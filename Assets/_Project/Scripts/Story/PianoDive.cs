using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 스토리 컷신 (Dribbble "Vadim Carazan Portfolio" 의 움직임을 본떴다):
    ///  1) 어두운 공간 깊은 곳에서 직사각형 조각들이 날아와 정면에서 보면 피아노 모양이 되고, 큰 이름이 올라온다. 화면을 누를 때까지 그대로 기다린다.
    ///  2) 카메라가 앞으로 나아가면 조각들이 깊이에 따라 흩어져 공간이 열리고, 조각 하나가 가운데로 와서 커지며 스토리 사진 한 장이 된다.
    ///  3) 누르면 카메라가 다음 사진으로 조각들 사이를 지나 날아간다. 마지막 사진을 지나면 곧바로 스테이지 맵으로 이어진다 (DiveHandoff).
    /// 엔딩(PlayEnding)은 같은 흐름을 두 사람이 앉은 피아노 모자이크로 보여 주되, 마지막 사진 뒤에 처음 자리로 물러나
    /// "Begin Again" 를 띄우고, 누르면 끊김 없이 인트로로 이어진다.
    ///
    /// 그림 넣는 곳 (Resources 폴더, 파일 이름이 곧 연결 이름):
    ///   Resources/Piano/piano.png        피아노 그림 (검은 바탕에 흰 피아노). 밝은 곳에만 조각이 놓인다
    ///   Resources/Piano/ending_duet.png  엔딩 그림 (검은 바탕, 피아노는 회색, 두 사람은 금빛)
    ///   Resources/StoryPhotos/{문서id}.png   스토리 사진 한 장씩 (id 는 StoryDocs 의 문서 id)
    /// 그림이 없으면 임시 모양과 임시 종이로 보여 준다.
    /// </summary>
    public sealed class PianoDive : MonoBehaviour
    {
        const float D = PianoMosaic.D;
        const float TitleLift = 120f;      // 제목을 화면 아래에서 띄우는 높이 (p 의 꼬리가 잘리지 않게)

        // 카메라: x, y 는 월드, z 는 앞으로 나아간 거리 (0,0,0 에서 보면 피아노)
        Vector3 cam;
        RectTransform root;
        // 조각 층: [0] 은 첫 사진보다 앞, [i] 는 i-1 번과 i 번 사진 사이, 마지막은 모든 사진 뒤. 사진과 번갈아 쌓여서 앞뒤가 절대 뒤바뀌지 않는다
        readonly List<PianoTileCloud> clouds = new List<PianoTileCloud>();
        Image cover;
        Text title;
        Text caption;
        float captionTarget, captionAlpha;
        float titleBase;
        float tileFade = 1f;
        PianoMosaic mosaic;

        sealed class Card
        {
            public RawImage raw; public Image frame; public Vector2 size; public float z, alpha, endScale, wx, wy;
        }
        readonly List<Card> cards = new List<Card>();
        IList<string> pageIds;
        Action onDone;
        float time;
        bool skip;

        public static readonly Color Navy = new Color(0.004f, 0.008f, 0.03f, 1f);
        /// <summary>조각의 기본 색 (스테이지 맵의 별가루도 같은 색을 쓴다)</summary>
        public static readonly Color TileColor = new Color(0.82f, 0.85f, 0.94f, 1f);

        /// <summary>pageIds 순서대로 사진을 보여 주고, 끝나면 onDone 을 부른다 (화면은 이미 어둡게 가라앉은 상태)</summary>
        /// <param name="intro">true 면 피아노와 이름이 먼저 나오고 화면을 누르면 시작한다 (프롤로그).
        /// false 면 지금 화면 위로 조각들이 서서히 나타나며 곧바로 첫 사진으로 들어간다 (스테이지를 깬 뒤의 이야기).</param>
        public static PianoDive Play(IList<string> pageIds, Action onDone, bool intro = true)
        {
            var go = new GameObject("PianoDive");
            var d = go.AddComponent<PianoDive>();
            d.pageIds = pageIds; d.onDone = onDone; d.intro = intro;
            if (!intro) d.tileStart = -5.3f;
            return d;
        }
        bool intro = true;
        bool ending;                    // 마지막 화면 (PlayEnding)
        bool seamless;                  // 엔딩에서 바로 이어 온 인트로: 막 없이 지금 하늘 위로 조각이 날아온다
        float tileStart = 0.7f;         // 조각이 날아오기 시작하는 때 (초)
        const int EndingCols = 176;     // 엔딩 모자이크는 두 사람이 보이도록 더 촘촘하게
        Image bgImg;
        List<PianoMosaic.Tile> screenDots;
        /// <summary>
        /// 마지막 화면: 하얀 빛이 가라앉으며 두 사람이 앉은 피아노가 모이고(글자 없음), 누르면 탑승권과 답장을 지나
        /// 처음 자리로 돌아와 "Begin Again". 거기서 누르면 진행을 지우고 인트로가 이어진다. afterIntro 는 그 인트로가 끝난 뒤에 부른다.
        /// </summary>
        public static PianoDive PlayEnding(Action afterIntro)
        {
            var d = Play(new[] { StoryDocs.Ticket().id, StoryDocs.Reply().id }, afterIntro);
            d.ending = true;
            d.tileStart = 1.9f;
            return d;
        }

        static readonly List<Image> sourceDots = new List<Image>();      // 조각으로 옮겨 간 원래 화면의 점들 (겹쳐 보이지 않게 숨긴다; 스테이지 완료 화면)

        /// <summary>
        /// 지금 화면에 떠 있는 별 조각들(완료 화면의 별점·숫자·편지 조각·배경 별)이 그대로 조각이 되어, 그 안으로 들어가며 사진을 본다.
        /// 끝나면 어두워졌다가 onDone (보통 스테이지 맵으로 이동) 을 부른다.
        /// </summary>
        public static PianoDive PlayFromScreen(IList<string> pageIds, Action onDone)
        {
            var dots = CollectScreenDots();
            var go = new GameObject("PianoDive");
            var d = go.AddComponent<PianoDive>();
            d.pageIds = pageIds; d.onDone = onDone; d.intro = false; d.screenDots = dots;
            d.tileStart = -5.3f;                 // 이미 모여 있는 채로 시작
            return d;
        }

        /// <summary>화면에 보이는 점(이름이 D 또는 Dust 인 사각형 그림)을 캔버스 좌표(가운데 원점, 위가 +y)의 조각으로 모은다</summary>
        static List<PianoMosaic.Tile> CollectScreenDots()
        {
            var list = new List<PianoMosaic.Tile>();
            sourceDots.Clear();
            var corners = new Vector3[4];
            foreach (var canvas in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.renderMode != RenderMode.ScreenSpaceOverlay || !canvas.isRootCanvas) continue;
                var root = (RectTransform)canvas.transform;
                foreach (var img in canvas.GetComponentsInChildren<Image>(false))
                {
                    if (img.name != "D" && img.name != "Dust") continue;
                    var cr = img.canvasRenderer;
                    float a = img.color.a * cr.GetAlpha() * cr.GetInheritedAlpha();
                    if (a < 0.06f || !img.enabled) continue;
                    img.rectTransform.GetWorldCorners(corners);
                    var p0 = (Vector2)root.InverseTransformPoint(corners[0]);
                    var p2 = (Vector2)root.InverseTransformPoint(corners[2]);
                    var size = new Vector2(Mathf.Abs(p2.x - p0.x), Mathf.Abs(p2.y - p0.y));
                    var pos = (p0 + p2) * 0.5f;
                    if (size.x < 0.5f || Mathf.Abs(pos.x) > 1000f || Mathf.Abs(pos.y) > 580f) continue;
                    var c = img.color; c.a = Mathf.Clamp01(a);
                    list.Add(new PianoMosaic.Tile { pos = pos, size = size, color = c });
                    sourceDots.Add(img);
                }
            }
            return list;
        }

        // ------------------------------------------------------------------ 화면 만들기

        void Start()
        {
            if (Camera.main != null) { Camera.main.clearFlags = CameraClearFlags.SolidColor; Camera.main.backgroundColor = Navy; }
            if (FindAnyObjectByType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(UnityEngine.EventSystems.EventSystem));
                es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            }
            var canvas = UiFactory.CreateCanvas();
            canvas.sortingOrder = 5000;                      // 다른 화면(스테이지 완료 화면 등) 위에 올라오도록
            canvas.transform.SetParent(transform, false);
            root = (RectTransform)canvas.transform;

            var bg = UiFactory.Img("Bg", root, BackgroundView.DepthGradient(Navy), Color.white);   // 스테이지 맵 배경과 같은 깊은 남색 그라데이션
            UiFactory.Stretch(bg.rectTransform); bg.raycastTarget = false;
            bgImg = bg;

            string art = ending ? "Piano/ending_duet" : "Piano/piano";
            var piano = Resources.Load<Texture2D>(art);
            if (piano == null) Debug.LogWarning("PianoDive: Resources/" + art + ".png 가 없어 임시 모양으로 보여 줍니다. 그림을 그 자리에 넣어 주세요.");
            mosaic = screenDots != null ? PianoMosaic.FromScreen(screenDots, pageIds.Count)
                : ending ? PianoMosaic.Build(piano, pageIds.Count, 7, EndingCols, true)
                : PianoMosaic.Build(piano, pageIds.Count);

            var cardsRt = UiFactory.Rect("Cards", root);
            cardsRt.anchorMin = cardsRt.anchorMax = cardsRt.pivot = new Vector2(0.5f, 0.5f);
            cardsRt.sizeDelta = Vector2.zero;
            // 먼 것부터 쌓는다: (모든 사진 뒤 조각) → 가장 먼 사진 → 그 앞 조각 → … → 첫 사진 → 첫 사진 앞 조각
            int pages = Mathf.Min(pageIds.Count, mosaic.slots.Count);
            clouds.Add(NewCloud("Tiles" + pages, cardsRt));
            for (int i = pages - 1; i >= 0; i--)
            {
                var slot = mosaic.slots[i];
                var tex = Resources.Load<Texture2D>("StoryPhotos/" + pageIds[i]);
                if (tex == null) tex = PlaceholderPage(pageIds[i]);
                float h = slot.size.y, w = h * tex.width / tex.height;
                var c = new Card { size = new Vector2(w, h), z = slot.z, wx = slot.pos.x * slot.z / D, wy = slot.pos.y * slot.z / D };
                c.endScale = 900f / h;      // 화면 세로 900 만큼 커졌을 때의 배율
                c.frame = UiFactory.Img("Frame" + i, cardsRt, null, new Color(1f, 1f, 1f, 0f));
                Anchor(c.frame.rectTransform);
                var rt = UiFactory.Rect("Photo" + i, cardsRt);
                Anchor(rt);
                c.raw = rt.gameObject.AddComponent<RawImage>();
                c.raw.texture = tex; c.raw.color = new Color(1f, 1f, 1f, 0f); c.raw.raycastTarget = false;
                cards.Add(c);
                clouds.Add(NewCloud("Tiles" + i, cardsRt));
            }
            cards.Reverse();                  // 사진 번호 순서로 되돌린다
            clouds.Reverse();
            foreach (var cl in clouds) { cl.tiles = mosaic.tiles; cl.assemble = screenDots == null; }
            if (screenDots != null) SetReveal(0f);      // 뒤에 가려진 별은 슬라이드가 시작될 때까지 보이지 않는다

            // 게임 이름: 화면 아래에 가로로 꽉 차는 큰 이탤릭 세리프 (레퍼런스의 큰 이름)
            var tr = UiFactory.Rect("Title", root);
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0f);
            tr.pivot = new Vector2(0.5f, 0f);
            tr.sizeDelta = new Vector2(2000f, 520f);
            title = tr.gameObject.AddComponent<Text>();
            title.font = TitleFont();
            title.fontStyle = FontStyle.Italic;
            title.fontSize = 350;
            title.alignment = TextAnchor.LowerCenter;
            title.horizontalOverflow = HorizontalWrapMode.Overflow;
            title.verticalOverflow = VerticalWrapMode.Overflow;
            title.text = "DaCapo";
            title.raycastTarget = false;
            title.color = new Color(1f, 1f, 1f, 0f);
            if (ending)
            {
                // 마지막 화면은 DaCapo 의 뜻을 풀어 쓴다. 글꼴·기울임·색은 인트로의 이름 그대로, 길이에 맞춰 크기만 조금 작게
                title.text = "Begin Again";
                title.fontSize = 300;
            }
            tr.gameObject.AddComponent<PianoTitleGradient>();

            // 사진 아래 한 줄 자막 (사진에 가까이 도착하면 떠오르고, 다음 사진으로 넘어갈 때 사라진다)
            var cr = UiFactory.Rect("Caption", root);
            cr.anchorMin = cr.anchorMax = new Vector2(0.5f, 0f);
            cr.pivot = new Vector2(0.5f, 0f);
            cr.anchoredPosition = new Vector2(0f, 26f);
            cr.sizeDelta = new Vector2(1800f, 60f);
            caption = cr.gameObject.AddComponent<Text>();
            caption.font = StoryFonts.Myeongjo;
            caption.fontSize = 34;
            caption.alignment = TextAnchor.LowerCenter;
            caption.horizontalOverflow = HorizontalWrapMode.Overflow;
            caption.verticalOverflow = VerticalWrapMode.Overflow;
            caption.raycastTarget = false;
            caption.color = new Color(0.82f, 0.85f, 0.94f, 0f);
            cr.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0.02f, 0.9f);

            cover = UiFactory.Img("Cover", root, null, Navy);
            UiFactory.Stretch(cover.rectTransform); cover.raycastTarget = false;

            cam = Vector3.zero;
            if (!intro)
            {
                cover.color = new Color(Navy.r, Navy.g, Navy.b, 0f);   // 지금 화면 위로 서서히
                bgImg.color = new Color(1f, 1f, 1f, 0f);
                tileFade = screenDots != null ? 1f : 0f;              // 화면의 점은 처음부터 그 자리에 그대로
                for (int i = 0; i < cards.Count; i++) cards[i].alpha = 0f;
            }
            if (screenDots != null)
            {
                // 점은 같은 자리의 조각이 이어받으므로, 원래 점은 지금 바로 숨긴다 (아니면 새로 모이는 점과 겹쳐 글씨가 깨져 보인다)
                foreach (var im in sourceDots) if (im != null) im.enabled = false;
                sourceDots.Clear();
            }
            if (ending)
            {
                cover.color = Color.white;                            // 스테이지 맵의 하얀 빛에서 이어진다
                if (DiveHandoff.Pending) { DiveHandoff.Pending = false; DiveHandoff.Release(0.05f, 0.05f); }
            }
            else if (seamless) cover.color = new Color(Navy.r, Navy.g, Navy.b, 0f);
            StartCoroutine(Run());
        }

        void SetReveal(float v) { foreach (var cl in clouds) cl.reveal = v; }

        PianoTileCloud NewCloud(string name, RectTransform parent)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = Vector2.zero;
            var c = rt.gameObject.AddComponent<PianoTileCloud>();
            c.raycastTarget = false;
            return c;
        }

        static void Anchor(RectTransform rt) { rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f); }

        static void Stretch(RectTransform rt) { rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero; }

        // Resources/Fonts/TitleSerif.ttf 가 있으면 그것을, 없으면 컴퓨터에 있는 고급스러운 세리프 글꼴을 쓴다
        static Font TitleFont()
        {
            var f = Resources.Load<Font>("Fonts/TitleSerif");
            if (f != null) return f;
            return Font.CreateDynamicFontFromOSFont(new[] { "Didot", "Bodoni 72", "Baskerville", "Georgia", "Times New Roman" }, 400);
        }

        // 사진이 아직 없을 때 쓰는 임시 종이 (글줄 모양만)
        static Texture2D PlaceholderPage(string id)
        {
            const int W = 96, H = 132;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var rnd = new System.Random(id.GetHashCode());
            var paper = new Color(0.94f, 0.91f, 0.83f);
            var ink = new Color(0.45f, 0.42f, 0.38f);
            var px = new Color[W * H];
            for (int i = 0; i < px.Length; i++) px[i] = paper;
            void Bar(int x0, int x1, int y, int th, Color c)
            {
                for (int yy = y; yy < y + th && yy < H; yy++)
                    for (int xx = x0; xx < x1 && xx < W; xx++) px[yy * W + xx] = c;
            }
            Bar(12, W - 12, H - 22, 5, ink);
            for (int y = H - 40; y > 14; y -= 8) Bar(12, 12 + 30 + rnd.Next(W - 54), y, 2, new Color(ink.r, ink.g, ink.b, 1f) * 0.9f + paper * 0.1f);
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        // ------------------------------------------------------------------ 카메라

        /// <summary>사진 하나가 화면 세로 900 만큼 크게 보이는 카메라 자리</summary>
        Vector3 CardCam(int i)
        {
            var c = cards[i];
            float zEnd = c.z - c.size.y * c.z / 900f;
            return new Vector3(c.wx, c.wy, zEnd);
        }

        static float EaseInOut(float t) { t = Mathf.Clamp01(t); return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f; }
        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        /// <summary>카메라를 to 로 옮긴다. 옆으로는 먼저(조금 빨리), 앞으로는 부드럽게 속도를 올렸다 줄인다.</summary>
        IEnumerator Fly(Vector3 to, float dur, Action<float> each = null)
        {
            Vector3 from = cam; float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                float ez = EaseInOut(u), exy = EaseInOut(Mathf.Clamp01(u / 0.82f));
                cam = new Vector3(Mathf.Lerp(from.x, to.x, exy), Mathf.Lerp(from.y, to.y, exy), Mathf.Lerp(from.z, to.z, ez));
                if (each != null) each(u);
                yield return null;
            }
            cam = to;
            if (each != null) each(1f);
        }

        // ------------------------------------------------------------------ 흐름

        static bool Pressed()
        {
            var k = Keyboard.current; var m = Mouse.current;
            return (k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
                || (m != null && m.leftButton.wasPressedThisFrame);
        }

        IEnumerator Run()
        {
            // 1) 어둠 속에서 조각들이 깊은 곳에서 날아와 피아노가 되고, 이름이 올라온다.
            float t = 0f;
            float build = ending ? tileStart + 4.4f : 5.0f;
            while (!intro && t < (screenDots != null ? 0.7f : 1.0f))
            {
                // 스테이지 뒤 이야기: 지금 화면 위로 조각이 서서히 나타난다 (이미 모여 있는 채로)
                t += Time.deltaTime;
                float f = Smooth(0f, 1f, t / (screenDots != null ? 0.7f : 1.0f));
                bgImg.color = new Color(1f, 1f, 1f, f);
                if (screenDots == null) tileFade = f;
                for (int i = 0; i < cards.Count; i++) cards[i].alpha = screenDots != null ? 0f : f;   // 화면의 점으로 시작할 땐 사진이 아직 보이지 않는다
                yield return null;
            }
            while (intro && t < build)
            {
                t += Time.deltaTime;
                float pa;
                if (ending)
                {
                    // 하얀 빛이 밤하늘 색으로 가라앉은 뒤 막이 걷히며 조각이 모인다 (글자는 아직 없다)
                    var w = Color.Lerp(Color.white, Navy, Smooth(0.3f, tileStart, t));
                    w.a = 1f - Smooth(tileStart, tileStart + 1f, t);
                    cover.color = w;
                    pa = Smooth(tileStart + 2.7f, tileStart + 3.9f, t);
                }
                else
                {
                    if (!seamless) cover.color = new Color(Navy.r, Navy.g, Navy.b, 1f - Smooth(0f, 0.9f, t));
                    titleBase = Smooth(2.4f, 4.0f, t);
                    pa = Smooth(3.4f, 4.6f, t);
                }
                for (int i = 0; i < cards.Count; i++) cards[i].alpha = pa;
                yield return null;
            }
            // 화면의 점으로 시작한 경우: 평면으로 보이던 화면 뒤에 별이 깊이 흩어져 있었음을 카메라가 옆으로 미끄러지며 보여 준다
            if (screenDots != null)
            {
                SetReveal(0f);
                float st = 0f; const float Slide = 2.2f;
                while (st < Slide)
                {
                    st += Time.deltaTime;
                    float u = Mathf.Clamp01(st / Slide);
                    float e = u * u * (3f - 2f * u);
                    cam = new Vector3(260f * e, 0f, 40f * e);
                    SetReveal(Smooth(0.02f, 0.7f, u));
                    for (int i = 0; i < cards.Count; i++) cards[i].alpha = Smooth(0.3f, 0.9f, u);
                    yield return null;
                }
                SetReveal(1f);
                for (int i = 0; i < cards.Count; i++) cards[i].alpha = 1f;
            }
            // 화면을 누를 때까지 가만히 숨 쉬듯 기다린다
            while (intro && !Pressed()) yield return null;
            if (intro) MenuAudio.Click(0.35f);   // 오프닝에서 화면을 누를 때는 클릭 소리를 작게
            tileFade = 1f;

            // 2) 사진 한 장씩: 조각들 사이를 지나 가까이 가고, 누르면 다음 사진으로 날아간다
            int count = Mathf.Min(cards.Count, pageIds.Count);
            for (int i = 0; i < count && !skip; i++)
            {
                bool first = i == 0;
                yield return Fly(CardCam(i), first ? 3.1f : 2.5f, u =>
                {
                    if (first && intro && !ending) titleBase = 1f - Smooth(0f, 0.4f, u);
                });
                caption.text = StoryCaptions.Get(pageIds[i]);
                captionTarget = 1f;
                float wait = 0f; bool advanced = false;
                while (!advanced)
                {
                    wait += Time.deltaTime;
                    if (wait > 0.8f && Pressed()) advanced = true;
                    var kb = Keyboard.current;
                    if (kb != null && kb.escapeKey.wasPressedThisFrame) { skip = true; advanced = true; }
                    yield return null;
                }
                if (skip) MenuAudio.Click(); else MenuAudio.PageSound();   // 건너뛰기는 클릭, 다음 사진은 종이 넘김
                captionTarget = 0f;
            }

            if (ending)
            {
                yield return EndingTail();
                yield break;
            }

            // 3) 마지막 사진을 지나 계속 앞으로 날아가 곧바로 스테이지 맵으로 이어진다 (되돌아오지 않는다)
            titleBase = 0f;
            if (cam.z < 1f) cam = Vector3.zero;                         // 사진을 하나도 안 보고 건너뛴 경우
            Vector3 from = cam;
            float endZ = Mathf.Max(from.z, PianoMosaic.ZMax(pageIds.Count)) + 200f;        // 조각들이 모두 지나가고 빈 어둠만 남을 때까지
            float dur = skip ? 1.4f : 4.2f; t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                float ez = k * (0.35f + 0.65f * k), exy = Smooth(0f, 1f, k);        // 처음엔 사진에서 천천히 빠져나가고 점점 빨라진다
                cam = new Vector3(Mathf.Lerp(from.x, 0f, exy), Mathf.Lerp(from.y, 0f, exy), Mathf.Lerp(from.z, endZ, ez));
                tileFade = 1f - Smooth(0.45f, 0.95f, k);                              // 조각이 하나둘 지나가며 어두워진다
                cover.color = new Color(Navy.r, Navy.g, Navy.b, Smooth(0.8f, 1f, k));
                yield return null;
            }
            cover.color = Navy;
            DiveHandoff.Begin(Navy);                                    // 어두워진 화면 그대로 장면이 바뀌어도 남는 막 (맵이 나타나는 동안 서서히 걷힌다)
            yield return null;
            if (onDone != null) onDone();
        }

        /// <summary>엔딩의 마지막: 처음 자리로 물러나 전체 모자이크 → "Begin Again" → 누르면 조각 속으로 들어가 인트로</summary>
        IEnumerator EndingTail()
        {
            // 뒤로 물러나 처음 보았던 전체 모습으로
            titleBase = 0f;
            Vector3 from = cam;
            float t = 0f, dur = skip ? 2f : 4.2f;
            int last = cards.Count - 1;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                cam = Vector3.Lerp(from, Vector3.zero, EaseInOut(k));
                // 마지막 사진은 멀어지며 모자이크 속 자리로, 앞의 사진들은 다 물러난 뒤에 다시 나타난다
                for (int i = 0; i < cards.Count; i++) cards[i].alpha = i == last ? 1f : Smooth(0.75f, 0.95f, k);
                yield return null;
            }
            cam = Vector3.zero;

            // 인트로의 이름이 있던 자리에 "Begin Again"
            t = 0f;
            while (t < 1.6f)
            {
                t += Time.deltaTime;
                titleBase = Smooth(0f, 1.6f, t);
                yield return null;
            }
            titleBase = 1f;
            while (!Pressed()) yield return null;
            MenuAudio.Click();

            // 다시 처음으로: 조각 속으로 들어가면, 그 안쪽에서 조각들이 날아와 인트로의 피아노가 된다
            t = 0f;
            const float Dive = 2.4f;
            float endZ = PianoMosaic.ZMax(pageIds.Count) + 200f;
            while (t < Dive)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / Dive);
                titleBase = 1f - Smooth(0f, 0.3f, k);
                cam = new Vector3(0f, 0f, endZ * EaseInOut(k));
                tileFade = 1f - Smooth(0.5f, 1f, k);
                for (int i = 0; i < cards.Count; i++) cards[i].alpha = 1f - Smooth(0f, 0.3f, k);
                yield return null;
            }
            StageProgress.NewGame();
            var ids = new List<string>();
            foreach (var d in StoryDocs.Prologue) ids.Add(d.id);
            var next = Play(ids, onDone);
            next.seamless = true;
            next.tileStart = 0.1f;
            Destroy(gameObject);
        }

        void Update()
        {
            time += Time.deltaTime;
            if (clouds.Count == 0) return;
            float ct = time - tileStart;
            for (int i = 0; i < clouds.Count; i++)
            {
                var cl = clouds[i];
                cl.time = ct; cl.cam = cam; cl.alphaMul = tileFade;
                cl.depthMin = i == 0 ? -1e9f : cards[i - 1].z - cam.z;              // 앞 사진보다 뒤부터
                cl.depthMax = i < cards.Count ? cards[i].z - cam.z : 1e9f;          // 이 사진보다 앞까지
                cl.SetVerticesDirty();
            }

            if (caption != null)
            {
                captionAlpha = Mathf.MoveTowards(captionAlpha, captionTarget, Time.deltaTime * (captionTarget > 0f ? 1.6f : 4f));
                var cc = caption.color; cc.a = captionAlpha; caption.color = cc;
            }
            if (title != null)
            {
                title.color = new Color(1f, 1f, 1f, titleBase);
                var tr = (RectTransform)title.transform;
                tr.anchoredPosition = new Vector2(0f, TitleLift - (1f - titleBase) * 60f);
            }

            // 카드(스토리 사진): 깊이에 맞춰 위치와 크기를 정한다
            for (int i = 0; i < cards.Count; i++)
            {
                var c = cards[i];
                float d = c.z - cam.z;
                float dEnd = c.size.y * c.z / 900f;       // 화면 세로 900 으로 보이는 거리
                bool show = d > dEnd * 0.25f && c.alpha > 0.002f;
                c.raw.enabled = show; c.frame.enabled = show;
                if (!show) continue;
                float k = D / d;
                Vector2 p = new Vector2((c.wx - cam.x) * k, (c.wy - cam.y) * k);
                float s = c.z / d;                         // 제자리일 때 1
                var size = c.size * s;
                float a = c.alpha * Smooth(dEnd * 0.3f, dEnd * 0.85f, d);   // 다가가다 지나치면 옅어진다
                var rt = (RectTransform)c.raw.transform; rt.anchoredPosition = p; rt.sizeDelta = size;
                var fr = c.frame.rectTransform; fr.anchoredPosition = p; fr.sizeDelta = size + Vector2.one * Mathf.Min(6f, 1.6f * s);
                c.raw.color = new Color(1f, 1f, 1f, a);
                c.frame.color = new Color(1f, 1f, 1f, 0.55f * a);
            }
        }
    }
}
