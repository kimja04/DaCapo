using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 컷신의 책상: 위에서 내려다본 나무 책상 한 면이 화면 전체이고, 램프 빛 웅덩이, 소품, 먼지, 가장자리 비네트가 있다.
    /// World 안에 책상과 종이가 들어가 컷신 동안 아주 천천히 확대된다 (카메라 숨쉬기).
    /// </summary>
    public sealed class StoryDesk
    {
        static readonly Color Lamp = new Color(1f, 0.80f, 0.52f, 1f);

        public RectTransform World { get; private set; }
        /// <summary>읽은 종이가 쌓이는 자리 (World 좌표)</summary>
        public static readonly Vector2 PileAnchor = new Vector2(-650f, -270f);

        Image wood, pool, vignette;
        bool photo;   // 책상 사진을 쓰는 중 (코드로 그린 소품은 숨긴다)
        CanvasGroup props;
        float k = 1f, elapsed;
        bool animate;
        readonly List<RectTransform> dust = new List<RectTransform>();
        readonly List<Vector4> dustData = new List<Vector4>(); // x 시작 x, y 시작 y, z 속도, w 위상
        readonly List<Image> dustImg = new List<Image>();

        public static StoryDesk Build(RectTransform root, bool animate)
        {
            var d = new StoryDesk { animate = animate };
            d.World = UiFactory.Rect("World", root);
            UiFactory.Stretch(d.World);

            d.photo = DeskPhoto.Available;
            d.wood = UiFactory.Img("Wood", d.World, d.photo ? DeskPhoto.Top : StoryArt.Wood(), Color.white);
            if (d.photo) DeskPhoto.Cover(d.wood.rectTransform); else UiFactory.Stretch(d.wood.rectTransform);

            d.pool = UiFactory.Img("LightPool", d.World, StoryArt.LightPool(), new Color(Lamp.r, Lamp.g, Lamp.b, 0f));
            d.pool.rectTransform.sizeDelta = new Vector2(1900f, 1250f);
            d.pool.rectTransform.anchoredPosition = new Vector2(-120f, 80f);

            d.BuildProps();
            d.BuildDust();
            d.Set(0f);
            return d;
        }

        /// <summary>종이 위에 덮이는 가장자리 어둠. 가운데는 투명이라 종이는 어두워지지 않는다. hint 보다 아래에 있도록 종이 층을 만든 뒤에 부른다.</summary>
        public void BuildFront(RectTransform root)
        {
            vignette = UiFactory.Img("Vignette", root, StoryArt.Vignette(), new Color(1f, 1f, 1f, 0f));
            UiFactory.Stretch(vignette.rectTransform);
        }

        // ------------------------------------------------------------------ 소품
        void BuildProps()
        {
            var g = UiFactory.Rect("Props", World);
            UiFactory.Stretch(g);
            props = g.gameObject.AddComponent<CanvasGroup>();

            // 오른쪽 위에 걸친 스탠드 갓의 그림자
            var shade = UiFactory.Img("ShadeShadow", g, SpriteFactory.SoftCircle(), new Color(0f, 0f, 0f, 0.5f));
            shade.rectTransform.sizeDelta = new Vector2(1000f, 520f);
            shade.rectTransform.anchoredPosition = new Vector2(820f, 560f);

            // 찻잔 자국: 끊긴 갈색 고리 두 겹
            var ring1 = UiFactory.Img("TeaRing", g, SpriteFactory.Ring(0.05f), new Color(0.30f, 0.17f, 0.08f, 0.22f));
            ring1.rectTransform.sizeDelta = new Vector2(180f, 180f);
            ring1.rectTransform.anchoredPosition = new Vector2(690f, 300f);
            var ring2 = UiFactory.Img("TeaRing2", g, SpriteFactory.Ring(0.03f), new Color(0.30f, 0.17f, 0.08f, 0.12f));
            ring2.rectTransform.sizeDelta = new Vector2(170f, 168f);
            ring2.rectTransform.anchoredPosition = new Vector2(697f, 296f);

            // 왼쪽 위 화면 밖으로 반쯤 나간 악보 몇 장 (오선과 음표)
            var sheet = StoryArt.Paper2(Color.white, StoryArt.Hex("D9CFB8"), 0.5f, 7);
            float[] rot = { -14f, -6f, -10f };
            Vector2[] pos = { new Vector2(-760f, 500f), new Vector2(-690f, 560f), new Vector2(-830f, 420f) };
            for (int i = 0; i < 3; i++)
            {
                var im = UiFactory.Img("Score" + i, g, sheet, new Color(0.62f, 0.58f, 0.50f, 1f));
                im.rectTransform.sizeDelta = new Vector2(560f, 400f);
                im.rectTransform.anchoredPosition = pos[i];
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot[i]);
                var sh = UiFactory.Img("Shadow", im.transform, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.5f), Image.Type.Sliced);
                sh.rectTransform.anchorMin = Vector2.zero; sh.rectTransform.anchorMax = Vector2.one;
                sh.rectTransform.offsetMin = new Vector2(-30f, -48f); sh.rectTransform.offsetMax = new Vector2(46f, -12f);
                sh.transform.SetAsFirstSibling();
                if (i == 1) BuildStaff(im.rectTransform);
            }

            BuildPencil(g);
        }

        static void BuildStaff(RectTransform sheet)
        {
            // 오선 세 줄 묶음과 음표 몇 개
            var ink = new Color(0.08f, 0.06f, 0.05f, 0.5f);
            for (int s = 0; s < 3; s++)
            {
                float y0 = 110f - s * 110f;
                for (int l = 0; l < 5; l++)
                {
                    var line = UiFactory.Img("Staff", sheet, null, ink);
                    line.rectTransform.sizeDelta = new Vector2(480f, 1.6f);
                    line.rectTransform.anchoredPosition = new Vector2(0f, y0 - l * 13f);
                }
                float[] nx = { -170f, -90f, -10f, 70f, 150f };
                for (int n = 0; n < nx.Length; n++)
                {
                    float ny = y0 - 6f - ((n * 7 + s * 3) % 5) * 13f * 0.5f - 6f;
                    var head = UiFactory.Img("Note", sheet, SpriteFactory.Circle(), ink);
                    head.rectTransform.sizeDelta = new Vector2(17f, 13f);
                    head.rectTransform.anchoredPosition = new Vector2(nx[n], ny);
                    head.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 20f);
                    var stem = UiFactory.Img("Stem", sheet, null, ink);
                    stem.rectTransform.sizeDelta = new Vector2(1.8f, 44f);
                    stem.rectTransform.anchoredPosition = new Vector2(nx[n] + 7.5f, ny + 22f);
                }
            }
        }

        static void BuildPencil(RectTransform parent)
        {
            // 연필: 몸통 + 밝은 줄 + 깎은 나무 + 흑연 끝 + 금속 띠 + 지우개
            var pencil = UiFactory.Rect("Pencil", parent);
            pencil.sizeDelta = new Vector2(320f, 18f);
            pencil.anchoredPosition = new Vector2(610f, -330f);
            pencil.localRotation = Quaternion.Euler(0f, 0f, 12f);

            var shadow = UiFactory.Img("Shadow", pencil, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.5f), Image.Type.Sliced);
            shadow.rectTransform.anchorMin = Vector2.zero; shadow.rectTransform.anchorMax = Vector2.one;
            shadow.rectTransform.offsetMin = new Vector2(-6f, -34f); shadow.rectTransform.offsetMax = new Vector2(24f, 0f);

            float bodyL = 215f;
            var body = UiFactory.Img("Body", pencil, null, new Color(0.46f, 0.34f, 0.12f, 0.95f));
            body.rectTransform.anchorMin = body.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            body.rectTransform.pivot = new Vector2(0f, 0.5f);
            body.rectTransform.sizeDelta = new Vector2(bodyL, 18f);
            body.rectTransform.anchoredPosition = new Vector2(48f, 0f);
            var hi = UiFactory.Img("Highlight", body.transform, null, new Color(0.78f, 0.62f, 0.26f, 0.7f));
            hi.rectTransform.anchorMin = new Vector2(0f, 0.55f); hi.rectTransform.anchorMax = new Vector2(1f, 0.85f);
            hi.rectTransform.offsetMin = hi.rectTransform.offsetMax = Vector2.zero;
            var low = UiFactory.Img("Low", body.transform, null, new Color(0.18f, 0.12f, 0.04f, 0.5f));
            low.rectTransform.anchorMin = new Vector2(0f, 0.05f); low.rectTransform.anchorMax = new Vector2(1f, 0.3f);
            low.rectTransform.offsetMin = low.rectTransform.offsetMax = Vector2.zero;

            var wood = UiFactory.Img("Wood", pencil, StoryArt.Triangle(), new Color(0.74f, 0.60f, 0.40f, 0.95f));
            wood.rectTransform.anchorMin = wood.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            wood.rectTransform.pivot = new Vector2(1f, 0.5f);
            wood.rectTransform.localScale = new Vector3(-1f, 1f, 1f); // 뾰족한 쪽이 왼쪽
            wood.rectTransform.sizeDelta = new Vector2(48f, 18f);
            wood.rectTransform.anchoredPosition = new Vector2(48f, 0f);
            var lead = UiFactory.Img("Lead", pencil, StoryArt.Triangle(), new Color(0.10f, 0.09f, 0.08f, 0.95f));
            lead.rectTransform.anchorMin = lead.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            lead.rectTransform.pivot = new Vector2(1f, 0.5f);
            lead.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            lead.rectTransform.sizeDelta = new Vector2(14f, 6f);
            lead.rectTransform.anchoredPosition = new Vector2(14f, 0f);

            var band = UiFactory.Img("Band", pencil, null, new Color(0.62f, 0.60f, 0.56f, 0.9f));
            band.rectTransform.anchorMin = band.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            band.rectTransform.pivot = new Vector2(0f, 0.5f);
            band.rectTransform.sizeDelta = new Vector2(26f, 18f);
            band.rectTransform.anchoredPosition = new Vector2(48f + bodyL, 0f);
            var eraser = UiFactory.Img("Eraser", pencil, null, new Color(0.66f, 0.36f, 0.34f, 0.95f));
            eraser.rectTransform.anchorMin = eraser.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            eraser.rectTransform.pivot = new Vector2(0f, 0.5f);
            eraser.rectTransform.sizeDelta = new Vector2(30f, 18f);
            eraser.rectTransform.anchoredPosition = new Vector2(48f + bodyL + 26f, 0f);
        }

        void BuildDust()
        {
            // 빛 속에 떠다니는 먼지 16개
            for (int i = 0; i < 16; i++)
            {
                float h1 = Hash01(i, 1), h2 = Hash01(i, 2), h3 = Hash01(i, 3), h4 = Hash01(i, 4);
                var im = UiFactory.Img("Dust", World, SpriteFactory.SoftCircle(), new Color(1f, 0.92f, 0.78f, 0f));
                float size = 3f + h3 * 4f;
                im.rectTransform.sizeDelta = new Vector2(size, size);
                dust.Add(im.rectTransform);
                dustImg.Add(im);
                dustData.Add(new Vector4(-700f + h1 * 1100f, -450f + h2 * 800f, 6f + h4 * 10f, h1 * 6.28f));
            }
        }

        static float Hash01(int a, int b)
        {
            float v = Mathf.Sin(a * 12.9898f + b * 78.233f) * 43758.5453f;
            return v - Mathf.Floor(v);
        }

        // ------------------------------------------------------------------ 켜짐과 움직임
        /// <summary>책상이 켜진 정도 0~1 (게임 화면 위에서 열릴 때 서서히 켜고 끈다)</summary>
        public void Set(float on)
        {
            k = on;
            ApplyLook(1f);
        }

        void ApplyLook(float breath)
        {
            wood.color = new Color(1f, 1f, 1f, k);
            pool.color = new Color(Lamp.r, Lamp.g, Lamp.b, (photo ? DeskPhoto.PoolAlpha : 0.30f) * k * breath);
            props.alpha = photo ? 0f : k;
            if (vignette != null) vignette.color = new Color(1f, 1f, 1f, k);
            for (int i = 0; i < dustImg.Count; i++)
            {
                float a = (0.04f + 0.08f * (0.5f + 0.5f * Mathf.Sin(elapsed * 0.7f + dustData[i].w))) * k;
                dustImg[i].color = new Color(1f, 0.92f, 0.78f, a);
            }
        }

        /// <summary>재생 중에만 부른다. 램프 숨쉬기, 먼지, 카메라 숨쉬기.</summary>
        public void Tick(float dt)
        {
            if (!animate) return;
            elapsed += dt;
            float breath = 1f + 0.03f * (Mathf.Sin(elapsed * 1.1f) + 0.6f * Mathf.Sin(elapsed * 0.63f + 1.3f)) / 1.6f;
            ApplyLook(breath);
            for (int i = 0; i < dust.Count; i++)
            {
                var d = dustData[i];
                float y = d.y + (elapsed * d.z) % 900f;
                if (y > 450f) y -= 900f;
                dust[i].anchoredPosition = new Vector2(d.x + Mathf.Sin(elapsed * 0.5f + d.w) * 24f, y);
            }
            float zoom = 1f + 0.015f * Mathf.Clamp01(elapsed / 45f);
            World.localScale = new Vector3(zoom, zoom, 1f);
        }
    }
}
