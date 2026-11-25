using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 보드 위에 잠깐 떠올랐다 사라지는 연출 모음: 별 가루 꼬리, 충격파 고리, 잔상, 빛 자국, 붙임줄 곡선,
    /// 도돌이표 고무줄, 별이 HUD 숫자로 날아가는 궤적.
    /// 모두 칸 좌표계(보드 안, 왼쪽 위가 원점, 아래로 갈수록 y가 작아짐)로 그리고, 시간은 실제 시간으로 흐릅니다.
    /// 퍼즐 상태와 소리는 건드리지 않는 순수 시각 효과입니다.
    /// </summary>
    internal sealed class StarBoardFx
    {
        enum Kind { Dot, Glint, Ring, Line, Ghost }

        sealed class Particle
        {
            public Image img;
            public RectTransform rt;
            public Kind kind;
            public bool active;
            public float age, life, delay, size0, size1, alpha0, spin, rot, drag, phase, width;
            public Vector2 pos, vel, pos2;
            public Color color;
        }

        /// <summary>점선처럼 이어 붙인 조각으로 그리는 곡선 (붙임줄, 고무줄)</summary>
        internal sealed class Curve
        {
            readonly Image[] segs;
            readonly RectTransform[] rts;

            public Curve(Transform parent, string name, int count)
            {
                segs = new Image[count];
                rts = new RectTransform[count];
                for (int i = 0; i < count; i++)
                {
                    segs[i] = UiFactory.Img(name + i, parent, null, Color.clear);
                    rts[i] = segs[i].rectTransform;
                    rts[i].anchorMin = rts[i].anchorMax = Vector2.up;
                    segs[i].enabled = false;
                }
            }

            public void Hide() { for (int i = 0; i < segs.Length; i++) segs[i].enabled = false; }

            /// <summary>
            /// a에서 b까지. normal 쪽으로 bulge만큼 부풀고(포물선), wobble만큼 물결친다. 앞쪽 reveal(0~1)만큼만 그린다.
            /// taper가 작을수록 양 끝이 가늘다.
            /// </summary>
            public void Draw(Vector2 a, Vector2 b, Vector2 normal, float bulge, float wobble, float waves, float phase,
                float width, float taper, float reveal, Color color)
            {
                int n = segs.Length;
                Vector2 prev = Point(a, b, normal, bulge, wobble, waves, phase, 0f);
                for (int i = 0; i < n; i++)
                {
                    float s0 = i / (float)n, s1 = Mathf.Min((i + 1) / (float)n, reveal);
                    bool show = s1 > s0 + 1e-4f && color.a > 0.003f;
                    segs[i].enabled = show;
                    if (!show) continue;
                    Vector2 q = Point(a, b, normal, bulge, wobble, waves, phase, s1);
                    float w = width * (taper + (1f - taper) * Mathf.Sin((s0 + s1) * 0.5f * Mathf.PI));
                    PlaceSegment(rts[i], prev, q, Mathf.Max(1f, w), 1.5f);
                    segs[i].color = color;
                    prev = q;
                }
            }

            static Vector2 Point(Vector2 a, Vector2 b, Vector2 normal, float bulge, float wobble, float waves, float phase, float s)
            {
                float arch = 4f * s * (1f - s);
                float wave = Mathf.Sin(s * Mathf.PI) * Mathf.Sin(s * waves * Mathf.PI * 2f + phase);
                return Vector2.Lerp(a, b, s) + normal * (bulge * arch + wobble * wave);
            }
        }

        /// <summary>붙임줄 곡선 하나. Reveal로 그려지는 만큼을 정하고, Release하면 잠시 머물다 사라진다.</summary>
        public sealed class Arc
        {
            internal Vector2 a, b, normal;
            internal Color color;
            internal float released = -1f, width, bulge;
            internal bool active;
            internal Curve curve;
            public float Reveal;
            public void Release() { if (active && released < 0f) released = 0f; }
        }

        const int MaxParticles = 260, ArcCount = 3;
        const float ArcLinger = 0.9f;

        readonly RectTransform layer;
        readonly List<Particle> particles = new List<Particle>();
        readonly Arc[] arcs = new Arc[ArcCount];
        readonly Curve tether;
        readonly Image tetherGlowA, tetherGlowB;
        float cell;
        float tetherAlpha, tetherClock;
        bool tetherOn;
        Vector2 tetherA, tetherB;
        Color tetherColor;

        public StarBoardFx(RectTransform fxLayer)
        {
            layer = fxLayer;
            for (int i = 0; i < ArcCount; i++)
                arcs[i] = new Arc { curve = new Curve(layer, "TieArc" + i + "_", 20) };
            tether = new Curve(layer, "Tether", 26);
            tetherGlowA = UiFactory.Img("TetherGlowA", layer, SpriteFactory.SoftCircle(), Color.clear);
            tetherGlowB = UiFactory.Img("TetherGlowB", layer, SpriteFactory.SoftCircle(), Color.clear);
            foreach (var g in new[] { tetherGlowA, tetherGlowB })
            {
                g.rectTransform.anchorMin = g.rectTransform.anchorMax = Vector2.up;
                g.enabled = false;
            }
        }

        public float CellSize { get { return cell; } set { cell = value; } }

        // ---------------- 만들기 ----------------

        Particle Spawn(Kind kind, Vector2 pos, Color color, float size0, float size1, float life, float delay, float alpha0 = 1f)
        {
            Particle p = null;
            foreach (var q in particles) if (!q.active) { p = q; break; }
            if (p == null)
            {
                if (particles.Count >= MaxParticles) return null;
                p = new Particle();
                p.img = UiFactory.Img("Fx", layer, null, Color.clear);
                p.rt = p.img.rectTransform;
                p.rt.anchorMin = p.rt.anchorMax = Vector2.up;
                particles.Add(p);
            }
            p.active = true; p.kind = kind;
            p.age = 0f; p.life = Mathf.Max(0.05f, life); p.delay = delay;
            p.pos = pos; p.vel = Vector2.zero; p.drag = 0f; p.spin = 0f; p.rot = 0f; p.phase = Random.value * 6.28f;
            p.size0 = size0; p.size1 = size1; p.alpha0 = alpha0; p.color = color;
            switch (kind)
            {
                case Kind.Glint: p.img.sprite = ModernGlow.Sparkle(); p.img.type = Image.Type.Simple; break;
                case Kind.Ring: p.img.sprite = SpriteFactory.Ring(0.032f, 0, 256); p.img.type = Image.Type.Simple; break;
                case Kind.Ghost: p.img.sprite = SpriteFactory.Circle(); p.img.type = Image.Type.Simple; break;
                case Kind.Line: p.img.sprite = ModernGlow.SoftRect(); p.img.type = Image.Type.Sliced; break;
                default: p.img.sprite = SpriteFactory.SoftCircle(); p.img.type = Image.Type.Simple; break;
            }
            p.rt.localRotation = Quaternion.identity;
            p.img.color = new Color(color.r, color.g, color.b, 0f);
            p.img.enabled = delay <= 0f;
            return p;
        }

        static Color Brighten(Color c, float toWhite) { return Color.Lerp(c, Color.white, toWhite); }

        /// <summary>별 가루 하나 (이동 꼬리). strength가 클수록 많이, 크게</summary>
        public void Dust(Vector2 pos, Color color, float strength = 1f)
        {
            if (cell <= 0f) return;
            Vector2 jitter = new Vector2(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f)) * cell;
            var dot = Spawn(Kind.Dot, pos + jitter, Brighten(color, 0.25f), cell * Random.Range(0.32f, 0.52f) * strength, cell * 0.05f,
                Random.Range(0.50f, 0.80f), 0f, 0.75f);
            if (dot != null) { dot.vel = new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(-0.1f, 0.45f)) * cell; dot.drag = 1.6f; }
            if (Random.value < 0.75f)
            {
                var glint = Spawn(Kind.Glint, pos + jitter * 1.4f, Brighten(color, 0.55f), cell * Random.Range(0.34f, 0.62f) * strength, cell * 0.04f,
                    Random.Range(0.60f, 1.05f), 0f, 1f);
                if (glint != null)
                {
                    glint.vel = new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.0f, 0.55f)) * cell; glint.drag = 1.8f;
                    glint.spin = Random.Range(-140f, 140f);
                }
            }
        }

        /// <summary>도착 지점에서 사방으로 터지는 별빛</summary>
        public void Burst(Vector2 pos, Color color, int count, float speed, float size = 0.46f)
        {
            if (cell <= 0f) return;
            for (int i = 0; i < count; i++)
            {
                float angle = (i + Random.value * 0.8f) / count * Mathf.PI * 2f;
                float v = speed * Random.Range(0.55f, 1.15f);
                var p = Spawn(i % 3 == 0 ? Kind.Dot : Kind.Glint, pos, Brighten(color, Random.Range(0.3f, 0.7f)), cell * size * Random.Range(0.8f, 1.3f), cell * 0.03f,
                    Random.Range(0.55f, 0.95f), 0f, 1f);
                if (p == null) return;
                p.vel = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * v * cell;
                p.drag = 2.4f; p.spin = Random.Range(-200f, 200f);
            }
        }

        /// <summary>퍼져 나가는 고리. fromCells, toCells = 지름(칸 수)</summary>
        public void Ring(Vector2 pos, Color color, float fromCells, float toCells, float life, float delay = 0f, float alpha = 0.9f)
        {
            if (cell <= 0f) return;
            Spawn(Kind.Ring, pos, color, cell * fromCells, cell * toCells, life, delay, alpha);
        }

        /// <summary>지나간 자리에 남는 희미한 원 (되감기 잔상)</summary>
        public void Ghost(Vector2 pos, Color color, float sizeCells, float life)
        {
            if (cell <= 0f) return;
            Spawn(Kind.Ghost, pos, color, cell * sizeCells, cell * sizeCells, life, 0f, 0.5f);
        }

        /// <summary>두 점을 잇는 빛 자국 (지나간 길에 남는다)</summary>
        public void Streak(Vector2 a, Vector2 b, Color color, float widthCells, float life, float alpha = 0.85f)
        {
            if (cell <= 0f) return;
            var p = Spawn(Kind.Line, a, color, 0f, 0f, life, 0f, alpha);
            if (p == null) return;
            p.pos2 = b; p.width = cell * widthCells;
        }

        /// <summary>붙임줄 곡선을 새로 시작한다. 남는 슬롯이 없으면 null</summary>
        public Arc NewArc(Vector2 a, Vector2 b, Color color)
        {
            foreach (var arc in arcs)
            {
                if (arc.active) continue;
                arc.active = true; arc.released = -1f; arc.Reveal = 0f;
                arc.a = a; arc.b = b; arc.color = color;
                Vector2 d = b - a;
                Vector2 n = new Vector2(-d.y, d.x).normalized;
                if (n.y < 0f) n = -n;
                if (Mathf.Abs(n.y) < 0.2f) n = Vector2.right;      // 세로로 뛸 때는 옆으로 부푼다
                arc.normal = n;
                arc.bulge = cell * 0.62f;                          // 건너뛰는 몸의 높이(0.62칸)와 같은 곡선
                arc.width = cell * 0.075f;
                return arc;
            }
            return null;
        }

        /// <summary>도돌이표 고무줄: 복귀 지점 a에서 지금 위치 b까지. on=false면 사라진다.</summary>
        public void SetTether(bool on, Vector2 a, Vector2 b, Color color)
        {
            tetherOn = on;
            if (on) { tetherA = a; tetherB = b; tetherColor = color; }
        }

        public void Clear()
        {
            foreach (var p in particles) { p.active = false; p.img.enabled = false; }
            foreach (var arc in arcs) { arc.active = false; arc.curve.Hide(); }
            tether.Hide(); tetherAlpha = 0f; tetherOn = false;
            tetherGlowA.enabled = tetherGlowB.enabled = false;
        }

        // ---------------- 매 프레임 ----------------

        public void Update(float dt)
        {
            for (int i = 0; i < particles.Count; i++)
            {
                var p = particles[i];
                if (!p.active) continue;
                if (p.delay > 0f) { p.delay -= dt; p.img.enabled = p.delay <= 0f; if (p.delay > 0f) continue; }
                p.age += dt;
                float k = p.age / p.life;
                if (k >= 1f)
                {
                    p.active = false; p.img.enabled = false; continue;
                }
                UpdateParticle(p, k, dt);
            }
            for (int i = 0; i < arcs.Length; i++) UpdateArc(arcs[i], dt);
            UpdateTether(dt);
        }

        void UpdateParticle(Particle p, float k, float dt)
        {
            float size = Mathf.Lerp(p.size0, p.size1, k);
            float alpha;
            switch (p.kind)
            {
                case Kind.Ring:
                    size = Mathf.Lerp(p.size0, p.size1, 1f - Mathf.Pow(1f - k, 3f));
                    alpha = p.alpha0 * (1f - k) * (1f - k);
                    break;
                case Kind.Ghost:
                    size = p.size0 * (1f + 0.35f * k);
                    alpha = p.alpha0 * (1f - k) * (1f - k);
                    break;
                case Kind.Line:
                {
                    Vector2 d = p.pos2 - p.pos;
                    p.rt.anchoredPosition = (p.pos + p.pos2) * 0.5f;
                    float w = p.width * (1.5f - 0.9f * k);
                    p.rt.sizeDelta = new Vector2(d.magnitude + w * 1.4f, w * 2.4f);
                    p.rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                    p.img.color = new Color(p.color.r, p.color.g, p.color.b, p.alpha0 * Mathf.Pow(1f - k, 1.5f));
                    return;
                }
                default:
                    p.pos += p.vel * dt;
                    if (p.drag > 0f) p.vel *= Mathf.Exp(-p.drag * dt);
                    alpha = p.alpha0 * Mathf.Pow(1f - k, 1.6f);
                    if (p.kind == Kind.Glint)
                    {
                        alpha *= 0.65f + 0.35f * Mathf.Sin(p.age * 30f + p.phase);
                        p.rot += p.spin * dt;
                        p.rt.localRotation = Quaternion.Euler(0f, 0f, p.rot);
                    }
                    break;
            }
            p.rt.anchoredPosition = p.pos;
            p.rt.sizeDelta = Vector2.one * Mathf.Max(0f, size);
            p.img.color = new Color(p.color.r, p.color.g, p.color.b, Mathf.Clamp01(alpha));
        }

        void UpdateArc(Arc arc, float dt)
        {
            if (!arc.active) return;
            float alpha = 0.95f;
            if (arc.released >= 0f)
            {
                arc.released += dt;
                float k = arc.released / ArcLinger;
                if (k >= 1f) { arc.active = false; arc.curve.Hide(); return; }
                alpha *= (1f - k) * (1f - k);
            }
            float reveal = arc.released >= 0f ? 1f : Mathf.Clamp01(arc.Reveal);
            arc.curve.Draw(arc.a, arc.b, arc.normal, arc.bulge, 0f, 1f, 0f, arc.width, 0.25f, reveal,
                new Color(arc.color.r, arc.color.g, arc.color.b, alpha));
        }

        void UpdateTether(float dt)
        {
            tetherAlpha = Mathf.MoveTowards(tetherAlpha, tetherOn ? 1f : 0f, dt * (tetherOn ? 4f : 7f));
            tetherClock += dt;
            if (tetherAlpha <= 0.003f || cell <= 0f)
            {
                tether.Hide();
                tetherGlowA.enabled = tetherGlowB.enabled = false;
                return;
            }
            Vector2 a = tetherA, b = tetherB;
            float dist = (b - a).magnitude;
            float tension = Mathf.Clamp01(dist / (cell * 5f));              // 멀어질수록 팽팽
            float slack = 1f - Mathf.Clamp01(dist / (cell * 3.2f));         // 가까우면 늘어진다
            Vector2 d = b - a;
            Vector2 n = d.sqrMagnitude > 1e-3f ? new Vector2(-d.y, d.x).normalized : Vector2.up;
            if (n.y < 0f) n = -n;
            float bulge = -cell * 0.38f * slack * (0.75f + 0.25f * Mathf.Sin(tetherClock * 2.4f));        // 아래로 처진다
            float wobble = cell * Mathf.Lerp(0.05f, 0.012f, tension) * (0.7f + 0.3f * Mathf.Sin(tetherClock * 7f));
            Color c = Color.Lerp(tetherColor, Color.white, tension * 0.55f);
            float width = cell * Mathf.Lerp(0.06f, 0.11f, tension);
            c.a = tetherAlpha * Mathf.Lerp(0.55f, 0.95f, tension);
            tether.Draw(a, b, n, bulge, wobble, Mathf.Lerp(1.2f, 2.5f, tension), tetherClock * 9f, width, 0.55f, 1f, c);

            // 양 끝에 빛무리 (복귀 지점은 고정, 몸 쪽은 따라다닌다)
            float glow = cell * Mathf.Lerp(0.55f, 0.85f, tension);
            var ca = new Color(tetherColor.r, tetherColor.g, tetherColor.b, tetherAlpha * 0.35f);
            tetherGlowA.enabled = tetherGlowB.enabled = true;
            tetherGlowA.rectTransform.anchoredPosition = a; tetherGlowA.rectTransform.sizeDelta = Vector2.one * glow; tetherGlowA.color = ca;
            tetherGlowB.rectTransform.anchoredPosition = b; tetherGlowB.rectTransform.sizeDelta = Vector2.one * glow * 0.8f; tetherGlowB.color = ca;
        }

        static void PlaceSegment(RectTransform rt, Vector2 p, Vector2 q, float width, float overlap)
        {
            Vector2 d = q - p;
            rt.anchoredPosition = (p + q) * 0.5f;
            rt.sizeDelta = new Vector2(d.magnitude + overlap, width);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
    }
}
