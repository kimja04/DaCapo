using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 글로우(빛이 번지는 효과)를 그리는 도구.
    /// UI 캔버스에는 후처리(Bloom)가 적용되지 않으므로, 가장자리가 부드럽게 사라지는 그림을 선과 별 뒤에 한 겹 더 깔아서
    /// 조명처럼 빛나 보이게 합니다. (원형은 SpriteFactory.SoftCircle, 선/막대는 아래 SoftRect)
    /// </summary>
    public static class ModernGlow
    {
        public const int Border = 28;
        static Sprite softRect;

        /// <summary>
        /// 가운데는 꽉 차고 바깥 28픽셀은 부드럽게 사라지는 사각형(9분할).
        /// 선 크기만큼의 사각형을 가운데에 두고 사방으로 늘려 쓰면, 선 둘레로 빛이 번지는 모양이 된다.
        /// </summary>
        public static Sprite SoftRect()
        {
            if (softRect != null) return softRect;
            const int size = 64;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float cx = x + 0.5f, cy = y + 0.5f;
                    float dx = Mathf.Max(Border - cx, 0f, cx - (size - Border));
                    float dy = Mathf.Max(Border - cy, 0f, cy - (size - Border));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy) / Border;
                    float a = Mathf.Clamp01(1f - dist);
                    a *= a;                                  // 안쪽은 진하고 바깥으로 갈수록 빠르게 옅어짐
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            softRect = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect, new Vector4(Border, Border, Border, Border));
            return softRect;
        }

        static Sprite vignette, sparkle;

        static Sprite Make(int size, System.Func<float, float, float> alpha)
        {
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f, v = (y + 0.5f) / size * 2f - 1f;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(u, v)) * 255f));
                }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>가운데는 투명하고 가장자리와 모서리로 갈수록 진해지는 그림 (화면 가장자리를 어둡게 눌러 시선을 모은다)</summary>
        public static Sprite Vignette()
        {
            if (vignette == null)
                vignette = Make(128, (u, v) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.45f, Mathf.Sqrt(u * u + v * v))));
            return vignette;
        }

        static readonly Sprite[] shards = new Sprite[3];

        /// <summary>날아가는 유리 조각 (모양 세 가지: 뾰족한 삼각형들과 비뚤어진 사각형)</summary>
        public static Sprite Shard(int variant)
        {
            variant = Mathf.Clamp(variant, 0, shards.Length - 1);
            if (shards[variant] != null) return shards[variant];
            Vector2[][] polys =
            {
                new[] { new Vector2(-0.9f, -0.7f), new Vector2(0.8f, -0.4f), new Vector2(-0.2f, 0.95f) },
                new[] { new Vector2(-0.3f, -0.95f), new Vector2(0.6f, 0.2f), new Vector2(-0.7f, 0.6f) },
                new[] { new Vector2(-0.8f, -0.5f), new Vector2(0.4f, -0.8f), new Vector2(0.85f, 0.5f), new Vector2(-0.3f, 0.7f) },
            };
            var poly = polys[variant];
            shards[variant] = Make(32, (u, v) =>
            {
                bool inside = false;
                for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                    if ((poly[i].y > v) != (poly[j].y > v) && u < (poly[j].x - poly[i].x) * (v - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                        inside = !inside;
                return inside ? 0.75f + 0.25f * Mathf.Clamp01((u + v + 1f) * 0.5f) : 0f;   // 한쪽 면이 더 밝아 유리처럼
            });
            return shards[variant];
        }

        /// <summary>가운데가 밝고 십자로 가늘게 뻗는 반짝임(별빛 십자) 그림</summary>
        public static Sprite Sparkle()
        {
            if (sparkle == null)
                sparkle = Make(96, (u, v) =>
                {
                    float h = Mathf.Exp(-Mathf.Pow(v * 16f, 2f)) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(u)), 2f);
                    float w = Mathf.Exp(-Mathf.Pow(u * 16f, 2f)) * Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(v)), 2f);
                    float core = Mathf.Exp(-(u * u + v * v) * 40f);
                    return h + w + core;
                });
            return sparkle;
        }

        static Sprite gemStar;

        /// <summary>
        /// 보석 면 별: 날카로운 5각 별을 10개의 면으로 나누고, 면마다 밝기를 달리해 크리스털처럼 보이게 한다.
        /// 그림 자체는 흰색 계열의 명암만 갖고 있어서, Image.color(별 색)를 곱해 칠한다.
        /// </summary>
        public static Sprite GemStar()
        {
            if (gemStar != null) return gemStar;
            const int size = 96;
            const int ss = 4;                                   // 가장자리를 매끈하게 하려고 한 픽셀을 4x4로 나눠 계산
            float R = size * 0.46f, r = R * 0.44f;
            float cx = size * 0.5f;
            float cy = size * 0.5f - 0.0955f * R;                // 위 꼭짓점과 아래 꼭짓점이 상자 안에서 균형 잡히도록
            var verts = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float angle = (90f + i * 36f) * Mathf.Deg2Rad;
                float radius = i % 2 == 0 ? R : r;
                verts[i] = new Vector2(cx + radius * Mathf.Cos(angle), cy + radius * Mathf.Sin(angle));
            }

            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int hit = 0;
                    float lum = 0f;
                    for (int sy = 0; sy < ss; sy++)
                        for (int sx = 0; sx < ss; sx++)
                        {
                            float fx = x + (sx + 0.5f) / ss, fy = y + (sy + 0.5f) / ss;
                            if (!InsidePolygon(verts, fx, fy)) continue;
                            hit++;
                            float dx = fx - cx, dy = fy - cy;
                            float theta = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                            int facet = Mathf.FloorToInt(Mathf.Repeat(theta - 90f, 360f) / 36f);
                            float b = facet % 2 == 0 ? 1f : 0.78f;          // 밝은 면과 어두운 면이 번갈아 (너무 대비가 크면 바람개비처럼 보인다)
                            float dist = Mathf.Sqrt(dx * dx + dy * dy) / R;
                            lum += b * (1.06f - 0.20f * dist);               // 가운데가 살짝 더 밝게
                        }
                    if (hit == 0) { px[y * size + x] = new Color32(255, 255, 255, 0); continue; }
                    byte l = (byte)Mathf.RoundToInt(Mathf.Clamp01(lum / hit) * 255f);
                    byte a = (byte)Mathf.RoundToInt(hit / (float)(ss * ss) * 255f);
                    px[y * size + x] = new Color32(l, l, l, a);
                }

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(px);
            tex.Apply(false, true);
            gemStar = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
            return gemStar;
        }

        static bool InsidePolygon(Vector2[] poly, float x, float y)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > y) != (poly[j].y > y) &&
                    x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>선 둘레에 깔 글로우 이미지 하나를 만든다 (크기와 위치는 부르는 쪽이 정한다)</summary>
        public static Image Line(Transform parent, string name, Color color)
        {
            return UiFactory.Img(name, parent, SoftRect(), color, Image.Type.Sliced);
        }
    }
}
