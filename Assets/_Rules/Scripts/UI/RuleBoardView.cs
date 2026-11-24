using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Rules
{
    /// <summary>
    /// 13x7 판을 그립니다. 기존 모던 UI(밤하늘 팔레트)와 같은 면적(가로 세로 100칸)을 쓰고,
    /// 조각이 부드럽게 미끄러지고, 문장이 맞물리면 테두리가 번쩍이고, 변신과 소멸과 클리어에는 별가루가 튑니다.
    /// 판의 상태는 RuleWorld가 가지고 있고, 이 클래스는 읽어서 보여 주기만 합니다.
    /// </summary>
    public sealed class RuleBoardView : MonoBehaviour
    {
        static Color H(uint rgb, float a = 1f) { return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a); }

        static readonly Color NoteC = RuleIcons.NoteC, ChordC = RuleIcons.ChordC, RestC = RuleIcons.RestC;
        static readonly Color Gold = H(0xF2BD7F), WordDark = H(0x171A26), EqC = H(0x6B4FD0);

        sealed class PieceView
        {
            public int id; public bool word; public int type;
            public RectTransform root, vis;
            public Image ring, halo, glow;
            public Text label;
            public Vector2 target, vel;
            public float pop, dying, spin;
            public bool you, win, light, active;
            public bool alive = true;
        }

        sealed class Particle
        {
            public RectTransform rt; public Image img; public Vector2 v; public float life, max, size;
        }

        sealed class Link { public RectTransform rt; public Image img; public float flash; public string key; }

        StageTheme theme;
        RectTransform area, grid, tileLayer, linkLayer, pieceLayer, fxLayer;
        Image flashOverlay;
        float cell = 100f;
        readonly Dictionary<int, PieceView> views = new Dictionary<int, PieceView>();
        readonly List<PieceView> dying = new List<PieceView>();
        readonly List<Link> links = new List<Link>();
        readonly List<Particle> particles = new List<Particle>();
        readonly Dictionary<string, float> flashKeys = new Dictionary<string, float>();
        float winFlash;
        float clock;

        public float Cell { get { return cell; } }

        public static RuleBoardView Create(RectTransform area, StageTheme theme)
        {
            var v = area.gameObject.AddComponent<RuleBoardView>();
            v.Build(area, theme);
            return v;
        }

        void Build(RectTransform areaRect, StageTheme t)
        {
            area = areaRect; theme = t;
            cell = 100f; // 칸은 항상 100 단위로 그리고, 화면 크기에 맞추는 것은 grid 전체의 크기 조절로 한다 (모든 조각이 같이 줄고 늘어남)
            grid = UiFactory.Rect("Grid", area);
            grid.anchorMin = grid.anchorMax = new Vector2(0.5f, 0.5f);
            grid.sizeDelta = new Vector2(cell * RuleWorld.Width, cell * RuleWorld.Height);
            grid.anchoredPosition = Vector2.zero;

            // 박 테두리 (모던 UI의 직사각형 테두리와 같은 느낌)
            var frame = UiFactory.Img("Frame", grid, SpriteFactory.RoundedOutline(10, 3), theme.ringColor, Image.Type.Sliced);
            frame.rectTransform.anchorMin = Vector2.zero; frame.rectTransform.anchorMax = Vector2.one;
            frame.rectTransform.offsetMin = new Vector2(-18f, -18f); frame.rectTransform.offsetMax = new Vector2(18f, 18f);
            var frameGlow = UiFactory.Img("FrameGlow", grid, SpriteFactory.RoundedOutline(10, 10), new Color(theme.ringColor.r, theme.ringColor.g, theme.ringColor.b, 0.13f), Image.Type.Sliced);
            frameGlow.rectTransform.anchorMin = Vector2.zero; frameGlow.rectTransform.anchorMax = Vector2.one;
            frameGlow.rectTransform.offsetMin = new Vector2(-24f, -24f); frameGlow.rectTransform.offsetMax = new Vector2(24f, 24f);

            tileLayer = UiFactory.Rect("Tiles", grid); UiFactory.Stretch(tileLayer);
            linkLayer = UiFactory.Rect("Links", grid); UiFactory.Stretch(linkLayer);
            pieceLayer = UiFactory.Rect("Pieces", grid); UiFactory.Stretch(pieceLayer);
            fxLayer = UiFactory.Rect("Fx", grid); UiFactory.Stretch(fxLayer);

            for (int y = 0; y < RuleWorld.Height; y++)
                for (int x = 0; x < RuleWorld.Width; x++)
                {
                    float g = cell * 0.04f;
                    var tile = UiFactory.Img("Tile", tileLayer, SpriteFactory.RoundedRect(12), new Color(theme.mapBase.r, theme.mapBase.g, theme.mapBase.b, 0.5f), Image.Type.Sliced);
                    Place(tile.rectTransform, new Vector2(x, y), cell - g * 2f);
                    var line = UiFactory.Img("Line", tileLayer, SpriteFactory.RoundedOutline(12, 2), new Color(theme.ringColor.r, theme.ringColor.g, theme.ringColor.b, 0.15f), Image.Type.Sliced);
                    Place(line.rectTransform, new Vector2(x, y), cell - g * 2f);
                }

            flashOverlay = UiFactory.Img("Flash", fxLayer, SpriteFactory.SoftCircle(), new Color(1f, 0.93f, 0.75f, 0f));
            flashOverlay.rectTransform.anchorMin = Vector2.zero; flashOverlay.rectTransform.anchorMax = Vector2.one;
            flashOverlay.rectTransform.offsetMin = new Vector2(-120f, -120f); flashOverlay.rectTransform.offsetMax = new Vector2(120f, 120f);
        }

        Vector2 CellCenter(float x, float y)
        {
            return new Vector2((x + 0.5f - RuleWorld.Width * 0.5f) * cell, -(y + 0.5f - RuleWorld.Height * 0.5f) * cell);
        }

        void Place(RectTransform rt, Vector2 cellPos, float size)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
            rt.anchoredPosition = CellCenter(cellPos.x, cellPos.y);
        }

        // ---------------- 판 상태를 화면으로 ----------------

        /// <summary>world를 그대로 보여 준다. instant면 미끄러지지 않고 바로 놓는다 (스테이지 시작, 처음부터).</summary>
        public void Show(RuleWorld world, MoveReport report, bool instant)
        {
            var seen = new HashSet<int>();
            foreach (var p in world.Pieces)
            {
                seen.Add(p.Id);
                PieceView v;
                bool created = false;
                if (!views.TryGetValue(p.Id, out v))
                {
                    v = new PieceView { id = p.Id, word = p.Word, type = p.T };
                    BuildPiece(v);
                    views[p.Id] = v;
                    created = true;
                    v.target = CellCenter(p.X, p.Y);
                    v.root.anchoredPosition = v.target;
                    if (!instant) v.pop = 1f;
                }
                else if (v.type != p.T)
                {
                    v.type = p.T;
                    Rebuild(v);
                    v.pop = 1f;
                    Burst(CellCenter(p.X, p.Y), p.T == (int)Obj.Note ? NoteC : EqC, 10, 220f);
                }
                v.target = CellCenter(p.X, p.Y);
                if (instant && !created) v.root.anchoredPosition = v.target;
                v.you = !p.Word && world.IsYou(p.T);
                v.win = !p.Word && world.IsWin(p.T);
                v.light = !p.Word && world.IsLight(p.T);
                v.active = p.Word && world.IsActiveWord(p.X, p.Y);
                Style(v);
            }
            var gone = new List<int>();
            foreach (var kv in views) if (!seen.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (int id in gone)
            {
                var v = views[id]; views.Remove(id);
                if (instant) { Destroy(v.root.gameObject); continue; }
                v.dying = 1f; dying.Add(v);
                Burst(v.root.anchoredPosition, v.word ? Gold : RestC, 12, 260f);
            }
            RebuildLinks(world, report);
            Order();
            if (report != null && report.Won) { winFlash = 1f; WinBurst(world); }
        }

        void Order()
        {
            var list = new List<PieceView>(views.Values);
            list.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            for (int i = 0; i < list.Count; i++) list[i].root.SetSiblingIndex(i);
        }

        static int Rank(PieceView v)
        {
            if (v.word) return 100;
            int r;
            switch ((Obj)v.type) { case Obj.Rest: r = 0; break; case Obj.Chord: r = 10; break; case Obj.Low: r = 20; break; case Obj.High: r = 30; break; default: r = 40; break; }
            return r + (v.you ? 8 : 0);
        }

        void RebuildLinks(RuleWorld world, MoveReport report)
        {
            var formed = new HashSet<string>();
            if (report != null) foreach (var s in report.Formed) formed.Add(s.Key);
            foreach (var l in links) Destroy(l.rt.gameObject);
            links.Clear();
            foreach (var s in world.Sentences)
            {
                int c0 = s.Cells[0], c1 = s.Cells[s.Cells.Count - 1];
                int x0 = c0 % RuleWorld.Width, y0 = c0 / RuleWorld.Width, x1 = c1 % RuleWorld.Width, y1 = c1 / RuleWorld.Width;
                var img = UiFactory.Img("Link", linkLayer, SpriteFactory.RoundedOutline(14, 3), Gold, Image.Type.Sliced);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                Vector2 a = CellCenter(x0, y0), b = CellCenter(x1, y1);
                rt.anchoredPosition = (a + b) * 0.5f;
                rt.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + cell - cell * 0.02f, Mathf.Abs(b.y - a.y) + cell - cell * 0.02f);
                var fill = UiFactory.Img("Fill", rt, SpriteFactory.RoundedRect(14), new Color(Gold.r, Gold.g, Gold.b, 0.12f), Image.Type.Sliced);
                UiFactory.Stretch(fill.rectTransform);
                var link = new Link { rt = rt, img = img, key = s.Key, flash = formed.Contains(s.Key) ? 1f : 0f };
                links.Add(link);
            }
        }

        // ---------------- 조각 그리기 ----------------

        void BuildPiece(PieceView v)
        {
            v.root = UiFactory.Rect(v.word ? "Word" : "Obj", pieceLayer);
            v.root.anchorMin = v.root.anchorMax = new Vector2(0.5f, 0.5f);
            v.root.sizeDelta = new Vector2(cell, cell);
            Rebuild(v);
        }

        void Rebuild(PieceView v)
        {
            if (v.vis != null) Destroy(v.vis.gameObject);
            if (v.ring != null) Destroy(v.ring.gameObject);
            if (v.halo != null) Destroy(v.halo.gameObject);
            v.ring = null; v.halo = null; v.glow = null; v.label = null;
            v.vis = UiFactory.Rect("Vis", v.root);
            v.vis.anchorMin = v.vis.anchorMax = new Vector2(0.5f, 0.5f);
            v.vis.sizeDelta = new Vector2(cell, cell);
            v.vis.anchoredPosition = Vector2.zero;

            if (v.word) BuildWord(v); else BuildObject(v);
        }

        Image Sized(RectTransform parent, string name, Sprite sprite, Color c, float size, Image.Type type = Image.Type.Simple)
        {
            var img = UiFactory.Img(name, parent, sprite, c, type);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.anchoredPosition = Vector2.zero;
            return img;
        }

        Text Lbl(RectTransform parent, string text, int size, Color c, FontStyle style = FontStyle.Bold)
        {
            var t = UiFactory.Label("Text", parent, text, size, c, TextAnchor.MiddleCenter, style);
            t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(cell, cell);
            t.rectTransform.anchoredPosition = Vector2.zero;
            return t;
        }

        void BuildWord(PieceView v)
        {
            v.glow = Sized(v.vis, "Glow", SpriteFactory.RoundedRect(16), new Color(Gold.r, Gold.g, Gold.b, 0f), cell * 1.02f, Image.Type.Sliced);
            var body = Sized(v.vis, "Body", SpriteFactory.RoundedRect(14), WordDark, cell * 0.84f, Image.Type.Sliced);
            var outline = Sized(v.vis, "Outline", SpriteFactory.RoundedOutline(14, 3), Gold, cell * 0.84f, Image.Type.Sliced);
            bool noun = v.type < RuleWorld.Nouns, eq = v.type == RuleWorld.Equals;
            if (noun)
            {
                // 글자 블록 안에 판 위 오브젝트와 똑같은 그림을 넣는다 (그림이 위, 이름이 아래)
                body.color = WordDark;
                outline.color = NounColor(v.type);
                var iconHolder = UiFactory.Rect("Icon", v.vis);
                iconHolder.anchorMin = iconHolder.anchorMax = new Vector2(0.5f, 0.5f);
                iconHolder.sizeDelta = new Vector2(cell, cell);
                iconHolder.anchoredPosition = new Vector2(0f, cell * 0.11f);
                iconHolder.localScale = Vector3.one * 0.6f;
                RuleIcons.Draw(iconHolder, v.type, cell);
                v.label = Lbl(v.vis, RuleWorld.NameOf(v.type, true), Mathf.RoundToInt(cell * 0.2f), NounColor(v.type));
                v.label.rectTransform.anchoredPosition = new Vector2(0f, -cell * 0.265f);
            }
            else
            {
                Color tc = eq ? Color.white : H(0x1A130B);
                body.color = eq ? EqC : Gold;
                outline.color = eq ? H(0xB9A6FF) : Gold;
                v.label = Lbl(v.vis, RuleWorld.NameOf(v.type, true), Mathf.RoundToInt(cell * (eq ? 0.44f : 0.30f)), tc);
            }
        }

        static Color NounColor(int t) { return RuleIcons.ColorOf(t); }

        void BuildObject(PieceView v)
        {
            v.halo = Sized(v.root, "Halo", SpriteFactory.SoftCircle(), new Color(Gold.r, Gold.g, Gold.b, 0f), cell * 1.25f);
            v.halo.transform.SetAsFirstSibling();
            v.label = RuleIcons.Draw(v.vis, v.type, cell);
            if (v.type == (int)Obj.Low || v.type == (int)Obj.High)
            {
                // 가벼워졌다는 표시 (높게가 붙었을 때만 보이는 작은 삼각형)
                v.label = Lbl(v.vis, "▲", Mathf.RoundToInt(cell * 0.16f), new Color(1f, 1f, 1f, 0f));
                v.label.rectTransform.anchoredPosition = new Vector2(0f, v.type == (int)Obj.Low ? cell * 0.28f : cell * 0.34f);
            }
        }

        void Style(PieceView v)
        {
            if (v.word)
            {
                if (v.glow != null) v.glow.color = new Color(Gold.r, Gold.g, Gold.b, v.active ? 0.28f : 0f);
                return;
            }
            // 주인공 표시: 점선 고리와 은은한 후광
            if (v.you)
            {
                if (v.ring == null)
                {
                    v.ring = Sized(v.root, "YouRing", SpriteFactory.Ring(0.045f, 14), Gold, cell * 0.9f);
                }
                v.halo.color = new Color(Gold.r, Gold.g, Gold.b, 0.2f);
            }
            else
            {
                if (v.ring != null) { Destroy(v.ring.gameObject); v.ring = null; }
                v.halo.color = new Color(Gold.r, Gold.g, Gold.b, v.win ? 0.16f : 0f);
            }
            if (v.type == (int)Obj.Chord && v.label != null)
                v.label.color = v.win ? ChordC : new Color(0.62f, 0.55f, 0.38f, 0.85f);
            if (v.label != null && (v.type == (int)Obj.High || v.type == (int)Obj.Low))
                v.label.color = new Color(1f, 1f, 1f, v.light ? 0.95f : 0f);
        }

        // ---------------- 효과 ----------------

        void Burst(Vector2 pos, Color c, int count, float speed)
        {
            for (int i = 0; i < count; i++)
            {
                var img = UiFactory.Img("P", fxLayer, SpriteFactory.SoftCircle(), c);
                var rt = img.rectTransform;
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
                float size = Random.Range(cell * 0.06f, cell * 0.16f);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = pos;
                float a = Random.value * Mathf.PI * 2f;
                particles.Add(new Particle { rt = rt, img = img, v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * speed * Random.Range(0.35f, 1f), life = Random.Range(0.45f, 0.9f), max = 0.9f, size = size });
                particles[particles.Count - 1].max = particles[particles.Count - 1].life;
            }
        }

        void WinBurst(RuleWorld world)
        {
            foreach (var p in world.Pieces)
                if (!p.Word && world.IsWin(p.T)) Burst(CellCenter(p.X, p.Y), ChordC, 34, 380f);
        }

        void Fit()
        {
            Vector2 s = area.rect.size;
            if (s.x < 10f || s.y < 10f) return;
            float k = Mathf.Min(s.x / (cell * RuleWorld.Width), s.y / (cell * RuleWorld.Height));
            grid.localScale = new Vector3(k, k, 1f);
        }

        void Update()
        {
            Fit();
            clock += Time.unscaledDeltaTime;
            float dt = Time.unscaledDeltaTime;
            foreach (var v in views.Values)
            {
                v.root.anchoredPosition = Vector2.SmoothDamp(v.root.anchoredPosition, v.target, ref v.vel, 0.07f, 4000f, dt);
                float s = 1f;
                if (v.pop > 0f) { v.pop = Mathf.Max(0f, v.pop - dt * 3.6f); s += Mathf.Sin(v.pop * Mathf.PI) * 0.32f - (v.pop > 0.7f ? (v.pop - 0.7f) * 1.2f : 0f); }
                if (!v.word && v.win) s *= 1f + 0.06f * Mathf.Sin(clock * 4.2f + v.id);
                v.vis.localScale = Vector3.one * s;
                if (v.ring != null) v.ring.rectTransform.localRotation = Quaternion.Euler(0f, 0f, clock * -22f);
            }
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var v = dying[i];
                v.dying -= dt * 4.5f;
                v.vis.localScale = Vector3.one * Mathf.Max(0f, v.dying);
                if (v.dying <= 0f) { Destroy(v.root.gameObject); dying.RemoveAt(i); }
            }
            foreach (var l in links)
            {
                l.flash = Mathf.Max(0f, l.flash - dt * 1.6f);
                float a = 0.78f + 0.22f * Mathf.Sin(clock * 2.4f);
                l.img.color = Color.Lerp(new Color(Gold.r, Gold.g, Gold.b, a), new Color(1f, 0.96f, 0.82f, 1f), l.flash);
                l.rt.localScale = Vector3.one * (1f + l.flash * 0.06f);
            }
            for (int i = particles.Count - 1; i >= 0; i--)
            {
                var p = particles[i];
                p.life -= dt;
                if (p.life <= 0f) { Destroy(p.rt.gameObject); particles.RemoveAt(i); continue; }
                p.v *= Mathf.Pow(0.06f, dt);
                p.rt.anchoredPosition += p.v * dt;
                float k = p.life / p.max;
                var c = p.img.color; c.a = k; p.img.color = c;
                p.rt.sizeDelta = new Vector2(p.size * (0.4f + k), p.size * (0.4f + k));
            }
            if (winFlash > 0f)
            {
                winFlash = Mathf.Max(0f, winFlash - dt * 1.4f);
                flashOverlay.color = new Color(1f, 0.93f, 0.75f, winFlash * 0.42f);
            }
        }
    }
}
