using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > Validate V2 Chord Placement: 5단계(규칙 기반 코드 배치, docs/prototype-v2.md 5장)를 확인합니다.
    /// 친화도 표, 칸 순서, 같은 시드 같은 배치, 고정 칸, 분포 검사와 시드 올리기, 통계(같은 코드 이웃이 드묾, 잘 이어지는 쌍이 잦음), 직접 배치, 에셋 연결.
    /// 결과는 Console과 Library/DaCapoV2PlacementChecks.json에 남습니다.
    /// </summary>
    public static class ChordPlacementChecks
    {
        [Serializable] class Report { public string utc; public int passed; public int total; public string[] results; }
        static readonly List<string> results = new List<string>();

        // StarStage01 확정 맵 (docs/prototype-v2.md 4장). 에셋이 바뀌어도 이 검사는 같은 맵으로 돈다.
        const string Stage01Layout =
            "*#.~>###...#*\n.#.#.###@#.#.\n...#.###.#...\n#D##..S..###D\n..^#.###.#...\n.#.#.###.#.##\n*#N..###.~.#*";

        [MenuItem("Dacapo/Validate V2 Chord Placement")]
        public static void Run()
        {
            results.Clear();
            Check("친화도 표: 문서 5장 값, 대칭, 같은 코드 0.1, 표에 없는 쌍", Table);
            Check("칸 순서: 걸어서 가까운 순, 같으면 위→아래·왼쪽→오른쪽, 못 가는 칸은 맨해튼 순으로 뒤", Order);
            Check("같은 시드 같은 배치, 다른 시드 다른 배치", Deterministic);
            Check("출발 칸 1도, 별 칸 1도(옵션), 벽은 코드 없음, 나머지 1~6", FixedCells);
            Check("분포: 시드 1~200 모두 통과 (6개 모두, 35% 이하)", Distribution);
            Check("시드 올리기: 실제로 쓴 시드로 다시 만들면 같은 배치, 불가능하면 실패로 알림", Retry);
            Check("통계: 같은 코드 이웃 5% 미만, 잘 이어지는 쌍 50% 이상, 드문 쌍 7% 미만", Statistics);
            Check("직접 배치: 크기 검사, 도수가 아닌 글자·팩에 없는 도수는 코드 없음", Designed);
            Check("에셋: StarStage01의 Chord Rules, 기본 표와 같은 값", Assets);

            int passed = results.FindAll(s => s.StartsWith("PASS")).Count;
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = passed, total = results.Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoV2PlacementChecks.json", JsonUtility.ToJson(report, true));
            if (passed == results.Count) Debug.Log("DACAPO_V2_PLACEMENT: " + passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_V2_PLACEMENT FAILED (" + passed + "/" + results.Count + ")\n" + string.Join("\n", results));
        }

        static void Check(string name, Action action)
        {
            try { action(); results.Add("PASS " + name); }
            catch (Exception e) { results.Add("FAIL " + name + ": " + e.Message); }
        }

        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }

        static StarMap Map(string layout)
        {
            return StarMap.Parse(layout.Replace('|', '\n'), new StarSettings { budget = 36, minStarsToFinish = 2, repeatMaxMoves = 8, starRatingThresholds = new[] { 2, 3, 4 } });
        }

        static bool Same(int[,] a, int[,] b)
        {
            for (int y = 0; y < a.GetLength(1); y++) for (int x = 0; x < a.GetLength(0); x++) if (a[x, y] != b[x, y]) return false;
            return true;
        }

        static void Table()
        {
            var a = ChordPlacementRules.DefaultSettings(6).Affinity;
            int[,] strong = { { 2, 5 }, { 5, 1 }, { 1, 6 }, { 6, 2 }, { 1, 4 }, { 4, 5 } };
            int[,] normal = { { 3, 6 }, { 2, 4 }, { 1, 3 }, { 3, 4 }, { 4, 6 }, { 5, 6 }, { 1, 2 } };
            int[,] rare = { { 2, 3 }, { 3, 5 } };
            for (int i = 0; i < 6; i++) Require(a[strong[i, 0], strong[i, 1]] == 3f, "3.0: " + strong[i, 0] + "–" + strong[i, 1]);
            for (int i = 0; i < 7; i++) Require(a[normal[i, 0], normal[i, 1]] == 1.5f, "1.5: " + normal[i, 0] + "–" + normal[i, 1]);
            for (int i = 0; i < 2; i++) Require(a[rare[i, 0], rare[i, 1]] == 0.6f, "0.6: " + rare[i, 0] + "–" + rare[i, 1]);
            for (int i = 1; i <= 6; i++)
            {
                Require(a[i, i] == 0.1f, "같은 코드 " + i);
                for (int j = 1; j <= 6; j++) Require(a[i, j] == a[j, i], "대칭 " + i + "–" + j);
            }
            Require(ChordPlacementRules.DefaultPairs().Count == 15, "15쌍");
            var seven = ChordPlacementRules.DefaultSettings(7).Affinity;
            Require(seven[7, 1] == 1f && seven[7, 7] == 0.1f && seven[2, 5] == 3f, "도수 7개 팩: 표에 없는 쌍은 1");
        }

        static void Order()
        {
            var order = ChordPlacement.Order(Map("S..|.#.|..."));
            Require(string.Join(",", order) == "1,3,2,6,5,7,8", "순서 " + string.Join(",", order));
            var cut = ChordPlacement.Order(Map("S#.|##."));
            Require(string.Join(",", cut) == "2,5", "걸어서 못 가는 칸 " + string.Join(",", cut));
            var stage = Map(Stage01Layout);
            int nonWall = 0;
            for (int i = 0; i < stage.CellCount; i++) if (stage.IsWalkable(i)) nonWall++;
            Require(ChordPlacement.Order(stage).Count == nonWall - 1, "StarStage01: 출발 칸을 뺀 모든 칸");
        }

        static void Deterministic()
        {
            var m = Map(Stage01Layout);
            var s = ChordPlacementRules.DefaultSettings(6);
            var a = ChordPlacement.Generate(m, 6, s, 7);
            var b = ChordPlacement.Generate(m, 6, s, 7);
            var c = ChordPlacement.Generate(m, 6, s, 8);
            Require(Same(a.Degrees, b.Degrees) && a.SeedUsed == b.SeedUsed, "같은 시드 같은 배치");
            Require(!Same(a.Degrees, c.Degrees), "다른 시드 다른 배치");
        }

        static void FixedCells()
        {
            var m = Map(Stage01Layout);
            var s = ChordPlacementRules.DefaultSettings(6);
            for (int seed = 1; seed <= 30; seed++)
            {
                var d = ChordPlacement.Generate(m, 6, s, seed).Degrees;
                for (int y = 0; y < m.Height; y++)
                    for (int x = 0; x < m.Width; x++)
                    {
                        var k = m.KindAt(x, y);
                        if (k == CellKind.Wall) Require(d[x, y] == 0, "벽 (" + x + "," + y + ")");
                        else if (k == CellKind.Start || k == CellKind.Star) Require(d[x, y] == 1, k + " (" + x + "," + y + ") = " + d[x, y]);
                        else Require(d[x, y] >= 1 && d[x, y] <= 6, "범위 (" + x + "," + y + ")");
                    }
            }
            var off = ChordPlacementRules.DefaultSettings(6);
            off.StarTonic = false;
            bool varied = false;
            for (int seed = 1; seed <= 50 && !varied; seed++)
            {
                var d = ChordPlacement.Generate(m, 6, off, seed).Degrees;
                for (int i = 0; i < m.CellCount; i++)
                    if (m.KindAt(i) == CellKind.Star) { var c = m.CellOf(i); if (d[c.x, c.y] != 1) varied = true; }
                var st = m.CellOf(m.StartIndex);
                Require(d[st.x, st.y] == 1, "옵션을 꺼도 출발 칸은 1도");
            }
            Require(varied, "starCellsTonic을 끄면 별 칸이 1도가 아닐 때도 있음");
        }

        static void Distribution()
        {
            var m = Map(Stage01Layout);
            var s = ChordPlacementRules.DefaultSettings(6);
            int nonWall = 0;
            for (int i = 0; i < m.CellCount; i++) if (m.IsWalkable(i)) nonWall++;
            for (int seed = 1; seed <= 200; seed++)
            {
                var r = ChordPlacement.Generate(m, 6, s, seed);
                Require(r.Passed, "시드 " + seed + ": " + r.Problem);
                for (int k = 1; k <= 6; k++)
                    Require(r.Counts[k] >= 1 && r.Counts[k] <= 0.35f * nonWall, "시드 " + r.SeedUsed + " " + k + "도 " + r.Counts[k] + "칸");
            }
        }

        static void Retry()
        {
            var m = Map(Stage01Layout);
            var s = ChordPlacementRules.DefaultSettings(6);
            bool sawRetry = false;
            for (int seed = 1; seed <= 300 && !sawRetry; seed++)
            {
                var r = ChordPlacement.Generate(m, 6, s, seed);
                if (r.Attempts == 1) continue;
                sawRetry = true;
                Require(r.Passed && r.SeedUsed == seed + r.Attempts - 1, "올린 시드 " + r.SeedUsed);
                var again = ChordPlacement.Generate(m, 6, s, r.SeedUsed);
                Require(again.Attempts == 1 && Same(again.Degrees, r.Degrees), "저장한 시드로 같은 배치");
            }
            Require(sawRetry, "시드 1~300에서 다시 만든 경우가 없음 (검사가 너무 느슨할 수 있음)");
            var impossible = ChordPlacementRules.DefaultSettings(6);
            impossible.MaxShare = 0.01f; impossible.MaxAttempts = 5;
            var bad = ChordPlacement.Generate(m, 6, impossible, 10);
            Require(!bad.Passed && bad.Attempts == 5 && bad.SeedUsed == 14 && !string.IsNullOrEmpty(bad.Problem), "불가능한 조건은 실패로 알림");
        }

        static void Statistics()
        {
            var m = Map(Stage01Layout);
            var s = ChordPlacementRules.DefaultSettings(6);
            long adj = 0, same = 0, strong = 0, rare = 0;
            for (int seed = 1; seed <= 200; seed++)
            {
                var d = ChordPlacement.Generate(m, 6, s, seed).Degrees;
                for (int y = 0; y < m.Height; y++)
                    for (int x = 0; x < m.Width; x++)
                    {
                        if (d[x, y] == 0) continue;
                        if (x + 1 < m.Width && d[x + 1, y] > 0) Pair(d[x, y], d[x + 1, y], s, ref adj, ref same, ref strong, ref rare);
                        if (y + 1 < m.Height && d[x, y + 1] > 0) Pair(d[x, y], d[x, y + 1], s, ref adj, ref same, ref strong, ref rare);
                    }
            }
            double pSame = same / (double)adj, pStrong = strong / (double)adj, pRare = rare / (double)adj;
            string text = "같은 " + (pSame * 100).ToString("F1") + "%, 잘 이어짐 " + (pStrong * 100).ToString("F1") + "%, 드묾 " + (pRare * 100).ToString("F1") + "% (균등 무작위면 약 17% / 33% / 11%)";
            Require(pSame < 0.05 && pStrong > 0.50 && pRare < 0.07, text);
        }

        static void Pair(int a, int b, PlacementSettings s, ref long adj, ref long same, ref long strong, ref long rare)
        {
            adj++;
            if (a == b) same++;
            else if (s.Affinity[a, b] >= 3f) strong++;
            else if (s.Affinity[a, b] < 1f) rare++;
        }

        static void Designed()
        {
            var m = Map("S.#|...");
            int[,] d; string problem, note;
            Require(ChordPlacement.TryDesigned(m, "12x\n345", 6, out d, out problem, out note) && problem == null && note == null, "정상 (벽 자리 x는 무시)");
            Require(d[0, 0] == 1 && d[1, 0] == 2 && d[2, 0] == 0 && d[0, 1] == 3 && d[2, 1] == 5, "도수 읽기");
            Require(!ChordPlacement.TryDesigned(m, "123", 6, out d, out problem, out note) && problem.Contains("줄 수"), "줄 수 다름");
            Require(!ChordPlacement.TryDesigned(m, "12\n345", 6, out d, out problem, out note) && problem.Contains("줄 길이"), "줄 길이 다름");
            Require(!ChordPlacement.TryDesigned(m, "", 6, out d, out problem, out note) && problem.Contains("비어"), "비어 있음");
            Require(ChordPlacement.TryDesigned(m, "1a#\n37.", 6, out d, out problem, out note) && d[1, 0] == 0 && d[1, 1] == 0 && d[2, 1] == 0 && note != null && note.Contains("3개"), "글자·없는 도수(7)는 코드 없음: " + note);
        }

        static void Assets()
        {
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(StarSolverMenu.DefaultStagePath);
            Require(stage != null && stage.chordRules != null, "StarStage01의 Chord Rules가 비어 있음");
            var asset = stage.chordRules.BuildSettings(6).Affinity;
            var defaults = ChordPlacementRules.DefaultSettings(6).Affinity;
            for (int i = 1; i <= 6; i++)
                for (int j = 1; j <= 6; j++)
                    Require(Mathf.Approximately(asset[i, j], defaults[i, j]), "에셋 값이 문서 기본값과 다름: " + i + "–" + j + " = " + asset[i, j] + " (의도한 변경이면 이 검사를 고칠 것)");
            Require(stage.chordRules.starCellsTonic && Mathf.Approximately(stage.chordRules.maxShare, 0.35f), "starCellsTonic·maxShare 기본값");
        }
    }
}
