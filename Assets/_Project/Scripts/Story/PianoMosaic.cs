using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>
    /// 그림 한 장(피아노)을 수천 개의 직사각형 조각으로 쪼갠 모자이크.
    /// 밝은 곳에만 조각이 놓이고, 밝을수록 크고 환하다. 몇 개는 스토리 사진 자리(PhotoSlot)로 따로 떼어 둔다.
    /// 좌표는 월드 픽셀 (가운데가 원점, 위쪽이 +y).
    /// </summary>
    public sealed class PianoMosaic
    {
        public struct Tile
        {
            public Vector2 pos, size, scatter;
            public Color color, accent;   // accent: 알파가 있으면 조각 한가운데에 사진 썸네일처럼 색 조각이 한 겹 더 얹힌다
            public float delay, phase;
            public bool late;           // 카메라가 앞으로 나아간 뒤에야 나타나는 조각 (처음 모양에는 보이지 않는다)
            public float z, zOff;       // 깊이(카메라에서 멀수록 큼), 처음 모일 때 더 뒤에서 날아오는 거리
        }

        public sealed class PhotoSlot
        {
            public Vector2 pos, size;
            public float z;
        }

        /// <summary>기준 거리: 카메라가 맨 처음 자리에 있을 때 모든 조각이 이 거리에 있는 것처럼 같은 크기로 보인다(그래서 피아노 모양이 된다)</summary>
        public const float D = 1000f;
        public static float CardZ(int i) { return 620f + 640f * i; }
        public static float ZMax(int pages) { return 1300f + 640f * pages; }

        public readonly List<Tile> tiles = new List<Tile>();
        public readonly List<PhotoSlot> slots = new List<PhotoSlot>();
        public Vector2 worldSize;
        public Vector2 center;      // 모자이크의 밝은 부분 무게중심 (마지막으로 빨려 들어갈 곳)

        const float CellAspect = 1.55f;          // 조각 하나의 가로:세로 (사진 조각처럼 가로로 긴 직사각형)
        static readonly Vector2 Fit = new Vector2(1700f, 1000f);

        static readonly Color Gold = new Color(1.12f, 0.90f, 0.56f, 1f);      // 금빛 조각 (밝기에 곱한다)
        static bool Warm(Color c) { return c.r - c.b > 0.2f; }

        /// <summary>src 가 비어 있으면 임시 모양(타원)으로 만든다. photoCount 만큼 사진 자리를 뽑는다.</summary>
        /// <param name="Cols">가로 조각 수. 클수록 촘촘해서 사람처럼 작은 형태가 살아난다</param>
        /// <param name="warm">true 면 그림에서 금빛(붉은 기가 도는 노랑)으로 칠한 곳은 금빛 조각이 되고, 그 자리에는 사진을 놓지 않는다 (엔딩의 두 사람)</param>
        public static PianoMosaic Build(Texture2D src, int photoCount, int seed = 7, int Cols = 120, bool warm = false)
        {
            var m = new PianoMosaic();
            Rect crop = new Rect(0f, 0f, 1f, 1f);
            if (src != null) crop = BrightBounds(src);
            float aspect = src != null ? src.width * crop.width / (src.height * crop.height) : 1.6f;
            float scale = Mathf.Min(Fit.x / aspect, Fit.y);
            m.worldSize = new Vector2(scale * aspect, scale);
            float cw = m.worldSize.x / Cols;
            float ch = cw / CellAspect;
            int rows = Mathf.Max(8, Mathf.RoundToInt(m.worldSize.y / ch));
            ch = m.worldSize.y / rows;

            Color[] px = src != null ? ReadSmall(src, Cols, rows, crop) : Placeholder(Cols, rows);
            var rnd = new System.Random(seed);
            var lum = new float[Cols * rows];
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < Cols; i++)
                {
                    var c = px[j * Cols + i];
                    float ux = crop.x + (i + 0.5f) / Cols * crop.width, uy = crop.y + (j + 0.5f) / rows * crop.height;
                    bool logo = src != null && ux > 0.88f && uy < 0.18f;     // 생성 도구의 작은 로고 자리 (오른쪽 아래)
                    lum[j * Cols + i] = logo ? 0f : (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) * c.a;
                }

            Vector2 sum = Vector2.zero; float wsum = 0f;
            var candidates = new List<Vector2Int>();
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < Cols; i++)
                {
                    float l = lum[j * Cols + i];
                    if (l < 0.10f) continue;
                    var p = new Vector2((i + 0.5f - Cols * 0.5f) * cw, (j + 0.5f - rows * 0.5f) * ch);
                    sum += p * l; wsum += l;
                    if (l > 0.55f && !(warm && Warm(px[j * Cols + i])) && i > 2 && j > 2 && i < Cols - 3 && j < rows - 3 && Bright(lum, i - 2, j, Cols) && Bright(lum, i + 2, j, Cols) && Bright(lum, i, j - 2, Cols) && Bright(lum, i, j + 2, Cols))
                        candidates.Add(new Vector2Int(i, j));
                }
            m.center = wsum > 0f ? sum / wsum : Vector2.zero;

            // 사진 자리: 서로 멀리 떨어지도록 하나씩 고른다 (가장 먼 후보 고르기)
            Vector2 photoSize = new Vector2(cw * 2.5f, cw * 2.5f / 0.72f);
            var chosen = new List<Vector2>();
            if (candidates.Count > 0 && photoCount > 0)
            {
                Vector2 first = CellPos(candidates[rnd.Next(candidates.Count)], cw, ch, Cols, rows);
                chosen.Add(first);
                while (chosen.Count < photoCount)
                {
                    float best = -1f; Vector2 bestP = first;
                    for (int k = 0; k < candidates.Count; k += 3)
                    {
                        var p = CellPos(candidates[k], cw, ch, Cols, rows);
                        float d = float.MaxValue;
                        foreach (var c in chosen) d = Mathf.Min(d, (p - c).sqrMagnitude);
                        if (d > best) { best = d; bestP = p; }
                    }
                    chosen.Add(bestP);
                }
                // 읽는 순서: 왼쪽에서 오른쪽
                chosen.Sort((a, b) => a.x.CompareTo(b.x));
                for (int q = 0; q < chosen.Count; q++) m.slots.Add(new PhotoSlot { pos = chosen[q], size = photoSize, z = CardZ(q) });
            }

            // 조각: 밝은 곳은 촘촘하고 환하게, 어두워질수록 성기고 작게 (그라데이션처럼 흩어짐). 군데군데 비고, 바깥에는 옅은 먼지 조각이 번진다.
            var blur = Blur(lum, Cols, rows, 3);
            Color[] thumbs =
            {
                new Color(0.25f, 0.40f, 1f), new Color(0.2f, 0.9f, 0.95f), new Color(1f, 0.25f, 0.72f),
                new Color(1f, 0.85f, 0.25f), new Color(0.35f, 0.95f, 0.5f), new Color(1f, 0.55f, 0.2f), new Color(0.7f, 0.4f, 1f),
            };
            for (int j = 0; j < rows; j++)
                for (int i = 0; i < Cols; i++)
                {
                    float l = lum[j * Cols + i], bl = blur[j * Cols + i];
                    var p = new Vector2((i + 0.5f - Cols * 0.5f) * cw, (j + 0.5f - rows * 0.5f) * ch);
                    bool covered = false;
                    foreach (var sl in m.slots)
                        if (Mathf.Abs(p.x - sl.pos.x) < sl.size.x * 0.5f + cw && Mathf.Abs(p.y - sl.pos.y) < sl.size.y * 0.5f + ch) { covered = true; break; }
                    if (covered) continue;

                    float patch = Mathf.Lerp(0.68f, 1f, Mathf.PerlinNoise(i * 0.11f + 3.7f, j * 0.16f + 1.3f));   // 덩어리지게 비는 곳
                    float keep, sizeK, alpha, shade;
                    if (l >= 0.10f)
                    {
                        float k = Mathf.SmoothStep(0.10f, 0.60f, l);
                        keep = Mathf.Lerp(0.22f, 0.97f, k) * patch;
                        sizeK = Mathf.Lerp(0.30f, 0.86f, Mathf.SmoothStep(0.10f, 0.85f, l));
                        alpha = Mathf.Lerp(0.38f, 0.92f, k);
                        shade = Mathf.Lerp(0.50f, 0.90f, k);
                    }
                    else if (bl > 0.04f)
                    {
                        // 그림 바깥으로 번지는 옅은 먼지
                        keep = Mathf.SmoothStep(0.04f, 0.30f, bl) * 0.32f;
                        sizeK = Mathf.Lerp(0.16f, 0.30f, Mathf.SmoothStep(0.04f, 0.30f, bl));
                        alpha = Mathf.Lerp(0.20f, 0.50f, Mathf.SmoothStep(0.04f, 0.30f, bl));
                        shade = 0.7f;
                    }
                    else continue;
                    if (rnd.NextDouble() > keep) continue;

                    float jit = 0.80f + 0.35f * (float)rnd.NextDouble();
                    float v = Mathf.Min(0.93f, shade * jit);
                    var col = new Color(v * 0.95f, v * 0.97f, v, alpha);
                    var accent = new Color(0f, 0f, 0f, 0f);
                    if (l > 0.50f && rnd.NextDouble() < 0.20 * patch)
                    {
                        // 사진 썸네일 같은 색 조각
                        accent = thumbs[rnd.Next(thumbs.Length)];
                        accent = Color.Lerp(accent, Color.white, (float)rnd.NextDouble() * 0.35f);
                        accent.a = 0.85f;
                        col = new Color(0.78f, 0.80f, 0.88f, 0.95f);
                    }
                    if (warm && l >= 0.10f && Warm(px[j * Cols + i]))
                    {
                        col = new Color(Mathf.Min(1f, v * Gold.r), v * Gold.g, v * Gold.b, 1f);
                        accent = new Color(0f, 0f, 0f, 0f);
                    }
                    m.tiles.Add(new Tile
                    {
                        pos = p,
                        size = new Vector2(cw * sizeK * (0.85f + 0.3f * (float)rnd.NextDouble()), ch * sizeK * (0.85f + 0.3f * (float)rnd.NextDouble())),
                        color = col, accent = accent,
                        scatter = new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 700f,
                        z = Mathf.Lerp(260f, ZMax(photoCount), (float)rnd.NextDouble()),
                        zOff = 900f + 2200f * (float)rnd.NextDouble(),
                        delay = (float)rnd.NextDouble() * 1.6f + (1f - l) * 0.6f,
                        phase = (float)rnd.NextDouble() * 6.283f,
                    });
                }

            // 아주 옅은 먼지: 그림 둘레에 흩뿌린 작은 조각
            for (int n = 0; n < 420; n++)
            {
                var p = new Vector2(((float)rnd.NextDouble() - 0.5f) * m.worldSize.x * 0.95f, ((float)rnd.NextDouble() - 0.5f) * m.worldSize.y * 0.95f);
                float sz = Mathf.Lerp(0.10f, 0.26f, (float)rnd.NextDouble());
                m.tiles.Add(new Tile
                {
                    pos = p, size = new Vector2(cw * sz * 1.4f, ch * sz * 1.4f),
                    color = new Color(0.8f, 0.84f, 0.95f, Mathf.Lerp(0.10f, 0.36f, (float)rnd.NextDouble())),
                    scatter = new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 700f,
                    z = Mathf.Lerp(260f, ZMax(photoCount), (float)rnd.NextDouble()),
                    zOff = 900f + 2200f * (float)rnd.NextDouble(),
                    delay = (float)rnd.NextDouble() * 2f, phase = (float)rnd.NextDouble() * 6.283f,
                });
            }
            // 피아노 둘레에만 가볍게 흩뿌린 조각: 가운데에 가까울수록 많고, 멀어질수록 금세 성겨진다 (화면 전체를 채우지 않는다)
            for (int n = 0; n < 380; n++)
            {
                float gx = (float)(rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * 2f;   // 대략 -3..3 의 종 모양
                float gy = (float)(rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * 2f;
                var p = new Vector2(gx * m.worldSize.x * 0.20f, gy * m.worldSize.y * 0.20f);
                float sz = Mathf.Lerp(0.30f, 0.75f, (float)rnd.NextDouble());
                float v = Mathf.Lerp(0.62f, 0.9f, (float)rnd.NextDouble());
                float edge = Mathf.Clamp01(1f - (Mathf.Abs(gx) + Mathf.Abs(gy)) / 5f);       // 바깥일수록 옅게
                m.tiles.Add(new Tile
                {
                    pos = p, size = new Vector2(cw * sz * 1.5f, ch * sz * 1.5f),
                    color = new Color(v * 0.95f, v * 0.97f, v, Mathf.Lerp(0.12f, 0.7f, (float)rnd.NextDouble()) * (0.35f + 0.65f * edge)),
                    scatter = new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * 700f,
                    z = Mathf.Lerp(260f, ZMax(photoCount), (float)rnd.NextDouble()),
                    zOff = 900f + 2200f * (float)rnd.NextDouble(),
                    delay = (float)rnd.NextDouble() * 2.2f, phase = (float)rnd.NextDouble() * 6.283f,
                });
            }
            return m;
        }

        /// <summary>화면에 이미 있는 점(직사각형)들을 그대로 조각으로 삼는다. 카메라가 제자리일 때는 화면과 똑같이 보이고, 앞으로 나아가면 깊이에 따라 흩어진다.</summary>
        public static PianoMosaic FromScreen(List<Tile> dots, int photoCount, int seed = 5)
        {
            var m = new PianoMosaic { worldSize = new Vector2(1920f, 1080f) };
            var rnd = new System.Random(seed);
            Vector2 sum = Vector2.zero;
            foreach (var d in dots)
            {
                var t = d;
                t.scatter = Vector2.zero;
                t.z = Mathf.Lerp(260f, ZMax(photoCount), (float)rnd.NextDouble());
                t.zOff = 0f; t.delay = 0f; t.phase = (float)rnd.NextDouble() * 6.283f;
                m.tiles.Add(t);
                sum += t.pos;
            }
            m.center = dots.Count > 0 ? sum / dots.Count : Vector2.zero;
            // 앞으로 나아갈 때 공간이 비어 보이지 않도록, 처음 화면에는 보이지 않다가 나아가면서 나타나는 조각을 더 뿌린다
            if (dots.Count > 0)
            {
                for (int n = 0; n < 1400; n++)
                {
                    var src = dots[rnd.Next(dots.Count)];
                    float gx = (float)(rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * 2f;
                    float gy = (float)(rnd.NextDouble() + rnd.NextDouble() + rnd.NextDouble() - 1.5) * 2f;
                    var col = src.color; col.a = Mathf.Lerp(0.25f, 0.8f, (float)rnd.NextDouble());
                    float s = Mathf.Lerp(0.8f, 1.8f, (float)rnd.NextDouble());
                    m.tiles.Add(new Tile
                    {
                        pos = m.center + new Vector2(gx * 330f, gy * 190f), size = src.size * s, color = col, late = true,
                        z = Mathf.Lerp(260f, ZMax(photoCount), (float)rnd.NextDouble()), phase = (float)rnd.NextDouble() * 6.283f,
                    });
                }
            }
            // 사진 자리: 가운데 근처에서 좌우로 번갈아 (읽는 순서는 왼쪽에서 오른쪽)
            for (int q = 0; q < photoCount; q++)
            {
                // 첫 사진은 카메라가 미끄러져 가는 쪽(오른쪽)에, 그다음부터 좌우로 번갈아
                float x = (q % 2 == 0 ? 1f : -1f) * 230f;
                float y = m.center.y + (q % 2 == 0 ? 36f : -36f);
                m.slots.Add(new PhotoSlot { pos = new Vector2(x, y), size = new Vector2(34f, 48f), z = CardZ(q) });
            }
            return m;
        }

        // 상자 흐림 (옅은 번짐을 만드는 데 씀)
        static float[] Blur(float[] src, int w, int h, int r)
        {
            var tmp = new float[src.Length]; var dst = new float[src.Length];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f; int n = 0;
                    for (int k = -r; k <= r; k++) { int xx = x + k; if (xx < 0 || xx >= w) continue; sum += src[y * w + xx]; n++; }
                    tmp[y * w + x] = sum / n;
                }
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float sum = 0f; int n = 0;
                    for (int k = -r; k <= r; k++) { int yy = y + k; if (yy < 0 || yy >= h) continue; sum += tmp[yy * w + x]; n++; }
                    dst[y * w + x] = sum / n;
                }
            return dst;
        }

        static bool Bright(float[] lum, int i, int j, int cols) { return lum[j * cols + i] > 0.45f; }
        static Vector2 CellPos(Vector2Int c, float cw, float ch, int cols, int rows) { return new Vector2((c.x + 0.5f - cols * 0.5f) * cw, (c.y + 0.5f - rows * 0.5f) * ch); }

        // 읽을 수 없는(Read/Write 꺼진) 그림도 작은 렌더 텍스처로 줄여 읽는다
        // 밝은 부분(피아노)이 차지하는 네모를 찾는다 (uv 0~1). 둘레에 여백을 조금 두고, 그림이 너무 작게 보이지 않게 자동으로 확대하는 데 쓴다
        static Rect BrightBounds(Texture2D src)
        {
            const int W = 320, H = 180;
            var px = ReadSmall(src, W, H, new Rect(0f, 0f, 1f, 1f));
            int x0 = W, x1 = -1, y0 = H, y1 = -1;
            for (int j = 0; j < H; j++)
                for (int i = 0; i < W; i++)
                {
                    if (i > W * 0.88f && j < H * 0.18f) continue;      // 생성 도구의 작은 로고 자리 (오른쪽 아래)
                    var c = px[j * W + i];
                    if ((0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) * c.a < 0.14f) continue;
                    if (i < x0) x0 = i; if (i > x1) x1 = i; if (j < y0) y0 = j; if (j > y1) y1 = j;
                }
            if (x1 < 0) return new Rect(0f, 0f, 1f, 1f);
            float mx = (x1 - x0 + 1) * 0.04f + 2f, my = (y1 - y0 + 1) * 0.04f + 2f;
            float ux0 = Mathf.Max(0f, (x0 - mx) / W), ux1 = Mathf.Min(1f, (x1 + 1 + mx) / W);
            float uy0 = Mathf.Max(0f, (y0 - my) / H), uy1 = Mathf.Min(1f, (y1 + 1 + my) / H);
            return new Rect(ux0, uy0, ux1 - ux0, uy1 - uy0);
        }

        static Color[] ReadSmall(Texture2D src, int w, int h, Rect uv)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            var oldFilter = src.filterMode;
            src.filterMode = FilterMode.Bilinear;
            Graphics.Blit(src, rt, new Vector2(uv.width, uv.height), new Vector2(uv.x, uv.y));
            RenderTexture.active = rt;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            src.filterMode = oldFilter;
            var px = t.GetPixels();
            Object.Destroy(t);
            return px;
        }

        // 피아노 그림이 아직 없을 때만 쓰는 임시 모양 (그림을 넣으면 쓰이지 않는다)
        static Color[] Placeholder(int w, int h)
        {
            var px = new Color[w * h];
            for (int j = 0; j < h; j++)
                for (int i = 0; i < w; i++)
                {
                    float x = (i + 0.5f) / w * 2f - 1f, y = (j + 0.5f) / h * 2f - 1f;
                    float v = Mathf.Clamp01(1.3f - Mathf.Sqrt(x * x * 1.1f + y * y * 2.2f) * 1.2f);
                    px[j * w + i] = new Color(v, v, v, 1f);
                }
            return px;
        }
    }
}
