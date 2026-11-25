using System;
using System.Collections.Generic;
using System.Text;

namespace Dacapo.V2
{
    /// <summary>배치 계산에 쓰는 값 (ChordPlacementRules에서 만듦). Affinity[a, b] = 도수 a와 b가 이웃할 때의 친화도 (0번은 안 씀)</summary>
    public sealed class PlacementSettings
    {
        public float[,] Affinity;
        /// <summary>집 코드의 도수 (출발 칸, StarTonic이면 별 칸도). 범위를 벗어나면 1</summary>
        public int Tonic = 1;
        public bool StarTonic;
        public float MaxShare;
        public int MaxAttempts;
    }

    /// <summary>배치 결과. Degrees[x, y] = 도수 (벽 = 0)</summary>
    public sealed class PlacementResult
    {
        public int[,] Degrees;
        public int Seed;        // 요청한 시드
        public int SeedUsed;    // 실제로 쓴 시드 (검사를 통과하지 못하면 1씩 올림)
        public int Attempts;
        public bool Passed;
        public string Problem;  // 통과하지 못했을 때 마지막 이유
        public int[] Counts;    // 도수별 칸 수 (0번은 안 씀)
    }

    /// <summary>
    /// 규칙 기반 무작위 코드 배치 (docs/prototype-v2.md 5장).
    /// 1) 시드를 정한다 (같은 시드 = 같은 배치).
    /// 2) 출발 칸은 집 코드(Tonic, 기본 1도), 별 칸도 집 코드(StarTonic).
    /// 3) 나머지 칸은 출발 칸에서 걸어서 가까운 순서(같으면 위→아래, 왼쪽→오른쪽, 걸어서 못 가는 칸은 맨해튼 거리로 맨 뒤)로 정한다.
    ///    후보 도수의 가중치 = 이미 정해진 상하좌우 이웃들과의 친화도를 곱한 값. 가중치에 비례해 고른다.
    /// 4) 모든 도수가 한 번 이상, 한 도수가 MaxShare 이하인지 검사하고, 아니면 시드를 1 올려 다시 만든다.
    /// </summary>
    public static class ChordPlacement
    {
        static readonly int[] DX = { 0, 0, -1, 1 };
        static readonly int[] DY = { -1, 1, 0, 0 };

        /// <summary>칸을 정하는 순서 (출발 칸 제외, 벽 제외)</summary>
        public static List<int> Order(StarMap m)
        {
            int n = m.CellCount;
            var dist = new int[n];
            for (int i = 0; i < n; i++) dist[i] = -1;
            var queue = new Queue<int>();
            dist[m.StartIndex] = 0; queue.Enqueue(m.StartIndex);
            while (queue.Count > 0)
            {
                int c = queue.Dequeue(), x = c % m.Width, y = c / m.Width;
                for (int d = 0; d < 4; d++)
                {
                    int nx = x + DX[d], ny = y + DY[d];
                    if (!m.InBounds(nx, ny)) continue;
                    int ni = m.Index(nx, ny);
                    if (!m.IsWalkable(ni) || dist[ni] >= 0) continue;
                    dist[ni] = dist[c] + 1; queue.Enqueue(ni);
                }
            }
            int sx = m.StartIndex % m.Width, sy = m.StartIndex / m.Width;
            var reachable = new List<int>(); var unreachable = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (i == m.StartIndex || !m.IsWalkable(i)) continue;
                (dist[i] >= 0 ? reachable : unreachable).Add(i);
            }
            // 칸 번호 = y * Width + x 이므로 번호 순서가 곧 "위→아래, 왼쪽→오른쪽"
            reachable.Sort((a, b) => dist[a] != dist[b] ? dist[a].CompareTo(dist[b]) : a.CompareTo(b));
            Func<int, int> manhattan = i => Math.Abs(i % m.Width - sx) + Math.Abs(i / m.Width - sy);
            unreachable.Sort((a, b) => manhattan(a) != manhattan(b) ? manhattan(a).CompareTo(manhattan(b)) : a.CompareTo(b));
            reachable.AddRange(unreachable);
            return reachable;
        }

        public static PlacementResult Generate(StarMap m, int degreeCount, PlacementSettings s, int seed)
        {
            var order = Order(m);
            PlacementResult last = null;
            for (int attempt = 0; attempt < Math.Max(1, s.MaxAttempts); attempt++)
            {
                int used = unchecked(seed + attempt);
                var degrees = GenerateOnce(m, degreeCount, s, new Random(used), order);
                int[] counts;
                string problem = Distribution(m, degrees, degreeCount, s.MaxShare, out counts);
                last = new PlacementResult { Degrees = degrees, Seed = seed, SeedUsed = used, Attempts = attempt + 1, Passed = problem == null, Problem = problem, Counts = counts };
                if (problem == null) return last;
            }
            return last;
        }

        static int[,] GenerateOnce(StarMap m, int n, PlacementSettings s, Random random, List<int> order)
        {
            var d = new int[m.Width, m.Height];
            if (n <= 0) return d;
            var fixedCell = new bool[m.CellCount];
            int tonic = s.Tonic >= 1 && s.Tonic <= n ? s.Tonic : 1;
            var start = m.CellOf(m.StartIndex);
            d[start.x, start.y] = tonic; fixedCell[m.StartIndex] = true;
            if (s.StarTonic)
                for (int i = 0; i < m.CellCount; i++)
                    if (m.KindAt(i) == CellKind.Star) { var c = m.CellOf(i); d[c.x, c.y] = tonic; fixedCell[i] = true; }

            var weights = new double[n + 1];
            foreach (int i in order)
            {
                if (fixedCell[i]) continue;
                int x = i % m.Width, y = i / m.Width;
                double sum = 0;
                for (int k = 1; k <= n; k++)
                {
                    double w = 1.0;
                    for (int dir = 0; dir < 4; dir++)
                    {
                        int nx = x + DX[dir], ny = y + DY[dir];
                        if (!m.InBounds(nx, ny)) continue;
                        int nd = d[nx, ny];
                        if (nd > 0) w *= s.Affinity[k, nd];
                    }
                    weights[k] = w; sum += w;
                }
                int pick;
                if (sum <= 0) pick = random.Next(n) + 1;
                else
                {
                    double r = random.NextDouble() * sum;
                    pick = n;
                    for (int k = 1; k <= n; k++) { r -= weights[k]; if (r < 0) { pick = k; break; } }
                }
                d[x, y] = pick;
            }
            return d;
        }

        /// <summary>분포 검사. 문제가 없으면 null</summary>
        public static string Distribution(StarMap m, int[,] d, int n, float maxShare, out int[] counts)
        {
            counts = new int[n + 1];
            int total = 0;
            for (int y = 0; y < m.Height; y++)
                for (int x = 0; x < m.Width; x++)
                {
                    if (m.KindAt(x, y) == CellKind.Wall) continue;
                    total++;
                    int v = d[x, y];
                    if (v >= 1 && v <= n) counts[v]++;
                }
            var sb = new StringBuilder();
            for (int k = 1; k <= n; k++)
            {
                if (counts[k] == 0) sb.Append(k).Append("도가 없음. ");
                else if (total > 0 && counts[k] > maxShare * total) sb.Append(k).Append("도가 ").Append((100.0 * counts[k] / total).ToString("F0")).Append("%. ");
            }
            return sb.Length == 0 ? null : sb.ToString().Trim();
        }

        /// <summary>
        /// 직접 적은 배치 (StarStage.chordLayout): 맵과 같은 크기의 문자 격자, 칸마다 도수 1~9.
        /// 크기가 다르면 false (problem에 이유). 도수가 아닌 글자나 팩에 없는 도수는 코드 없음(0)으로 두고 note에 알림.
        /// </summary>
        public static bool TryDesigned(StarMap m, string layout, int n, out int[,] d, out string problem, out string note)
        {
            d = null; problem = null; note = null;
            var lines = new List<string>();
            foreach (var raw in (layout ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length > 0) lines.Add(line);
            }
            if (lines.Count == 0) { problem = "직접 배치가 비어 있습니다."; return false; }
            if (lines.Count != m.Height) { problem = "직접 배치의 줄 수(" + lines.Count + ")가 맵(" + m.Height + ")과 다릅니다."; return false; }
            foreach (var line in lines)
                if (line.Length != m.Width) { problem = "직접 배치의 줄 길이(" + line.Length + ")가 맵(" + m.Width + ")과 다릅니다."; return false; }
            d = new int[m.Width, m.Height];
            int missing = 0;
            for (int y = 0; y < m.Height; y++)
                for (int x = 0; x < m.Width; x++)
                {
                    if (m.KindAt(x, y) == CellKind.Wall) continue;
                    char ch = lines[y][x];
                    int v = ch >= '1' && ch <= '9' ? ch - '0' : 0;
                    if (v > n) v = 0;
                    if (v == 0) missing++;
                    d[x, y] = v;
                }
            if (missing > 0) note = "코드가 없는 칸 " + missing + "개 (그 칸은 소리가 나지 않음)";
            return true;
        }
    }
}
