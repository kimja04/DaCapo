using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Dacapo
{
    /// <summary>
    /// 게임이 시작될 때 화면과 규칙을 조립하는 출발점.
    /// 씬(Game.unity)에 이 컴포넌트가 붙은 물건이 하나 있고, ▶(Play)를 누르면 Unity가 Start()를 불러 줍니다.
    ///
    /// 조립 순서: 배경 → 맵(BoardView) → 상단 바(HudView) → 규칙(PuzzleState) → 연결(GameController)
    /// 스테이지를 바꾸고 싶으면 코드가 아니라 아래 'stage' 칸에 다른 StageData 파일을 끼워 넣으면 됩니다.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("이 씬에서 보여 줄 스테이지 (StageData 파일)")]
        public StageData stage;

        void Start()
        {
            if (stage == null || stage.theme == null)
            {
                Debug.LogError("GameBootstrap: stage 또는 stage.theme 이 비어 있습니다. 메뉴 Dacapo > Setup Game Scene 을 먼저 실행하세요.");
                return;
            }

            var theme = stage.theme;
            UiFactory.SetFont(theme);

            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = theme.background;
            }

            // 버튼 클릭 같은 입력을 받으려면 씬에 EventSystem이 하나 있어야 한다.
            if (Object.FindAnyObjectByType<EventSystem>() == null)
            {
                var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
                var inputModule = eventSystem.AddComponent<InputSystemUIInputModule>();
                inputModule.AssignDefaultActions(); // 클릭·터치 입력 설정을 기본값으로 연결
            }

            var canvas = UiFactory.CreateCanvas();
            var root = (RectTransform)canvas.transform;

            var background = BackgroundView.Build(root, theme, stage.art);

            // 맵이 들어갈 영역: 상단 바 아래부터 화면 아래쪽 여백 전까지
            var boardArea = UiFactory.Rect("BoardArea", root);
            boardArea.anchorMin = Vector2.zero;
            boardArea.anchorMax = Vector2.one;
            boardArea.offsetMin = new Vector2(64f, 144f);   // 하단 아이템 안내 영역
            boardArea.offsetMax = new Vector2(-64f, -184f); // 오른쪽 64, 위 184 (상단 바 자리)
            if (stage.art != null && stage.art.Dream)
            {
                // 꿈속 연습실: 섬 두께와 아래 안내 글자까지 여유를 두고 맵을 조금 작게 둔다.
                boardArea.offsetMin = new Vector2(64f, 190f);
                boardArea.offsetMax = new Vector2(-64f, -196f);
            }
            if (theme.modernUi)
            {
                // 모던 UI: 화면 가운데에 정방형 맵 (배치 약속은 ModernLayout)
                boardArea.anchorMin = boardArea.anchorMax = boardArea.pivot = new Vector2(0.5f, 0.5f);
                boardArea.sizeDelta = new Vector2(ModernLayout.MapSize, ModernLayout.MapSize);
                boardArea.anchoredPosition = Vector2.zero;
            }
            var board = BoardView.Create(boardArea, stage);

            var hud = HudView.Build(root, stage);

            // 소리가 나려면 씬에 "귀"(AudioListener)가 하나 있어야 한다. 보통 카메라에 붙어 있다.
            if (Object.FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            // 소리: 곡을 박 수만큼 나눠 재생하고, 박자 신호를 배경에 전달한다.
            var audio = gameObject.AddComponent<AudioConductor>();
            audio.Init(stage);
            background.Conductor = audio;

            // 칸별 코드 테스트가 켜져 있으면 칸 위에 코드 이름과 현재 설정을 표시한다.
            if (audio.Chords != null) ChordCellOverlay.Create(root, board, stage, audio.Chords);

            // 결과 화면은 가장 위에 그려져야 하므로 마지막에 만든다.
            var result = ResultPanel.Build(root, theme);

            var state = new PuzzleState(stage);
            var controller = gameObject.AddComponent<GameController>();
            controller.Init(state, board, hud, background, audio, result);
        }
    }
}
