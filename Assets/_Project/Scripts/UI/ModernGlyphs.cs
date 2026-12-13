using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 별들이 모여서 만들 글자와 아이콘의 점 좌표를 만들어 주는 도구.
    /// 글자는 곡선과 직선으로 그린 획(선)이고, 그 선을 따라 아주 작은 간격으로 점을 찍어서
    /// 별이 작아도 모양이 또렷하게 읽힌다. 좌표는 (0,0)이 가운데이고 위쪽이 +y입니다.
    /// </summary>
    public static class ModernGlyphs
    {
        sealed class Glyph
        {
            public float width;
            public List<Vector2[]> strokes;
        }

        // 글자 하나는 높이 1, 폭 width 인 상자 안의 획들 (왼쪽 아래가 (0,0))
        static readonly Dictionary<char, Glyph> Font = BuildFont();

        static Glyph G(float width, params Vector2[][] strokes)
        {
            return new Glyph { width = width, strokes = new List<Vector2[]>(strokes) };
        }

        static Dictionary<char, Glyph> BuildFont()
        {
            var f = new Dictionary<char, Glyph>();
            f['0'] = G(0.6f, Arc(0.3f, 0.5f, 0.28f, 0.5f, 90f, 450f, 30));
            f['1'] = G(0.5f, new[] { V(0.08f, 0.74f), V(0.30f, 1f), V(0.30f, 0f) });
            f['2'] = G(0.6f, Join(Arc(0.30f, 0.72f, 0.27f, 0.28f, 165f, -35f, 18), new[] { V(0.02f, 0f), V(0.58f, 0f) }));
            f['3'] = G(0.6f, Arc(0.30f, 0.74f, 0.26f, 0.24f, 150f, -90f, 16), Arc(0.30f, 0.26f, 0.28f, 0.26f, 90f, -150f, 16));
            f['4'] = G(0.6f, new[] { V(0.46f, 0f), V(0.46f, 1f), V(0f, 0.30f), V(0.6f, 0.30f) });
            f['5'] = G(0.6f, Join(new[] { V(0.54f, 1f), V(0.08f, 1f), V(0.04f, 0.56f) }, Arc(0.28f, 0.32f, 0.30f, 0.32f, 130f, -140f, 18)));
            f['6'] = G(0.6f, Join(new[] { V(0.50f, 0.98f), V(0.18f, 0.72f), V(0.03f, 0.36f) }, Arc(0.30f, 0.30f, 0.28f, 0.30f, 180f, -180f, 26)));
            f['7'] = G(0.6f, new[] { V(0.02f, 1f), V(0.58f, 1f), V(0.22f, 0f) });
            f['8'] = G(0.6f, Arc(0.30f, 0.76f, 0.24f, 0.24f, 0f, 360f, 22), Arc(0.30f, 0.27f, 0.28f, 0.27f, 0f, 360f, 24));
            f['9'] = G(0.6f, Arc(0.30f, 0.70f, 0.28f, 0.30f, 0f, 360f, 24), new[] { V(0.57f, 0.70f), V(0.50f, 0.25f), V(0.24f, 0f) });
            f['/'] = G(0.54f, new[] { V(0.02f, 0f), V(0.52f, 1f) });
            f['T'] = G(0.6f, new[] { V(0f, 1f), V(0.6f, 1f) }, new[] { V(0.3f, 1f), V(0.3f, 0f) });
            f['A'] = G(0.6f, new[] { V(0f, 0f), V(0.3f, 1f), V(0.6f, 0f) }, new[] { V(0.12f, 0.38f), V(0.48f, 0.38f) });
            f['B'] = G(0.6f,
                Join(new[] { V(0.04f, 0f), V(0.04f, 1f), V(0.30f, 1f) }, Arc(0.30f, 0.76f, 0.24f, 0.24f, 90f, -90f, 14), new[] { V(0.04f, 0.52f) }),
                Join(new[] { V(0.04f, 0.52f), V(0.32f, 0.52f) }, Arc(0.32f, 0.26f, 0.28f, 0.26f, 90f, -90f, 14), new[] { V(0.04f, 0f) }));
            // 남은 이동(박) 표시: 테두리 끝의 빛나는 머리를 닮은 작은 고리와 가운데 점
            f['o'] = G(0.5f, Arc(0.25f, 0.5f, 0.22f, 0.22f, 90f, 450f, 20), new[] { V(0.25f, 0.5f) });
            // 별 모양(윤곽선)
            var star = new Vector2[11];
            for (int i = 0; i < 10; i++)
            {
                float angle = (90f + i * 36f) * Mathf.Deg2Rad;
                float radius = i % 2 == 0 ? 0.5f : 0.22f;      // 먹을 별(보석 면 별)과 같은 비율의 날카로운 5각 별
                star[i] = new Vector2(0.5f + radius * Mathf.Cos(angle), 0.5f + radius * Mathf.Sin(angle));
            }
            star[10] = star[0];
            f['*'] = G(1f, star);
            return f;
        }

        /// <summary>
        /// 글자(숫자, '/', '*'(별), 'o'(남은 이동 표시), TAB)를 점으로 바꿉니다.
        /// height = 글자 높이(화면 단위), spacing = 점 사이 간격(작을수록 점이 많아져 해상도가 높아짐)
        /// </summary>
        public static List<Vector2> Write(string text, float height, float spacing)
        {
            var pts = new List<Vector2>();
            float unitSpacing = spacing / Mathf.Max(1f, height);
            float x = 0f;
            foreach (char ch in text)
            {
                if (ch == ' ') { x += 0.15f; continue; }   // 별과 숫자 사이처럼 글자 사이 띄어쓰기는 좁게
                if (!Font.TryGetValue(ch, out var glyph)) continue;
                foreach (var stroke in glyph.strokes)
                {
                    var moved = new Vector2[stroke.Length];
                    for (int i = 0; i < stroke.Length; i++) moved[i] = stroke[i] + new Vector2(x, 0f);
                    Sample(pts, moved, unitSpacing);
                }
                x += glyph.width + 0.2f;
            }
            return Center(pts, height);
        }

        static List<Vector2> Center(List<Vector2> pts, float scale)
        {
            if (pts.Count == 0) return pts;
            float minX = float.MaxValue, maxX = float.MinValue;
            foreach (var p in pts) { minX = Mathf.Min(minX, p.x); maxX = Mathf.Max(maxX, p.x); }
            var offset = new Vector2((minX + maxX) * 0.5f, 0.5f);     // 세로는 글자 상자(높이 1)의 가운데
            for (int i = 0; i < pts.Count; i++) pts[i] = (pts[i] - offset) * scale;
            return pts;
        }

        /// <summary>버튼 아이콘(되돌리기, 처음부터, 재생)을 점으로 바꿉니다. scale = 아이콘 크기(화면 단위)</summary>
        public static List<Vector2> Icon(IconKind kind, float scale)
        {
            var lines = new List<Vector2[]>();
            var extra = new List<Vector2>();
            switch (kind)
            {
                case IconKind.Play:
                    lines.Add(new[] { V(-0.35f, 0.62f), V(-0.35f, -0.62f), V(0.65f, 0f), V(-0.35f, 0.62f) });
                    extra.Add(V(0f, 0f));
                    break;
                case IconKind.Undo:
                    // 위로 휘는 호와 왼쪽 끝의 화살촉(아래를 가리킴)
                    lines.Add(Arc(0.05f, -0.05f, 0.6f, 0.6f, -25f, 180f, 28));
                    lines.Add(new[] { V(-0.85f, -0.02f), V(-0.55f, -0.40f), V(-0.25f, -0.02f) });
                    break;
                default:
                {
                    // 거의 한 바퀴 도는 화살표
                    lines.Add(Arc(0f, 0f, 0.6f, 0.6f, 60f, -240f, 40));
                    float a = 120f * Mathf.Deg2Rad;
                    var p = new Vector2(0.6f * Mathf.Cos(a), 0.6f * Mathf.Sin(a));
                    var t = new Vector2(Mathf.Sin(a), -Mathf.Cos(a));
                    var n = new Vector2(-t.y, t.x);
                    lines.Add(new[] { p - t * 0.1f + n * 0.22f, p + t * 0.22f, p - t * 0.1f - n * 0.22f });
                    break;
                }
            }

            var pts = new List<Vector2>();
            foreach (var line in lines) Sample(pts, line, 0.09f);
            pts.AddRange(extra);
            for (int i = 0; i < pts.Count; i++) pts[i] *= scale;
            return pts;
        }

        static Vector2 V(float x, float y) { return new Vector2(x, y); }

        // 타원 호: 중심 (cx,cy), 반지름 (rx,ry), 각도 a0 → a1 (도)
        static Vector2[] Arc(float cx, float cy, float rx, float ry, float a0, float a1, int steps)
        {
            var pts = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.Lerp(a0, a1, i / (float)steps) * Mathf.Deg2Rad;
                pts[i] = new Vector2(cx + rx * Mathf.Cos(a), cy + ry * Mathf.Sin(a));
            }
            return pts;
        }

        internal static Vector2[] Join(params Vector2[][] parts)
        {
            var all = new List<Vector2>();
            foreach (var p in parts) all.AddRange(p);
            return all.ToArray();
        }

        // 꺾은선을 따라 일정한 간격으로 점을 찍는다.
        internal static void Sample(List<Vector2> output, Vector2[] line, float spacing)
        {
            output.Add(line[0]);
            float acc = 0f; // 마지막 점에서 이 구간 시작까지 이미 걸어온 거리
            for (int i = 1; i < line.Length; i++)
            {
                Vector2 a = line[i - 1], b = line[i];
                float len = (b - a).magnitude;
                if (len < 1e-4f) continue;
                float d = spacing - acc;
                while (d <= len)
                {
                    output.Add(Vector2.Lerp(a, b, d / len));
                    d += spacing;
                }
                acc = len - (d - spacing);
            }
        }
    }
}
