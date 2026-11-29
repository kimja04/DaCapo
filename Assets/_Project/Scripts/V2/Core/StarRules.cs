using System.Collections.Generic;

namespace Dacapo.V2
{
    /// <summary>
    /// 행동 하나에서 일어난 일 (화면·소리·기록용). 솔버는 null을 넘겨 기록을 생략합니다.
    /// </summary>
    public sealed class StepInfo
    {
        /// <summary>들어간 칸 순서. 글리산도는 지나간 칸 전부, 자동 복귀가 있으면 마지막에 복귀 지점</summary>
        public readonly List<int> Entered = new List<int>();
        /// <summary>Entered 중 자동 복귀 전까지의 개수 (자동 복귀가 없으면 Entered.Count)</summary>
        public int EnteredBeforeReturn;
        /// <summary>이번 행동으로 새로 얻은 줍기 비트</summary>
        public ulong Gained;
        /// <summary>^가 이번 행동에서 처음 발동한 Entered 위치. 없으면 -1</summary>
        public int PitchIndex = -1;
        public bool AutoReturned;

        public void Clear() { Entered.Clear(); EnteredBeforeReturn = 0; Gained = 0; PitchIndex = -1; AutoReturned = false; }
    }

    /// <summary>
    /// 프로토타입 v2 규칙 (docs/prototype-v2.md 2~3장). 상태(StarState)를 받아 바꾸기만 하고 다른 것은 기억하지 않습니다.
    /// 게임과 솔버가 이 코드를 함께 쓰므로 규칙은 여기에만 둡니다.
    ///
    /// 정한 해석
    /// - 예산이 0이거나 완주했으면 어떤 행동도 할 수 없다 (예산 0인 다카포·도돌이표 포함). 복귀만 예외.
    /// - "나들이에서 움직일 수 있음" = 이동·붙임줄·당김음·글리산도 중 하나라도 대상이 있음 (다카포는 나들이를 끝내므로 제외).
    ///   도돌이표는 이 조건을 만족할 때만 쓸 수 있고, 나들이 중 이 조건이 깨지면 자동 복귀한다.
    /// - 나들이 행동 수는 이동·붙임줄·당김음·글리산도만 센다. 다카포는 나들이를 그 자리에서 끝낸다.
    /// - 다카포는 아무것도 바뀌지 않는 경우(출발 칸에 있고 지나온 칸이 출발 칸뿐이며 나들이 중이 아님)에는 쓸 수 없다.
    /// </summary>
    public static class StarRules
    {
        // Dacapo.Direction 순서 (Up, Down, Left, Right)
        static readonly int[] DX = { 0, 0, -1, 1 };
        static readonly int[] DY = { -1, 1, 0, 0 };
        // 나이트 이동 8곳
        static readonly int[] KX = { 1, 2, 2, 1, -1, -2, -2, -1 };
        static readonly int[] KY = { -2, -1, 1, 2, 2, 1, -1, -2 };

        public const int MaxTargets = 8;

        public static StarState Initial(StarMap m)
        {
            var s = new StarState();
            s.Pos = m.StartIndex;
            s.Visited = Bits128.Single(m.StartIndex);
            return s;
        }

        public static int PopCount(ulong v)
        {
            v = v - ((v >> 1) & 0x5555555555555555UL);
            v = (v & 0x3333333333333333UL) + ((v >> 2) & 0x3333333333333333UL);
            v = (v + (v >> 4)) & 0x0F0F0F0F0F0F0F0FUL;
            return (int)((v * 0x0101010101010101UL) >> 56);
        }

        public static int Stars(StarMap m, in StarState s) { return PopCount(s.Picked & m.StarMask); }
        public static bool HasBudget(StarMap m, in StarState s) { return !s.Finished && s.Used < m.Budget; }
        public static bool CanFinish(StarMap m, in StarState s) { return !s.Finished && Stars(m, s) >= m.Settings.minStarsToFinish; }

        public static ActionKind ActionOf(ItemKind item)
        {
            switch (item)
            {
                case ItemKind.DaCapo: return ActionKind.DaCapo;
                case ItemKind.Tie: return ActionKind.Tie;
                case ItemKind.Syncopation: return ActionKind.Syncopation;
                case ItemKind.Glissando: return ActionKind.Glissando;
                default: return ActionKind.RepeatStart;
            }
        }

        /// <summary>행동에 필요한 아이템. 이동·복귀는 false</summary>
        public static bool ItemOf(ActionKind kind, out ItemKind item)
        {
            switch (kind)
            {
                case ActionKind.DaCapo: item = ItemKind.DaCapo; return true;
                case ActionKind.Tie: item = ItemKind.Tie; return true;
                case ActionKind.Syncopation: item = ItemKind.Syncopation; return true;
                case ActionKind.Glissando: item = ItemKind.Glissando; return true;
                case ActionKind.RepeatStart: item = ItemKind.Repeat; return true;
                default: item = ItemKind.DaCapo; return false;
            }
        }

        static bool Open(StarMap m, in StarState s, int x, int y)
        {
            if (!m.InBounds(x, y)) return false;
            int i = m.Index(x, y);
            return m.IsWalkable(i) && !s.Visited.Get(i);
        }

        // ---------------- 대상 칸 ----------------

        /// <summary>
        /// 행동의 대상 칸(도착 칸)을 buffer에 채우고 개수를 돌려줍니다. buffer 길이는 MaxTargets 이상.
        /// 아이템이 없거나 쓸 수 없으면 0입니다.
        /// </summary>
        public static int Targets(StarMap m, in StarState s, ActionKind kind, int[] buffer)
        {
            if (kind == ActionKind.RepeatReturn)
            {
                if (s.Finished || !s.InExcursion) return 0;
                buffer[0] = s.ReturnPos; return 1;
            }
            if (!HasBudget(m, s)) return 0;
            ItemKind item;
            if (ItemOf(kind, out item) && s.Count(item) <= 0) return 0;

            int px = s.Pos % m.Width, py = s.Pos / m.Width, n = 0;
            switch (kind)
            {
                case ActionKind.Move:
                    for (int d = 0; d < 4; d++)
                        if (Open(m, s, px + DX[d], py + DY[d])) buffer[n++] = m.Index(px + DX[d], py + DY[d]);
                    return n;

                case ActionKind.Tie:
                    for (int d = 0; d < 4; d++)
                    {
                        int mx = px + DX[d], my = py + DY[d];
                        if (!m.InBounds(mx, my)) continue; // 맵 밖은 건너뛸 수 없음
                        int mid = m.Index(mx, my);
                        if (m.IsWalkable(mid) && !s.Visited.Get(mid)) continue; // 아직 밟지 않은 칸은 건너뛸 수 없음
                        if (Open(m, s, px + 2 * DX[d], py + 2 * DY[d])) buffer[n++] = m.Index(px + 2 * DX[d], py + 2 * DY[d]);
                    }
                    return n;

                case ActionKind.Syncopation:
                    for (int k = 0; k < 8; k++)
                        if (Open(m, s, px + KX[k], py + KY[k])) buffer[n++] = m.Index(px + KX[k], py + KY[k]);
                    return n;

                case ActionKind.Glissando:
                    for (int d = 0; d < 4; d++)
                    {
                        int stop = GlideStop(m, s, px, py, d);
                        if (stop >= 0) buffer[n++] = stop;
                    }
                    return n;

                case ActionKind.DaCapo:
                    if (s.Pos == m.StartIndex && !s.InExcursion && s.Visited == Bits128.Single(m.StartIndex)) return 0;
                    buffer[0] = m.StartIndex; return 1;

                case ActionKind.RepeatStart:
                    if (s.InExcursion || !CanMoveInExcursion(m, s)) return 0;
                    buffer[0] = s.Pos; return 1;
            }
            return 0;
        }

        // 글리산도가 d 방향으로 멈추는 칸. 1칸도 못 가면 -1
        static int GlideStop(StarMap m, in StarState s, int px, int py, int d)
        {
            int x = px, y = py, steps = 0;
            while (Open(m, s, x + DX[d], y + DY[d])) { x += DX[d]; y += DY[d]; steps++; }
            return steps > 0 ? m.Index(x, y) : -1;
        }

        static readonly int[] scratch = new int[MaxTargets];

        public static bool CanCancelRepeat(StarMap m, in StarState s)
        {
            return !s.Finished && s.InExcursion && s.ExcursionLeft == m.Settings.repeatMaxMoves;
        }

        /// <summary>대상이 하나라도 있는지 (스레드 하나에서만 호출)</summary>
        public static bool Any(StarMap m, in StarState s, ActionKind kind) { return Targets(m, s, kind, scratch) > 0; }

        /// <summary>이동·붙임줄·당김음·글리산도 중 하나라도 할 수 있는지 (아이템 개수 포함)</summary>
        public static bool CanMoveInExcursion(StarMap m, in StarState s)
        {
            return Any(m, s, ActionKind.Move) || Any(m, s, ActionKind.Tie) || Any(m, s, ActionKind.Syncopation) || Any(m, s, ActionKind.Glissando);
        }

        /// <summary>복귀를 뺀 행동이 하나라도 있는지. 없으면 더 진행할 수 없는 상태</summary>
        public static bool HasAnyAction(StarMap m, in StarState s)
        {
            return CanMoveInExcursion(m, s) || Any(m, s, ActionKind.DaCapo) || Any(m, s, ActionKind.RepeatStart);
        }

        /// <summary>할 수 있는 모든 행동 (솔버용)</summary>
        public static void LegalActions(StarMap m, in StarState s, List<StarAction> result, int[] buffer)
        {
            result.Clear();
            for (int k = 0; k <= (int)ActionKind.RepeatReturn; k++)
            {
                // 제자리에서 취소하면 시작 전 상태로 돌아가므로 탐색할 경로가 되지 않는다.
                if ((ActionKind)k == ActionKind.RepeatReturn && CanCancelRepeat(m, s)) continue;
                int n = Targets(m, s, (ActionKind)k, buffer);
                for (int i = 0; i < n; i++) result.Add(new StarAction((ActionKind)k, buffer[i]));
            }
        }

        /// <summary>글리산도로 target에 갈 때 들어가는 칸 순서 (target 포함). target이 같은 줄이 아니면 비어 있음</summary>
        public static void GlidePath(StarMap m, int from, int target, List<int> result)
        {
            result.Clear();
            int fx = from % m.Width, fy = from / m.Width, tx = target % m.Width, ty = target / m.Width;
            if ((fx != tx && fy != ty) || from == target) return;
            int dx = tx > fx ? 1 : tx < fx ? -1 : 0, dy = ty > fy ? 1 : ty < fy ? -1 : 0;
            int x = fx, y = fy;
            while (x != tx || y != ty) { x += dx; y += dy; result.Add(m.Index(x, y)); }
        }

        // ---------------- 적용 ----------------

        static readonly int[] check = new int[MaxTargets];

        /// <summary>규칙에 맞으면 적용하고 true. 맞지 않으면 상태를 바꾸지 않고 false</summary>
        public static bool TryApply(StarMap m, ref StarState s, StarAction a, StepInfo info)
        {
            int n = Targets(m, s, a.Kind, check);
            bool ok = false;
            for (int i = 0; i < n; i++) if (check[i] == a.Target) { ok = true; break; }
            if (!ok) return false;
            ApplyUnchecked(m, ref s, a, info);
            return true;
        }

        /// <summary>LegalActions/Targets로 확인한 행동을 적용합니다 (검사 생략).</summary>
        public static void ApplyUnchecked(StarMap m, ref StarState s, StarAction a, StepInfo info)
        {
            if (info != null) info.Clear();
            ItemKind item;
            if (ItemOf(a.Kind, out item)) s.AddItem(item, -1);
            bool counts = false; // 나들이 행동 수에 들어가는 행동인지

            switch (a.Kind)
            {
                case ActionKind.Move:
                case ActionKind.Tie:
                case ActionKind.Syncopation:
                    Enter(m, ref s, a.Target, info);
                    s.Used++; counts = true;
                    break;

                case ActionKind.Glissando:
                {
                    int fx = s.Pos % m.Width, fy = s.Pos / m.Width, tx = a.Target % m.Width, ty = a.Target / m.Width;
                    int dx = tx > fx ? 1 : tx < fx ? -1 : 0, dy = ty > fy ? 1 : ty < fy ? -1 : 0;
                    int x = fx, y = fy;
                    while (x != tx || y != ty) { x += dx; y += dy; Enter(m, ref s, m.Index(x, y), info); }
                    s.Used++; counts = true;
                    break;
                }

                case ActionKind.DaCapo:
                    s.Visited = Bits128.Single(m.StartIndex);
                    s.InExcursion = false; s.ExcursionLeft = 0;
                    Enter(m, ref s, m.StartIndex, info);
                    break;

                case ActionKind.RepeatStart:
                    s.InExcursion = true;
                    s.ReturnPos = s.Pos;
                    s.ExcursionLeft = m.Settings.repeatMaxMoves;
                    s.VisitedAtExcursion = s.Visited;
                    if (info != null) info.Entered.Add(s.Pos);
                    break;

                case ActionKind.RepeatReturn:
                    Return(m, ref s, info);
                    break;
            }

            if (info != null) info.EnteredBeforeReturn = info.Entered.Count;

            // 나들이: 행동 수를 세고, 다 썼거나 더 움직일 수 없으면 바로 복귀 (그 행동과 한 묶음)
            if (counts && s.InExcursion)
            {
                s.ExcursionLeft--;
                if (s.ExcursionLeft <= 0 || !CanMoveInExcursion(m, s))
                {
                    Return(m, ref s, info);
                    if (info != null) info.AutoReturned = true;
                }
            }
        }

        static void Return(StarMap m, ref StarState s, StepInfo info)
        {
            if (m.Settings.repeatClearsExcursion) s.Visited = s.VisitedAtExcursion;
            s.Pos = s.ReturnPos;
            s.Visited.Set(s.Pos);
            s.InExcursion = false;
            s.ExcursionLeft = 0;
            if (info != null) info.Entered.Add(s.Pos);
        }

        static void Enter(StarMap m, ref StarState s, int cell, StepInfo info)
        {
            s.Pos = cell;
            s.Visited.Set(cell);
            if (info != null) info.Entered.Add(cell);
            int p = m.PickupOf(cell);
            if (p < 0) return;
            ulong bit = 1UL << p;
            if ((s.Picked & bit) != 0) return; // 이미 얻은 별·아이템은 다시 생기지 않음
            s.Picked |= bit;
            if (info != null) info.Gained |= bit;
            var kind = m.KindAt(cell);
            ItemKind item;
            if (StarMap.TryItemOf(kind, out item)) s.AddItem(item, +1);
            else if (kind == CellKind.PitchUp && !s.PitchUp)
            {
                s.PitchUp = true;
                if (info != null) info.PitchIndex = info.Entered.Count - 1;
            }
        }
    }
}
