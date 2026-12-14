using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// BackgroundView의 모던 UI 부분: 몽환적인 밤하늘.
    ///  - 안개빛: 크고 부드러운 빛 덩어리들이 아주 천천히 흐른다. 맵 뒤에는 따뜻한 빛이 번져 나온다.
    ///  - 별: 깊이가 다른 세 겹(멀수록 작고 느림)이 천천히 떠다니고, 둘레로 빛이 번진다. 맵 자리에는 놓지 않는다.
    ///  - 별똥별: 가끔 하늘을 가로질러 지나간다.
    ///  - 비네팅: 화면 가장자리를 어둡게 눌러 시선을 가운데 맵으로 모은다.
    ///  - 별 모으기(Gather): 별 개수 숫자와 버튼 아이콘은 새 파티클이 아니라 "배경에 떠 있던 별"을 가까운 것부터 끌어와서 만든다.
    ///    모이는 동안 배경이 어두워지고 나머지 별은 흐려지며, 글씨 뒤에만 따뜻한 빛이 켜진다. 흩어질 때는 원래 떠다니던 자리로 돌아간다.
    /// 세기는 테마의 atmosphere(안개·비네팅), motion(움직임 속도), glowStrength(별빛 번짐)로 조절합니다.
    /// </summary>
    public partial class BackgroundView
    {
        internal enum StarState { Free, Moving, Held, Returning }

        /// <summary>배경에 떠 있는 점 수 (악기별 효과의 피아노 반짝임이 점 하나를 골라 그 위에 빛을 얹는다)</summary>
        public int DotCount { get { return dust.Count; } }
        /// <summary>i번째 점. 모여서 글씨·아이콘이 된 점은 null</summary>
        public RectTransform FreeDustAt(int i) { return dust[i].state == StarState.Free ? dust[i].core.rectTransform : null; }

        internal sealed class Dust
        {
            public Image halo, core;
            public float x0, y0, vx, vy, depth, baseAlpha, speed, phase, size;
            // 별 모으기
            public StarState state;
            public Vector2 cur, from, to;           // 지금 위치 / 이동 시작 위치 / 도착 위치 (정규화 좌표: 왼쪽 아래 (0,0))
            public float clock, delay, dur, arc, amount;
            public float px, py;                    // 가장 최근 떠다니는 위치 (1920x1080 기준, 위에서 아래로)
        }

        /// <summary>한 번에 모이는 별 묶음 하나 (숫자 하나, 아이콘 하나)</summary>
        public sealed class StarGroup
        {
            internal readonly List<Dust> dots = new List<Dust>();
            internal Vector2 center;
            internal float autoRelease = -1f;
            /// <summary>아직 흩어지기 전이면 true</summary>
            public bool IsAlive { get; internal set; }
        }

        sealed class Haze
        {
            public Image img;
            public Vector2 anchor;
            public float baseAlpha, phase, speed;
        }

        readonly List<Dust> dust = new List<Dust>();
        readonly List<Haze> haze = new List<Haze>();
        readonly List<StarGroup> starGroups = new List<StarGroup>();
        RectTransform layerRt;
        Image dimOverlay, vignette, streak, streakHead;
        float dim, streakStart = -1f, nextStreak;
        Vector2 streakFrom, streakDir;

        const int DustCount = 420;
        /// <summary>켜면 맵 자리에도 별을 같은 밀도로 깐다 (유리 맵처럼 맵 뒤 배경이 비쳐 보이는 화면). Build 전에 정한다.</summary>
        public static bool StarsBehindMap;
        /// <summary>켜고 Build 하면 배경 별가루를 둥근 점 대신 직사각형 조각으로 그린다 (스토리 컷신의 조각과 같은 모양). Build 직후 끈다.</summary>
        public static bool RectDust;
        bool rectDust;
        bool behindMap;
        const float StreakDuration = 1.0f;
        const float MapHalf = 486f;           // 가운데 맵(900) + 박 테두리가 차지하는 반 변 (1920x1080 기준)
        const float GatheredSize = 3.6f;      // 모였을 때 별 하나의 크기: 작을수록 글씨의 점이 촘촘해져 또렷하게 읽힌다

        static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        void BuildModern(RectTransform layer)
        {
            layerRt = layer;

            if (theme.cleanSpace)
            {
                // 1') 깔끔한 우주: 안개 대신 깊이감만 주는 세로 그라데이션 (위쪽은 짙은 남색, 아래쪽은 거의 검정)
                var depthImg = UiFactory.Img("DepthGradient", layer, DepthGradient(theme.background), Color.white);
                UiFactory.Stretch(depthImg.rectTransform);
            }
            else
            {
                // 1) 안개빛: 갈색(맵 색)과 복숭아(테두리 색)의 아주 옅은 빛 덩어리
                AddHaze(layer, new Vector2(0.14f, 0.80f), 1250f, theme.mapBase, 0.34f, 1.0f);
                AddHaze(layer, new Vector2(0.88f, 0.22f), 1350f, theme.mapBase, 0.30f, 0.8f);
                AddHaze(layer, new Vector2(0.82f, 0.86f), 850f, theme.ringColor, 0.06f, 1.2f);
                AddHaze(layer, new Vector2(0.10f, 0.16f), 750f, theme.ringColor, 0.05f, 0.9f);
                AddHaze(layer, new Vector2(0.5f, 0.5f), 1500f, theme.ringColor, 0.075f, 0.6f);   // 맵 뒤에서 번져 나오는 따뜻한 빛
            }

            // 2) 별을 모을 때 배경을 어둡게 누르는 막
            dimOverlay = UiFactory.Img("Dim", layer, null, WithAlpha(theme.background, 0f));
            UiFactory.Stretch(dimOverlay.rectTransform);

            // 3) 별: 깊이 세 겹 (0.35 = 멀리, 1 = 가까이)
            behindMap = StarsBehindMap;
            rectDust = RectDust;
            // 맵 자리까지 깔 때는 화면 전체에 같은 밀도가 되도록 개수를 늘린다 (맵 밖 넓이 : 화면 넓이)
            float outside = 1920f * 1080f - (MapHalf * 2f) * (MapHalf * 2f);
            int baseCount = theme.cleanSpace ? 170 : DustCount;
            int count = behindMap ? Mathf.RoundToInt(baseCount * (1920f * 1080f) / outside) : baseCount;
            int made = 0;
            for (int i = 0; i < 8000 && made < count; i++)
            {
                float x = 16f + Hash(i, 31f) * 1888f;
                float y = 16f + Hash(i, 32f) * 1048f;
                if (!behindMap && Mathf.Abs(x - 960f) < MapHalf && Mathf.Abs(y - 540f) < MapHalf) continue;

                float layerPick = Hash(i, 37f);
                float depth = layerPick < 0.5f ? 0.35f : layerPick < 0.82f ? 0.65f : 1f;
                float size = (theme.cleanSpace ? Mathf.Lerp(1.3f, 3.8f, depth) : Mathf.Lerp(1.8f, 5.6f, depth)) * (0.8f + 0.4f * Hash(i, 33f));
                var halo = UiFactory.Img("DustHalo", layer, SpriteFactory.SoftCircle(), theme.dustColor);
                halo.rectTransform.sizeDelta = Vector2.one * size * 3.8f;
                if (rectDust) halo.enabled = false;                       // 직사각형 조각은 번짐 없이 또렷하게
                var core = UiFactory.Img("Dust", layer, rectDust ? null : SpriteFactory.Circle(), theme.dustColor);
                core.rectTransform.sizeDelta = rectDust ? new Vector2(size * 1.5f, size) : Vector2.one * size;
                dust.Add(new Dust
                {
                    halo = halo,
                    core = core,
                    x0 = x,
                    y0 = y,
                    vx = (Hash(i, 38f) - 0.3f) * 5f * depth,          // 아주 느리게 오른쪽 위로 흘러감
                    vy = -(2f + 7f * depth) * (0.6f + 0.8f * Hash(i, 39f)),
                    depth = depth,
                    size = size,
                    baseAlpha = Mathf.Lerp(0.30f, 0.9f, depth) * (0.6f + 0.4f * Hash(i, 34f)),
                    speed = 0.6f + Hash(i, 35f) * 1.6f,
                    phase = Hash(i, 36f) * 6.28f
                });
                made++;
            }

            // 4) 별똥별 (평소에는 숨어 있다)
            var streakColor = Color.Lerp(theme.dustColor, Color.white, 0.55f);
            streak = ModernGlow.Line(layer, "ShootingStar", streakColor);
            streak.rectTransform.sizeDelta = new Vector2(260f, 16f);
            streakHead = UiFactory.Img("ShootingStarHead", layer, SpriteFactory.SoftCircle(), streakColor);
            streakHead.rectTransform.sizeDelta = Vector2.one * 34f;
            streak.enabled = streakHead.enabled = false;
            nextStreak = Time.time + 5f;

            // 5) 비네팅: 가장 위에 덮어 가장자리를 어둡게
            vignette = UiFactory.Img("Vignette", layer, ModernGlow.Vignette(), WithAlpha(theme.background, 0.9f));
            UiFactory.Stretch(vignette.rectTransform);
        }

        static Sprite depthGradient;
        static Color depthGradientFor;

        /// <summary>위에서 아래로: 짙은 남색 → 배경색. 안개 없이 깊이감만 준다.</summary>
        public static Sprite DepthGradient(Color bg)
        {
            if (depthGradient != null && depthGradientFor == bg) return depthGradient;
            const int h = 128;
            var tex = new Texture2D(2, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var top = new Color(0.043f, 0.055f, 0.19f, 1f);
            var mid = new Color(0.02f, 0.025f, 0.09f, 1f);
            for (int y = 0; y < h; y++)
            {
                float t = y / (h - 1f);                     // 아래 0 → 위 1
                Color c = t > 0.5f ? Color.Lerp(mid, top, (t - 0.5f) / 0.5f) : Color.Lerp(bg, mid, t / 0.5f);
                tex.SetPixel(0, y, c); tex.SetPixel(1, y, c);
            }
            tex.Apply(false, true);
            depthGradient = Sprite.Create(tex, new Rect(0, 0, 2, h), new Vector2(0.5f, 0.5f), 100f);
            depthGradientFor = bg;
            return depthGradient;
        }

        void AddHaze(RectTransform layer, Vector2 anchor, float size, Color color, float alpha, float speed)
        {
            var img = UiFactory.Img("Haze", layer, SpriteFactory.SoftCircle(), WithAlpha(color, alpha));
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = anchor;
            img.rectTransform.sizeDelta = Vector2.one * size;
            haze.Add(new Haze { img = img, anchor = anchor, baseAlpha = alpha, speed = speed, phase = Hash(haze.Count, 51f) * 6.28f });
        }

        // ------------------------------------------------------------------
        // 별 모으기: 배경 별을 끌어와 글씨/아이콘을 만든다
        // ------------------------------------------------------------------

        // 캔버스 가운데 기준 좌표(위쪽이 +)를 정규화 좌표(왼쪽 아래가 (0,0))로 바꾼다.
        Vector2 ToAnchor(Vector2 centered)
        {
            var size = layerRt.rect.size;
            return new Vector2(0.5f + centered.x / Mathf.Max(1f, size.x), 0.5f + centered.y / Mathf.Max(1f, size.y));
        }

        // 지금 놀고 있는(아직 어디에도 모이지 않은) 별의 수
        int FreeDustCount()
        {
            int n = 0;
            foreach (var d in dust) if (d.state == StarState.Free) n++;
            return n;
        }

        // 점이 별보다 많으면 모양이 유지되도록 균등하게 솎는다. (별이 모자라도 글씨가 끊기지 않는다)
        static List<Vector2> Fit(List<Vector2> points, int max)
        {
            if (points.Count <= max) return points;
            var fitted = new List<Vector2>(max);
            float step = points.Count / (float)max;
            for (int i = 0; i < max; i++) fitted.Add(points[Mathf.Min(points.Count - 1, (int)(i * step))]);
            return fitted;
        }

        // target 근처에서 가장 가까운, 지금 놀고 있는 별. 맵 아래에 가려진 별도 포함해 배경의 모든 별을 쓸 수 있다.
        Dust PickDust(Vector2 targetAnchor)
        {
            Dust best = null;
            float bestDist = float.MaxValue;
            foreach (var d in dust)
            {
                if (d.state != StarState.Free) continue;
                float ax = (d.cur.x - targetAnchor.x) * 1920f, ay = (d.cur.y - targetAnchor.y) * 1080f;
                float dist = ax * ax + ay * ay;
                if (dist < bestDist) { bestDist = dist; best = d; }
            }
            return best;
        }

        void SendTo(Dust d, Vector2 targetAnchor, float delayMax, float dur)
        {
            d.from = d.cur;
            d.to = targetAnchor;
            d.state = StarState.Moving;
            d.clock = 0f;
            d.delay = Hash(d.phase * 10f, 7f) * delayMax;
            d.dur = dur * (0.85f + 0.3f * Hash(d.phase * 10f, 9f));
            d.arc = (Hash(d.phase * 10f, 11f) - 0.5f) * 0.6f;      // 곧게 날아오지 않고 휘어서 모인다
        }

        void LetGo(Dust d)
        {
            if (d.state == StarState.Free) return;
            d.from = d.cur;
            d.state = StarState.Returning;
            d.clock = 0f;
            d.delay = Hash(d.phase * 10f, 13f) * 0.3f;
            d.dur = 0.9f;
            d.arc = (Hash(d.phase * 10f, 15f) - 0.5f) * 0.6f;
        }

        /// <summary>
        /// 점 좌표들(offsets, center 기준)마다 가장 가까운 배경 별을 하나씩 데려와 모양을 만든다.
        /// holdSeconds 뒤에 저절로 흩어지고, -1이면 ReleaseStars로 직접 흩어 준다.
        /// </summary>
        public StarGroup GatherStars(List<Vector2> offsets, Vector2 center, float holdSeconds)
        {
            var g = new StarGroup { center = center, IsAlive = true };
            offsets = Fit(offsets, FreeDustCount());
            foreach (var offset in offsets)
            {
                var target = ToAnchor(center + offset);
                var d = PickDust(target);
                if (d == null) break;
                SendTo(d, target, 0.35f, 0.85f);
                g.dots.Add(d);
            }
            g.autoRelease = holdSeconds > 0f ? Time.time + holdSeconds : -1f;
            starGroups.Add(g);
            return g;
        }

        /// <summary>이미 모인 별들을 새 모양으로 옮긴다 (숫자가 바뀔 때). 모자라는 별은 더 데려오고 남는 별은 놓아 준다.</summary>
        public void RegatherStars(StarGroup g, List<Vector2> offsets, float holdSeconds)
        {
            offsets = Fit(offsets, g.dots.Count + FreeDustCount());
            for (int i = 0; i < offsets.Count; i++)
            {
                var target = ToAnchor(g.center + offsets[i]);
                if (i < g.dots.Count) SendTo(g.dots[i], target, 0.12f, 0.55f);
                else
                {
                    var d = PickDust(target);
                    if (d == null) break;
                    SendTo(d, target, 0.2f, 0.7f);
                    g.dots.Add(d);
                }
            }
            for (int i = g.dots.Count - 1; i >= offsets.Count; i--)
            {
                LetGo(g.dots[i]);
                g.dots.RemoveAt(i);
            }
            g.autoRelease = holdSeconds > 0f ? Time.time + holdSeconds : -1f;
        }

        /// <summary>모인 별들을 놓아 준다. 별들은 원래 떠다니던 자리로 돌아가고, 배경은 다시 밝아진다.</summary>
        public void ReleaseStars(StarGroup g)
        {
            if (g == null || !g.IsAlive) return;
            foreach (var d in g.dots) LetGo(d);
            g.dots.Clear();
            g.IsAlive = false;
            g.autoRelease = -1f;
        }

        // ------------------------------------------------------------------
        // 매 프레임
        // ------------------------------------------------------------------

        void UpdateModern()
        {
            float dt = Time.deltaTime;
            float glow = theme.glowStrength;
            float atmosphere = theme.atmosphere;
            float t = Time.time * theme.motion;

            foreach (var h in haze)
            {
                var offset = new Vector2(Mathf.Sin(t * 0.07f * h.speed + h.phase) * 90f, Mathf.Cos(t * 0.05f * h.speed + h.phase * 1.3f) * 60f);
                float scale = 1f + 0.05f * Mathf.Sin(t * 0.09f * h.speed + h.phase);
                h.img.rectTransform.anchoredPosition = offset;
                h.img.rectTransform.localScale = new Vector3(scale, scale, 1f);
                float a = h.baseAlpha * atmosphere;
                h.img.color = WithAlpha(h.img.color, a);
            }

            UpdateStarGroups(dt);

            foreach (var d in dust)
            {
                // 떠다니는 자리 (모이는 중이어도 계속 계산해 두어야, 흩어질 때 자연스럽게 돌아간다)
                float x = Mathf.Repeat(d.x0 + d.vx * t + Mathf.Sin(t * 0.25f + d.phase) * 10f * d.depth, 1920f);
                float y = Mathf.Repeat(d.y0 + d.vy * t, 1080f);
                d.px = x;
                d.py = y;
                var drift = new Vector2(x / 1920f, 1f - y / 1080f);

                switch (d.state)
                {
                    case StarState.Free:
                        d.cur = drift;
                        d.amount = 0f;
                        break;
                    case StarState.Moving:
                    {
                        d.clock += dt;
                        float k = Mathf.Clamp01((d.clock - d.delay) / d.dur);
                        float e = Ease(k);
                        d.cur = Curve(d.from, d.to, e, d.arc);
                        d.amount = e;
                        if (k >= 1f) d.state = StarState.Held;
                        break;
                    }
                    case StarState.Held:
                        d.cur = d.to + new Vector2(Mathf.Sin(Time.time * 1.7f + d.phase) * 0.0005f, Mathf.Cos(Time.time * 1.3f + d.phase) * 0.0008f);
                        d.amount = 1f;
                        break;
                    default:
                    {
                        d.clock += dt;
                        float k = Mathf.Clamp01((d.clock - d.delay) / d.dur);
                        float e = Ease(k);
                        d.cur = Curve(d.from, drift, e, d.arc);
                        d.amount = 1f - e;
                        if (k >= 1f) { d.state = StarState.Free; d.amount = 0f; }
                        break;
                    }
                }

                d.core.rectTransform.anchorMin = d.core.rectTransform.anchorMax = d.cur;
                d.halo.rectTransform.anchorMin = d.halo.rectTransform.anchorMax = d.cur;

                // 가운데 맵 자리를 지나갈 때는 부드럽게 사라진다. (모인 별은 맵 밖 글씨 자리라 영향 없음)
                float dx = Mathf.Max(Mathf.Abs(x - 960f) - MapHalf, 0f);
                float dy = Mathf.Max(Mathf.Abs(y - 540f) - MapHalf, 0f);
                float mapFade = behindMap ? 1f : Mathf.Lerp(Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy) / 70f), 1f, d.amount);

                float twinkle = 0.65f + 0.35f * Mathf.Sin(Time.time * d.speed + d.phase);
                float free = Mathf.Clamp01(d.baseAlpha * twinkle);
                // 다른 별들은 배경이 어두워지는 만큼 흐려지고, 모인 별은 밝게 또렷해진다.
                float dimmed = free * (1f - 0.7f * dim);
                float a = Mathf.Lerp(dimmed, 0.95f, d.amount) * mapFade;
                float coreSize = Mathf.Lerp(d.size, GatheredSize, d.amount);
                var c = theme.dustColor;
                c.a = a;
                d.core.color = c;
                d.core.rectTransform.sizeDelta = rectDust ? new Vector2(coreSize * 1.5f, coreSize) : Vector2.one * coreSize;
                // 모인 별은 작아진 만큼 빛무리를 키우고 진하게 해서, 글씨가 어둡지 않고 빛나 보이게 한다.
                // 깔끔한 우주: 먼 별은 빛무리 없이 점으로만, 가까운 별만 살짝 번진다
                float haloK = theme.cleanSpace ? Mathf.Lerp(d.depth > 0.9f ? 1f : 0.12f, 1f, d.amount) : 1f;
                c.a = Mathf.Clamp01(a * 0.38f * glow * haloK * Mathf.Lerp(1f, 1.9f, d.amount));
                d.halo.color = c;
                d.halo.rectTransform.sizeDelta = Vector2.one * (coreSize * Mathf.Lerp(3.8f, 5.2f, d.amount));
            }

            dimOverlay.color = WithAlpha(theme.background, 0.62f * dim * Mathf.Clamp01(atmosphere));
            vignette.color = WithAlpha(theme.background, 0.9f * Mathf.Clamp01(atmosphere));
            UpdateStreak();
        }

        static float Ease(float k) { return k * k * (3f - 2f * k); }

        // 시작과 끝을 곧게 잇는 대신 옆으로 휘어서 가는 곡선 (모일 때 휘감기는 느낌)
        static Vector2 Curve(Vector2 from, Vector2 to, float e, float arc)
        {
            var dir = to - from;
            var perp = new Vector2(-dir.y, dir.x);
            return Vector2.Lerp(from, to, e) + perp * (arc * Mathf.Sin(e * Mathf.PI));
        }

        void UpdateStarGroups(float dt)
        {
            bool anyAlive = false;
            for (int i = starGroups.Count - 1; i >= 0; i--)
            {
                var g = starGroups[i];
                if (g.IsAlive)
                {
                    anyAlive = true;
                    if (g.autoRelease > 0f && Time.time >= g.autoRelease) ReleaseStars(g);
                }
                if (!g.IsAlive) starGroups.RemoveAt(i);      // 흩어진 묶음은 더 챙기지 않는다 (별들은 스스로 제자리로 돌아간다)
            }
            dim = Mathf.MoveTowards(dim, anyAlive ? 1f : 0f, dt * 2.0f);
        }

        void UpdateStreak()
        {
            if (streakStart < 0f && Time.time >= nextStreak)
            {
                streakStart = Time.time;
                streakFrom = new Vector2(Mathf.Lerp(200f, 1500f, Random.value), Mathf.Lerp(40f, 380f, Random.value));
                float angle = Mathf.Lerp(18f, 34f, Random.value) * Mathf.Deg2Rad;
                streakDir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));        // 화면 기준: 오른쪽 아래로
                streak.enabled = streakHead.enabled = true;
            }
            if (streakStart < 0f) return;

            float p = (Time.time - streakStart) / StreakDuration;
            if (p >= 1f)
            {
                streak.enabled = streakHead.enabled = false;
                streakStart = -1f;
                nextStreak = Time.time + Mathf.Lerp(7f, 13f, Random.value);
                return;
            }
            Vector2 head = streakFrom + streakDir * (1100f * p);                    // 1920x1080 기준 좌표 (아래로 갈수록 y 증가)
            Vector2 tailCenter = head - streakDir * 130f;
            // 가운데 맵 위를 지날 때는 사라진다.
            float mdx = Mathf.Max(Mathf.Abs(head.x - 960f) - MapHalf, 0f);
            float mdy = Mathf.Max(Mathf.Abs(head.y - 540f) - MapHalf, 0f);
            float mapFade = behindMap ? 1f : Mathf.Clamp01(Mathf.Sqrt(mdx * mdx + mdy * mdy) / 120f);
            float alpha = Mathf.Sin(p * Mathf.PI) * 0.9f * Mathf.Clamp01(theme.atmosphere) * mapFade * (1f - 0.7f * dim);
            float angleDeg = Mathf.Atan2(-streakDir.y, streakDir.x) * Mathf.Rad2Deg;

            streak.rectTransform.anchorMin = streak.rectTransform.anchorMax = new Vector2(tailCenter.x / 1920f, 1f - tailCenter.y / 1080f);
            streak.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
            streak.color = WithAlpha(streak.color, alpha);
            streakHead.rectTransform.anchorMin = streakHead.rectTransform.anchorMax = new Vector2(head.x / 1920f, 1f - head.y / 1080f);
            streakHead.color = WithAlpha(streakHead.color, alpha);
        }
    }
}
