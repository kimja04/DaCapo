using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 검은 화면에 제목과 "시작하기" 버튼만 있는 간단한 시작 화면.
    /// 누르면(또는 Enter/Space) 스토리 컷신 씬으로, 컷신 씬이 아직 없으면 nextScene으로 넘어간다.
    /// 카메라 연출·3D 없이 화면을 전부 코드로 만든다.
    /// </summary>
    public class SimpleTitleScreen : MonoBehaviour
    {
        [Tooltip("스토리 컷신 씬 이름. 비어 있거나 빌드에 없으면 nextScene으로 간다.")]
        public string cutsceneScene = "";
        public string nextScene = "StageSelect";
        public string title = "DaCapo";
        public string subtitle = "다시 처음부터, 한 번 더";
        [Tooltip("제목 글꼴 (팀 비주얼 콘셉트의 손글씨 글꼴). 비우면 기본 글꼴")]
        public Font titleFont;

        CanvasGroup group;
        RectTransform button;
        Image buttonBg, buttonEdge;
        Text buttonLabel;
        float t, hover;
        bool started;

        // 팀 비주얼 콘셉트(책상 위 편지·종이·스탠드 불빛) 색
        static readonly Color Paper = new Color(0.96f, 0.93f, 0.85f, 1f);
        static readonly Color Ink = new Color(0.22f, 0.18f, 0.14f, 1f);
        static readonly Color Lamp = new Color(1f, 0.82f, 0.52f, 1f);
        Image glow;
        RectTransform underline;

        void Start()
        {
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            var font = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 64);
            var canvas = UiFactory.CreateCanvas();
            canvas.transform.SetParent(transform, false);

            var bg = UiFactory.Img("Black", canvas.transform, null, Color.black);
            UiFactory.Stretch(bg.rectTransform);
            // 스탠드 불빛처럼 가운데만 따뜻하게
            glow = UiFactory.Img("LampGlow", canvas.transform, SpriteFactory.SoftCircle(), new Color(Lamp.r, Lamp.g, Lamp.b, 0f));
            glow.rectTransform.sizeDelta = new Vector2(1500f, 1100f);
            glow.rectTransform.anchoredPosition = new Vector2(0f, 40f);

            var root = UiFactory.Rect("Content", canvas.transform);
            UiFactory.Stretch(root);
            group = root.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;

            bool script = titleFont != null;
            var titleText = Make(root, "Title", script ? titleFont : font, title, script ? 170 : 120, Paper, new Vector2(0f, 130f));
            if (!script) titleText.fontStyle = FontStyle.Bold;
            // 연필로 그은 듯한 밑줄
            underline = UiFactory.Img("Underline", root, null, new Color(Paper.r, Paper.g, Paper.b, 0.45f)).rectTransform;
            underline.sizeDelta = new Vector2(0f, 2f);
            underline.anchoredPosition = new Vector2(0f, 28f);
            underline.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            Make(root, "Subtitle", font, subtitle, 28, new Color(Paper.r, Paper.g, Paper.b, 0.6f), new Vector2(0f, -10f));

            button = UiFactory.Rect("StartButton", root);
            button.sizeDelta = new Vector2(280f, 72f);
            button.anchoredPosition = new Vector2(0f, -150f);
            // 종이 쪽지 같은 버튼 (살짝 기울임)
            button.localRotation = Quaternion.Euler(0f, 0f, 1.2f);
            var shadow = UiFactory.Img("Shadow", button, SpriteFactory.RoundedRect(10), new Color(0f, 0f, 0f, 0.45f), Image.Type.Sliced);
            UiFactory.Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(5f, -6f);
            buttonBg = UiFactory.Img("Bg", button, SpriteFactory.RoundedRect(10), Paper, Image.Type.Sliced);
            UiFactory.Stretch(buttonBg.rectTransform);
            buttonEdge = UiFactory.Img("Edge", button, SpriteFactory.RoundedOutline(10, 2), new Color(Ink.r, Ink.g, Ink.b, 0.25f), Image.Type.Sliced);
            UiFactory.Stretch(buttonEdge.rectTransform);
            buttonLabel = Make(button, "Label", font, "시작하기", 34, Ink, Vector2.zero);
            buttonLabel.fontStyle = FontStyle.Bold;
            buttonLabel.rectTransform.sizeDelta = button.sizeDelta;
        }

        static Text Make(Transform parent, string name, Font f, string s, int size, Color c, Vector2 pos)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.sizeDelta = new Vector2(1400f, size * 1.6f);
            rt.anchoredPosition = pos;
            var tx = rt.gameObject.AddComponent<Text>();
            tx.font = f; tx.text = s; tx.fontSize = size; tx.color = c;
            tx.alignment = TextAnchor.MiddleCenter;
            tx.horizontalOverflow = HorizontalWrapMode.Overflow;
            tx.verticalOverflow = VerticalWrapMode.Overflow;
            tx.raycastTarget = false;
            return tx;
        }

        void Update()
        {
            if (group == null) return;
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(t / 0.8f);

            bool over = false;
            var mouse = Mouse.current;
            if (mouse != null)
                over = RectTransformUtility.RectangleContainsScreenPoint(button, mouse.position.ReadValue(), null);
            hover = Mathf.MoveTowards(hover, over ? 1f : 0f, Time.unscaledDeltaTime * 6f);

            // 불빛이 천천히 켜지고 아주 약하게 숨쉰다, 밑줄은 연필로 긋듯 늘어난다
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 1.3f);
            glow.color = new Color(Lamp.r, Lamp.g, Lamp.b, Mathf.Clamp01(t / 1.6f) * (0.16f + 0.04f * breathe));
            float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.6f) / 0.9f));
            underline.sizeDelta = new Vector2(520f * u, 2f);
            buttonBg.color = Color.Lerp(Paper, Color.white, hover * 0.6f);
            buttonEdge.color = new Color(Lamp.r * 0.6f, Lamp.g * 0.45f, Lamp.b * 0.3f, 0.25f + 0.5f * hover);
            button.localScale = Vector3.one * (1f + 0.04f * hover);
            button.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(1.2f, 0f, hover));

            // 다른 앱을 쓰는 중에 들어온 클릭·키는 무시 (에디터가 뒤에 있을 때 저절로 시작되던 문제)
            if (started || t < 0.4f || !Application.isFocused) return;
            var kb = Keyboard.current;
            bool click = over && mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool key = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            if (click || key) { MenuAudio.Click(); Begin(); }
        }

        /// <summary>시작하기: 컷신 씬이 빌드에 있으면 그쪽, 없으면 nextScene.</summary>
        public void Begin()
        {
            if (started || SceneFader.Busy) return;
            started = true;
            string target = !string.IsNullOrEmpty(cutsceneScene) && Application.CanStreamedLevelBeLoaded(cutsceneScene)
                ? cutsceneScene : nextScene;
            if (!string.IsNullOrEmpty(target)) SceneFader.Go(target);
        }
    }
}
