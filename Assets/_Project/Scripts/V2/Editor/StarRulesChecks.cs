using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > Validate V2 Rules: 프로토타입 v2 규칙(docs/prototype-v2.md 2~3장)을 작은 테스트 맵으로 확인합니다.
    /// 결과는 Console과 Library/DaCapoV2RuleChecks.json에 남습니다.
    /// 테스트 맵은 '|'로 줄을 나눕니다. 좌표는 (x, y), 맨 윗줄이 y = 0.
    /// </summary>
    public static class StarRulesChecks
    {
        [Serializable] class Report { public string utc; public int passed; public int total; public string[] results; }
        static readonly List<string> results = new List<string>();

        [MenuItem("Dacapo/Validate V2 Rules")]
        public static void Run()
        {
            results.Clear();
            Check("맵 해석: 기호, 줍기 번호, 크기 제한, 중앙 출발 경고", Parse);
            Check("이동: 벽·맵 밖·지나온 칸·출발 칸 재방문 금지, 예산 상한", MoveAndBudget);
            Check("별: 완주하기 조건, 별점 기준, 완주 되돌리기(R7)", StarsAndFinish);
            Check("자동 완주 시험 맵(예전 StarStage01): 네 번째 별로 즉시 완주하고 마지막 획득을 한 번에 되돌림", StageAutoFinish);
            Check("아이템 획득과 되돌리기", ItemPickup);
            Check("다카포: 출발 복귀, 길 해제, 별·아이템 유지, 다시 생기지 않음, 쓸모없을 때·예산 0 금지(R3)", DaCapo);
            Check("붙임줄: 벽·지나온 칸만 건너뜀, 맵 밖 금지(R5)", Tie);
            Check("공백(_): 벽처럼 막힘, 붙임줄로 건너뜀", VoidCells);
            Check("당김음: 나이트 8곳, 사이 칸 무시", Syncopation);
            Check("글리산도: 막힐 때까지, 지나간 칸 획득, 출발 칸 앞 정지(R6), ^ 통과 발동", Glissando);
            Check("도돌이표: 8번 뒤 자동 복귀, 자동 복귀는 묶어서 되돌림(R1), 조기 복귀는 따로(R4)", RepeatBasics);
            Check("도돌이표: 이동 전 재입력은 아이템과 경로 기록 복원", RepeatCancel);
            Check("도돌이표: 막히면 자동 복귀, 예산 소진 복귀, 나들이 중 재사용 금지, 다카포로 종료", RepeatEdges);
            Check("도돌이표: repeatClearsExcursion, 막힌 자리에서는 쓸 수 없음(R2)", RepeatOptions);
            Check("진행 불가 판정: 다카포를 가지면 막히지 않음, Blocked/Failed", StuckStatus);
            Check("^: 한 번만 적용, 기록의 높은 버전 위치, 되돌리기", PitchUp);
            Check("기록: 행동마다 1개, 자동 복귀 따로 1개, 되돌리기로 지움", Records);
            Check("거부 이유, 처음부터, 상태 복사(솔버용)", RejectResetCopy);
            Check("정답 경로 여러 개: 하나의 앞부분과 같으면 경로 위", MultipleRoutes);
            Check("체크포인트: 정답대로 도달하면 저장, R로 복원, 한 번만 발동, 처음부터 지움", Checkpoints);

            int passed = results.FindAll(s => s.StartsWith("PASS")).Count;
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = passed, total = results.Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoV2RuleChecks.json", JsonUtility.ToJson(report, true));
            if (passed == results.Count) Debug.Log("DACAPO_V2_RULES: " + passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_V2_RULES FAILED (" + passed + "/" + results.Count + ")\n" + string.Join("\n", results));
        }

        // ---------------- 도구 ----------------

        static void Check(string name, Action action)
        {
            try { action(); results.Add("PASS " + name); }
            catch (Exception e) { results.Add("FAIL " + name + ": " + e.Message); }
        }

        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

        static StarMap Map(string layout, int budget = 20, int minStars = 1, int repeatMax = 8, bool clears = false)
        {
            return StarMap.Parse(layout.Replace('|', '\n'), new StarSettings
            {
                budget = budget, minStarsToFinish = minStars, repeatMaxMoves = repeatMax,
                repeatClearsExcursion = clears, starRatingThresholds = new[] { 2, 3, 4 },
            });
        }

        static Vector2Int V(int x, int y) { return new Vector2Int(x, y); }

        sealed class Run1
        {
            public StarPuzzle P;
            public RejectReason? Last;
            public Run1(StarMap m) { P = new StarPuzzle(m); P.Rejected += r => Last = r; }
            public void Go(params Direction[] dirs)
            {
                foreach (var d in dirs) Require(P.TryMove(d), "이동 거부: " + d + " at " + P.Current + " (" + Last + ")");
            }
            public void Refuse(Direction d, RejectReason expected)
            {
                Last = null;
                Require(!P.TryMove(d), "거부되어야 할 이동이 성공: " + d);
                Require(Last == expected, "거부 이유 " + Last + ", 기대 " + expected);
            }
        }

        const Direction U = Direction.Up, D = Direction.Down, L = Direction.Left, R = Direction.Right;

        static bool SameCells(List<Vector2Int> a, params Vector2Int[] b)
        {
            if (a.Count != b.Length) return false;
            foreach (var c in b) if (!a.Contains(c)) return false;
            return true;
        }

        static string Show(List<Vector2Int> cells) { return string.Join(" ", cells); }

        // ---------------- 검사 ----------------

        static void Parse()
        {
            var m = Map("#.*|.S.|D~N|>@^");
            Require(m.Problems.Count == 0, "문제 없어야 함: " + string.Join(", ", m.Problems));
            Require(m.Width == 3 && m.Height == 4, "크기");
            Require(m.KindAt(0, 0) == CellKind.Wall && m.KindAt(2, 0) == CellKind.Star && m.KindAt(1, 1) == CellKind.Start, "기호 1");
            Require(m.KindAt(0, 2) == CellKind.DaCapo && m.KindAt(1, 2) == CellKind.Tie && m.KindAt(2, 2) == CellKind.Syncopation, "기호 2");
            Require(m.KindAt(0, 3) == CellKind.Glissando && m.KindAt(1, 3) == CellKind.Repeat && m.KindAt(2, 3) == CellKind.PitchUp, "기호 3");
            Require(m.KindAt(-1, 0) == CellKind.Wall && m.KindAt(3, 0) == CellKind.Wall, "맵 밖은 벽");
            Require(m.StartIndex == m.Index(1, 1) && m.StarsTotal == 1 && m.PickupCount == 7, "출발·별·줍기 수");

            Require(Map("S.x.").Problems.Count == 1, "모르는 기호 경고");
            var big = Map("S............|.............|.............|.............|.............|.............|.............|.............|.............|.............");
            Require(!big.IsUsable && big.Problems.Count > 0, "칸 128개 초과");
            Require(Map("S..|...|...").Problems.Count == 1, "중앙이 아닌 출발 경고");
            Require(Map(".......|...S...|.......").Problems.Count == 0, "중앙 출발은 경고 없음");
            Require(Map("...|...").Problems.Count == 1 && !Map("...|...").IsUsable, "출발 없음");
        }

        static void MoveAndBudget()
        {
            var r = new Run1(Map("S..#.|.....", budget: 3));
            r.Refuse(U, RejectReason.Blocked);           // 맵 밖
            r.Go(R);
            Require(r.P.BudgetUsed == 1 && r.P.BudgetLeft == 2, "예산 1 사용");
            r.Refuse(L, RejectReason.Blocked);           // 출발 칸 재방문
            r.Go(R);
            r.Refuse(R, RejectReason.Blocked);           // 벽
            r.Go(D);
            Require(r.P.Current == V(2, 1) && r.P.BudgetLeft == 0, "예산 소진");
            r.Refuse(R, RejectReason.NoBudget);
            Require(r.P.Status == PlayStatus.Failed, "예산 0 + 별 부족 = 실패, 실제 " + r.P.Status);
        }

        static void StarsAndFinish()
        {
            var r = new Run1(Map("S****", budget: 10, minStars: 2));
            r.Go(R);
            Require(r.P.Stars == 1 && !r.P.CanFinish, "별 1개는 완주 불가");
            r.Last = null;
            Require(!r.P.Finish() && r.Last == RejectReason.CannotFinish, "완주 거부");
            r.Go(R);
            Require(r.P.Stars == 2 && r.P.CanFinish && r.P.Rating == 1, "별 2개 ★");
            r.Go(R);
            Require(r.P.Rating == 2, "별 3개 ★★");
            r.Go(R);
            Require(r.P.Stars == 4 && r.P.Rating == 3 && r.P.StarsTotal == 4, "별 4개 ★★★");
            Require(r.P.Status == PlayStatus.Blocked, "막혔지만 완주 가능 = Blocked, 실제 " + r.P.Status);
            Require(r.P.Finish() && r.P.Status == PlayStatus.Finished && r.P.IsFinished, "완주");
            r.Refuse(L, RejectReason.Finished);
            Require(r.P.Undo() && !r.P.IsFinished && r.P.Stars == 4 && r.P.Records.Count == 4, "완주 되돌리기(R7)");
            Require(r.P.Undo() && r.P.Stars == 3 && r.P.Current == V(3, 0), "한 칸 되돌리기");
        }

        // 예전 StarStage01.asset (4e04af1에서 지움)의 맵과 설정. 검사가 지워진 에셋이나 다른 스테이지 설정에 기대지 않도록 여기에 둔다
        const string AutoFinishLayout =
            "*#.~>###...#*|" +
            ".#.#.###@#.#.|" +
            "...#.###.#...|" +
            "#D##..S..###D|" +
            "..^#.###.#...|" +
            ".#.#.###.#.##|" +
            "*#N..###.~.#*";

        static void StageAutoFinish()
        {
            var map = StarMap.Parse(AutoFinishLayout.Replace('|', '\n'), new StarSettings
            {
                budget = 36, minStarsToFinish = 2, autoFinishAtStars = 4,
                repeatMaxMoves = 8, repeatClearsExcursion = true, starRatingThresholds = new[] { 2, 3, 4 },
            });
            Require(map.IsUsable && map.Settings.autoFinishAtStars == 4, "자동 완주 설정");
            var r = new Run1(map);
            r.Go(L, L, U, U, U, L, L);
            Require(r.P.TryUse(ItemKind.Tie, V(0, 0)), "첫 별 착지");
            r.Go(D, D, R, D, D, L, D, D);
            Require(r.P.Stars == 2 && r.P.CanFinish && !r.P.IsFinished, "별 2개에서 수동 완주 가능");
            Require(r.P.TryUse(ItemKind.DaCapo), "첫 다카포");
            r.Go(R, R, U, U, U, R, R, D, D, R, R);
            Require(r.P.TryUse(ItemKind.Repeat), "도돌이표 시작");
            r.Go(U, U);
            Require(r.P.Stars == 3 && r.P.CanFinish && !r.P.IsFinished, "별 3개에서 수동 완주 가능");
            r.Go(D);
            Require(r.P.TryUse(ItemKind.DaCapo), "두 번째 다카포");
            r.Go(R, R);
            Require(r.P.TryUse(ItemKind.Glissando, V(8, 6)), "글리산도 착지");
            r.Go(R, R);

            int changes = 0;
            r.P.Changed += () => changes++;
            Require(r.P.TryUse(ItemKind.Tie, V(12, 6)), "마지막 별 착지");
            Require(changes == 1 && r.P.Status == PlayStatus.Finished && r.P.Stars == 4 &&
                r.P.Rating == 3 && r.P.BudgetLeft == 0, "마지막 이동의 완료 상태");
            Require(r.P.LastStep.Gained != 0 && r.P.Records[r.P.Records.Count - 1].Kind == ActionKind.Tie,
                "마지막 별 획득과 음악 경로 기록 유지");
            Require(r.P.Undo() && !r.P.IsFinished && r.P.Current == V(10, 6) && r.P.Stars == 3 &&
                r.P.Count(ItemKind.Tie) == 1 && r.P.BudgetLeft == 1, "마지막 획득과 자동 완주를 함께 취소");
        }

        static void ItemPickup()
        {
            var r = new Run1(Map("SD~N>@", budget: 10));
            r.Go(R, R, R, R, R);
            foreach (ItemKind k in Enum.GetValues(typeof(ItemKind)))
                Require(r.P.Count(k) == 1, k + " 1개");
            Require(r.P.IsPicked(V(5, 0)) && !r.P.IsPicked(V(0, 0)), "얻은 칸 표시");
            r.P.Undo();
            Require(r.P.Count(ItemKind.Repeat) == 0 && r.P.Count(ItemKind.Glissando) == 1 && !r.P.IsPicked(V(5, 0)), "되돌리면 인벤토리 복원");
            Require(r.P.Records.Count == 4, "기록도 되돌림");
        }

        static void DaCapo()
        {
            // 별을 얻고, 다카포를 얻고, 출발로 돌아간 뒤 다시 별 칸을 밟아도 별은 그대로 1개
            var r = new Run1(Map("*S|D.", budget: 10));
            r.Go(L, D);
            Require(r.P.Stars == 1 && r.P.Count(ItemKind.DaCapo) == 1 && r.P.BudgetUsed == 2, "준비");
            Require(r.P.TryUse(ItemKind.DaCapo), "다카포 사용");
            Require(r.P.Current == V(1, 0) && r.P.BudgetUsed == 2 && r.P.Count(ItemKind.DaCapo) == 0, "출발 복귀, 예산 0");
            Require(!r.P.IsVisited(V(0, 0)) && !r.P.IsVisited(V(0, 1)) && r.P.IsVisited(V(1, 0)), "지나온 칸 해제");
            r.Go(L);
            Require(r.P.Stars == 1, "별은 다시 생기지 않음");
            r.Go(D);
            Require(r.P.Count(ItemKind.DaCapo) == 0 && r.P.IsPicked(V(0, 1)), "아이템도 다시 생기지 않음");

            // 아무것도 바뀌지 않는 다카포는 쓸 수 없음
            var r2 = new Run1(Map("SDD", budget: 10));
            r2.Go(R, R);
            Require(r2.P.TryUse(ItemKind.DaCapo) && r2.P.Count(ItemKind.DaCapo) == 1, "첫 다카포");
            Require(!r2.P.CanUse(ItemKind.DaCapo), "출발 칸뿐일 때 다카포 불가");
            r2.Last = null;
            Require(!r2.P.TryUse(ItemKind.DaCapo) && r2.Last == RejectReason.NoTarget, "거부 이유 NoTarget");

            // 예산 0이면 다카포도 못 씀 (R3)
            var r3 = new Run1(Map("SD", budget: 1));
            r3.Go(R);
            Require(!r3.P.CanUse(ItemKind.DaCapo) && r3.P.Status == PlayStatus.Failed, "예산 0 다카포 불가");
        }

        static void Tie()
        {
            var r = new Run1(Map("S~#..|.....", budget: 10));
            r.Go(R);
            var t = new List<Vector2Int>();
            r.P.GetTargets(ItemKind.Tie, t);
            // 오른쪽: 벽 건너 (3,0). 왼쪽: 출발 칸 건너지만 착지가 맵 밖. 아래: 밟지 않은 칸이라 불가. 위: 맵 밖은 건너뛸 수 없음
            Require(SameCells(t, V(3, 0)), "붙임줄 대상: " + Show(t));
            Require(r.P.TargetInDirection(ItemKind.Tie, R) == V(3, 0) && r.P.TargetInDirection(ItemKind.Tie, D) == null, "방향으로 고르기");
            Require(r.P.TryUse(ItemKind.Tie, V(3, 0)) && r.P.Current == V(3, 0) && r.P.BudgetUsed == 2 && r.P.Count(ItemKind.Tie) == 0, "붙임줄 사용");
            Require(!r.P.IsVisited(V(2, 0)), "건너뛴 칸은 밟지 않음");

            var r2 = new Run1(Map("~S..", budget: 10));
            r2.Go(L);
            r2.P.GetTargets(ItemKind.Tie, t);
            Require(SameCells(t, V(2, 0)), "지나온 칸(출발) 건너뛰기: " + Show(t));
        }

        static void VoidCells()
        {
            var m = Map("S~_..|.....", budget: 10);
            Require(m.Problems.Count == 0, "문제 없어야 함: " + string.Join(", ", m.Problems));
            Require(m.KindAt(2, 0) == CellKind.Void && !m.IsWalkable(m.Index(2, 0)), "_ = 걸을 수 없는 공백");
            var r = new Run1(m);
            r.Go(R);
            r.Refuse(R, RejectReason.Blocked);           // 공백으로 이동 불가
            var t = new List<Vector2Int>();
            r.P.GetTargets(ItemKind.Tie, t);
            Require(SameCells(t, V(3, 0)), "붙임줄로 공백 건너뛰기: " + Show(t));
            var g = new Run1(Map("S>.._.", budget: 10));
            g.Go(R);
            Require(g.P.TryUse(ItemKind.Glissando, V(3, 0)) && g.P.Current == V(3, 0), "글리산도는 공백 앞에서 멈춤");
        }

        static void Syncopation()
        {
            var r = new Run1(Map(".....|.....|..SN.|.....|.....", budget: 10));
            r.Go(R);
            var t = new List<Vector2Int>();
            r.P.GetTargets(ItemKind.Syncopation, t);
            Require(SameCells(t, V(4, 0), V(4, 4), V(2, 4), V(1, 3), V(1, 1), V(2, 0)), "나이트 대상 6곳(2곳은 맵 밖): " + Show(t));
            Require(PuzzleSyncOffset(R, U) == V(2, -1) && PuzzleSyncOffset(R, L) == null, "방향키 두 번(R9)");

            var r2 = new Run1(Map("SN###|#####|..#..", budget: 10));
            r2.Go(R);
            r2.P.GetTargets(ItemKind.Syncopation, t);
            Require(SameCells(t, V(0, 2)), "벽 사이를 건너뜀: " + Show(t));
            Require(r2.P.TryUse(ItemKind.Syncopation, V(0, 2)) && r2.P.BudgetUsed == 2, "당김음 사용");
        }

        static Vector2Int? PuzzleSyncOffset(Direction two, Direction one) { return StarPuzzle.KnightOffset(two, one); }

        static void Glissando()
        {
            var r = new Run1(Map("S>*^.#", budget: 10));
            r.Go(R);
            var t = new List<Vector2Int>();
            r.P.GetTargets(ItemKind.Glissando, t);
            Require(SameCells(t, V(4, 0)), "벽 앞에서 멈춤: " + Show(t));
            var path = new List<Vector2Int>();
            r.P.GetGlidePath(V(4, 0), path);
            Require(path.Count == 3 && path[0] == V(2, 0) && path[2] == V(4, 0), "지나갈 경로");
            Require(r.P.TryUse(ItemKind.Glissando, V(4, 0)), "글리산도 사용");
            Require(r.P.Stars == 1 && r.P.PitchUp && r.P.BudgetUsed == 2 && r.P.IsVisited(V(3, 0)), "지나가며 별과 ^ 획득, 예산 1");
            var rec = r.P.Records[r.P.Records.Count - 1];
            Require(rec.Kind == ActionKind.Glissando && rec.Cells.Length == 3 && rec.HighFrom == 1, "기록: 지나간 칸, ^ 칸부터 높게");
            Require(!r.P.CanUse(ItemKind.Glissando), "다 썼음");

            var r2 = new Run1(Map(">S....|......", budget: 20));
            r2.Go(L, D, R, R, R, R, U);
            Require(r2.P.Current == V(4, 0), "준비");
            r2.P.GetTargets(ItemKind.Glissando, t);
            Require(SameCells(t, V(2, 0), V(5, 0)), "출발 칸(지나온 칸) 바로 앞 정지, 맵 끝 정지: " + Show(t));

            var r3 = new Run1(Map("S...>", budget: 20));
            r3.Go(R, R, R, R);
            Require(!r3.P.CanUse(ItemKind.Glissando), "1칸도 못 가면 불가");
        }

        static void RepeatBasics()
        {
            var r = new Run1(Map("S@......*|.........", budget: 20));
            r.Go(R);
            Require(r.P.TryUse(ItemKind.Repeat), "도돌이표 사용");
            Require(r.P.InExcursion && r.P.ExcursionLeft == 8 && r.P.ReturnPoint == V(1, 0) && r.P.BudgetUsed == 1, "나들이 시작, 예산 0");
            Require(r.P.Count(ItemKind.Repeat) == 0 && r.P.CanUse(ItemKind.Repeat), "쓴 뒤에도 복귀용으로 쓸 수 있음(R4)");
            r.Go(R, R, R, R, R, R, R);
            Require(r.P.ExcursionLeft == 1 && r.P.Stars == 1, "7번 행동 뒤 1번 남음, 별 획득");
            r.Go(D);
            Require(!r.P.InExcursion && r.P.Current == V(1, 0) && r.P.BudgetUsed == 9, "8번째 행동 뒤 자동 복귀, 복귀는 예산 0");
            Require(r.P.LastStep.AutoReturned && r.P.Stars == 1 && r.P.IsVisited(V(8, 1)), "별 유지, 나들이 칸은 지나온 칸으로 남음");
            Require(r.P.Records.Count == 11, "기록 11개 (자동 복귀 따로), 실제 " + r.P.Records.Count);

            Require(r.P.Undo() && r.P.InExcursion && r.P.Current == V(8, 0) && r.P.ExcursionLeft == 1 && r.P.BudgetUsed == 8, "자동 복귀는 8번째 행동과 함께 취소(R1)");
            Require(r.P.Records.Count == 9, "기록도 2개 지움");
            Require(r.P.TryUse(ItemKind.Repeat), "조기 복귀(같은 키)");
            Require(!r.P.InExcursion && r.P.Current == V(1, 0) && r.P.BudgetUsed == 8, "조기 복귀 예산 0");
            var last = r.P.Records[r.P.Records.Count - 1];
            Require(last.Kind == ActionKind.RepeatReturn && !last.Auto, "조기 복귀 기록");
            Require(r.P.Undo() && r.P.InExcursion && r.P.Current == V(8, 0), "조기 복귀는 따로 취소");
        }

        static void RepeatCancel()
        {
            var r = new Run1(Map("S@*..", clears: true));
            r.Go(R);
            var before = r.P.State;
            int records = r.P.Records.Count;
            Require(r.P.TryUse(ItemKind.Repeat) && r.P.CanCancelRepeat, "도돌이표 시작");
            r.Refuse(L, RejectReason.Blocked);
            Require(r.P.TryUse(ItemKind.Repeat) && !r.P.InExcursion, "이동 전 재입력은 취소");
            Require(r.P.State.Equals(before) && r.P.Records.Count == records, "아이템·위치·박·기록 복원");

            Require(r.P.TryUse(ItemKind.Repeat), "돌려받은 아이템 다시 사용");
            r.Go(R);
            Require(!r.P.CanCancelRepeat && r.P.TryUse(ItemKind.Repeat), "이동 후 재입력은 복귀");
            Require(r.P.Count(ItemKind.Repeat) == 0 && r.P.Stars == 1 && r.P.Current == V(1, 0), "복귀는 별을 유지하고 아이템 소비");
        }

        static void RepeatEdges()
        {
            // 막히면 자동 복귀
            var r = new Run1(Map("S@..", budget: 20));
            r.Go(R);
            Require(r.P.TryUse(ItemKind.Repeat), "사용");
            r.Go(R, R);
            Require(!r.P.InExcursion && r.P.Current == V(1, 0) && r.P.LastStep.AutoReturned, "막혀서 자동 복귀");
            Require(r.P.Status == PlayStatus.Failed, "복귀 뒤 막힘 = 실패");

            // 예산을 다 쓰면 자동 복귀
            var r2 = new Run1(Map("S@.....", budget: 3));
            r2.Go(R);
            r2.P.TryUse(ItemKind.Repeat);
            r2.Go(R, R);
            Require(!r2.P.InExcursion && r2.P.Current == V(1, 0) && r2.P.BudgetLeft == 0, "예산 소진 복귀");

            // 나들이 중에는 도돌이표를 또 쓸 수 없음
            var r3 = new Run1(Map("S@@.....", budget: 20));
            r3.Go(R, R);
            Require(r3.P.TryUse(ItemKind.Repeat) && r3.P.Count(ItemKind.Repeat) == 1, "하나 남김");
            Require(!StarRules.Any(r3.P.Map, r3.P.State, ActionKind.RepeatStart), "나들이 중 재사용 불가");

            // 다카포를 쓰면 나들이가 그 자리에서 끝남
            var r4 = new Run1(Map("SD@....", budget: 20));
            r4.Go(R, R);
            r4.P.TryUse(ItemKind.Repeat);
            r4.Go(R, R);
            Require(r4.P.TryUse(ItemKind.DaCapo), "다카포");
            Require(!r4.P.InExcursion && r4.P.Current == V(0, 0) && !r4.P.IsVisited(V(4, 0)), "나들이 종료, 출발 복귀");
        }

        static void RepeatOptions()
        {
            var r = new Run1(Map("S@..", budget: 20, clears: true));
            r.Go(R);
            r.P.TryUse(ItemKind.Repeat);
            r.Go(R, R);
            Require(r.P.Current == V(1, 0) && !r.P.IsVisited(V(2, 0)) && !r.P.IsVisited(V(3, 0)), "repeatClearsExcursion: 나들이 칸 해제");
            r.Go(R);

            var r2 = new Run1(Map("@S......", budget: 20));
            r2.Go(L);
            Require(r2.P.Count(ItemKind.Repeat) == 1 && !r2.P.CanUse(ItemKind.Repeat), "막힌 자리에서는 도돌이표 불가(R2)");
            Require(r2.P.Status == PlayStatus.Failed, "도돌이표만 있으면 막힘");

            var r3 = new Run1(Map("S@......", budget: 20, repeatMax: 2));
            r3.Go(R);
            r3.P.TryUse(ItemKind.Repeat);
            Require(r3.P.ExcursionLeft == 2, "repeatMaxMoves 값 반영");
        }

        static void StuckStatus()
        {
            var r = new Run1(Map("SD", budget: 5));
            r.Go(R);
            Require(r.P.Status == PlayStatus.Playing, "다카포가 있으면 막히지 않음");
            r.P.TryUse(ItemKind.DaCapo);
            r.Go(R);
            Require(r.P.Status == PlayStatus.Failed, "다카포도 없으면 실패");
        }

        static void PitchUp()
        {
            var r = new Run1(Map("S.^.^.", budget: 10));
            r.Go(R);
            Require(!r.P.PitchUp && r.P.Records[0].HighFrom == 1, "^ 전에는 낮음");
            r.Go(R);
            Require(r.P.PitchUp && r.P.LastStep.PitchIndex == 0 && r.P.Records[1].HighFrom == 0, "^ 칸부터 높음");
            r.Go(R, R);
            Require(r.P.PitchUp && r.P.LastStep.PitchIndex == -1, "두 번째 ^는 다시 발동하지 않음");
            r.P.Undo(); r.P.Undo(); r.P.Undo();
            Require(!r.P.PitchUp, "되돌리면 해제");
        }

        static void Records()
        {
            var r = new Run1(Map("S@>.....|........", budget: 20, repeatMax: 2));
            r.Go(R);                                      // Move
            r.P.TryUse(ItemKind.Repeat);                  // RepeatStart (제자리)
            r.Go(R);                                      // Move (> 획득)
            r.P.TryUse(ItemKind.Glissando, V(7, 0));      // Glissando → 2번째 행동이라 자동 복귀
            var rec = r.P.Records;
            Require(rec.Count == 5, "기록 5개, 실제 " + rec.Count);
            Require(rec[1].Kind == ActionKind.RepeatStart && rec[1].Cell == r.P.Map.Index(1, 0), "도돌이표 사용 기록은 제자리 칸");
            Require(rec[3].Kind == ActionKind.Glissando && rec[3].Cells.Length == 5 && rec[3].Cell == r.P.Map.Index(7, 0), "글리산도 기록");
            Require(rec[4].Kind == ActionKind.RepeatReturn && rec[4].Auto && rec[4].Cell == r.P.Map.Index(1, 0), "자동 복귀 기록");
            r.P.Undo();
            Require(rec.Count == 3, "되돌리기는 글리산도와 자동 복귀를 함께 지움");
        }

        static void RejectResetCopy()
        {
            var r = new Run1(Map("S...", budget: 10));
            r.Last = null;
            Require(!r.P.TryUse(ItemKind.Tie, V(2, 0)) && r.Last == RejectReason.NoItem, "아이템 없음");
            r.Last = null;
            Require(!r.P.TryReturn() && r.Last == RejectReason.NotInExcursion, "나들이 아님");
            Require(!r.P.CanUndo && !r.P.Undo(), "되돌릴 것 없음");

            r.Go(R, R);
            r.P.Reset();
            Require(r.P.State.Equals(StarRules.Initial(r.P.Map)) && r.P.Records.Count == 0 && !r.P.CanUndo, "처음부터");

            var m = r.P.Map;
            var original = StarRules.Initial(m);
            var copy = original;
            Require(StarRules.TryApply(m, ref copy, new StarAction(ActionKind.Move, m.Index(1, 0)), null), "복사본에 적용");
            Require(original.Pos == m.StartIndex && !original.Visited.Get(m.Index(1, 0)) && original.Used == 0, "원본은 그대로 (값 형식)");
            var list = new List<StarAction>();
            StarRules.LegalActions(m, copy, list, new int[StarRules.MaxTargets]);
            Require(list.Count == 1 && list[0].Kind == ActionKind.Move && list[0].Target == m.Index(2, 0), "가능한 행동 목록");
        }

        static void MultipleRoutes()
        {
            var route = AnswerRoute.Parse(new[] { "→ → →", "", "↓ → →" });
            Require(route.RouteCount == 2 && route.Count == 3 && route.Problem == null, "빈 경로는 빼고 2개");
            var r = new Run1(Map("S...|....", budget: 10));
            r.Go(D);
            Require(route.OffSteps(r.P.Records, r.P.Map, null) == 0, "두 번째 경로의 앞부분 = 경로 위");
            r.Go(R, U);
            Require(route.OffSteps(r.P.Records, r.P.Map, null) == 1, "두 번째 경로에서 1걸음 벗어남");
            var single = AnswerRoute.Parse("→ → →");
            Require(single.OffSteps(r.P.Records, r.P.Map, null) == 3, "경로 하나: 첫 걸음부터 벗어남");
        }

        static void Checkpoints()
        {
            var stage = ScriptableObject.CreateInstance<StarStage>();
            try
            {
                stage.answerRoute = "→ → →";
                stage.extraAnswerRoutes = new[] { "↓ → →" };
                stage.checkpoints = new List<StageCheckpoint> { new StageCheckpoint { step = 2 } };
                var r = new Run1(Map("S...|....", budget: 10));
                var cp = new CheckpointTracker(r.P, stage);
                int fired = 0;
                cp.Reached += (i, c) => fired++;
                r.Go(R);
                Require(!cp.HasSaved && fired == 0, "1걸음: 아직 아님");
                r.Go(R);
                Require(cp.HasSaved && fired == 1 && cp.ReachedIndex == 0, "2걸음 정답: 저장");
                var saved = r.P.State;
                r.Go(D, L);
                Require(cp.StepBack() && r.P.State.Equals(saved) && r.P.Records.Count == 2 && r.P.Current == V(2, 0), "체크포인트로 복원 (위치·지나온 칸·예산)");
                Require(fired == 1, "복원으로 다시 발동하지 않음");
                r.Go(R);
                Require(r.P.Current == V(3, 0) && r.P.BudgetUsed == 3, "복원 뒤 이어서 진행");

                r.P.Reset(); cp.Clear();
                Require(!cp.HasSaved && cp.ReachedIndex == -1, "처음부터: 기록 지움");
                r.Go(R, D);
                Require(!cp.HasSaved, "벗어난 길에서는 발동하지 않음");

                r.P.Reset(); cp.Clear();
                r.Go(D, R);
                Require(cp.HasSaved && fired == 2, "다른 정답 경로로도 발동");
                cp.Detach();

                stage.checkpoints = new List<StageCheckpoint> { new StageCheckpoint { step = 1 }, new StageCheckpoint { step = 2 } };
                var r2 = new Run1(Map("S...|....", budget: 10));
                var two = new CheckpointTracker(r2.P, stage);
                r2.Go(R, R, R);
                Require(two.StepBack() && r2.P.Current == V(2, 0) && two.ReachedIndex == 1, "R 한 번: 마지막 체크포인트");
                Require(two.StepBack() && r2.P.Current == V(1, 0) && two.ReachedIndex == 0, "그 자리에서 R: 그 앞 체크포인트");
                Require(!two.CanStepBack && !two.StepBack(), "첫 체크포인트에서 R: 처음부터");
                r2.Go(R);
                Require(two.ReachedIndex == 1 && two.CanStepBack, "다시 도달하면 다시 저장");
                two.Detach();
            }
            finally { ScriptableObject.DestroyImmediate(stage); }
        }
    }
}
