using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>책상, 빛, 종이 질감, 번진 그림자 같은 컷신 바탕 그림을 코드로 만든다 (StoryArt 의 나머지 절반).</summary>
    public static partial class StoryArt
    {
        // ------------------------------------------------------------------ 잡음 도우미
        static float Smooth(float t) { return t * t * (3f - 2f * t); }

        /// <summary>0~1 값 잡음. 격자점 값을 부드럽게 이어 붙인다.</summary>
        static float VNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = Smooth(x - xi), fy = Smooth(y - yi);
            float a = Hash(xi + seed * 131, yi + seed * 71);
            float b = Hash(xi + 1 + seed * 131, yi + seed * 71);
            float c = Hash(xi + seed * 131, yi + 1 + seed * 71);
            float d = Hash(xi + 1 + seed * 131, yi + 1 + seed * 71);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static Sprite StoreSliced(string key, Texture2D tex, float border)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            cache[key] = sp;
            return sp;
        }

        /// <summary>문서 id 로 만든 고정 seed (캡처할 때마다 얼룩 위치가 바뀌지 않게)</summary>
        public static int SeedOf(string id)
        {
            int h = 17;
            if (!string.IsNullOrEmpty(id)) foreach (char ch in id) h = h * 31 + ch;
            return (h & 0x7fffffff) % 997;
        }

        // ------------------------------------------------------------------ 종이
        /// <summary>
        /// 새 종이 질감 (512×512): 위아래 그라데이션 + 섬유 잡음 + 가장자리 변색 + 오래된 정도(age)에 따른 누래짐과 얼룩.
        /// 색은 곱해서 쓰므로 Color.white 로 칠한다.
        /// </summary>
        public static Sprite Paper2(Color top, Color bottom, float age, int seed)
        {
            age = Mathf.Round(Mathf.Clamp01(age) * 10f) / 10f;
            string key = "paper2" + ColorUtility.ToHtmlStringRGB(top) + ColorUtility.ToHtmlStringRGB(bottom) + age + "_" + seed;
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 512;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            // 얼룩 두 개의 위치 (seed 로 고정)
            Vector2 st1 = new Vector2(0.15f + Hash(seed, 1) * 0.7f, 0.15f + Hash(seed, 2) * 0.7f);
            Vector2 st2 = new Vector2(0.15f + Hash(seed, 3) * 0.7f, 0.15f + Hash(seed, 4) * 0.7f);
            float stainK = Mathf.Clamp01((age - 0.4f) / 0.5f);
            var yellow = new Color(1f, 1f - 0.05f * age, 1f - 0.18f * age, 1f);
            var edgeTint = new Color(0.86f, 0.74f, 0.52f, 1f);
            for (int y = 0; y < n; y++)
            {
                float v = y / (n - 1f);
                var baseC = Color.Lerp(bottom, top, v);
                for (int x = 0; x < n; x++)
                {
                    float u = x / (n - 1f);
                    float k = 1f
                        + (VNoise(x * 0.025f, y * 0.025f, seed) - 0.5f) * 0.05f      // 큰 얼룩진 밝기
                        + (VNoise(x * 0.35f, y * 0.35f, seed + 3) - 0.5f) * 0.03f    // 고운 섬유 알갱이
                        + (VNoise(x * 0.02f, y * 0.9f, seed + 5) - 0.5f) * 0.025f    // 가로로 긴 섬유
                        + (VNoise(x * 0.9f, y * 0.02f, seed + 7) - 0.5f) * 0.02f     // 세로로 긴 섬유
                        + (Hash(x, y) - 0.5f) * 0.02f;
                    var c = new Color(baseC.r * yellow.r, baseC.g * yellow.g, baseC.b * yellow.b, 1f) * k;
                    // 가장자리가 살짝 누렇고 어둡게
                    float d = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v)) * n;
                    float e = Mathf.Clamp01(1f - d / 38f);
                    e *= e;
                    c = Color.Lerp(c, new Color(c.r * edgeTint.r, c.g * edgeTint.g, c.b * edgeTint.b, 1f), e * (0.25f + 0.55f * age));
                    // 오래된 종이의 얼룩
                    if (stainK > 0f)
                    {
                        float d1 = Vector2.Distance(new Vector2(u, v), st1), d2 = Vector2.Distance(new Vector2(u, v), st2);
                        float sv = Mathf.Exp(-d1 * d1 / 0.012f) * 0.12f + Mathf.Exp(-d2 * d2 / 0.006f) * 0.09f;
                        sv *= 0.6f + 0.8f * VNoise(x * 0.06f, y * 0.06f, seed + 11);
                        c *= 1f - sv * stainK;
                    }
                    px[y * n + x] = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
                }
            }
            tex.SetPixels32(px);
            return Store(key, tex);
        }

        /// <summary>
        /// 번진 그림자: 가장자리 46px 가 부드럽게 사라지는 검은 사각형. 9분할(border 48)로 늘려 쓴다.
        /// 종이보다 사방으로 조금 크게(약 36px) 깔면 종이 둘레에 자연스러운 그림자가 생긴다.
        /// </summary>
        public static Sprite SoftShadow()
        {
            const string key = "softshadow";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Min(x, n - 1 - x) / 46f, dy = Mathf.Min(y, n - 1 - y) / 46f;
                    float a = Smooth(Mathf.Clamp01(dx)) * Smooth(Mathf.Clamp01(dy));
                    px[y * n + x] = new Color(0f, 0f, 0f, a);
                }
            tex.SetPixels32(px);
            return StoreSliced(key, tex, 48f);
        }

        // ------------------------------------------------------------------ 책상
        /// <summary>
        /// 위에서 내려다본 나무 책상 (1024×576): 가로로 긴 판자 3장, 판자 사이 어두운 틈, 휘어진 결, 옹이 두 개.
        /// 밝기는 낮게 두어 종이가 주인공이 되게 한다.
        /// </summary>
        public static Sprite Wood()
        {
            const string key = "wood";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int w = 1024, h = 576;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            var dark = Hex("2B1E14");
            var light = Hex("3E2D1E");
            float plankH = h / 3f;
            // 옹이: 위치와 크기
            Vector2[] knots = { new Vector2(710f, 410f), new Vector2(210f, 120f) };
            for (int y = 0; y < h; y++)
            {
                int plank = Mathf.Min(2, (int)(y / plankH));
                float inPlank = y - plank * plankH;
                float plankBright = 0.94f + Hash(plank, 91) * 0.12f;
                float shiftX = Hash(plank, 33) * 400f; // 판자마다 결이 다르게
                for (int x = 0; x < w; x++)
                {
                    // 휘어진 결: 낮은 주파수 잡음으로 y 를 흔든 뒤 줄무늬를 만든다
                    float warp = VNoise((x + shiftX) * 0.004f, y * 0.02f, 21) * 34f + VNoise((x + shiftX) * 0.015f, y * 0.05f, 22) * 6f;
                    float grain = Mathf.Sin((y + warp) * 0.55f) * 0.5f + 0.5f;
                    float fine = VNoise(x * 0.04f, y * 0.9f, 23);
                    float t = Mathf.Clamp01(grain * 0.45f + fine * 0.4f + VNoise(x * 0.006f, y * 0.04f, 24) * 0.35f);
                    // 옹이 둘레의 둥근 결
                    for (int k = 0; k < knots.Length; k++)
                    {
                        float dx = (x - knots[k].x) * 0.55f, dy = y - knots[k].y;
                        float dist = Mathf.Sqrt(dx * dx + dy * dy);
                        float ring = Mathf.Sin(dist * 0.42f) * Mathf.Exp(-dist / 34f);
                        t = Mathf.Clamp01(t + ring * 0.35f);
                        float core = Mathf.Exp(-dist * dist / 90f);
                        t *= 1f - core * 0.5f;
                    }
                    var c = Color.Lerp(dark, light, t) * plankBright;
                    // 판자 사이 틈
                    if (inPlank < 3f) c *= 0.35f + 0.22f * inPlank;
                    else if (inPlank < 6f) c *= 0.82f + 0.06f * (inPlank - 3f);
                    c.a = 1f;
                    px[y * w + x] = c;
                }
            }
            tex.SetPixels32(px);
            return Store(key, tex);
        }

        /// <summary>램프가 책상에 떨어뜨리는 빛 웅덩이: 가운데가 가장 밝고 가장자리로 아주 부드럽게 퍼진다. 흰색(알파만)이라 색을 곱해 쓴다.</summary>
        public static Sprite LightPool()
        {
            const string key = "lightpool";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            float c = n * 0.5f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float r = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c)) / c;
                    float a = Mathf.Pow(1f - Smooth(Mathf.Clamp01(r)), 1.7f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px);
            return Store(key, tex);
        }

        /// <summary>화면 가장자리를 어둡게 하는 비네트 (검정, 알파만). 화면 전체에 늘려 쓴다.</summary>
        public static Sprite Vignette()
        {
            const string key = "vignette";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int w = 256, h = 144;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x / (w - 1f) - 0.5f) * 2f, dy = (y / (h - 1f) - 0.5f) * 2f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / 1.25f;
                    float a = 0.72f * Smooth(Mathf.Clamp01((r - 0.42f) / 0.6f));
                    px[y * w + x] = new Color(0f, 0f, 0f, a);
                }
            tex.SetPixels32(px);
            return Store(key, tex);
        }

        /// <summary>오른쪽을 가리키는 삼각형 (연필 깎은 부분 등). 흰색이라 색을 곱해 쓴다.</summary>
        public static Sprite Triangle()
        {
            const string key = "triangle";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = Mathf.Abs(y / (n - 1f) - 0.5f) * 2f; // 0 가운데, 1 가장자리
                    float limit = 1f - x / (n - 1f);               // 오른쪽으로 갈수록 좁아짐
                    float a = Mathf.Clamp01((limit - v) * n * 0.5f);
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            tex.SetPixels32(px);
            return Store(key, tex);
        }
    }
}
