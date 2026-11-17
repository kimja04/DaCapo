using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > Validate V2 Screen: 3단계(화면과 조작, 재생기)의 계산을 확인합니다.
    /// 박·마디 경계, 패턴 고르기, 조준 모드, 임시 아이콘, 씬·설정 연결. (코드 배치는 Validate V2 Chord Placement)
    /// 결과는 Console과 Library/DaCapoV2ScreenChecks.json에 남습니다.
    /// </summary>
    public static class StarScreenChecks
    {
        [Serializable] class Report { public string utc; public int passed; public int total; public string[] results; }
        static readonly List<string> results = new List<string>();

        [MenuItem("Dacapo/Validate V2 Screen")]
        public static void Run()
        {
            results.Clear();
            Check("박·마디 경계 계산 (110BPM, 루프 뒤 구간 포함)", Clock);
            Check("패턴: 직전 패턴 피하기", Patterns);
            Check("조준: 붙임줄·글리산도 방향, 글리산도 경로 강조, 클릭, 취소", AimTieGlide);
            Check("조준: 당김음 세 칸을 순서대로 표시하고 클릭과 방향키 모두 착지 지정", AimKnight);
            Check("당김음: 경로를 따라 이동하고 착지할 때만 소비·수집·기록, 취소와 Undo", SyncopationTravel);
            Check("조준: 대상 없으면 들어가지 않음, 다카포·도돌이표는 조준 없음", AimNoTarget);
            Check("임시 아이콘: 별·아이템 5종·^ 모두 글자 있음", Visuals);
            Check("설정 연결: StarStage01 Theme·Sound, 코드 6개 도수 대응, 백킹·드럼, 씬", Setup);

            int passed = results.FindAll(s => s.StartsWith("PASS")).Count;
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = passed, total = results.Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoV2ScreenChecks.json", JsonUtility.ToJson(report, true));
            if (passed == results.Count) Debug.Log("DACAPO_V2_SCREEN: " + passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_V2_SCREEN FAILED (" + passed + "/" + results.Count + ")\n" + string.Join("\n", results));
        }

        static void Check(string name, Action action)
        {
            try { action(); results.Add("PASS " + name); }
            catch (Exception e) { results.Add("FAIL " + name + ": " + e.Message); }
        }

        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
        static bool Near(double a, double b) { return Math.Abs(a - b) < 1e-6; }

        static StarMap Map(string layout, int budget = 20)
        {
            return StarMap.Parse(layout.Replace('|', '\n'), new StarSettings
            {
                budget = budget, minStarsToFinish = 1, repeatMaxMoves = 8, starRatingThresholds = new[] { 2, 3, 4 },
            });
        }

        static void Clock()
        {
            var c = new BarClock(110, 4, 0, 48000);
            Require(c.BarStartSample(1) == 0 && c.BarStartSample(2) == 104727, "마디 시작 샘플: " + c.BarStartSample(2));
            Require(c.BeatStartSample(2) == 26182, "박 시작 샘플: " + c.BeatStartSample(2));
            Require(Near(c.NextBarDsp(10.0, 0, 10.0), 10.0), "경계 위에 있으면 그 시각");
            Require(Near(c.NextBarDsp(10.0, 0, 10.001), 10.0 + 104727 / 48000.0), "다음 마디");
            Require(Near(c.NextBeatDsp(10.0, 0, 10.3), 10.0 + 26182 / 48000.0), "다음 박");
            int loopStart = c.BarStartSample(9);
            Require(Near(c.NextBarDsp(20.0, loopStart, 20.0), 20.0), "루프 뒤 구간: 루프 시작 마디 경계");
            // 9마디 = 33박. 0.6초는 1.1박이므로 다음 경계는 35박
            Require(Near(c.NextBeatDsp(20.0, loopStart, 20.6), 20.0 + (c.BeatStartSample(35) - loopStart) / 48000.0), "루프 뒤 구간: 다음 박");
            Require(c.BarAt(c.BarStartSample(9)) == 9 && c.BarAt(c.BarStartSample(9) - 1) == 8, "마디 번호");
        }

        static void Patterns()
        {
            var random = new System.Random(3);
            Require(PatternPicker.Pick(random, 1, 0) == 0, "패턴 하나면 그것");
            var seen = new HashSet<int>();
            for (int i = 0; i < 300; i++)
            {
                int p = PatternPicker.Pick(random, 3, 1);
                Require(p != 1, "직전 패턴(1)이 나옴");
                seen.Add(p);
            }
            Require(seen.Contains(0) && seen.Contains(2), "나머지 패턴은 모두 나옴");
        }

        static void AimTieGlide()
        {
            var p = new StarPuzzle(Map("S~#..|.>...", 20));
            Require(p.TryMove(Direction.Right), "붙임줄 줍기");
            var aim = new AimState();
            Require(aim.Begin(p, ItemKind.Tie) && aim.Active && aim.Targets.Count == 1, "붙임줄 조준");
            bool rejected;
            Require(aim.OnDirection(p, Direction.Down, out rejected) == null && rejected, "막힌 방향 거부");
            Require(aim.OnDirection(p, Direction.Right, out rejected) == new Vector2Int(3, 0), "오른쪽 확정");
            Require(aim.OnClick(new Vector2Int(3, 0)) == new Vector2Int(3, 0) && aim.OnClick(new Vector2Int(0, 1)) == null, "클릭");
            aim.Cancel();
            Require(!aim.Active && aim.Targets.Count == 0, "취소");

            Require(p.TryMove(Direction.Down), "글리산도 줍기");
            Require(aim.Begin(p, ItemKind.Glissando), "글리산도 조준");
            // (1,1)에서 오른쪽으로 (4,1)까지, 왼쪽으로 (0,1)
            Require(aim.Targets.Contains(new Vector2Int(4, 1)) && aim.Targets.Contains(new Vector2Int(0, 1)), "글리산도 대상: " + string.Join(" ", aim.Targets));
            Require(aim.Path.Contains(new Vector2Int(2, 1)) && aim.Path.Contains(new Vector2Int(3, 1)) && aim.Path.Contains(new Vector2Int(4, 1)), "지나갈 경로 전체 강조");
            Require(aim.OnDirection(p, Direction.Right, out rejected) == new Vector2Int(4, 1), "방향으로 확정");
        }

        static void AimKnight()
        {
            var p = new StarPuzzle(Map(".....|.....|..SN.|.....|.....", 20));
            Require(p.TryMove(Direction.Right), "당김음 줍기");
            var aim = new AimState();
            Require(aim.Begin(p, ItemKind.Syncopation) && aim.Targets.Count == 6, "대상 6곳");
            bool rejected;
            Require(aim.OnDirection(p, Direction.Left, out rejected) == null && !rejected &&
                aim.Path.Count == 1 && aim.Path[0] == new Vector2Int(2, 2), "왼쪽 한 칸");
            Require(aim.OnDirection(p, Direction.Right, out rejected) == null && rejected &&
                aim.Path.Count == 1, "역행은 입력 경로에 추가하지 않음");
            Require(aim.OnDirection(p, Direction.Up, out rejected) == null && !rejected &&
                aim.Path[1] == new Vector2Int(2, 1), "위 한 칸");
            Require(aim.OnDirection(p, Direction.Left, out rejected) == new Vector2Int(1, 1) &&
                aim.Path[2] == new Vector2Int(1, 1), "왼쪽-위-왼쪽 확정");
            Require(aim.Begin(p, ItemKind.Syncopation) && aim.OnClick(new Vector2Int(4, 0)) == new Vector2Int(4, 0) &&
                aim.Path.Count == 3 && aim.Path[0] == new Vector2Int(3, 1), "클릭으로 경로 확정");
            Require(aim.Begin(p, ItemKind.Syncopation), "재조준");
            aim.OnDirection(p, Direction.Left, out rejected);
            Require(!rejected && aim.OnClick(new Vector2Int(4, 0)) == null, "선택한 경로와 연결되지 않는 후보 제외");
            Require(aim.OnClick(new Vector2Int(1, 1)) == new Vector2Int(1, 1) &&
                aim.Path[0] == new Vector2Int(2, 2) && aim.Path[2] == new Vector2Int(1, 1), "클릭이 입력한 경로를 유지");
        }

        static void SyncopationTravel()
        {
            var p = new StarPuzzle(Map(".....|.*D..|..SN.|.....|....."));
            Require(p.TryMove(Direction.Right), "당김음 줍기");
            var fixture = new GameObject("SyncopationTravelCheck", typeof(RectTransform));
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(StarSolverMenu.DefaultStagePath);
            try
            {
                var root = (RectTransform)fixture.transform;
                root.sizeDelta = new Vector2(500f, 500f);
                var area = UiFactory.Rect("Board", root);
                area.sizeDelta = root.sizeDelta;
                var board = StarBoardView.Create(area, p.Map, stage.theme);
                var controller = fixture.AddComponent<StarController>();
                controller.logActions = false;
                controller.Init(p, board, StarHud.Build(root, stage, stage.theme), InventoryBar.Build(root, stage.theme),
                    StarResultPanel.Build(root, stage.theme), null);

                void Invoke(string method, params object[] args) =>
                    typeof(StarController).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(controller, args);
                var origin = new Vector2Int(3, 2);
                var target = new Vector2Int(1, 1);
                var layer = area.Find("Grid/SyncopationTravel");
                var player = (RectTransform)layer.Find("TravelPlayer");
                var originPlayer = area.Find("Grid/Tile_3_2/Player").GetComponent<Image>();
                void Begin()
                {
                    Require(controller.Aim.Begin(p, ItemKind.Syncopation), "조준 시작");
                    controller.Aim.OnDirection(p, Direction.Left, out _);
                    controller.Aim.OnDirection(p, Direction.Up, out _);
                    Require(controller.Aim.OnDirection(p, Direction.Left, out _) == target, "왼-위-왼 입력 확정");
                    Invoke("UseAimed", target);
                }

                Begin();
                Require(layer.gameObject.activeSelf && !originPlayer.enabled && p.Current == origin && p.BudgetUsed == 1 &&
                    p.Count(ItemKind.Syncopation) == 1 && p.Stars == 0, "선택만으로 착지 상태가 적용됨");
                Invoke("AdvanceSyncopation", controller.syncopationTravelSeconds / 2f);
                Vector2 middle = player.anchoredPosition;
                Require(Mathf.Abs(middle.x - 250f) < 0.01f && Mathf.Abs(middle.y + 200f) < 0.01f &&
                    p.Current == origin && p.Records.Count == 1, "이동 표시가 왼-위-왼 경로를 따르지 않음");
                Invoke("Undo");
                Require(!layer.gameObject.activeSelf && originPlayer.enabled && p.Current == origin &&
                    p.Count(ItemKind.Syncopation) == 1 && p.Records.Count == 1, "이동 중 취소가 실제 상태를 바꿈");

                Begin();
                Invoke("AdvanceSyncopation", controller.syncopationTravelSeconds);
                Require(player.anchoredPosition == new Vector2(150f, -150f) && p.Current == origin, "착지 전 화면 위치");
                Invoke("AdvanceSyncopation", 0f);
                Require(!layer.gameObject.activeSelf && p.Current == target && p.Stars == 1 && p.BudgetUsed == 2 &&
                    p.Count(ItemKind.Syncopation) == 0 && p.Count(ItemKind.DaCapo) == 0 && p.Records.Count == 2 &&
                    !p.IsVisited(new Vector2Int(2, 1)), "착지 칸만 수집·방문·행동 기록");
                Invoke("Undo");
                Require(p.Current == origin && p.Stars == 0 && p.Count(ItemKind.Syncopation) == 1, "착지 이후 Undo");
            }
            finally { UnityEngine.Object.DestroyImmediate(fixture); }
        }

        static void AimNoTarget()
        {
            var p = new StarPuzzle(Map("S..", 20));
            var aim = new AimState();
            Require(!aim.Begin(p, ItemKind.Tie) && !aim.Active, "아이템 없음");
            Require(!AimState.NeedsTarget(ItemKind.DaCapo) && !AimState.NeedsTarget(ItemKind.Repeat), "다카포·도돌이표는 바로 발동");
            var p2 = new StarPuzzle(Map("S...>", 20));
            for (int i = 0; i < 4; i++) p2.TryMove(Direction.Right);
            Require(p2.Count(ItemKind.Glissando) == 1 && !aim.Begin(p2, ItemKind.Glissando), "아이템이 있어도 대상이 없으면 들어가지 않음");
        }

        static void Visuals()
        {
            foreach (CellKind k in Enum.GetValues(typeof(CellKind)))
            {
                string g; Color c;
                bool has = StarVisuals.CellGlyph(k, out g, out c);
                bool should = k != CellKind.Floor && k != CellKind.Wall && k != CellKind.Start;
                Require(has == should && (!has || !string.IsNullOrEmpty(g)), "글자: " + k);
            }
            foreach (ItemKind i in Enum.GetValues(typeof(ItemKind)))
                Require(!string.IsNullOrEmpty(StarVisuals.ItemName(i)), "이름: " + i);
        }

        static void Setup()
        {
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(StarSolverMenu.DefaultStagePath);
            Require(stage != null, "StarStage01 없음");
            Require(stage.theme != null && stage.sound != null, "Theme 또는 Sound가 비어 있음 → Dacapo > V2 > Setup Scene 실행");
            // 4단계부터 음원은 사운드 팩에서 온다 (팩 자체의 자세한 검사는 Validate V2 Sound Packs)
            var pack = stage.soundPack;
            Require(pack != null, "Sound Pack이 비어 있음 → Dacapo > Audio > Migrate HomeJazz Pack 실행");
            Require(pack.backingFull != null && pack.backingDrums != null, "백킹·드럼 음원 (F5 전환용)");
            var instruments = pack.Instruments();
            Require(instruments.Count >= 1, "코드 음원 없음");
            var source = new SoundPackSource(pack, instruments[0], 0);
            string[] expected = { "Ebmaj7", "Fm7", "Gm7", "Abmaj7", "Bb7", "Cm7" };
            Require(source.DegreeCount == 6, "코드 6개, 실제 " + source.DegreeCount);
            for (int d = 1; d <= 6; d++)
                Require(source.NameOf(d) == expected[d - 1] && source.PatternCount(d) >= 1 && source.Clip(d, 0, false) != null, d + "도 = " + source.NameOf(d));
            Require(pack.chordsGroup != null && pack.backingGroup != null && pack.sfxGroup != null, "믹서 그룹");
            Require(File.Exists(StarSceneSetup.ScenePath), "씬 없음 → Dacapo > V2 > Setup Scene 실행");
        }
    }
}
