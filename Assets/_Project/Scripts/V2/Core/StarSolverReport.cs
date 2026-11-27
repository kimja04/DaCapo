using System;
using System.Collections.Generic;
using System.Text;

namespace Dacapo.V2
{
    /// <summary>솔버 보고서 한 번의 결과</summary>
    public sealed class SolverReport
    {
        public string Text;
        public readonly List<string> Conditions = new List<string>();
        public bool AllPass;
        public bool Cancelled;
        public double Seconds;
        /// <summary>별 전부의 최소 이동 수 (예산 안에서 못 찾으면 -1)</summary>
        public int MinAllStars = -1;
    }

    /// <summary>
    /// 맵 설계 조건(docs/prototype-v2.md 4장)을 솔버로 확인하고 읽기 쉬운 보고서를 만듭니다.
    /// 에디터 메뉴(Dacapo > V2 > Run Solver)가 이 결과를 Console과 파일로 남깁니다.
    /// </summary>
    public static class StarSolverReport
    {
        public static SolverReport Build(StarMap m, string stageName, SolverOptions options)
        {
            var report = new SolverReport();
            var sb = new StringBuilder();
            var started = DateTime.UtcNow;
            var solver = new StarSolver(m, options);
            int n = solver.StarCount, budget = m.Budget;

            sb.AppendLine("=== DaCapo v2 솔버: " + stageName + " ===");
            sb.AppendLine("크기 " + m.Width + "×" + m.Height + ", 별 " + n + "개, 예산 " + budget + ", minStarsToFinish " + m.Settings.minStarsToFinish +
                ", repeatMaxMoves " + m.Settings.repeatMaxMoves);
            sb.AppendLine(Grid(m, solver));
            foreach (var p in m.Problems) sb.AppendLine("맵 경고: " + p);
            if (!m.IsUsable || n == 0)
            {
                sb.AppendLine("맵을 쓸 수 없거나 별이 없습니다.");
                report.Text = sb.ToString();
                return report;
            }

            // 1) 아이템 없이 걸어서
            var walk = solver.WalkDistances(m.StartIndex);
            sb.AppendLine("[아이템 없이 걸어서 닿는 거리]");
            int walkReachable = 0; bool someUnreachable = false;
            for (int k = 0; k < n; k++)
            {
                int d = walk[solver.StarCell(k)];
                if (d >= 0) walkReachable++; else someUnreachable = true;
                sb.AppendLine("  " + StarName(solver, k) + ": " + (d >= 0 ? d + "칸" : "걸어서 닿을 수 없음"));
            }

            // 2) 별 조합마다 최소 이동 수
            sb.AppendLine();
            sb.AppendLine("[별 조합별 최소 이동 수 (예산 " + budget + " 이하에서, 아이템 사용 가능)]");
            var bySize = new List<SolverResult>[n + 1];
            for (int i = 0; i <= n; i++) bySize[i] = new List<SolverResult>();
            var allResults = new List<SolverResult>();
            for (int mask = 1; mask < (1 << n); mask++)
            {
                ulong t = 0; int size = 0;
                for (int k = 0; k < n; k++) if ((mask & (1 << k)) != 0) { t |= solver.StarBit(k); size++; }
                var r = solver.MinMoves(t, budget, false, "조합 " + StarSet(solver, t));
                allResults.Add(r); bySize[size].Add(r);
                if (r.Cancelled) { report.Cancelled = true; break; }
            }
            allResults.Sort((a, b) => StarRules.PopCount(a.Target) != StarRules.PopCount(b.Target)
                ? StarRules.PopCount(a.Target).CompareTo(StarRules.PopCount(b.Target)) : a.Target.CompareTo(b.Target));
            foreach (var r in allResults)
                sb.AppendLine("  " + StarSet(solver, r.Target).PadRight(12) + "  " + MovesText(r) + "   (" + r.Nodes.ToString("N0") + " 노드, " + r.Seconds.ToString("F2") + "초)");

            sb.AppendLine();
            sb.AppendLine("[별 개수별 최소 이동 수]");
            var minBySize = new int[n + 1];
            var allComplete = true;
            for (int size = 1; size <= n; size++)
            {
                int best = -1; string which = ""; int solvable = 0; bool complete = true;
                foreach (var r in bySize[size])
                {
                    if (!r.Complete) complete = false;
                    if (!r.Found) continue;
                    solvable++;
                    if (best < 0 || r.MinMoves < best) { best = r.MinMoves; which = StarSet(solver, r.Target); }
                }
                if (!complete) allComplete = false;
                minBySize[size] = best;
                sb.AppendLine("  별 " + size + "개: " + (best >= 0 ? best + "번 (" + which + ")" : "예산 안에서 불가") +
                    ", 예산 안에서 가능한 조합 " + solvable + " / " + bySize[size].Count + (complete ? "" : "  ※ 시간 초과 있음"));
            }

            // 3) 별 전부: 서로 다른 최단 풀이
            sb.AppendLine();
            var allTarget = solver.AllStars;
            var fullMin = bySize[n].Count > 0 ? bySize[n][0] : null;
            SolverResult distinct = null;
            if (fullMin != null && fullMin.Found && !report.Cancelled)
            {
                report.MinAllStars = fullMin.MinMoves;
                distinct = solver.Enumerate(allTarget, fullMin.MinMoves, false, "별 전부 최단 풀이 모으기");
                if (distinct.Cancelled) report.Cancelled = true;
                sb.AppendLine("[별 " + n + "개 최단 풀이 (" + fullMin.MinMoves + "번)] 서로 다른 풀이 " + distinct.Solutions.Count +
                    (distinct.Capped ? "개 이상 (" + distinct.Solutions.Count + "개에서 멈춤)" : distinct.Complete ? "개" : "개 (시간 초과, 더 있을 수 있음)") +
                    "  (" + distinct.Seconds.ToString("F2") + "초)");
                for (int i = 0; i < distinct.Solutions.Count && i < 2; i++)
                    sb.AppendLine(DescribeSolution(m, solver, distinct.Solutions[i], "예시 " + (i + 1)));
                if (distinct.Solutions.Count > 2)
                {
                    sb.AppendLine("  나머지 풀이 요약:");
                    for (int i = 2; i < distinct.Solutions.Count; i++)
                        sb.AppendLine("    " + Summary(solver, distinct.Solutions[i]));
                }
            }
            else sb.AppendLine("[별 " + n + "개] 예산 " + budget + " 안에서 풀이를 찾지 못했습니다.");

            // 4) 도돌이표로 막다른 별
            sb.AppendLine();
            SolverResult repeat = null;
            if (!report.Cancelled)
            {
                repeat = solver.MinMoves(allTarget, budget, true, "도돌이표 나들이 중 별 얻기");
                if (repeat.Cancelled) report.Cancelled = true;
                sb.AppendLine("[도돌이표 나들이 중에 별을 얻는 별 " + n + "개 풀이] " + MovesText(repeat) + "  (" + repeat.Seconds.ToString("F2") + "초)");
                if (repeat.Found) sb.AppendLine(DescribeSolution(m, solver, repeat.Solutions[0], "예시"));
            }

            // 5) 설계 조건
            int pairs = 0; bool pairsComplete = true;
            foreach (var r in bySize[Math.Min(2, n)]) { if (r.Found) pairs++; if (!r.Complete) pairsComplete = false; }
            bool fullOk = fullMin != null && fullMin.Found;
            bool fullComplete = fullMin != null && fullMin.Complete;
            int distinctCount = distinct != null ? distinct.Solutions.Count : 0;

            Cond(report, walkReachable >= 1, true, "아이템 없이 별 1개 이상 (걸어서 닿는 별 " + walkReachable + "개)");
            Cond(report, pairs >= 3, pairsComplete || pairs >= 3, "별 2개 조합 3가지 이상 (" + pairs + "가지)");
            Cond(report, fullOk && distinctCount >= 2, fullComplete || distinctCount >= 2, "별 " + n + "개를 예산 안에서, 서로 다른 최단 풀이 2개 이상 (" + distinctCount + (distinct != null && distinct.Capped ? "개 이상)" : "개)"));
            Cond(report, someUnreachable, true, "아이템 없이는 별 " + n + "개 불가 (걸어서 닿을 수 없는 별이 있음)");
            Cond(report, fullOk && fullMin.MinMoves == budget, fullComplete, "예산 = 별 " + n + "개 최단 이동 수 (예산 " + budget + ", 최단 " + (fullOk ? fullMin.MinMoves.ToString() : "없음") + ")");
            bool slack2 = n >= 2 && minBySize[2] >= 0 && minBySize[2] < budget;
            bool slack3 = n >= 3 && minBySize[3] >= 0 && minBySize[3] < budget;
            Cond(report, slack2 && slack3, allComplete || (slack2 && slack3), "별 2개·3개는 예산이 남는 풀이 (최소 " + minBySize[Math.Min(2, n)] + "번, " + (n >= 3 ? minBySize[3].ToString() : "-") + "번)");
            Cond(report, repeat != null && repeat.Found, repeat != null && repeat.Complete, "도돌이표 나들이로 막다른 별을 얻는 별 " + n + "개 풀이" + (repeat != null && repeat.Found ? " (" + repeat.MinMoves + "번)" : ""));

            report.AllPass = !report.Cancelled;
            foreach (var c in report.Conditions) if (!c.StartsWith("PASS")) report.AllPass = false;
            report.Seconds = (DateTime.UtcNow - started).TotalSeconds;

            sb.AppendLine();
            sb.AppendLine("[설계 조건]");
            foreach (var c in report.Conditions) sb.AppendLine("  " + c);
            sb.AppendLine();
            sb.AppendLine("전체 실행 시간 " + report.Seconds.ToString("F1") + "초" + (report.Cancelled ? " (취소됨)" : ""));
            report.Text = sb.ToString();
            return report;
        }

        static void Cond(SolverReport report, bool pass, bool certain, string text)
        {
            report.Conditions.Add((pass ? "PASS " : certain ? "FAIL " : "미확인 ") + text);
        }

        static string MovesText(SolverResult r)
        {
            if (r.Found) return r.MinMoves + "번" + (r.Complete ? "" : " 이하 (시간 초과로 최소 미확인)");
            return r.Complete ? "예산 안에서 불가" : "미확인 (시간 초과)";
        }

        // ---------------- 표시 ----------------

        public static string StarName(StarSolver solver, int k)
        {
            var c = solver.Map.CellOf(solver.StarCell(k));
            return "별" + (char)('A' + k) + "(" + c.x + "," + c.y + ")";
        }

        static string StarSet(StarSolver solver, ulong target)
        {
            var sb = new StringBuilder();
            for (int k = 0; k < solver.StarCount; k++) if ((target & solver.StarBit(k)) != 0) sb.Append((char)('A' + k));
            return sb.ToString();
        }

        /// <summary>맵 격자 (별은 A, B, C… 로 바꿔 표시, 좌표 눈금 포함)</summary>
        public static string Grid(StarMap m, StarSolver solver)
        {
            var sb = new StringBuilder();
            sb.Append("    ");
            for (int x = 0; x < m.Width; x++) sb.Append(x % 10);
            sb.AppendLine();
            for (int y = 0; y < m.Height; y++)
            {
                sb.Append("  ").Append(y).Append(' ');
                for (int x = 0; x < m.Width; x++)
                {
                    int i = m.Index(x, y);
                    char ch = Symbol(m.KindAt(i));
                    if (solver != null && m.KindAt(i) == CellKind.Star)
                        for (int k = 0; k < solver.StarCount; k++) if (solver.StarCell(k) == i) ch = (char)('A' + k);
                    sb.Append(ch);
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        public static char Symbol(CellKind kind)
        {
            switch (kind)
            {
                case CellKind.Wall: return '#';
                case CellKind.Start: return 'S';
                case CellKind.Star: return '*';
                case CellKind.DaCapo: return 'D';
                case CellKind.Tie: return '~';
                case CellKind.Syncopation: return 'N';
                case CellKind.Glissando: return '>';
                case CellKind.Repeat: return '@';
                case CellKind.PitchUp: return '^';
                case CellKind.Void: return '_';
                default: return '.';
            }
        }

        static readonly string[] ItemNames = { "다카포", "붙임줄", "당김음", "글리산도", "도돌이표" };

        static string Summary(StarSolver solver, StarSolution s)
        {
            var order = new StringBuilder();
            foreach (var k in s.StarOrder) order.Append((char)('A' + k));
            var items = new List<string>();
            for (int t = 0; t < ItemNames.Length; t++) if ((s.ItemTypes & (1 << t)) != 0) items.Add(ItemNames[t]);
            return "별 순서 " + order + ", 쓴 아이템: " + (items.Count > 0 ? string.Join(", ", items) : "없음") + ", " + s.Moves + "번";
        }

        /// <summary>풀이를 행동 순서대로 적습니다. 이동은 화살표, 아이템과 별은 칸 좌표와 함께.</summary>
        public static string DescribeSolution(StarMap m, StarSolver solver, StarSolution sol, string title)
        {
            var sb = new StringBuilder();
            sb.AppendLine("  " + title + ": " + Summary(solver, sol));
            var line = new StringBuilder("    ");
            var s = StarRules.Initial(m);
            var info = new StepInfo();
            foreach (var a in sol.Actions)
            {
                var before = s;
                StarRules.ApplyUnchecked(m, ref s, a, info);
                var to = m.CellOf(a.Target);
                string token;
                switch (a.Kind)
                {
                    case ActionKind.Move:
                    {
                        var from = m.CellOf(before.Pos);
                        token = to.x > from.x ? "→" : to.x < from.x ? "←" : to.y > from.y ? "↓" : "↑";
                        break;
                    }
                    case ActionKind.Tie: token = " [붙임줄→(" + to.x + "," + to.y + ")] "; break;
                    case ActionKind.Syncopation: token = " [당김음→(" + to.x + "," + to.y + ")] "; break;
                    case ActionKind.Glissando: token = " [글리산도→(" + to.x + "," + to.y + ")] "; break;
                    case ActionKind.DaCapo: token = " [다카포→출발] "; break;
                    case ActionKind.RepeatStart: token = " [도돌이표 시작 @(" + to.x + "," + to.y + ")] "; break;
                    default: token = " [조기 복귀→(" + to.x + "," + to.y + ")] "; break;
                }
                line.Append(token);
                for (int p = 0; p < m.PickupCount; p++)
                {
                    if ((info.Gained & (1UL << p)) == 0) continue;
                    int cell = m.CellOfPickup(p);
                    var c = m.CellOf(cell);
                    var kind = m.KindAt(cell);
                    if (kind == CellKind.Star)
                    {
                        int k = 0;
                        for (int j = 0; j < solver.StarCount; j++) if (solver.StarCell(j) == cell) k = j;
                        line.Append("★" + (char)('A' + k) + (before.InExcursion && a.Kind != ActionKind.DaCapo ? "(나들이 중)" : "") + " ");
                    }
                    else if (kind == CellKind.PitchUp) line.Append("^ ");
                    else line.Append("+" + ItemNames[(int)ItemOfKind(kind)] + "(" + c.x + "," + c.y + ") ");
                }
                if (info.AutoReturned) line.Append(" [자동 복귀→(" + m.CellOf(s.Pos).x + "," + m.CellOf(s.Pos).y + ")] ");
            }
            sb.Append(line.ToString().Replace("  ", " "));
            return sb.ToString();
        }

        static ItemKind ItemOfKind(CellKind kind)
        {
            ItemKind item;
            StarMap.TryItemOf(kind, out item);
            return item;
        }
    }
}
