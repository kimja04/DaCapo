using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    public enum IconKind { Play, Undo, Restart, Rest, Star, RepeatStart, RepeatEnd, PitchUp }

    /// <summary>
    /// 그림 파일 없이, 코드로 모양(둥근 사각형, 원, 고리, 아이콘)을 직접 그려서 Sprite로 만들어 주는 도구.
    ///
    /// [Sprite란?]
    /// 화면(UI)에 올릴 수 있는 이미지 한 장입니다. 여기서는 "흰색 + 투명도"로만 그려 두고,
    /// 화면에 올릴 때 Image.color로 원하는 색을 곱해서 칠합니다. (그래서 테마 색만 바꾸면 전부 바뀜)
    /// 나중에 디자이너가 진짜 그림을 넣게 되면, 이 파일의 호출부만 그림 파일로 바꾸면 됩니다.
    /// </summary>
    public static class SpriteFactory
    {
        // 한 번 만든 모양은 다시 만들지 않도록 보관 (key = 모양 이름)
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        static bool TryGet(string key, out Sprite sprite)
        {
            return cache.TryGetValue(key, out sprite) && sprite != null;
        }

        static Color32 White(float alpha)
        {
            return new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
        }

        static Sprite Store(string key, Color32[] pixels, int size, Vector4 border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
                0, SpriteMeshType.FullRect, border);
            cache[key] = sprite;
            return sprite;
        }

        // ------------------------------------------------------------------
        // 둥근 사각형 (9-slice: 모서리는 그대로 두고 가운데만 늘어나는 방식)
        // ------------------------------------------------------------------

        /// <summary>모서리 반지름 radius(픽셀)인 채워진 둥근 사각형</summary>
        public static Sprite RoundedRect(int radius)
        {
            radius = Mathf.Max(2, radius);
            string key = "rr" + radius;
            if (TryGet(key, out var cached)) return cached;

            int size = radius * 2 + 2;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = White(0.5f - RoundedDistance(x, y, size, radius));
            return Store(key, px, size, new Vector4(radius, radius, radius, radius));
        }

        /// <summary>둥근 사각형의 테두리(두께 stroke 픽셀)만 있는 모양</summary>
        public static Sprite RoundedOutline(int radius, int stroke)
        {
            radius = Mathf.Max(2, radius);
            stroke = Mathf.Max(1, stroke);
            string key = "ro" + radius + "_" + stroke;
            if (TryGet(key, out var cached)) return cached;

            int size = radius * 2 + 2;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = RoundedDistance(x, y, size, radius);
                    float a = Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + stroke + 0.5f);
                    px[y * size + x] = White(a);
                }
            }
            return Store(key, px, size, new Vector4(radius, radius, radius, radius));
        }

        // 둥근 사각형 바깥까지의 거리(안쪽이면 음수). 이 값으로 테두리를 매끈하게(안티앨리어싱) 칠한다.
        static float RoundedDistance(int x, int y, int size, int radius)
        {
            float half = size * 0.5f;
            float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
            float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
        }

        // ------------------------------------------------------------------
        // 원, 고리, 번지는 원
        // ------------------------------------------------------------------

        public static Sprite Circle()
        {
            const string key = "circle";
            if (TryGet(key, out var cached)) return cached;

            const int size = 128;
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    px[y * size + x] = White(c - 1f - dist + 0.5f);
                }
            return Store(key, px, size, Vector4.zero);
        }

        /// <summary>
        /// 고리. strokeFrac = 두께(전체 지름 대비 비율), dashes = 점선 개수(0이면 실선)
        /// </summary>
        public static Sprite Ring(float strokeFrac, int dashes = 0, int size = 128)
        {
            string key = "ring" + size + "_" + strokeFrac.ToString("F3") + "_" + dashes;
            if (TryGet(key, out var cached)) return cached;

            var px = new Color32[size * size];
            float c = size * 0.5f;
            float outer = c - 1f;
            float stroke = Mathf.Max(1f, strokeFrac * size);
            float mid = outer - stroke * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - c, dy = y + 0.5f - c;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = stroke * 0.5f - Mathf.Abs(dist - mid) + 0.5f;
                    if (dashes > 0)
                    {
                        float t = Mathf.Atan2(dy, dx) / (2f * Mathf.PI) + 0.5f;
                        if (Mathf.Repeat(t * dashes, 1f) >= 0.5f) a = 0f;
                    }
                    px[y * size + x] = White(a);
                }
            }
            return Store(key, px, size, Vector4.zero);
        }

        /// <summary>가장자리로 갈수록 부드럽게 사라지는 원 (배경의 번진 빛, 현재 칸의 빛 번짐)</summary>
        public static Sprite SoftCircle()
        {
            const string key = "soft";
            if (TryGet(key, out var cached)) return cached;

            const int size = 256;
            var px = new Color32[size * size];
            float c = size * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dist = Mathf.Sqrt((x + 0.5f - c) * (x + 0.5f - c) + (y + 0.5f - c) * (y + 0.5f - c));
                    px[y * size + x] = White(Mathf.SmoothStep(1f, 0f, dist / c));
                }
            return Store(key, px, size, Vector4.zero);
        }

        // ------------------------------------------------------------------
        // 아이콘 (선으로 그린 모양)
        // ------------------------------------------------------------------

        public static Sprite Icon(IconKind kind)
        {
            string key = "icon" + kind;
            if (TryGet(key, out var cached)) return cached;

            // 모든 아이콘은 24x24 칸의 좌표계(위가 y=0)로 설계합니다.
            var lines = new List<Vector2[]>();
            var fills = new List<Vector2[]>();
            float stroke = 2f;

            switch (kind)
            {
                case IconKind.Play:
                {
                    var tri = new[] { V(7, 4), V(7, 20), V(20, 12) };
                    fills.Add(tri);
                    lines.Add(new[] { tri[0], tri[1], tri[2], tri[0] });
                    break;
                }
                case IconKind.Undo:
                    lines.Add(new[] { V(9, 14), V(5, 10), V(9, 6) });
                    lines.Add(Join(new[] { V(5, 10), V(16, 10) }, Arc(16, 14, 4, -90, 90, 10), new[] { V(15, 18) }));
                    break;
                case IconKind.Restart:
                    lines.Add(Arc(12, 12, 8, 15, -165, 20));
                    lines.Add(new[] { V(4.3f, 5.4f), V(4.3f, 9.9f), V(8.8f, 9.9f) });
                    lines.Add(Arc(12, 12, 8, 195, 15, 20));
                    lines.Add(new[] { V(19.7f, 18.6f), V(19.7f, 14.1f), V(15.2f, 14.1f) });
                    break;
                case IconKind.RepeatStart:
                case IconKind.RepeatEnd:
                {
                    bool start = kind == IconKind.RepeatStart;
                    float thick = start ? 6f : 18f, thin = start ? 10f : 14f, dot = start ? 16f : 8f;
                    lines.Add(new[] { V(thick, 4), V(thick, 20) });
                    lines.Add(new[] { V(thick + 1.8f, 4), V(thick + 1.8f, 20) });
                    lines.Add(new[] { V(thin, 4), V(thin, 20) });
                    lines.Add(Arc(dot, 9, 0.7f, 0, 360, 10));
                    lines.Add(Arc(dot, 15, 0.7f, 0, 360, 10));
                    break;
                }
                case IconKind.PitchUp:
                    lines.Add(new[] { V(9, 4), V(7, 21) });
                    lines.Add(new[] { V(16, 3), V(14, 20) });
                    lines.Add(new[] { V(4, 10), V(20, 7) });
                    lines.Add(new[] { V(3, 17), V(19, 14) });
                    break;
                case IconKind.Star:
                {
                    // 꽉 찬 별: 바깥 꼭짓점 5개와 안쪽 꼭짓점 5개를 번갈아 이은 다각형 + 둥근 테두리
                    stroke = 1.8f;
                    var pts = new Vector2[10];
                    for (int i = 0; i < 10; i++)
                    {
                        float angle = (-90f + i * 36f) * Mathf.Deg2Rad;
                        float radius = (i % 2 == 0) ? 9.6f : 4.2f;
                        pts[i] = new Vector2(12f + radius * Mathf.Cos(angle), 12.7f + radius * Mathf.Sin(angle));
                    }
                    fills.Add(pts);
                    var closed = new Vector2[11];
                    for (int i = 0; i < 10; i++) closed[i] = pts[i];
                    closed[10] = pts[0];
                    lines.Add(closed);
                    break;
                }
                case IconKind.Rest:
                {
                    stroke = 2.2f;
                    var pts = new List<Vector2> { RestPt(3, -18), RestPt(-5, -7), RestPt(4, 3), RestPt(-4, 13) };
                    for (int i = 1; i <= 10; i++)
                    {
                        float t = i / 10f, u = 1f - t;
                        // 쉼표 아래쪽 곡선 (베지어 곡선): (-4,13) -> (2,12),(6,15) -> (2,21)
                        float x = u * u * u * -4 + 3 * u * u * t * 2 + 3 * u * t * t * 6 + t * t * t * 2;
                        float y = u * u * u * 13 + 3 * u * u * t * 12 + 3 * u * t * t * 15 + t * t * t * 21;
                        pts.Add(RestPt(x, y));
                    }
                    lines.Add(pts.ToArray());
                    break;
                }
            }
            return Raster(key, 128, 24f, stroke, lines, fills);
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }
        static Vector2 RestPt(float x, float y) { return new Vector2(12f + (x - 0.5f) * 0.5f, 12f + (y - 1.5f) * 0.5f); }

        static Vector2[] Arc(float cx, float cy, float r, float a0, float a1, int steps)
        {
            var pts = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad;
                pts[i] = new Vector2(cx + r * Mathf.Cos(a), cy + r * Mathf.Sin(a));
            }
            return pts;
        }

        static Vector2[] Join(params Vector2[][] parts)
        {
            var all = new List<Vector2>();
            foreach (var p in parts) all.AddRange(p);
            return all.ToArray();
        }

        // 선(굵기 strokeUnits)과 채움 도형을 픽셀로 옮겨 그린다.
        static Sprite Raster(string key, int size, float design, float strokeUnits,
            List<Vector2[]> lines, List<Vector2[]> fills)
        {
            var px = new Color32[size * size];
            float scale = size / design;
            float halfStroke = strokeUnits * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // 텍스처는 아래가 y=0, 설계 좌표는 위가 y=0 이라서 뒤집어 준다.
                    var p = new Vector2((x + 0.5f) / scale, design - (y + 0.5f) / scale);
                    float best = float.MaxValue;
                    foreach (var line in lines)
                        for (int i = 0; i < line.Length - 1; i++)
                            best = Mathf.Min(best, DistToSegment(p, line[i], line[i + 1]));
                    float a = Mathf.Clamp01((halfStroke - best) * scale + 0.5f);
                    foreach (var poly in fills)
                        if (Inside(p, poly)) a = 1f;
                    px[y * size + x] = White(a);
                }
            }
            return Store(key, px, size, Vector4.zero);
        }

        static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return (p - (a + ab * t)).magnitude;
        }

        static bool Inside(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                    inside = !inside;
            }
            return inside;
        }
    }
}
