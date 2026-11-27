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
        [System.NonSerialized] public System.Action onLessonCompleted;
        [System.NonSerialized] public System.Action startAfterLesson;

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
            if (stage == null || stage.theme == null)
            {
                Debug.LogError("StarBootstrap: stage 또는 stage.theme이 비어 있습니다. 메뉴 Dacapo > V2 > Setup Scene을 먼저 실행하세요.");
                yield break;
            }
            var map = stage.Map;
            if (!map.IsUsable) { Debug.LogError("StarBootstrap: 맵을 쓸 수 없습니다. " + string.Join(", ", map.Problems), stage); yield break; }

            var theme = stage.theme;
            UiFactory.SetFont(theme);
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
            BackgroundView.StarsBehindMap = stage.squareGrid;
            var backdrop = theme.modernUi ? BackgroundView.Build(root, theme) : null;
            if (background != null)
            {
                var art = UiFactory.Img("StageBackground", backdrop != null ? backdrop.transform : root, background, Color.white);
                UiFactory.Stretch(art.rectTransform);
                art.rectTransform.SetSiblingIndex(1);
            }

            if (stage.isItemLesson)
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
            boardArea.offsetMin = new Vector2(64f, theme.modernUi ? 190f : 150f);
            boardArea.offsetMax = new Vector2(-64f, theme.modernUi ? -190f : -230f);
            if (stage.squareGrid && theme.modernUi)
            {
                // 정방형 맵: 아래 아이템 바와 같은 가로 길이 안에서 맵을 그린다 (양옆 남은 자리는 Tab 글씨와 버튼 자리)
                float half = InventoryBar.ModernTotalWidth * 0.5f;
                boardArea.anchorMin = new Vector2(0.5f, 0f); boardArea.anchorMax = new Vector2(0.5f, 1f);
                boardArea.offsetMin = new Vector2(-half, 190f);
                boardArea.offsetMax = new Vector2(half, -190f);
            }
            var board = StarBoardView.Create(boardArea, map, theme, stage.squareGrid);

            var hud = StarHud.Build(root, stage, theme, board.GridRect);
            var inventory = InventoryBar.Build(root, theme, map);
            System.Action returnToMap = null;
            if (!string.IsNullOrEmpty(hubScene))
            {
                returnToMap = () => UnityEngine.SceneManagement.SceneManager.LoadScene(hubScene);
                BrainHub.AddReturnButton(root, theme, returnToMap);
            }
            var result = StarResultPanel.Build(root, theme, returnToMap, startAfterLesson);

            var audioOut = gameObject.AddComponent<StarAudio>();
            if (!audioOut.Init(stage)) Debug.LogWarning("StarBootstrap: 소리 설정에 문제가 있어 일부 소리가 나지 않습니다.");

            System.Func<float> pulse = () => audioOut.BackingPlayer != null ? audioOut.BackingPlayer.Pulse : 0f;
            ModernHud.ExternalPulse = pulse;
            board.PulseSource = pulse;

            var puzzle = new StarPuzzle(map);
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
            var controller = gameObject.AddComponent<StarController>();
            controller.Init(puzzle, board, hud, inventory, result, audioOut);
        }
    }
}
