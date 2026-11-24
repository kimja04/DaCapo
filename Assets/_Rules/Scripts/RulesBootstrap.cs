using UnityEngine;

namespace Dacapo.Rules
{
    /// <summary>
    /// 규칙 퍼즐 씬(Rules.unity)의 출발점. 기존 v2 화면과 같은 판 영역(위 230, 아래 150, 좌우 64)과
    /// 같은 밤하늘 테마·배경을 쓰고, 소리는 RuleSynth가 코드로 만든 하이퍼팝 신스를 씁니다 (사운드 팩 불필요).
    /// 씬은 메뉴 Dacapo > Rules > Setup Scene 으로 만듭니다.
    /// </summary>
    public sealed class RulesBootstrap : MonoBehaviour
    {
        public StageTheme theme;
        [Tooltip("시작할 스테이지 (0부터)")]
        public int startStage;
        [Tooltip("끄면 소리 없이 화면만 확인합니다.")]
        public bool playSound = true;

        void Start()
        {
            if (theme == null) { Debug.LogError("RulesBootstrap: theme이 비어 있습니다. 메뉴 Dacapo > Rules > Setup Scene을 실행하세요."); return; }
            UiFactory.SetFont(theme);
            if (Camera.main != null)
            {
                Camera.main.clearFlags = CameraClearFlags.SolidColor;
                Camera.main.backgroundColor = theme.background;
            }
            if (Object.FindAnyObjectByType<AudioListener>() == null && Camera.main != null)
                Camera.main.gameObject.AddComponent<AudioListener>();

            var canvas = UiFactory.CreateCanvas();
            var root = (RectTransform)canvas.transform;
            if (theme.modernUi) BackgroundView.Build(root, theme);

            var boardArea = UiFactory.Rect("BoardArea", root);
            boardArea.anchorMin = Vector2.zero; boardArea.anchorMax = Vector2.one;
            boardArea.offsetMin = new Vector2(64f, 150f);
            boardArea.offsetMax = new Vector2(-64f, -230f);
            Canvas.ForceUpdateCanvases();
            var board = RuleBoardView.Create(boardArea, theme);
            var hud = RuleHud.Build(root, theme);

            RuleAudio audio = null;
            if (playSound)
            {
                audio = gameObject.AddComponent<RuleAudio>();
                if (!audio.Init()) { Destroy(audio); audio = null; }
            }

            var controller = gameObject.AddComponent<RulesController>();
            controller.Init(board, hud, audio, startStage);
        }
    }
}
