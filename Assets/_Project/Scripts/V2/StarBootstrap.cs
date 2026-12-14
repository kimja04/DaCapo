using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 씬(StarPrototype.unity)의 출발점 (기존 GameBootstrap과 별개).
    /// 조립 순서: 화면(보드, HUD, 인벤토리, 결과) → 소리(StarAudio) → 규칙(StarPuzzle) → 연결(StarController)
    /// 씬은 메뉴 Dacapo > V2 > Setup Scene으로 만듭니다.
    /// </summary>
    public sealed class StarBootstrap : MonoBehaviour
    {
        [Tooltip("보여 줄 스테이지 (StarStage 파일)")]
        public StarStage stage;

        [HideInInspector] public string hubScene;
        public Sprite background;
        [Tooltip("칸·아이템 그림 묶음 (StarArt 파일). 비우면 코드로 그린 모양")]
        public StarArt art;
        [Tooltip("아이템 설명 묶음 (ItemGuide 파일). 넣으면 스테이지 안에서 아이템을 우클릭해 게임 상 기능을 다시 볼 수 있음")]
        public ItemGuide itemGuide;
        [System.NonSerialized] public System.Action onLessonCompleted;
        [System.NonSerialized] public System.Action startAfterLesson;
        /// <summary>본 스테이지를 완주할 때마다 얻은 별 수를 알린다 (허브가 최고 기록을 남김). 비어 있으면 아무 일도 없다</summary>
        [System.NonSerialized] public System.Action<int> onStageFinished;

        internal static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        System.Collections.IEnumerator Start()
        {
            bool fromStageSelect = StageSelection.IsVisiting(gameObject.scene.name);
            int selectedIndex = fromStageSelect ? StageSelection.CurrentIndex : -1;
            if (fromStageSelect && StageSelection.PendingLesson != null)
            {
                stage = StageSelection.PendingLesson;
                onLessonCompleted = () => BrainHub.MarkLessonCleared(StageSelection.MainScene);
                startAfterLesson = Dacapo.Story.StoryHooks.StartAfterLesson;
            }
            if (stage == null || stage.theme == null)
            {
                Debug.LogError("StarBootstrap: stage 또는 stage.theme이 비어 있습니다. 메뉴 Dacapo > V2 > Setup Scene을 먼저 실행하세요.");
                yield break;
            }
            var map = stage.Map;
            if (!map.IsUsable) { Debug.LogError("StarBootstrap: 맵을 쓸 수 없습니다. " + string.Join(", ", map.Problems), stage); yield break; }

            var theme = stage.theme;
            UiFactory.SetFont(theme);
            // 깔끔한 우주 테마는 포인트 색(테마의 accent)을 아이템·조준·복귀 표시에 그대로 쓴다
            StarVisuals.SetAccent(theme.cleanSpace ? theme.accent : (Color?)null);
            StarVisuals.SetStarColor(theme.cleanSpace ? theme.starColor : (Color?)null);
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = theme.background;
            }
            EnsureEventSystem();
            if (Object.FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            var canvas = UiFactory.CreateCanvas();
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;

            // 모던 UI 테마(밤하늘)일 때만 배경 별가루를 깔아 준다. 가장 먼저 만들어 보드 뒤에 그려진다.
            var boardArt = stage.useThemeArtwork ? null : art;
            var boardBackground = stage.useThemeArtwork ? null : background;
            bool glassGrid = stage.squareGrid && boardArt == null;
            BackgroundView.StarsBehindMap = glassGrid;
            BackgroundView.RectDust = true;       // 별가루를 스토리 컷신의 조각과 같은 직사각형으로 (모일 때도 같은 모양)
            var backdrop = theme.modernUi ? BackgroundView.Build(root, theme) : null;
            BackgroundView.RectDust = false;
            if (boardBackground != null)
            {
                var image = UiFactory.Img("StageBackground", backdrop != null ? backdrop.transform : root, boardBackground, Color.white);
                UiFactory.Stretch(image.rectTransform);
                image.rectTransform.SetSiblingIndex(1);
            }

            // 깔끔한 우주 테마의 튜토리얼은 설명 창 없이 바로 시작한다 (튜토리얼 → 본 스테이지가 한 흐름으로 이어진다)
            if (stage.isItemLesson && !theme.cleanSpace)
            {
                bool ready = false;
                var intro = StarHud.CreateLessonIntro(root, stage, () => ready = true, out var advance);
                while (!ready)
                {
                    yield return null;
                    var keyboard = UnityEngine.InputSystem.Keyboard.current;
                    if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                        advance();
                }
                Destroy(intro);
                yield return null;
            }

            // 보드: 상단 HUD와 인벤토리 바 사이. 모던 UI는 위 바가 없어 맵을 살짝 위로 올려(위 190, 아래 190) 인벤토리 바와 여유를 둔다. 기존 테마는 위 230, 아래 150
            var boardArea = UiFactory.Rect("BoardArea", root);
            boardArea.anchorMin = Vector2.zero; boardArea.anchorMax = Vector2.one;
            float side = boardArt != null ? boardArt.boardSideMargin : 64f;
            boardArea.offsetMin = new Vector2(side, theme.modernUi ? 190f : 150f);
            boardArea.offsetMax = new Vector2(-side, theme.modernUi ? -190f : -230f);
            if (glassGrid && theme.modernUi)
            {
                float half = InventoryBar.ModernTotalWidth * 0.5f;
                boardArea.anchorMin = new Vector2(0.5f, 0f);
                boardArea.anchorMax = new Vector2(0.5f, 1f);
                boardArea.offsetMin = new Vector2(-half, 190f);
                boardArea.offsetMax = new Vector2(half, -190f);
            }
            var board = StarBoardView.Create(boardArea, map, theme, boardArt, glassGrid);

            var hud = StarHud.Build(root, stage, theme, board.GridRect);
            var inventory = InventoryBar.Build(root, theme, boardArt);
            System.Action returnToMap = null;
            string returnScene = fromStageSelect ? StageSelection.SelectScene : hubScene;
            if (!string.IsNullOrEmpty(returnScene))
            {
                returnToMap = () => { MenuAudio.SceneChanging(returnScene); UnityEngine.SceneManagement.SceneManager.LoadScene(returnScene); };
                EscMenu.SetMapReturn(this, returnToMap);      // Esc 메뉴의 "Back to Map"
            }
            var result = StarResultPanel.Build(root, theme, returnToMap, startAfterLesson, art);
            var itemInfo = ItemInfoPopup.Build(root, theme, boardArt);

            if (fromStageSelect && StageSelection.Arriving)
            {
                StageSelection.Arriving = false;
                WarpArrival.Play(root, boardArea, theme);
            }
            else if (fromStageSelect && StageSelection.HandoffRise)
            {
                // 튜토리얼에서 이어져 온 본 스테이지: 시작 칸과 캐릭터는 그대로 있고, 나머지 칸·선·테두리가 아래에서 올라온다
                StageSelection.HandoffRise = false;
                RiseArrival.Play(root, 0.35f, boardArea);
                board.PlayRise(map.CellOf(map.StartIndex), 0.35f);
            }

            var audioOut = gameObject.AddComponent<StarAudio>();
            if (!audioOut.Init(stage)) Debug.LogWarning("StarBootstrap: 소리 설정에 문제가 있어 일부 소리가 나지 않습니다.");

            // 악기별 화면 효과가 있는 곡은 박마다 반짝이는 테두리·캐릭터 고리를 쓰지 않는다 (InstrumentFx 가 대신함)
            bool instrumentFx = audioOut.LayerMode && hud.Modern != null && InstrumentFx.HasDataFor(audioOut.Layers.Song);
            ModernHud.ExternalPulse = null;
            if (!instrumentFx)
            {
                System.Func<float> pulse = () => audioOut.Pulse;
                ModernHud.ExternalPulse = pulse;
                board.PulseSource = pulse;
                // 박자 가이드 (조각 재생 모드): 캐릭터가 매 박 + 격자 박에 맞춰 움직임. 인트로 카운트다운부터 같은 박으로 이어짐
                board.AccentSource = () => audioOut.AccentPulse;
                board.Guide = audioOut.Guide;
            }
            // 조각 재생 모드: 인트로 끝 4, 3, 2, 1 (맵은 보이고 이동만 잠금)
            if (audioOut.FragmentMode) IntroCountdown.Create(boardArea, audioOut.Fragments, theme);
            // 악기 층 모드: 시작 구간(Lead In Bars)이 있으면 그 끝에 같은 카운트다운
            if (audioOut.LayerMode && audioOut.Layers.Song.HasLeadIn) IntroCountdown.Create(boardArea, audioOut.Layers, theme);

            var puzzle = new StarPuzzle(map);
            audioOut.AttachPuzzle(puzzle);   // 조각 재생 모드: 쓴 예산에 조각 번호를 맞춤
            // 체크포인트 (R로 돌아올 자리, 악기 층 모드의 스템 켜기). 모든 음악 모드에서 씀
            var checkpoints = new CheckpointTracker(puzzle, stage);
            audioOut.AttachCheckpoints(checkpoints);
            if (instrumentFx) InstrumentFx.Create(audioOut, puzzle, board, hud.Modern, backdrop, theme);
            if (onLessonCompleted != null)
            {
                void SaveWhenFinished()
                {
                    if (!puzzle.IsFinished) return;
                    puzzle.Changed -= SaveWhenFinished;
                    onLessonCompleted();
                }
                puzzle.Changed += SaveWhenFinished;
            }
            if (onStageFinished != null || (fromStageSelect && !stage.isItemLesson))
            {
                // 체크포인트로 돌아가 완주를 취소하고 다시 완주할 수 있으므로, "완주가 아니던 상태 → 완주"가 될 때마다 알린다
                bool wasFinished = false;
                void ReportWhenFinished()
                {
                    if (puzzle.IsFinished && !wasFinished)
                    {
                        onStageFinished?.Invoke(puzzle.Stars);
                        if (selectedIndex >= 0) StageProgress.MarkCleared(selectedIndex, puzzle.Rating, puzzle.Stars);
                    }
                    wasFinished = puzzle.IsFinished;
                }
                puzzle.Changed += ReportWhenFinished;
            }
            // 모던 UI: 완료 화면을 게임 화면 위에서 이어지는 연출로 (내가 만든 곡 → 별점 → 편지 조각 → 버튼)
            if (fromStageSelect && !stage.isItemLesson && theme.modernUi)
            {
                var complete = StageCompleteView.Create(root, boardArea, board, puzzle, audioOut, theme);
                complete.RestartClicked += result.RaiseRestart;
                complete.CheckpointClicked += result.RaiseCheckpoint;
                result.Modern = complete;
            }

            var controller = gameObject.AddComponent<StarController>();
            controller.Init(puzzle, board, hud, inventory, result, audioOut);
            controller.SetItemInfo(itemInfo, itemGuide);
            controller.SetCheckpoints(checkpoints);

            // 튜토리얼(깔끔한 우주): 완주 화면 없이 계단 길을 올라가는 카메라 이동으로 본 스테이지의 시작 칸에 이어 준다
            if (fromStageSelect && stage.isItemLesson && theme.cleanSpace && startAfterLesson != null && board != null && StageSelection.MainStage != null)
                LessonHandoff.Attach(gameObject, root, boardArea, board, hud, puzzle, controller, theme,
                    StageSelection.MainStage, StageSelection.StartMainStageRise);
        }
    }
}
