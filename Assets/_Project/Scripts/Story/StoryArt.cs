using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>컷신에 쓰는 종이·책상·악보집 그림을 코드로 만들고 캐시한다 (그림 파일 없음).</summary>
    public static partial class StoryArt
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { cache.Clear(); }

        public static Color Hex(string hex, float alpha = 1f)
        {
            Color c;
            ColorUtility.TryParseHtmlString(hex.StartsWith("#") ? hex : "#" + hex, out c);
            c.a = alpha;
            return c;
        }

        static bool TryGet(string key, out Sprite s) { return cache.TryGetValue(key, out s) && s != null; }

        static Sprite Store(string key, Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(false, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            cache[key] = sp;
            return sp;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
            }
        }

        /// <summary>위아래 두 색 그라데이션 + 아주 약한 점 잡음(밝기 ±3%)의 종이. 색은 곱해서 쓰므로 흰 바탕으로 만든다.</summary>
        public static Sprite Paper(Color top, Color bottom)
        {
            string key = "paper" + ColorUtility.ToHtmlStringRGB(top) + ColorUtility.ToHtmlStringRGB(bottom);
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
            {
                var c = Color.Lerp(bottom, top, y / (n - 1f));
                for (int x = 0; x < n; x++)
                {
                    float k = 1f + (Hash(x, y) - 0.5f) * 0.06f;
                    px[y * n + x] = new Color(c.r * k, c.g * k, c.b * k, 1f);
                }
            }
            tex.SetPixels32(px);
            return Store(key, tex);
        }

        /// <summary>세로 그라데이션 (색과 투명도 그대로)</summary>
        public static Sprite VGradient(Color top, Color bottom)
        {
            string key = "vg" + ColorUtility.ToHtmlStringRGBA(top) + ColorUtility.ToHtmlStringRGBA(bottom);
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int h = 128;
            var tex = new Texture2D(4, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
            {
                var c = Color.Lerp(bottom, top, y / (h - 1f));
                for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
            }
            return Store(key, tex);
        }

        /// <summary>찢긴 선의 높이 (0~1, 아래에서 위로). 위쪽 조각과 아래쪽 조각이 같은 선을 쓰므로 맞물린다.</summary>
        public static float TearLine(float x01, float cut)
        {
            return cut
                + 0.016f * Mathf.Sin(x01 * 41f + 0.7f)
                + 0.010f * Mathf.Sin(x01 * 97f + 2.1f)
                + 0.007f * Mathf.Sin(x01 * 211f + 4.3f)
                + (Hash((int)(x01 * 160f), 7) - 0.5f) * 0.012f;
        }

        /// <summary>찢긴 종이: topPiece 면 찢긴 선 위쪽만, 아니면 아래쪽만 남는다. 둘 다 종이 한 장 전체 크기에 늘려 쓴다.</summary>
        public static Sprite PaperTorn(bool topPiece, float cut = 0.60f)
        {
            string key = "torn" + topPiece + cut;
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int w = 512, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (int x = 0; x < w; x++)
            {
                float line = TearLine(x / (w - 1f), cut);
                for (int y = 0; y < h; y++)
                {
                    float v = y / (h - 1f);
                    float edge = (v - line) * h; // 위쪽 조각 기준 거리(픽셀)
                    float a = topPiece ? Mathf.Clamp01(edge + 0.5f) : Mathf.Clamp01(-edge + 0.5f);
                    float k = 1f + (Hash(x, y) - 0.5f) * 0.06f;
                    // 찢긴 가장자리에 아주 얇은 밝은 섬유 띠
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(edge) / 3f) * 0.12f;
                    px[y * w + x] = new Color(Mathf.Min(1f, k + rim), Mathf.Min(1f, k + rim), Mathf.Min(1f, k + rim), a);
                }
            }
            tex.SetPixels32(px);
            return Store(key, tex);
        }

        /// <summary>신문 사진 칸: 스포트라이트 아래 피아노와 연주자 실루엣 (세피아 흑백 인쇄 느낌)</summary>
        public static Sprite Photo()
        {
            const string key = "photo";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int w = 384, h = 96;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float u = x / (w - 1f), v = y / (h - 1f);
                    // 무대 뒤 어둠과 위에서 내리는 빛
                    float dx = (u - 0.42f) / 0.34f, dy = (v - 0.78f) / 0.9f;
                    float light = Mathf.Exp(-(dx * dx + dy * dy) * 1.6f);
                    float g = 0.07f + 0.50f * light;
                    // 바닥(무대 마루)
                    if (v < 0.18f) g = Mathf.Lerp(0.10f, 0.26f, v / 0.18f) * (0.6f + 0.6f * light);
                    // 피아노 본체와 비스듬히 세운 뚜껑
                    bool body = u > 0.50f && u < 0.95f && v > 0.18f && v < 0.44f;
                    float lidV = 0.44f + 0.34f * (0.95f - u) / 0.45f;
                    bool lid = u > 0.50f && u < 0.95f && Mathf.Abs(v - lidV) < 0.035f;
                    if (body || lid) g = 0.03f + 0.03f * v;
                    // 건반 줄
                    if (u > 0.50f && u < 0.80f && v > 0.36f && v < 0.42f) g = (x % 6 < 1) ? 0.04f : 0.60f;
                    // 연주자: 머리(원) + 어깨에서 허리로 좁아지는 몸 + 의자
                    float hx = (u - 0.38f) / 0.026f, hy = (v - 0.74f) / 0.13f;
                    bool head = hx * hx + hy * hy < 1f;
                    float half = v < 0.52f ? 0.040f : Mathf.Lerp(0.040f, 0.010f, (v - 0.52f) / 0.14f);
                    bool torso = v > 0.22f && v < 0.66f && Mathf.Abs(u - 0.38f) < half;
                    bool stool = v > 0.16f && v < 0.24f && Mathf.Abs(u - 0.38f) < 0.05f;
                    if (head || torso || stool) g = 0.02f;
                    g += (Hash(x, y) - 0.5f) * 0.06f;
                    g = Mathf.Clamp01(g);
                    tex.SetPixel(x, y, new Color(g * 1.06f, g, g * 0.88f, 1f)); // 약간 따뜻한 먹색
                }
            return Store(key, tex);
        }
    }
}
