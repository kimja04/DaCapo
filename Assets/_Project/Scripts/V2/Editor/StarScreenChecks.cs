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
            Check("조준: 당김음 후보 중 하나를 진하게 표시하고 방향키·클릭으로 착지 지정", AimKnight);
            Check("당김음: 경로를 따라 이동하고 착지할 때만 소비·수집·기록, 취소와 Undo", SyncopationTravel);
            Check("아이템 이동 연출 계획: 되감기·글리산도·붙임줄·복귀의 경로와 박 맞춤, 소리 시각", ItemTravelPlans);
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
            Require(aim.Selected == new Vector2Int(3, 0), "붙임줄: 조준을 시작하면 후보가 이미 골라져 있음");
            Require(!aim.OnDirection(p, Direction.Down) && aim.Selected == new Vector2Int(3, 0), "막힌 방향 거부, 선택 유지");
            Require(aim.OnDirection(p, Direction.Right) && aim.Selected == new Vector2Int(3, 0), "오른쪽 후보");
            Require(aim.OnClick(new Vector2Int(3, 0)) == new Vector2Int(3, 0) && aim.OnClick(new Vector2Int(0, 1)) == null, "클릭");
            aim.Cancel();
            Require(!aim.Active && aim.Targets.Count == 0, "취소");

            Require(p.TryMove(Direction.Down), "글리산도 줍기");
            Require(aim.Begin(p, ItemKind.Glissando), "글리산도 조준");
            // (1,1)에서 오른쪽으로 (4,1)까지, 왼쪽으로 (0,1)
            Require(aim.Targets.Contains(new Vector2Int(4, 1)) && aim.Targets.Contains(new Vector2Int(0, 1)), "글리산도 대상: " + string.Join(" ", aim.Targets));
            Require(aim.Selected.HasValue && aim.Targets.Contains(aim.Selected.Value), "글리산도: 후보 하나가 골라져 있음");
            Require(aim.OnDirection(p, Direction.Right) && aim.Selected == new Vector2Int(4, 1), "방향으로 고름");
            Require(aim.Path.Contains(new Vector2Int(3, 1)) && !aim.Path.Contains(new Vector2Int(0, 1)), "고른 쪽 경로만 강조");
            Require(aim.OnDirection(p, Direction.Left) && aim.Selected == new Vector2Int(0, 1) && !aim.Path.Contains(new Vector2Int(3, 1)), "다른 방향으로 바꿔 고름");
        }

        static void AimKnight()
        {
            var p = new StarPuzzle(Map(".....|.....|..SN.|.....|.....", 20));
            Require(p.TryMove(Direction.Right), "당김음 줍기");
            var aim = new AimState();
            Require(aim.Begin(p, ItemKind.Syncopation) && aim.Targets.Count == 6, "대상 6곳");
            Require(aim.Selected.HasValue && aim.Targets.Contains(aim.Selected.Value) && aim.Path.Count == 0, "후보 하나가 골라져 있음");
            // 위쪽으로 계속 옮기면 가장 위 후보에서 멈춘다. 옮길 수 없으면 선택이 그대로
            for (int i = 0; i < 8 && aim.OnDirection(p, Direction.Up); i++) { }
            Require(aim.Selected.Value.y == 0 && !aim.OnDirection(p, Direction.Up) && aim.Selected.Value.y == 0, "위로 옮기기: 맨 위 후보에서 멈춤 " + aim.Selected);
            Require(aim.OnDirection(p, Direction.Down) && aim.Selected.Value.y > 0, "아래로 옮기면 다른 후보");
            Require(aim.OnDirection(p, Direction.Up) && aim.Selected.Value.y == 0, "위로 되돌아옴 " + aim.Selected);
            Require(SelectCell(aim, p, new Vector2Int(1, 1)) && aim.Selected == new Vector2Int(1, 1), "방향키로 아무 후보나 고를 수 있음");
            Require(SelectCell(aim, p, new Vector2Int(4, 4)) && aim.Selected == new Vector2Int(4, 4), "반대편 후보도 고를 수 있음");
            Require(aim.OnClick(new Vector2Int(4, 0)) == new Vector2Int(4, 0) && aim.OnClick(new Vector2Int(0, 0)) == null, "클릭은 후보 칸만");
        }

        // 조준을 새로 시작해서 방향키 몇 번(4번 이하)으로 target 후보까지 선택이 옮겨지는지 본다 (검사용)
        static bool SelectCell(AimState aim, StarPuzzle p, Vector2Int target)
        {
            var item = aim.Item.Value;
            var dirs = new[] { Direction.Up, Direction.Down, Direction.Left, Direction.Right };
            for (int length = 0; length <= 4; length++)
            {
                int combos = 1;
                for (int i = 0; i < length; i++) combos *= 4;
                for (int c = 0; c < combos; c++)
                {
                    aim.Begin(p, item);
                    int rest = c;
                    for (int i = 0; i < length; i++) { aim.OnDirection(p, dirs[rest % 4]); rest /= 4; }
                    if (aim.Selected == target) return true;
                }
            }
            return false;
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
                TravelPlan Plan() => (TravelPlan)typeof(StarController).GetField("travel", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(controller);
                // 연출은 visualDelay만큼 늦게 그려지므로 그만큼 더해서 부른다
                void AdvanceAt(double time) => Invoke("AdvanceTravel", time + controller.visualDelaySeconds);
                var origin = new Vector2Int(3, 2);
                var target = new Vector2Int(1, 1);
                var layer = area.Find("Grid/ItemTravel");
                var player = (RectTransform)layer.Find("TravelPlayer");
                var originPlayer = area.Find("Grid/Tile_3_2/Player").GetComponent<Image>();
                void Begin()
                {
                    Require(controller.Aim.Begin(p, ItemKind.Syncopation), "조준 시작");
                    Require(SelectCell(controller.Aim, p, target), "방향키로 도착 칸 고름");
                    Require(Plan() == null && p.Records.Count == 1, "고르기만 해서는 사용되지 않음");
                    Invoke("SelectItem", ItemKind.Syncopation);   // 같은 숫자키 한 번 더 = 사용
                }

                Begin();
                var plan = Plan();
                Require(plan != null && plan.Cells.Length == 2 && plan.Styles[0] == TravelStyle.Hop, "당김음 계획: 붙임줄처럼 한 번에 포물선");
                Require(layer.gameObject.activeSelf && !originPlayer.enabled && p.Current == origin && p.BudgetUsed == 1 &&
                    p.Count(ItemKind.Syncopation) == 1 && p.Stars == 0, "연출 중에는 퍼즐 상태가 그대로");
                AdvanceAt((plan.Times[0] + plan.Times[1]) * 0.5);
                Vector2 middle = player.anchoredPosition;
                Require(Mathf.Abs(middle.x - 250f) < 0.01f && Mathf.Abs(middle.y + 138f) < 0.01f &&   // 두 칸 가운데에서 칸의 62%만큼 위로 솟아 있음

                    p.Current == origin && p.Records.Count == 1, "이동 표시가 포물선 한가운데에 있지 않음");
                Invoke("Undo");
                Require(!layer.gameObject.activeSelf && originPlayer.enabled && p.Current == origin &&
                    p.Count(ItemKind.Syncopation) == 1 && p.Records.Count == 1, "이동 중 취소가 실제 상태를 바꿈");

                Begin();
                plan = Plan();
                AdvanceAt(plan.EndTime - 0.0001);
                Require(Vector2.Distance(player.anchoredPosition, new Vector2(150f, -150f)) < 1f && p.Current == origin, "착지 전 화면 위치");
                AdvanceAt(plan.EndTime);
                Require(!layer.gameObject.activeSelf && p.Current == target && p.Stars == 1 && p.BudgetUsed == 2 &&
                    p.Count(ItemKind.Syncopation) == 0 && p.Count(ItemKind.DaCapo) == 0 && p.Records.Count == 2 &&
                    !p.IsVisited(new Vector2Int(2, 1)), "착지 칸만 수집·방문·행동 기록");
                Invoke("Undo");
                Require(p.Current == origin && p.Stars == 0 && p.Count(ItemKind.Syncopation) == 1, "착지 이후 Undo");
            }
            finally { UnityEngine.Object.DestroyImmediate(fixture); }
        }

        // 박 길이 0.5초, 박 분할 경계에 맞추는 가짜 시계 (소리 없이 계획만 확인)
        static TravelTiming FakeTiming(double now)
        {
            return new TravelTiming
            {
                UseDsp = false, Now = now, BeatSeconds = 0.5, Lead = 0.06,
                Grid = (after, div) => Math.Ceiling(after / (0.5 / div) - 1e-9) * (0.5 / div),
            };
        }

        static readonly TravelSettings FakeSettings = new TravelSettings { RewindFirstStep = 0.16f, RewindLastStep = 0.045f, RewindMaxSeconds = 1.1f };

        static bool OnGrid(double time, int divisions) { double k = time / (0.5 / divisions); return Math.Abs(k - Math.Round(k)) < 1e-6; }

        static void ItemTravelPlans()
        {
            // 다카포: 지나온 길을 거꾸로, 도착은 박 분할 경계, 소리는 도착 한 번
            var p = new StarPuzzle(Map("S....|..D.."));
            foreach (var d in new[] { Direction.Right, Direction.Right, Direction.Down, Direction.Right }) Require(p.TryMove(d), "걷기");
            var start = p.Map.CellOf(p.Map.StartIndex);
            var plan = StarTravel.Plan(p, ItemKind.DaCapo, start, FakeTiming(10.0), FakeSettings);
            Require(plan != null && plan.Cells[0] == p.Current && plan.Cells[plan.Cells.Length - 1] == start, "다카포: 지금 칸에서 출발 칸까지");
            Require(plan.Cells.Length == 5 && plan.Cells[1] == new Vector2Int(2, 1) && plan.Cells[2] == new Vector2Int(2, 0), "다카포: 걸어온 길을 거꾸로 (" + plan.Cells.Length + "칸)");
            Require(plan.Styles[0] == TravelStyle.Rewind && plan.Unlight[0] && !plan.Unlight[plan.Cells.Length - 1], "다카포: 떠나는 칸 표시를 끔");
            Require(OnGrid(plan.EndTime, 2) && plan.EndTime - plan.StartTime <= 1.1 + 0.32, "다카포: 박 경계 도착, 시간 상한");
            double first = plan.Times[1] - plan.Times[0], last = plan.Times[plan.Cells.Length - 1] - plan.Times[plan.Cells.Length - 2];
            Require(first > last, "다카포: 갈수록 빨라짐");
            Require(plan.Sounds.Count == 1 && plan.Sounds[0].Cell == start && Math.Abs(plan.Sounds[0].Time - plan.EndTime) < 1e-9, "다카포: 도착할 때 소리 한 번");
            Require(p.Records.Count == 4 && p.Current == new Vector2Int(3, 1), "계획만 세웠을 뿐 퍼즐은 그대로");

            // 글리산도: 지나는 칸마다 소리, 모두 박 분할 경계, 간격 일정
            var g = new StarPuzzle(Map("S>.....|......."));
            Require(g.TryMove(Direction.Right), "글리산도 줍기");
            plan = StarTravel.Plan(g, ItemKind.Glissando, new Vector2Int(6, 0), FakeTiming(10.0), FakeSettings);
            Require(plan != null && plan.Cells.Length == 6 && plan.Sounds.Count == 5, "글리산도: 5칸, 소리 5번 (" + (plan != null ? plan.Sounds.Count : -1) + ")");
            for (int i = 0; i < plan.Sounds.Count; i++)
            {
                Require(plan.Sounds[i].Cell == new Vector2Int(2 + i, 0) && OnGrid(plan.Sounds[i].Time, 16), "글리산도 소리 " + i + ": 칸과 박 경계");
                if (i > 0) Require(Math.Abs(plan.Sounds[i].Time - plan.Sounds[i - 1].Time - 0.09375) < 1e-6, "짧은 글리산도도 3/16박 간격");
            }
            Require(plan.Flash[1] && plan.Flash[5] && plan.Styles[2] == TravelStyle.Glide, "글리산도: 칸마다 번쩍");
            var singleGlide = new StarPuzzle(Map("S>."));
            Require(singleGlide.TryMove(Direction.Right), "한 칸 글리산도 줍기");
            plan = StarTravel.Plan(singleGlide, ItemKind.Glissando, new Vector2Int(2, 0), FakeTiming(10.0), FakeSettings);
            Require(plan != null && plan.Sounds.Count == 1 && OnGrid(plan.EndTime, 16) &&
                plan.EndTime - plan.StartTime <= 0.132, "한 칸도 바로 미끄러지고 도착에 소리가 맞음");
            var longGlide = new StarPuzzle(Map("S>............|..............", 40));
            Require(longGlide.TryMove(Direction.Right), "긴 글리산도 줍기");
            plan = StarTravel.Plan(longGlide, ItemKind.Glissando, new Vector2Int(13, 0), FakeTiming(10.0), FakeSettings);
            Require(plan != null && plan.Sounds.Count == 12 && OnGrid(plan.Sounds[1].Time, 16) &&
                Math.Abs(plan.Sounds[1].Time - plan.Sounds[0].Time - 0.09375) < 1e-6, "긴 글리산도: 3/16박 간격");

            var noGrid = FakeTiming(10.0);
            noGrid.Grid = null;
            plan = StarTravel.Plan(g, ItemKind.Glissando, new Vector2Int(6, 0), noGrid, FakeSettings);
            Require(Math.Abs(plan.Times[2] - plan.Times[1] - 0.046875) < 1e-6, "백킹 없이도 짧은 칸 이동 간격을 단축");

            // 붙임줄: 건너뛰는 한 구간, 도착 때 소리 한 번
            var tp = new StarPuzzle(Map("S~#..|....."));
            Require(tp.TryMove(Direction.Right), "붙임줄 줍기");
            plan = StarTravel.Plan(tp, ItemKind.Tie, new Vector2Int(3, 0), FakeTiming(10.0), FakeSettings);
            Require(plan != null && plan.Cells.Length == 2 && plan.Styles[0] == TravelStyle.Hop && plan.Sounds.Count == 1 &&
                OnGrid(plan.EndTime, 2), "붙임줄: 한 번 뛰어넘기, 박 경계 도착");
            var mid = plan.PoseAt((plan.StartTime + plan.EndTime) * 0.5);
            Require(mid.Lift > 0.5f && Math.Abs(mid.Cell.x - 0.5f * (plan.Cells[0].x + plan.Cells[1].x)) < 1e-4f, "붙임줄: 가운데에서 가장 높이");

            // 도돌이표 복귀: 나들이에서 걸은 길만 되감기
            var r = new StarPuzzle(Map("S@....|......", 20));
            Require(r.TryMove(Direction.Right), "도돌이표 줍기");
            Require(r.TryUse(ItemKind.Repeat) && r.InExcursion, "나들이 시작");
            Require(r.TryMove(Direction.Right) && r.TryMove(Direction.Right) && r.TryMove(Direction.Down), "나들이 걷기");
            plan = StarTravel.Plan(r, ItemKind.Repeat, r.ReturnPoint.Value, FakeTiming(10.0), FakeSettings);
            Require(plan != null && plan.Cells.Length == 4 && plan.Cells[3] == new Vector2Int(1, 0) && plan.Cells[1] == new Vector2Int(3, 0), "복귀: 나들이에서 걸은 길만 되감음 (" + (plan != null ? plan.Cells.Length : -1) + ")");
            Require(plan.Sounds.Count == 1 && plan.Sounds[0].Cell == new Vector2Int(1, 0), "복귀: 도착 때 소리 한 번");
            var shortExcursion = StarTravel.Plan(new StarPuzzle(Map("S....")), ItemKind.Repeat, Vector2Int.zero, FakeTiming(0), FakeSettings);
            Require(shortExcursion == null, "나들이 중이 아니면 복귀 연출 없음");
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
                bool should = k != CellKind.Floor && k != CellKind.Wall && k != CellKind.Start && k != CellKind.Void;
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
