using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 아이템 아이콘: 그 아이템이 하는 움직임을 화살표로 그리고, 선을 따라 작은 별 점을 찍는다 (게임 화면의 별 글씨와 같은 결).
    ///  처음으로(다카포)  출발점으로 돌아가는 둥근 화살표
    ///  넘기(붙임줄)      벽 하나를 넘는 아치 화살표
    ///  꺾어 뛰기(당김음) 두 칸 가고 한 칸 꺾는 기역자 화살표
    ///  미끄러지기(글리산도) 벽까지 쭉 가는 긴 화살표
    ///  다녀오기(도돌이표) 갔다가 제자리로 돌아오는 고리 화살표
    /// 좌표는 가운데 (0,0), 한 변 60 상자 기준 (위쪽 +y). 크기는 Build 의 size 로 맞춘다.
    /// </summary>
    public static class ItemIcons
    {
        public static readonly string[] Friendly = { "처음으로", "넘기", "꺾어 뛰기", "미끄러지기", "다녀오기" };
        public static string FriendlyName(ItemKind item) { return Friendly[(int)item]; }

        sealed class Shape
        {
            public readonly List<Vector2[]> main = new List<Vector2[]>();   // 밝은 선
            public readonly List<Vector2[]> dim = new List<Vector2[]>();    // 흐린 선 (벽, 속도선)
            public readonly List<Vector2> dots = new List<Vector2>();       // 출발점 같은 굵은 점
        }

        static readonly Dictionary<ItemKind, Shape> shapes = new Dictionary<ItemKind, Shape>();

        static Vector2 V(float x, float y) { return new Vector2(x, -y); }   // 시안(SVG) 좌표 → 위쪽 +y

        static Vector2[] Bezier(Vector2 a, Vector2 b, Vector2 c, Vector2 d, int n = 18)
        {
            var pts = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n, u = 1f - t;
                pts[i] = u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
            }
            return pts;
        }

        static Vector2[] Join(params Vector2[][] parts)
        {
            var list = new List<Vector2>();
            foreach (var p in parts) list.AddRange(p);
            return list.ToArray();
        }

        // 화살촉: 끝점 tip 에서 진행 방향 dir 반대쪽으로 짧은 두 선
        static void Head(Shape s, Vector2 tip, Vector2 dir, float len = 9f)
        {
            dir.Normalize();
            var back = -dir * len;
            var l = (Vector2)(Quaternion.Euler(0f, 0f, 34f) * back);
            var r = (Vector2)(Quaternion.Euler(0f, 0f, -34f) * back);
            s.main.Add(new[] { tip + l, tip });
            s.main.Add(new[] { tip, tip + r });
        }

        static Vector2[] Circle(Vector2 c, float r, int n = 14)
        {
            var pts = new Vector2[n + 1];
            for (int i = 0; i <= n; i++) { float a = i / (float)n * Mathf.PI * 2f; pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r; }
            return pts;
        }

        static Shape Get(ItemKind item)
        {
            if (shapes.TryGetValue(item, out var s)) return s;
            s = new Shape();
            switch (item)
            {
                case ItemKind.DaCapo:
                {
                    s.main.Add(Circle(V(-20f, 10f), 7f));
                    var arc = Join(Bezier(V(-10f, 10f), V(20f, 10f), V(26f, -24f), V(0f, -24f)), Bezier(V(0f, -24f), V(-14f, -24f), V(-20f, -14f), V(-20f, 0f)));
                    s.main.Add(arc);
                    Head(s, V(-20f, 0f), V(-20f, 0f) - V(-20f, -14f));
                    break;
                }
                case ItemKind.Tie:
                {
                    s.dim.Add(new[] { V(-8f, 0f), V(8f, 0f), V(8f, 22f), V(-8f, 22f), V(-8f, 0f) });
                    s.main.Add(Bezier(V(-28f, 18f), V(-22f, -24f), V(22f, -24f), V(28f, 18f)));
                    Head(s, V(28f, 18f), V(28f, 18f) - V(22f, -24f));
                    break;
                }
                case ItemKind.Syncopation:
                {
                    s.dots.Add(V(-14f, 24f));
                    s.main.Add(new[] { V(-14f, 24f), V(-14f, -20f), V(16f, -20f) });
                    Head(s, V(16f, -20f), V(1f, 0f));
                    break;
                }
                case ItemKind.Glissando:
                {
                    s.main.Add(new[] { V(-30f, 4f), V(22f, 4f) });
                    Head(s, V(22f, 4f), Vector2.right);
                    s.dim.Add(new[] { V(-26f, -8f), V(-10f, -8f) });
                    s.dim.Add(new[] { V(-22f, 16f), V(-6f, 16f) });
                    s.dim.Add(new[] { V(32f, -20f), V(32f, 26f) });
                    break;
                }
                case ItemKind.Repeat:
                {
                    s.dots.Add(V(-22f, 12f));
                    s.main.Add(Join(new[] { V(-22f, 12f), V(18f, 12f) }, Bezier(V(18f, 12f), V(34f, 12f), V(34f, -18f), V(18f, -18f)), new[] { V(18f, -18f), V(-14f, -18f) }));
                    Head(s, V(-14f, -18f), Vector2.left);
                    break;
                }
            }
            shapes[item] = s;
            return s;
        }

        // 선을 따라 일정한 간격으로 점 자리를 뽑는다 (60 상자 기준 간격)
        static void Sample(Vector2[] line, float spacing, List<Vector2> into)
        {
            float carry = 0f;
            into.Add(line[0]);
            for (int i = 0; i + 1 < line.Length; i++)
            {
                Vector2 a = line[i], b = line[i + 1];
                float len = Vector2.Distance(a, b);
                float d = spacing - carry;
                while (d <= len) { into.Add(Vector2.Lerp(a, b, d / len)); d += spacing; }
                carry = len - (d - spacing);
            }
        }

        /// <summary>
        /// parent 안에 아이콘을 별 점으로 그린다. size = 아이콘 한 변(화면 단위). 돌려주는 RectTransform 의 CanvasGroup 으로 밝기를 바꾼다.
        /// </summary>
        public static RectTransform Build(Transform parent, ItemKind item, float size, Color color)
        {
            var root = Dacapo.UiFactory.Rect("ItemIcon_" + item, parent);
            root.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            // 팀원이 그린 악보 기호 그림(흰색판)이 있으면 그것을 아이템 색으로 물들여 쓴다. 없으면 아래 별 점 화살표.
            var art = Art(item);
            if (art != null)
            {
                var halo = Dacapo.UiFactory.Img("Halo", root, Dacapo.SpriteFactory.SoftCircle(), new Color(color.r, color.g, color.b, 0.22f));
                halo.rectTransform.sizeDelta = Vector2.one * size * 0.9f;
                halo.raycastTarget = false;
                var img = Dacapo.UiFactory.Img("Art", root, art, Color.Lerp(color, Color.white, 0.2f));
                img.rectTransform.sizeDelta = Vector2.one * size;
                img.preserveAspect = true;
                img.raycastTarget = false;
                return root;
            }
            var s = Get(item);
            float k = size / 60f;
            float dot = Mathf.Max(2.2f, size * 0.068f);
            float spacing = Mathf.Max(5.2f, 3.4f / k);   // 화면에서 점 사이가 약 3.4 이상 벌어지게
            var bright = Color.Lerp(color, Color.white, 0.15f);
            var faint = new Color(color.r, color.g, color.b, color.a * 0.4f);
            var pts = new List<Vector2>();
            foreach (var line in s.main) { pts.Clear(); Sample(line, spacing, pts); foreach (var p in pts) Dot(root, p * k, dot, bright); }
            foreach (var line in s.dim) { pts.Clear(); Sample(line, spacing, pts); foreach (var p in pts) Dot(root, p * k, dot * 0.9f, faint); }
            foreach (var p in s.dots) { Dot(root, p * k, dot * 3.4f, new Color(color.r, color.g, color.b, 0.25f), Dacapo.SpriteFactory.SoftCircle()); Dot(root, p * k, dot * 1.9f, bright); }
            return root;
        }

        static readonly string[] ArtNames = { "dacapo", "tie", "syncopation", "glissando", "repeat" };
        static readonly Dictionary<ItemKind, Sprite> arts = new Dictionary<ItemKind, Sprite>();

        // Resources/ItemArt/item_<이름>_white.png (팀원 디자인 브랜치의 아이템 그림)
        static Sprite Art(ItemKind item)
        {
            if (arts.TryGetValue(item, out var sp) && sp != null) return sp;
            int i = (int)item;
            if (i < 0 || i >= ArtNames.Length) return null;
            var tex = Resources.Load<Texture2D>("ItemArt/item_" + ArtNames[i] + "_white");
            if (tex == null) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            sp.name = "ItemArt_" + ArtNames[i];
            arts[item] = sp;
            return sp;
        }

        static void Dot(Transform parent, Vector2 pos, float size, Color c, Sprite sprite = null)
        {
            var img = Dacapo.UiFactory.Img("D", parent, sprite != null ? sprite : Dacapo.SpriteFactory.Circle(), c);
            img.rectTransform.sizeDelta = Vector2.one * size;
            img.rectTransform.anchoredPosition = pos;
        }
    }
}
