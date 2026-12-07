using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>신문 사진, 기관 문장, 천 질감, 반짝이 같은 문서 속 작은 그림들 (StoryArt 의 나머지).</summary>
    public static partial class StoryArt
    {
        // ------------------------------------------------------------------ 도형 도우미
        static float SegDist(float px, float py, float ax, float ay, float bx, float by, out float t)
        {
            float dx = bx - ax, dy = by - ay;
            t = Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / Mathf.Max(0.0001f, dx * dx + dy * dy));
            float cx = ax + dx * t - px, cy = ay + dy * t - py;
            return Mathf.Sqrt(cx * cx + cy * cy);
        }

        static float SegDist(float px, float py, float ax, float ay, float bx, float by)
        {
            float t; return SegDist(px, py, ax, ay, bx, by, out t);
        }

        /// <summary>가장자리 1픽셀이 부드러운 덮임 정도 (거리 d 가 반지름 r 안이면 1)</summary>
        static float Cov(float d, float r) { return Mathf.Clamp01(r - d + 0.5f); }

        static float BoxCov(float x, float y, float x0, float y0, float x1, float y1)
        {
            float dx = Mathf.Max(x0 - x, x - x1), dy = Mathf.Max(y0 - y, y - y1);
            return Cov(Mathf.Max(dx, dy), 0f);
        }

        /// <summary>밉맵이 있는 스프라이트 (줄여서 보여 줄 때 계단이 지지 않게)</summary>
        static Sprite StoreMip(string key, Texture2D tex)
        {
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            tex.Apply(true, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            cache[key] = sp;
            return sp;
        }

        // ------------------------------------------------------------------ 신문 사진
        /// <summary>
        /// 신문 사진 (768×390): 스포트라이트 아래 그랜드 피아노와 연주자. 모든 모양을 거리 함수로 그려 가장자리가 매끈하고,
        /// 마지막에 망점(하프톤)을 40% 섞어 인쇄 사진 느낌을 낸다.
        /// </summary>
        public static Sprite Photo()
        {
            const string key = "photo2";
            Sprite s;
            if (TryGet(key, out s)) return s;
            return Store2(key, PhotoPixels(false));
        }

        /// <summary>지역 신문 사진: 벽 앞 업라이트 피아노와 작은 아이</summary>
        public static Sprite PhotoChild()
        {
            const string key = "photochild";
            Sprite s;
            if (TryGet(key, out s)) return s;
            return Store2(key, PhotoPixels(true));
        }

        static Sprite Store2(string key, Texture2D tex) { return StoreMip(key, tex); }

        static Texture2D PhotoPixels(bool child)
        {
            const int w = 768, h = 390;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true);
            var px = new Color32[w * h];
            float sx = w * 0.40f;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    // 배경: 어둠 + 위에서 내리는 빛 원뿔 + 바닥 빛 웅덩이
                    float half = 36f + (h - fy) * 0.5f;
                    float cone = (1f - Smooth(Mathf.Clamp01((Mathf.Abs(fx - sx) / half - 0.45f) / 0.55f))) * 0.30f * (0.5f + 0.5f * (1f - fy / h));
                    float pdx = (fx - sx) / 210f, pdy = (fy - 58f) / 36f;
                    float pool = Mathf.Exp(-(pdx * pdx + pdy * pdy) * 1.4f) * 0.30f;
                    float g = 0.055f + cone + pool;
                    if (child)
                    {
                        // 벽지 줄무늬와 가장자리가 어두운 방
                        g += 0.025f * (Mathf.Sin(fx * 0.16f) * 0.5f + 0.5f);
                        if (fy < 60f) g = Mathf.Lerp(0.07f, 0.20f, fy / 60f) * (0.7f + 0.8f * pool * 2f);
                    }
                    else if (fy < 78f)
                    {
                        // 무대 마루: 원근으로 모이는 판자 줄
                        float planks = Mathf.Abs(Mathf.Sin((fx - w * 0.5f) / (60f + (78f - fy) * 1.2f) * 3.1416f));
                        g = Mathf.Lerp(0.08f, 0.22f, fy / 78f) * (0.6f + 0.9f * pool * 2.2f) * (0.82f + 0.18f * planks);
                    }

                    float ink = 0f; // 어두운 물체가 덮은 정도
                    float lit = 0f; // 밝은 부분(건반, 하이라이트)
                    float litV = 0f;
                    if (!child)
                    {
                        // 그랜드 피아노: 본체, 비스듬히 열린 뚜껑과 받침대, 다리, 건반
                        ink = Mathf.Max(ink, BoxCov(fx, fy, 346f, 74f, 714f, 175f) * 1f);
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 361f, 180f, 683f, 304f), 5f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 476f, 180f, 476f, 224f), 1.6f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 390f, 74f, 390f, 22f), 4f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 560f, 74f, 560f, 20f), 4f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 690f, 74f, 690f, 24f), 4f));
                        // 둥근 꼬리
                        float ex = (fx - 690f) / 40f, ey = (fy - 124f) / 52f;
                        ink = Mathf.Max(ink, Mathf.Clamp01((1f - Mathf.Sqrt(ex * ex + ey * ey)) * 20f));
                        float keys = BoxCov(fx, fy, 336f, 160f, 470f, 174f);
                        if (keys > 0f) { lit = Mathf.Max(lit, keys); litV = 0.62f; if (((int)fx) % 6 < 3) { litV = 0.05f; } }
                        // 위쪽 가장자리의 은은한 빛
                        if (Mathf.Abs(fy - 175f) < 1.2f && fx > 346f && fx < 714f) { lit = Mathf.Max(lit, 0.8f); litV = Mathf.Max(litV, 0.20f); }
                        // 연주자: 머리, 앞으로 기운 몸, 팔, 다리, 의자
                        float torso; float tt;
                        torso = SegDist(fx, fy, 222f, 172f, 240f, 236f, out tt) - Mathf.Lerp(14f, 18f, tt);
                        ink = Mathf.Max(ink, Cov(torso, 0f));
                        ink = Mathf.Max(ink, Cov(Mathf.Sqrt((fx - 232f) * (fx - 232f) + (fy - 262f) * (fy - 262f)), 17f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 246f, 232f, 330f, 186f), 5f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 222f, 172f, 286f, 160f), 10f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 286f, 160f, 292f, 90f), 8f));
                        ink = Mathf.Max(ink, BoxCov(fx, fy, 188f, 148f, 266f, 160f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 198f, 148f, 198f, 96f), 3f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 256f, 148f, 256f, 96f), 3f));
                    }
                    else
                    {
                        // 업라이트 피아노: 몸통, 악보대, 건반
                        ink = Mathf.Max(ink, BoxCov(fx, fy, 380f, 60f, 714f, 300f));
                        float stand = BoxCov(fx, fy, 440f, 220f, 650f, 276f);
                        if (stand > 0f) { lit = Mathf.Max(lit, stand); litV = 0.34f; }
                        float keys = BoxCov(fx, fy, 360f, 128f, 700f, 146f);
                        if (keys > 0f) { lit = Mathf.Max(lit, keys); litV = (((int)fx) % 7 < 4) ? 0.60f : 0.05f; }
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 410f, 60f, 410f, 14f), 5f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 690f, 60f, 690f, 14f), 5f));
                        // 작은 아이: 머리가 작고 발이 바닥에 안 닿는 의자
                        float torso; float tt;
                        torso = SegDist(fx, fy, 262f, 150f, 272f, 200f, out tt) - Mathf.Lerp(11f, 12f, tt);
                        ink = Mathf.Max(ink, Cov(torso, 0f));
                        ink = Mathf.Max(ink, Cov(Mathf.Sqrt((fx - 272f) * (fx - 272f) + (fy - 220f) * (fy - 220f)), 13f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 276f, 192f, 352f, 148f), 4f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 262f, 150f, 318f, 142f), 7f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 318f, 142f, 322f, 96f), 5.5f));
                        ink = Mathf.Max(ink, BoxCov(fx, fy, 238f, 134f, 336f, 146f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 252f, 134f, 252f, 88f), 3f));
                        ink = Mathf.Max(ink, Cov(SegDist(fx, fy, 322f, 134f, 322f, 88f), 3f));
                    }
                    g = Mathf.Lerp(g, 0.025f, ink);
                    g = Mathf.Lerp(g, litV, lit);
                    g += (Hash(x, y) - 0.5f) * 0.05f;
                    g = Mathf.Clamp01(g);

                    // 망점: 45도로 기울인 5픽셀 격자, 어두울수록 점이 크다
                    float u = (fx + fy) * 0.7071f, v = (fx - fy) * 0.7071f;
                    float cell = 5f;
                    float cu = (Mathf.Floor(u / cell) + 0.5f) * cell, cv = (Mathf.Floor(v / cell) + 0.5f) * cell;
                    float dd = Mathf.Sqrt((u - cu) * (u - cu) + (v - cv) * (v - cv));
                    float radius = cell * 0.62f * Mathf.Sqrt(Mathf.Clamp01(1f - g));
                    float dot = Cov(dd, radius);
                    float printed = Mathf.Lerp(0.93f, 0.05f, dot);
                    float f = Mathf.Lerp(g, printed, 0.4f);
                    px[y * w + x] = new Color(f * 1.06f, f * 0.99f, f * 0.86f, 1f); // 따뜻한 먹색
                }
            tex.SetPixels32(px);
            return tex;
        }

        // ------------------------------------------------------------------ 기관 문장
        /// <summary>둥근 기관 문장 (128×128, 흰색 알파): 음악 학원은 오선과 음표, 병원은 십자. 색을 곱해 쓴다.</summary>
        public static Sprite Emblem(bool hospital)
        {
            string key = "emblem" + hospital;
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float fx = x + 0.5f, fy = y + 0.5f;
                    float r = Mathf.Sqrt((fx - 64f) * (fx - 64f) + (fy - 64f) * (fy - 64f));
                    float a = Mathf.Max(Cov(Mathf.Abs(r - 58f), 3.2f), Cov(Mathf.Abs(r - 50f), 1.1f));
                    if (hospital)
                    {
                        a = Mathf.Max(a, BoxCov(fx, fy, 54f, 24f, 74f, 104f));
                        a = Mathf.Max(a, BoxCov(fx, fy, 24f, 54f, 104f, 74f));
                    }
                    else
                    {
                        for (int l = 0; l < 5; l++) a = Mathf.Max(a, Cov(Mathf.Abs(fy - (44f + l * 10f)) , 1.2f) * (r < 44f ? 1f : 0f));
                        // 음표 두 개와 보
                        float h1 = Mathf.Sqrt(((fx - 48f) * (fx - 48f)) / 1.5f + (fy - 46f) * (fy - 46f));
                        float h2 = Mathf.Sqrt(((fx - 80f) * (fx - 80f)) / 1.5f + (fy - 54f) * (fy - 54f));
                        a = Mathf.Max(a, Cov(h1, 7f), Cov(h2, 7f));
                        a = Mathf.Max(a, BoxCov(fx, fy, 54f, 46f, 56.5f, 98f), BoxCov(fx, fy, 86f, 54f, 88.5f, 104f));
                        a = Mathf.Max(a, Cov(SegDist(fx, fy, 55f, 98f, 87f, 106f), 2.6f));
                    }
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
                }
            tex.SetPixels32(px);
            return StoreMip(key, tex);
        }

        // ------------------------------------------------------------------ 천 질감과 반짝임
        /// <summary>양장 악보집 표지의 천 질감 (256×256, 가로 세로 아주 고운 격자 잡음). 흰색에 가까운 밝기라 색을 곱해 쓴다.</summary>
        public static Sprite Cloth()
        {
            const string key = "cloth";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float warp = (Mathf.Sin(x * 2.2f) * 0.5f + 0.5f) * 0.5f + (Mathf.Sin(y * 2.2f) * 0.5f + 0.5f) * 0.5f;
                    float k = 0.86f + 0.10f * warp + (Hash(x, y) - 0.5f) * 0.05f + (VNoise(x * 0.05f, y * 0.05f, 31) - 0.5f) * 0.05f;
                    px[y * n + x] = new Color(k, k, k, 1f);
                }
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;
            tex.Apply(true, true);
            var sp = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            cache[key] = sp;
            return sp;
        }

        /// <summary>네 갈래 별 반짝임 (64×64, 흰색 알파). 별가루와 이름 주변 반짝임에 쓴다.</summary>
        public static Sprite Sparkle()
        {
            const string key = "sparkle";
            Sprite s;
            if (TryGet(key, out s)) return s;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Abs((x + 0.5f) / n - 0.5f) * 2f, dy = Mathf.Abs((y + 0.5f) / n - 0.5f) * 2f;
                    float armH = Mathf.Exp(-dy * 18f) * Mathf.Clamp01(1f - dx);
                    float armV = Mathf.Exp(-dx * 18f) * Mathf.Clamp01(1f - dy);
                    float glow = Mathf.Exp(-(dx * dx + dy * dy) * 16f) * 0.9f;
                    px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(Mathf.Max(armH, armV), glow)));
                }
            tex.SetPixels32(px);
            return Store(key, tex);
        }
    }
}
