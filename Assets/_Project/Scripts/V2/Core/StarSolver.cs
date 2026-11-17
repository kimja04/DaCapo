using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Dacapo.V2
{
    /// <summary>솔버 설정</summary>
    public sealed class SolverOptions
    {
        /// <summary>질문(조합) 하나에 쓸 수 있는 최대 시간(초). 넘으면 "시간 초과로 미확인"</summary>
        public double secondsPerQuery = 30.0;
        /// <summary>상태 기억 표의 최대 크기. 넘으면 더 기억하지 않고 계속 탐색합니다 (결과는 같고 느려질 뿐).</summary>
        public int maxTableEntries = 3000000;
        /// <summary>서로 다른 풀이를 이 개수까지만 모읍니다.</summary>
        public int maxDistinct = 20;
        /// <summary>진행 표시 (약 0.25초마다). true를 돌려주면 취소합니다.</summary>
        public Func<string, bool> progress;
    }

    /// <summary>풀이 하나. 행동 순서와 요약(별을 얻은 순서, 쓴 아이템 종류)</summary>
    public sealed class StarSolution
    {
        public readonly List<StarAction> Actions = new List<StarAction>();
        public int Moves;
        /// <summary>별을 얻은 순서 (별 번호 0부터, StarSolver.StarCell로 칸 확인)</summary>
        public int[] StarOrder;
        /// <summary>쓴 아이템 종류 비트 (1 &lt;&lt; ItemKind)</summary>
        public int ItemTypes;
    }

    /// <summary>질문 하나의 결과</summary>
    public sealed class SolverResult
    {
        public ulong Target;
        public int Bound;
        public bool Found;
        /// <summary>찾은 가장 짧은 이동 수. Complete면 최소가 확인된 값</summary>
        public int MinMoves = -1;
        /// <summary>시간 초과·취소 없이 끝까지 확인했는지</summary>
        public bool Complete;
        public bool Cancelled;
        /// <summary>서로 다른 풀이 수가 maxDistinct에 닿아 멈췄는지 (Enumerate)</summary>
        public bool Capped;
        public long Nodes;
        public double Seconds;
        public readonly List<StarSolution> Solutions = new List<StarSolution>();
    }

    /// <summary>
    /// 프로토타입 v2 맵 솔버 (docs/prototype-v2.md 4장). 규칙은 StarRules를 그대로 씁니다.
    ///
    /// 탐색: 깊이 우선 + 분기 한정.
    ///  - 하한(h): 남은 별마다 "아이템을 지금 쓸 수 있는 개수만큼 쓰고, 지나온 칸을 무시한" 완화 거리.
    ///    출발점은 현재 칸, (다카포가 남아 있으면) 출발 칸, (나들이 중이면) 복귀 지점 중 가장 가까운 곳. 남은 별 중 최댓값.
    ///    완화 거리는 실제 거리보다 항상 짧거나 같으므로 최소값을 놓치지 않습니다.
    ///  - 상태 기억: 같은 상태(위치, 지나온 칸, 얻은 것, 인벤토리, 나들이)를 같거나 적은 예산으로 이미 봤으면 그만 봅니다.
    ///  - 하한이 작은 행동부터 봅니다.
    /// "서로 다른 풀이" = 별을 얻은 순서나 쓴 아이템 종류가 다른 풀이 (문서 4장).
    /// </summary>
    public sealed class StarSolver
    {
        const int Inf = 1 << 20;

        readonly StarMap m;
        readonly SolverOptions opt;
        readonly int starCount;
        readonly int[] starCells;
        readonly ulong[] starBits;
        readonly ulong[] typeMask = new ulong[StarMap.ItemTypes];
        readonly ulong pitchMask;
        readonly int tMax, sMax, gMax, layers;
        readonly int[][] relax; // [별][칸 * layers + layer]

        public StarMap Map { get { return m; } }
        public int StarCount { get { return starCount; } }
        public int StarCell(int star) { return starCells[star]; }
        public ulong StarBit(int star) { return starBits[star]; }
        public ulong AllStars { get { return m.StarMask; } }

        public StarSolver(StarMap map, SolverOptions options = null)
        {
            m = map;
            opt = options ?? new SolverOptions();
            var cells = new List<int>(); var bits = new List<ulong>();
            for (int p = 0; p < m.PickupCount; p++)
            {
                int c = m.CellOfPickup(p);
                var kind = m.KindAt(c);
                if (kind == CellKind.Star) { cells.Add(c); bits.Add(1UL << p); }
                else if (kind == CellKind.PitchUp) pitchMask |= 1UL << p;
                ItemKind item;
                if (StarMap.TryItemOf(kind, out item)) typeMask[(int)item] |= 1UL << p;
            }
            starCells = cells.ToArray(); starBits = bits.ToArray(); starCount = starCells.Length;
            tMax = StarRules.PopCount(typeMask[(int)ItemKind.Tie]);
            sMax = StarRules.PopCount(typeMask[(int)ItemKind.Syncopation]);
            gMax = StarRules.PopCount(typeMask[(int)ItemKind.Glissando]);
            layers = (tMax + 1) * (sMax + 1) * (gMax + 1);
            relax = new int[starCount][];
            for (int k = 0; k < starCount; k++) relax[k] = RelaxedFrom(starCells[k]);
        }

        // ---------------- 거리 ----------------

        static readonly int[] DX = { 0, 0, -1, 1 };
        static readonly int[] DY = { -1, 1, 0, 0 };
        static readonly int[] KX = { 1, 2, 2, 1, -1, -2, -2, -1 };
        static readonly int[] KY = { -2, -1, 1, 2, 2, 1, -1, -2 };

        bool Walkable(int x, int y) { return m.InBounds(x, y) && m.IsWalkable(m.Index(x, y)); }

        /// <summary>아이템 없이 걸어서 가는 거리 (지나온 칸 무시). 닿을 수 없으면 -1</summary>
        public int[] WalkDistances(int from)
        {
            var dist = new int[m.CellCount];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            var queue = new Queue<int>();
            dist[from] = 0; queue.Enqueue(from);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), x = c % m.Width, y = c / m.Width;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], ny = y + DY[d];
                    if (!Walkable(nx, ny)) continue;
                    int n = m.Index(nx, ny);
                    if (dist[n] >= 0) continue;
                    dist[n] = dist[c] + 1; queue.Enqueue(n);
                }
            }
            return dist;
        }

        int Layer(int t, int s, int g) { return (t * (sMax + 1) + s) * (gMax + 1) + g; }

        // 완화 그래프(지나온 칸 무시, 글리산도는 벽 앞까지 아무 칸에나 멈춤)에서 star 칸까지의 거리.
        // 이 그래프는 양방향이라 star에서 퍼져 나간 거리 = star까지의 거리. 마지막에 "아이템을 그 개수 이하로 쓴" 최솟값으로 바꾼다.
        int[] RelaxedFrom(int star)
        {
            int n = m.CellCount;
            var dist = new int[n * layers];
            for (int i = 0; i < dist.Length; i++) dist[i] = Inf;
            var queue = new Queue<int>();
            int startState = star * layers + Layer(0, 0, 0);
            dist[startState] = 0; queue.Enqueue(startState);
            while (queue.Count > 0)
            {
                int st = queue.Dequeue();
                int c = st / layers, layer = st % layers;
                int g = layer % (gMax + 1), s = (layer / (gMax + 1)) % (sMax + 1), t = layer / ((gMax + 1) * (sMax + 1));
                int x = c % m.Width, y = c / m.Width, nd = dist[st] + 1;
                Action<int, int> visit = (cell, lay) =>
                {
                    int idx = cell * layers + lay;
                    if (dist[idx] <= nd) return;
                    dist[idx] = nd; queue.Enqueue(idx);
                };
                for (int d = 0; d < 4; d++)
                {
                    if (Walkable(x + DX[d], y + DY[d])) visit(m.Index(x + DX[d], y + DY[d]), layer);
                    if (t < tMax && m.InBounds(x + DX[d], y + DY[d]) && Walkable(x + 2 * DX[d], y + 2 * DY[d]))
                        visit(m.Index(x + 2 * DX[d], y + 2 * DY[d]), Layer(t + 1, s, g));
                    if (g < gMax)
                    {
                        int gx = x + DX[d], gy = y + DY[d];
                        while (Walkable(gx, gy)) { visit(m.Index(gx, gy), Layer(t, s, g + 1)); gx += DX[d]; gy += DY[d]; }
                    }
                }
                if (s < sMax)
                    for (int k = 0; k < 8; k++)
                        if (Walkable(x + KX[k], y + KY[k])) visit(m.Index(x + KX[k], y + KY[k]), Layer(t, s + 1, g));
            }
            // 쓴 개수 "정확히" → "이하"
            for (int c = 0; c < n; c++)
                for (int t = 0; t <= tMax; t++)
                    for (int s = 0; s <= sMax; s++)
                        for (int g = 0; g <= gMax; g++)
                        {
                            int best = dist[c * layers + Layer(t, s, g)];
                            if (t > 0) best = Math.Min(best, dist[c * layers + Layer(t - 1, s, g)]);
                            if (s > 0) best = Math.Min(best, dist[c * layers + Layer(t, s - 1, g)]);
                            if (g > 0) best = Math.Min(best, dist[c * layers + Layer(t, s, g - 1)]);
                            dist[c * layers + Layer(t, s, g)] = best;
                        }
            return dist;
        }

        int Heuristic(in StarState s, ulong target)
        {
            ulong rem = target & ~s.Picked;
            if (rem == 0) return 0;
            int ta = Math.Min(tMax, s.Count(ItemKind.Tie) + StarRules.PopCount(typeMask[(int)ItemKind.Tie] & ~s.Picked));
            int sa = Math.Min(sMax, s.Count(ItemKind.Syncopation) + StarRules.PopCount(typeMask[(int)ItemKind.Syncopation] & ~s.Picked));
            int ga = Math.Min(gMax, s.Count(ItemKind.Glissando) + StarRules.PopCount(typeMask[(int)ItemKind.Glissando] & ~s.Picked));
            bool daCapo = s.Count(ItemKind.DaCapo) > 0 || (typeMask[(int)ItemKind.DaCapo] & ~s.Picked) != 0;
            int layer = Layer(ta, sa, ga), h = 0;
            for (int k = 0; k < starCount; k++)
            {
                if ((rem & starBits[k]) == 0) continue;
                var D = relax[k];
                int d = D[s.Pos * layers + layer];
                if (daCapo) d = Math.Min(d, D[m.StartIndex * layers + layer]);
                if (s.InExcursion) d = Math.Min(d, D[s.ReturnPos * layers + layer]);
                if (d > h) h = d;
            }
            return h;
        }

        // ---------------- 탐색 ----------------

        struct Key : IEquatable<Key>
        {
            public ulong VLo, VHi, Picked, XLo, XHi;
            public uint Inv;
            public int Pos, Ret, Extra;
            public bool Equals(Key o)
            {
                return VLo == o.VLo && VHi == o.VHi && Picked == o.Picked && Inv == o.Inv && Pos == o.Pos &&
                    Ret == o.Ret && Extra == o.Extra && XLo == o.XLo && XHi == o.XHi;
            }
            public override bool Equals(object obj) { return obj is Key && Equals((Key)obj); }
            public override int GetHashCode()
            {
                unchecked
                {
                    ulong h = VLo * 0x9E3779B97F4A7C15UL ^ VHi * 0xC2B2AE3D27D4EB4FUL ^ Picked * 0x165667B19E3779F9UL ^ XLo ^ (XHi << 7);
                    h ^= (ulong)Inv * 0x27D4EB2F165667C5UL ^ (ulong)(uint)Pos << 40 ^ (ulong)(uint)Ret << 20 ^ (ulong)(uint)Extra << 50;
                    return (int)(h ^ (h >> 32));
                }
            }
        }

        // 탐색 한 번의 상태
        ulong target;
        int bound, maxDepth;
        bool enumerate, requireExcursion;
        Dictionary<Key, int> table;
        SolverResult result;
        HashSet<long> signatures;
        Stopwatch watch;
        double lastProgress;
        string label;
        bool abort;
        StarAction[] stack;
        List<StarAction>[] actionLists;
        int[][] buffers;
        StarState[][] children;
        int[][] childH, order;

        /// <summary>target 별을 모두 얻는 가장 짧은 이동 수 (bound 이하에서). requireExcursion이면 별 하나 이상을 나들이 중에 얻어야 함</summary>
        public SolverResult MinMoves(ulong target, int bound, bool requireExcursion = false, string label = "")
        {
            return Run(target, bound, false, requireExcursion, label);
        }

        /// <summary>maxMoves 이하로 target 별을 모두 얻는 서로 다른 풀이를 모읍니다 (maxDistinct개까지).</summary>
        public SolverResult Enumerate(ulong target, int maxMoves, bool requireExcursion = false, string label = "")
        {
            return Run(target, maxMoves, true, requireExcursion, label);
        }

        SolverResult Run(ulong target, int bound, bool enumerate, bool requireExcursion, string label)
        {
            this.target = target & m.StarMask; this.bound = bound; this.enumerate = enumerate;
            this.requireExcursion = requireExcursion; this.label = label;
            result = new SolverResult { Target = this.target, Bound = bound };
            table = new Dictionary<Key, int>(1 << 16);
            signatures = new HashSet<long>();
            abort = false;
            maxDepth = bound + m.PickupCount + 4;
            stack = new StarAction[maxDepth + 1];
            actionLists = new List<StarAction>[maxDepth + 1];
            buffers = new int[maxDepth + 1][];
            children = new StarState[maxDepth + 1][];
            childH = new int[maxDepth + 1][];
            order = new int[maxDepth + 1][];
            watch = Stopwatch.StartNew();
            lastProgress = 0;

            if (m.IsUsable) Dfs(StarRules.Initial(m), 0, false, 0);

            result.Seconds = watch.Elapsed.TotalSeconds;
            result.Complete = !abort;
            table = null;
            return result;
        }

        void Dfs(StarState s, int starOrder, bool exStar, int depth)
        {
            if (abort) return;
            if ((++result.Nodes & 0x1FFF) == 0)
            {
                double t = watch.Elapsed.TotalSeconds;
                if (t > opt.secondsPerQuery) { abort = true; return; }
                if (opt.progress != null && t - lastProgress > 0.25)
                {
                    lastProgress = t;
                    if (opt.progress(label + "  " + result.Nodes.ToString("N0") + " 노드, " + t.ToString("F1") + "초"))
                    { abort = true; result.Cancelled = true; return; }
                }
            }

            if (s.Used > bound) return;
            if ((s.Picked & target) == target && (!requireExcursion || exStar)) { OnSolution(s, starOrder, depth); return; }
            if (s.Used + Heuristic(s, target) > bound) return;
            if (depth >= maxDepth) return;

            var key = MakeKey(s, starOrder, exStar);
            int seen;
            if (table.TryGetValue(key, out seen) && seen <= s.Used) return;
            if (table.Count < opt.maxTableEntries || table.ContainsKey(key)) table[key] = s.Used;

            if (actionLists[depth] == null)
            {
                actionLists[depth] = new List<StarAction>(32);
                buffers[depth] = new int[StarRules.MaxTargets];
                children[depth] = new StarState[40];
                childH[depth] = new int[40];
                order[depth] = new int[40];
            }
            var list = actionLists[depth];
            StarRules.LegalActions(m, s, list, buffers[depth]);
            var kids = children[depth]; var hs = childH[depth]; var ord = order[depth];
            int count = 0;
            for (int i = 0; i < list.Count && i < kids.Length; i++)
            {
                var c = s;
                StarRules.ApplyUnchecked(m, ref c, list[i], null);
                int h = c.Used + Heuristic(c, target);
                if (h > bound) continue;
                kids[i] = c; hs[i] = h; ord[count++] = i;
            }
            // 하한이 작은 행동부터 (삽입 정렬, 개수가 작음)
            for (int a = 1; a < count; a++)
            {
                int v = ord[a], b = a - 1;
                while (b >= 0 && hs[ord[b]] > hs[v]) { ord[b + 1] = ord[b]; b--; }
                ord[b + 1] = v;
            }
            for (int a = 0; a < count; a++)
            {
                int i = ord[a];
                var c = kids[i];
                var action = list[i];
                ulong newStars = c.Picked & ~s.Picked & m.StarMask;
                int childOrder = starOrder;
                bool childEx = exStar;
                if (newStars != 0)
                {
                    if (enumerate)
                        for (int k = 0; k < starCount; k++)
                            if ((newStars & starBits[k]) != 0) childOrder = childOrder * (starCount + 1) + k + 1;
                    if (s.InExcursion && action.Kind != ActionKind.DaCapo && action.Kind != ActionKind.RepeatReturn) childEx = true;
                }
                stack[depth] = action;
                Dfs(c, childOrder, childEx, depth + 1);
                if (abort) return;
                // 최소 찾기에서는 bound가 줄어들 수 있으므로 남은 형제를 다시 거른다
                if (!enumerate && a + 1 < count && hs[ord[a + 1]] > bound) break;
            }
        }

        Key MakeKey(in StarState s, int starOrder, bool exStar)
        {
            var k = new Key
            {
                VLo = s.Visited.Lo, VHi = s.Visited.Hi, Picked = s.Picked & ~pitchMask, Inv = s.Inventory, Pos = s.Pos,
                Extra = (enumerate ? starOrder : 0) * 2 + (requireExcursion && exStar ? 1 : 0),
            };
            if (s.InExcursion)
            {
                k.Ret = s.ReturnPos * 256 + s.ExcursionLeft + 1;
                if (m.Settings.repeatClearsExcursion) { k.XLo = s.VisitedAtExcursion.Lo; k.XHi = s.VisitedAtExcursion.Hi; }
            }
            return k;
        }

        int ItemTypesUsed(in StarState s)
        {
            int types = 0;
            for (int t = 0; t < StarMap.ItemTypes; t++)
                if (StarRules.PopCount(typeMask[t] & s.Picked) - s.Count((ItemKind)t) > 0) types |= 1 << t;
            return types;
        }

        void OnSolution(in StarState s, int starOrder, int depth)
        {
            result.Found = true;
            if (!enumerate)
            {
                if (result.MinMoves >= 0 && s.Used >= result.MinMoves) return;
                result.MinMoves = s.Used;
                result.Solutions.Clear();
                result.Solutions.Add(MakeSolution(s, starOrder, depth));
                bound = s.Used - 1; // 더 짧은 풀이만 찾는다
                return;
            }
            if (result.MinMoves < 0 || s.Used < result.MinMoves) result.MinMoves = s.Used;
            int types = ItemTypesUsed(s);
            long sig = (long)starOrder * 64 + types;
            if (!signatures.Add(sig)) return;
            result.Solutions.Add(MakeSolution(s, starOrder, depth));
            if (result.Solutions.Count >= opt.maxDistinct) { result.Capped = true; abort = true; }
        }

        StarSolution MakeSolution(in StarState s, int starOrder, int depth)
        {
            var sol = new StarSolution { Moves = s.Used, ItemTypes = ItemTypesUsed(s) };
            for (int i = 0; i < depth; i++) sol.Actions.Add(stack[i]);
            // 별 순서는 최소 찾기에서는 따로 기록하지 않으므로 다시 따라가며 구한다
            var stars = new List<int>();
            var st = StarRules.Initial(m);
            foreach (var a in sol.Actions)
            {
                var before = st.Picked;
                StarRules.ApplyUnchecked(m, ref st, a, null);
                ulong got = st.Picked & ~before & m.StarMask;
                for (int k = 0; k < starCount; k++) if ((got & starBits[k]) != 0) stars.Add(k);
            }
            sol.StarOrder = stars.ToArray();
            return sol;
        }
    }
}
