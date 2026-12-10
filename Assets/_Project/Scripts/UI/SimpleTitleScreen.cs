using System.Collections;
using System.Collections.Generic;
using Dacapo.Story;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 시작 화면: 밤의 책상 사진 위에 제목과 "시작하기" 버튼.
    /// 켜질 때 스탠드가 깜빡이며 들어오고, 제목이 잉크로 쓰이듯 나타난다. 평소에는 사진이 아주 천천히 숨 쉬고 마우스를 따라 살짝 움직인다.
    /// 시작을 누르면 카메라가 고개를 숙여 책상을 수직으로 내려다보는 시점으로 넘어가고(사진 한 장을 DeskTilt 셰이더로 움직인다),
    /// 끝에서 같은 책상을 위에서 찍은 사진으로 이어져 컷신이 그 책상 위에서 바로 시작한다.
    /// 책상 사진(Resources/Title)이 없으면 예전처럼 검은 화면과 램프 빛만 쓴다.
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

        // 팀 비주얼 콘셉트(책상 위 편지·종이·스탠드 불빛) 색
        static readonly Color Paper = new Color(0.96f, 0.93f, 0.85f, 1f);
        static readonly Color Ink = new Color(0.22f, 0.18f, 0.14f, 1f);
        static readonly Color Lamp = new Color(1f, 0.82f, 0.52f, 1f);

        // 사진 속 스탠드 전구 위치 (사진 가로세로 비율)
        static readonly Vector2 BulbAt = new Vector2(0.692f, 0.742f);
        // 다가갈 때 카메라가 향하는 곳: 책상 가운데 아래쪽

        CanvasGroup content;
        RectTransform world, button, underline;
        Image wide, top, pool, lampGlow, black, buttonBg, buttonEdge, scrim;
        Text titleText, subText, buttonLabel;
        InkReveal ink;
        readonly List<RectTransform> dust = new List<RectTransform>();
        readonly List<Image> dustImg = new List<Image>();
        readonly List<Vector4> dustData = new List<Vector4>();
        bool photo;
        float t, hover, flare, glowK = 1f;
        Material tiltMat;
        bool started;
        Vector2 par;

        /// <summary>true 면 책상 시작 화면을 건너뛰고, 게임을 켜자마자 피아노 조각 인트로(컷신 씬)로 들어간다.</summary>
        const bool SkipToPianoIntro = true;

        void Start()
        {
            if (SkipToPianoIntro && !string.IsNullOrEmpty(cutsceneScene) && Application.CanStreamedLevelBeLoaded(cutsceneScene))
            {
                started = true;
                UnityEngine.SceneManagement.SceneManager.LoadScene(cutsceneScene);
                return;
            }
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            photo = DeskPhoto.Available;
            var font = StoryFonts.Ui;
            var canvas = UiFactory.CreateCanvas();
            canvas.transform.SetParent(transform, false);
            var root = (RectTransform)canvas.transform;

            var bg = UiFactory.Img("Black", root, null, Color.black);
            UiFactory.Stretch(bg.rectTransform);

            if (photo) BuildPhoto(root);
            else BuildFallback(root);

            // 가장자리를 어둡게 (컷신 책상과 같은 비네트)
            var vig = UiFactory.Img("Vignette", root, StoryArt.Vignette(), Color.white);
            UiFactory.Stretch(vig.rectTransform);

            // 글씨 뒤를 아주 살짝 눌러 주는 어둠
            scrim = UiFactory.Img("Scrim", root, SpriteFactory.SoftCircle(), new Color(0f, 0f, 0f, 0.34f));
            scrim.rectTransform.sizeDelta = new Vector2(1500f, 760f);
            scrim.rectTransform.anchoredPosition = new Vector2(0f, 10f);

            var rc = UiFactory.Rect("Content", root);
            UiFactory.Stretch(rc);
            content = rc.gameObject.AddComponent<CanvasGroup>();

            bool script = titleFont != null;
            titleText = Make(rc, "Title", script ? titleFont : font, title, script ? 190 : 130, Paper, new Vector2(0f, 120f));
            if (!script) titleText.fontStyle = FontStyle.Bold;
            var sh = titleText.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.6f); sh.effectDistance = new Vector2(0f, -5f);
            ink = titleText.gameObject.AddComponent<InkReveal>();
            ink.Progress = 0f;

            // 연필로 그은 듯한 밑줄
            underline = UiFactory.Img("Underline", rc, null, new Color(Paper.r, Paper.g, Paper.b, 0.5f)).rectTransform;
            underline.sizeDelta = new Vector2(0f, 2f);
            underline.anchoredPosition = new Vector2(0f, 16f);
            underline.localRotation = Quaternion.Euler(0f, 0f, -0.8f);
            subText = Make(rc, "Subtitle", font, subtitle, 30, new Color(Paper.r, Paper.g, Paper.b, 0f), new Vector2(0f, -28f));
            var sh2 = subText.gameObject.AddComponent<Shadow>();
            sh2.effectColor = new Color(0f, 0f, 0f, 0.55f); sh2.effectDistance = new Vector2(0f, -2f);

            button = UiFactory.Rect("StartButton", rc);
            button.sizeDelta = new Vector2(280f, 72f);
            button.anchoredPosition = new Vector2(0f, -170f);
            button.localRotation = Quaternion.Euler(0f, 0f, 1.2f);
            var shadow = UiFactory.Img("Shadow", button, SpriteFactory.RoundedRect(10), new Color(0f, 0f, 0f, 0.5f), Image.Type.Sliced);
            UiFactory.Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(5f, -6f);
            buttonBg = UiFactory.Img("Bg", button, SpriteFactory.RoundedRect(10), Paper, Image.Type.Sliced);
            UiFactory.Stretch(buttonBg.rectTransform);
            buttonEdge = UiFactory.Img("Edge", button, SpriteFactory.RoundedOutline(10, 2), new Color(Ink.r, Ink.g, Ink.b, 0.25f), Image.Type.Sliced);
            UiFactory.Stretch(buttonEdge.rectTransform);
            buttonLabel = Make(button, "Label", font, "시작하기", 34, Ink, Vector2.zero);
            buttonLabel.fontStyle = FontStyle.Bold;
            buttonLabel.rectTransform.sizeDelta = button.sizeDelta;

            // 처음에는 어둠 속에서 시작해 서서히 밝아진다
            black = UiFactory.Img("Fade", root, null, Color.black);
            UiFactory.Stretch(black.rectTransform);
            content.alpha = 1f;
            SetContent(0f, 0f, 0f);
        }

        // ------------------------------------------------------------------ 장면 만들기
        void BuildPhoto(RectTransform root)
        {
            // 책상 전체 사진 (카메라가 다가갈 때 이 층이 커진다)
            world = UiFactory.Rect("World", root);
            UiFactory.Stretch(world);
            world.pivot = DeskPhoto.FocusPivot;
            wide = UiFactory.Img("DeskWide", world, DeskPhoto.Wide, Color.white);
            DeskPhoto.Cover(wide.rectTransform);
            var tiltShader = Resources.Load<Shader>("Title/DeskTilt");
            if (tiltShader != null && tiltShader.isSupported)
            {
                tiltMat = new Material(tiltShader);
                wide.material = tiltMat;
                DeskTilt.Apply(tiltMat, 0f);
            }

            // 스탠드 불빛: 전구에서 번지는 빛 (켜질 때 깜빡인다)
            lampGlow = UiFactory.Img("LampGlow", wide.rectTransform, SpriteFactory.SoftCircle(), new Color(Lamp.r, Lamp.g, Lamp.b, 0f));
            lampGlow.rectTransform.anchorMin = lampGlow.rectTransform.anchorMax = BulbAt;
            lampGlow.rectTransform.sizeDelta = new Vector2(980f, 820f);

            // 책상을 수직으로 내려다본 사진: 시점 이동이 끝날 때 위로 겹쳐지며 컷신 책상이 된다
            top = UiFactory.Img("DeskTop", root, DeskPhoto.Top, new Color(1f, 1f, 1f, 0f));
            DeskPhoto.Cover(top.rectTransform);

            // 램프 빛 웅덩이: 컷신 책상과 같은 것. 다가가는 동안 켜져 컷신 첫 장면과 모양이 같아진다
            pool = UiFactory.Img("LightPool", root, StoryArt.LightPool(), new Color(Lamp.r, Lamp.g, Lamp.b, 0f));
            pool.rectTransform.sizeDelta = new Vector2(1900f, 1250f);
            pool.rectTransform.anchoredPosition = new Vector2(-120f, 80f);

            // 스탠드 빛 속에 떠다니는 먼지
            for (int i = 0; i < 26; i++)
            {
                float h1 = Hash01(i, 1), h2 = Hash01(i, 2), h3 = Hash01(i, 3), h4 = Hash01(i, 4);
                var im = UiFactory.Img("Dust", world, SpriteFactory.SoftCircle(), new Color(1f, 0.92f, 0.78f, 0f));
                float size = 3f + h3 * 5f;
                im.rectTransform.sizeDelta = new Vector2(size, size);
                dust.Add(im.rectTransform); dustImg.Add(im);
                dustData.Add(new Vector4(-300f + h1 * 1100f, -380f + h2 * 700f, 6f + h4 * 10f, h1 * 6.28f));
            }
        }

        void BuildFallback(RectTransform root)
        {
            // 사진이 없을 때: 스탠드 불빛처럼 가운데만 따뜻하게
            lampGlow = UiFactory.Img("LampGlow", root, SpriteFactory.SoftCircle(), new Color(Lamp.r, Lamp.g, Lamp.b, 0f));
            lampGlow.rectTransform.sizeDelta = new Vector2(1500f, 1100f);
            lampGlow.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        }

        static float Hash01(int a, int b)
        {
            float v = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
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

        // ------------------------------------------------------------------ 켜짐
        /// <summary>제목, 부제, 버튼이 나타난 정도 (각각 0~1)</summary>
        void SetContent(float titleK, float subK, float buttonK)
        {
            ink.Progress = titleK;
            var c = subText.color; c.a = 0.72f * subK; subText.color = c;
            float u = Mathf.SmoothStep(0f, 1f, titleK);
            underline.sizeDelta = new Vector2(560f * u, 2f);
            var g = button.GetComponent<CanvasGroup>();
            if (g == null) g = button.gameObject.AddComponent<CanvasGroup>();
            g.alpha = buttonK;
        }

        /// <summary>스탠드가 들어올 때의 깜빡임: 두세 번 껌벅이다 안정된다 (0~1 입력, 0~1 출력)</summary>
        static float LampOn(float u)
        {
            if (u <= 0f) return 0f;
            if (u >= 1f) return 1f;
            float[] key = { 0f, 0.35f, 0.05f, 0.7f, 0.15f, 0.9f, 0.55f, 1f };
            float f = u * (key.Length - 1);
            int i = Mathf.Min((int)f, key.Length - 2);
            return Mathf.Lerp(key[i], key[i + 1], f - i);
        }

        void Update()
        {
            if (content == null) return;
            float dt = Time.unscaledDeltaTime;
            t += dt;

            // 시작 연출: 어둠 → 스탠드 깜빡임 → 제목 잉크 → 부제 → 버튼
            if (!started)
            {
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 2.0f));
                black.color = new Color(0f, 0f, 0f, 1f - fade);
                SetContent(Mathf.Clamp01((t - 1.5f) / 1.7f), Mathf.Clamp01((t - 3.0f) / 0.9f), Mathf.Clamp01((t - 3.5f) / 0.7f));
            }

            float lampK = LampOn((t - 0.4f) / 1.1f);
            float breathe = 0.5f + 0.5f * Mathf.Sin(t * 1.3f);
            float lampBase = 0.55f + 0.06f * breathe + 0.03f * Mathf.Sin(t * 7.3f) * Mathf.Sin(t * 2.1f);
            if (lampGlow != null)
            {
                float a = photo ? 0.30f : 0.20f;
                lampGlow.color = new Color(Lamp.r, Lamp.g, Lamp.b, (a * lampBase + flare * 0.35f) * lampK * glowK);
            }

            bool over = false;
            var mouse = Mouse.current;
            if (mouse != null && !started)
                over = RectTransformUtility.RectangleContainsScreenPoint(button, mouse.position.ReadValue(), null);
            hover = Mathf.MoveTowards(hover, over ? 1f : 0f, dt * 6f);

            if (photo && !started)
            {
                // 사진이 천천히 숨 쉬고 마우스를 따라 살짝 움직인다
                Vector2 m = Vector2.zero;
                if (mouse != null)
                {
                    var p = mouse.position.ReadValue();
                    m = new Vector2(p.x / Screen.width - 0.5f, p.y / Screen.height - 0.5f) * 2f;
                    m = Vector2.ClampMagnitude(m, 1f);
                }
                par = Vector2.Lerp(par, m, dt * 2.5f);
                float zoom = 1.045f + 0.012f * Mathf.Sin(t * 0.45f);
                world.localScale = new Vector3(zoom, zoom, 1f);
                SetWorldPos(new Vector2(-par.x * 22f, -par.y * 14f));
                TickDust(0.5f + 0.5f * Mathf.Clamp01((t - 1.2f) / 1.5f));
            }

            buttonBg.color = Color.Lerp(Paper, Color.white, hover * 0.6f);
            buttonEdge.color = new Color(Lamp.r * 0.6f, Lamp.g * 0.45f, Lamp.b * 0.3f, 0.25f + 0.5f * hover);
            button.localScale = Vector3.one * (1f + 0.04f * hover);
            button.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(1.2f, 0f, hover));

            // 다른 앱을 쓰는 중에 들어온 클릭·키는 무시 (에디터가 뒤에 있을 때 저절로 시작되던 문제)
            if (started || t < 1.2f || !Application.isFocused) return;
            var kb = Keyboard.current;
            bool click = over && mouse != null && mouse.leftButton.wasPressedThisFrame;
            bool key = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame);
            if (click || key) Begin();
        }

        void TickDust(float k)
        {
            for (int i = 0; i < dust.Count; i++)
            {
                var d = dustData[i];
                float y = d.y + (t * d.z) % 800f;
                if (y > 420f) y -= 800f;
                dust[i].anchoredPosition = new Vector2(d.x + Mathf.Sin(t * 0.5f + d.w) * 26f, y);
                float a = (0.05f + 0.10f * (0.5f + 0.5f * Mathf.Sin(t * 0.7f + d.w))) * k;
                dustImg[i].color = new Color(1f, 0.92f, 0.78f, a);
            }
        }

        // ------------------------------------------------------------------ 시작
        /// <summary>시작하기: 책상 사진이 있으면 카메라가 다가가 컷신 책상으로 이어지고, 없으면 예전처럼 화면 전환.</summary>
        public void Begin()
        {
            if (started || SceneFader.Busy) return;
            started = true;
            string target = !string.IsNullOrEmpty(cutsceneScene) && Application.CanStreamedLevelBeLoaded(cutsceneScene)
                ? cutsceneScene : nextScene;
            if (string.IsNullOrEmpty(target)) return;
            if (photo && target == cutsceneScene) StartCoroutine(PushIn(target));
            else SceneFader.Go(target);
        }

        /// <summary>월드 층(늘려 놓은 사각형)을 옮긴다. 피벗이 가운데가 아니라서 anchoredPosition 대신 오프셋으로 옮긴다</summary>
        void SetWorldPos(Vector2 p) { world.offsetMin = p; world.offsetMax = p; }

        static float EaseInOut(float x) { x = Mathf.Clamp01(x); return x * x * x * (x * (x * 6f - 15f) + 10f); }

        IEnumerator PushIn(string target)
        {
            const float T = 3.6f;
            float t0 = 0f;
            Vector2 startPos = world.offsetMin;
            float startZoom = world.localScale.x;
            WorldAudioHint();
            while (t0 < T)
            {
                t0 += Time.unscaledDeltaTime;
                t += Time.unscaledDeltaTime;
                float u = Mathf.Clamp01(t0 / T);

                // 글씨가 먼저 물러난다
                float cf = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.2f));
                content.alpha = cf;
                scrim.color = new Color(0f, 0f, 0f, 0.34f * cf);

                // 숨 쉬던 사진이 제자리로 돌아온 뒤 고개를 숙인다
                float rest = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.22f));
                float z = Mathf.Lerp(startZoom, 1f, rest);
                world.localScale = new Vector3(z, z, 1f);
                SetWorldPos(Vector2.Lerp(startPos, Vector2.zero, rest));
                float p = Mathf.Clamp01((u - 0.04f) / 0.96f);
                if (tiltMat != null) DeskTilt.Apply(tiltMat, p);

                // 스탠드 불빛은 전구를 따라 위로 올라가다 사라진다
                Vector2 bulb;
                if (DeskTilt.ProjectWallPoint(BulbAt.x, BulbAt.y, p, out bulb))
                    lampGlow.rectTransform.anchorMin = lampGlow.rectTransform.anchorMax = bulb;
                glowK = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u / 0.45f));
                flare = Mathf.Sin(Mathf.Clamp01(u / 0.4f) * Mathf.PI) * glowK;

                // 끝에서 수직으로 내려다본 사진으로 이어진다
                float x = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.70f) / 0.30f));
                top.color = new Color(1f, 1f, 1f, x);
                pool.color = new Color(Lamp.r, Lamp.g, Lamp.b, DeskPhoto.PoolAlpha * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.6f) / 0.35f)));
                TickDust(1f - u);
                yield return null;
            }

            // 컷신 책상과 똑같은 첫 장면으로 맞춰 둔 뒤 씬을 바꾼다 (검은 막 없이)
            top.color = Color.white;
            pool.color = new Color(Lamp.r, Lamp.g, Lamp.b, DeskPhoto.PoolAlpha);
            glowK = 0f; flare = 0f;
            DeskPhoto.FromTitle = true;
            SceneManager.LoadScene(target);
        }

        /// <summary>(자리 표시) 다가갈 때 종이 넘기는 소리와 피아노 한 음을 넣을 자리. docs/sound-design.md 를 읽고 소리 작업 때 채운다.</summary>
        void WorldAudioHint() { }
    }
}
