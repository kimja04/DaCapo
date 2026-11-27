using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// 프로토타입 v2 솔버 메뉴 (docs/prototype-v2.md 4장).
    ///  - Dacapo > V2 > Run Solver: 선택한 StarStage(없으면 StarStage01)의 설계 조건을 확인하고
    ///    결과를 Console과 Library/DaCapoV2Solver_스테이지이름.txt에 남깁니다.
    ///  - Dacapo > Validate V2 Solver: 답을 아는 작은 맵으로 솔버를 확인하고, StarStage01이 설계 조건을 만족하는지 봅니다.
    /// </summary>
    public static class StarSolverMenu
    {
        public const string DefaultStagePath = "Assets/_Project/Data/Stages/V2/ItemShowcase.asset";

        [MenuItem("Dacapo/V2/Run Solver")]
        public static void RunSolver()
        {
            var stage = Selection.activeObject as StarStage;
            if (stage == null) stage = AssetDatabase.LoadAssetAtPath<StarStage>(DefaultStagePath);
            if (stage == null) { Debug.LogError("StarStage를 찾지 못했습니다: " + DefaultStagePath); return; }

            var report = Solve(stage);
            string path = "Library/DaCapoV2Solver_" + stage.name + ".txt";
            File.WriteAllText(path, report.Text);
            string head = (report.AllPass ? "DACAPO_V2_SOLVER: 설계 조건 모두 PASS" : report.Cancelled ? "DACAPO_V2_SOLVER: 취소됨" : "DACAPO_V2_SOLVER: 만족하지 않는 조건 있음") +
                " (" + report.Seconds.ToString("F1") + "초, 전체 결과: " + path + ")\n";
            if (report.AllPass) Debug.Log(head + report.Text, stage);
            else Debug.LogWarning(head + report.Text, stage);
        }

        static SolverReport Solve(StarStage stage)
        {
            try
            {
                var options = new SolverOptions
                {
                    secondsPerQuery = 30.0,
                    progress = text => EditorUtility.DisplayCancelableProgressBar("DaCapo v2 솔버 (" + stage.name + ")", text, 0.5f),
                };
                return StarSolverReport.Build(stage.Map, stage.name, options);
            }
            finally { EditorUtility.ClearProgressBar(); }
        }

        // ---------------- 검사 ----------------

        [Serializable] class Report { public string utc; public int passed; public int total; public string[] results; }
        static readonly List<string> results = new List<string>();

        [MenuItem("Dacapo/Validate V2 Solver")]
        public static void Validate()
        {
            results.Clear();
            Check("한 방향 최단 거리와 예산 상한", Straight);
            Check("붙임줄이 있어야만 닿는 별", NeedsTie);
            Check("다카포로 반대편 별까지", NeedsDaCapo);
            Check("도돌이표 나들이 중 별 얻기 조건", Excursion);
            Check("서로 다른 풀이 세기 (별 순서)", Distinct);
            Check("StarStage01 설계 조건 모두 만족", Stage01);

            int passed = results.FindAll(s => s.StartsWith("PASS")).Count;
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = passed, total = results.Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoV2SolverChecks.json", JsonUtility.ToJson(report, true));
            if (passed == results.Count) Debug.Log("DACAPO_V2_SOLVER_CHECKS: " + passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_V2_SOLVER_CHECKS FAILED (" + passed + "/" + results.Count + ")\n" + string.Join("\n", results));
        }

        static void Check(string name, Action action)
        {
            try { action(); results.Add("PASS " + name); }
            catch (Exception e) { results.Add("FAIL " + name + ": " + e.Message); }
        }

        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

        static StarSolver Solver(string layout, int budget = 10)
        {
            var map = StarMap.Parse(layout.Replace('|', '\n'), new StarSettings
            {
                budget = budget, minStarsToFinish = 1, repeatMaxMoves = 8, starRatingThresholds = new[] { 1, 2, 3 },
            });
            return new StarSolver(map, new SolverOptions { secondsPerQuery = 10 });
        }

        static void Straight()
        {
            var s = Solver("S..*");
            var r = s.MinMoves(s.AllStars, 10);
            Require(r.Found && r.Complete && r.MinMoves == 3, "최단 3, 실제 " + r.MinMoves);
            Require(r.Solutions.Count == 1 && r.Solutions[0].Actions.Count == 3, "예시 경로 3행동");
            var tight = Solver("S..*", 2);
            var r2 = tight.MinMoves(tight.AllStars, 2);
            Require(!r2.Found && r2.Complete, "예산 2로는 불가 (확인 완료)");
        }

        static void NeedsTie()
        {
            var s = Solver("S~#*");
            var r = s.MinMoves(s.AllStars, 10);
            Require(r.Found && r.MinMoves == 2, "붙임줄로 2, 실제 " + r.MinMoves);
            var none = Solver("S.#*");
            var r2 = none.MinMoves(none.AllStars, 10);
            Require(!r2.Found && r2.Complete, "아이템 없으면 불가");
            Require(none.WalkDistances(none.Map.StartIndex)[none.StarCell(0)] < 0, "걸어서 닿을 수 없음");
        }

        static void NeedsDaCapo()
        {
            var s = Solver("*.SD*");
            var r = s.MinMoves(s.AllStars, 10);
            Require(r.Found && r.Complete && r.MinMoves == 4, "다카포로 4, 실제 " + r.MinMoves);
            bool usedDaCapo = false;
            foreach (var a in r.Solutions[0].Actions) if (a.Kind == ActionKind.DaCapo) usedDaCapo = true;
            Require(usedDaCapo, "다카포 사용");
            var none = Solver("*.S.*");
            Require(!none.MinMoves(none.AllStars, 10).Found, "다카포 없으면 불가");
        }

        static void Excursion()
        {
            var s = Solver("S@.*");
            var r = s.MinMoves(s.AllStars, 10, true);
            Require(r.Found && r.MinMoves == 3, "나들이 중 별 3, 실제 " + r.MinMoves);
            var none = Solver("S..*");
            var r2 = none.MinMoves(none.AllStars, 10, true);
            Require(!r2.Found && r2.Complete, "도돌이표가 없으면 나들이 조건 불가");
        }

        static void Distinct()
        {
            var s = Solver(".*.|.S.|.*.");
            var min = s.MinMoves(s.AllStars, 10);
            Require(min.MinMoves == 5, "최단 5, 실제 " + min.MinMoves);
            var all = s.Enumerate(s.AllStars, 5);
            Require(all.Complete && all.Solutions.Count == 2, "별 순서만 다른 풀이 2개 (경로만 다른 것은 같은 풀이), 실제 " + all.Solutions.Count);
        }

        static void Stage01()
        {
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(DefaultStagePath);
            Require(stage != null, "에셋 없음: " + DefaultStagePath);
            var report = StarSolverReport.Build(stage.Map, stage.name, new SolverOptions { secondsPerQuery = 30 });
            var failed = report.Conditions.FindAll(c => !c.StartsWith("PASS"));
            Require(report.AllPass, string.Join(" / ", failed));
        }
    }
}
