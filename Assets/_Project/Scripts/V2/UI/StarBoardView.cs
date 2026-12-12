using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 보드 (기존 BoardView와 별개). 주어진 영역에 맞춰 칸 크기를 정하고, 퍼즐 상태를 그립니다.
    /// 지나온 칸의 색은 그 칸에 마지막으로 들어간 시점의 예산 사용량으로 정합니다 (처음 보라 → 끝 주황).
    /// </summary>
    public sealed class StarBoardView : MonoBehaviour
    {
        StarMap map;
        StageTheme theme;
        StarArt art;   // 칸·아이템 그림 (없으면 코드로 그림)
        Sprite PlayerArt { get { return art != null ? art.player : null; } }
        RectTransform area, grid;
        StarTileView[,] tiles;
        Vector2 lastAreaSize = new Vector2(-1f, -1f);
        float cellSize;
        readonly Dictionary<int, int> lastEntry = new Dictionary<int, int>();
        readonly HashSet<Vector2Int> aimTargets = new HashSet<Vector2Int>();
        readonly HashSet<Vector2Int> aimPath = new HashSet<Vector2Int>();
        // 아이템 이동 연출: 계획(TravelPlan)을 시각마다 그린다. 퍼즐 상태는 연출이 끝난 뒤에 바뀐다.
        const int CometCount = 12;
        RectTransform travelLayer, travelPlayer, travelShine, travelGlow, landingRing;
        readonly List<RectTransform> routeLines = new List<RectTransform>();
        readonly RectTransform[] comet = new RectTransform[CometCount];
        TravelPlan travelPlan;
        double travelTime;
        int unlightDone, flashDone, pingDone;
        double fxClock;
        StarBoardFx.Arc[] planArcs;
        // 연출 효과 (별 가루, 충격파, 붙임줄, 고무줄, 별 날아가기)
        RectTransform fxLayer;
        StarBoardFx fx;
        float punchTime = -1f, punchAmp;
        bool[,] pickedBefore;
        bool renderedOnce;
        bool tetherOn;
        Vector2Int tetherCell, tetherCurrent;
        Vector2 tetherEnd;
        const float PunchDuration = 0.38f;
        // 정방형 맵 모양: 지나갈 수 있는 칸은 틴팅된 유리, 벽은 빈 공간(뒤 배경이 그대로 보임).
        // 유리 칸의 경계에만 빛나는 선을 긋고, 유리와 빈 공간이 만나는 테두리는 더 밝고 굵게 그린다.
        bool square;
        readonly List<SquareLine> squareLines = new List<SquareLine>();
        sealed class SquareLine { public UnityEngine.UI.Image core, glow; public bool vertical, edge; public int x, y; public float fade = 1f, shown = 1f, target = 1f; public Color coreColor, glowColor; }
        // 지나온 길: 깨진 칸 가운데를 순서대로 잇는 별자리 선과 점. 되감기 때는 최근 쪽부터 거꾸로 걷힌다.
        RectTransform constLayer;
        readonly List<UnityEngine.UI.Image> constLines = new List<UnityEngine.UI.Image>(), constGlows = new List<UnityEngine.UI.Image>();
        readonly List<UnityEngine.UI.Image> constDots = new List<UnityEngine.UI.Image>(), constHalos = new List<UnityEngine.UI.Image>();
        readonly List<Vector2Int> pathCells = new List<Vector2Int>();
        readonly Dictionary<Vector2Int, Color> pathColors = new Dictionary<Vector2Int, Color>();
        int constShown;
        bool glassDirty;
        // 캐릭터 둘레의 빛과 박마다 퍼지는 고리 (1차 모던 화면과 같은 연출). 칸 뒤에 그려져 캐릭터 몸을 가리지 않는다.
        UnityEngine.UI.Image playerGlow, playerRing;
        Vector2 playerPos; bool playerPlaced;
        Vector2Int playerCell;
        /// <summary>박마다 1에서 0으로 줄어드는 값을 주는 곳 (반주가 재생 중일 때). 비어 있으면 박동 없이 그린다.</summary>
        public System.Func<float> PulseSource;
        /// <summary>격자 박(조각이 시작될 수 있는 박)에서만 1에서 0으로 줄어드는 값. 비어 있으면 0</summary>
        public System.Func<float> AccentSource;
        /// <summary>박자 가이드 설정. 있으면(켜져 있으면) 캐릭터가 매 박 살짝, 격자 박에 조금 더 커지고 고리가 퍼짐. 없으면 기존 박 표시</summary>
        public BeatGuide Guide;

        public bool Traveling { get { return travelPlan != null; } }

        /// <summary>
        /// 값이 있으면 캐릭터가 칸 위가 아니라 이 자리(격자 좌표, 왼쪽 위가 원점)로 간다.
        /// 튜토리얼에서 본 스테이지로 이어질 때, 맵 밖 다리 위를 지나가는 데 쓴다.
        /// </summary>
        public Vector2? PlayerOverride;
        /// <summary>캐릭터의 지금 자리 (격자 좌표, 왼쪽 위가 원점)</summary>
        public Vector2 PlayerLocalPos { get { return playerPos; } }
        /// <summary>칸 한 변 길이 (격자 좌표 기준)</summary>
        public float CellSize { get { return cellSize; } }
        /// <summary>캐릭터(빛 구슬)와 둘레 빛의 크기 배율. 칸 크기가 다른 맵으로 이어질 때 부드럽게 맞추는 데 쓴다</summary>
        public float OrbScale = 1f;

        sealed class RiseItem { public RectTransform rt; public CanvasGroup group; public System.Func<Vector2> home; public float start; }

        /// <summary>
        /// 시작 칸(keep)과 캐릭터만 그대로 두고, 나머지 칸과 칸 사이 선이 아래에서 위로 떠오르며 나타난다.
        /// 시작 칸에서 먼 칸일수록 조금 늦게 올라온다. 보드를 만든 직후에 부른다.
        /// </summary>
        public void PlayRise(Vector2Int keep, float delay = 0.35f, float duration = 0.95f, float rise = 150f)
        {
            if (cellSize <= 0f) return;
            var items = new List<RiseItem>();
            // 자리는 값으로 기억하지 않고 매번 다시 계산한다: 보드를 만든 첫 프레임에는 화면 배율이 아직 적용되기 전이라,
            // 게임 창이 1080 보다 작거나 크면(윈도우에서 흔함) 다음 프레임에 칸 크기가 바뀐다
            void Add(RectTransform rt, System.Func<Vector2> home, float dist)
            {
                var g = rt.GetComponent<CanvasGroup>();
                if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
                items.Add(new RiseItem { rt = rt, group = g, home = home, start = delay + dist * 0.05f });
            }
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if ((x == keep.x && y == keep.y) || !tiles[x, y].gameObject.activeSelf) continue;
                    var at = new Vector2Int(x, y);
                    Add(tiles[x, y].Rect, () => CellCenter(at), Mathf.Abs(x - keep.x) + Mathf.Abs(y - keep.y));
                }
            foreach (var l in squareLines)
            {
                // 시작 칸을 두른 네 줄은 시작 칸과 함께 처음부터 보인다
                bool around = l.vertical ? (l.y == keep.y && (l.x == keep.x || l.x == keep.x + 1))
                                         : (l.x == keep.x && (l.y == keep.y || l.y == keep.y + 1));
                if (around) continue;
                float d = (LineCenter(l) - CellPos(keep)).magnitude / cellSize;
                var line = l;
                Add(l.core.rectTransform, () => LineCenter(line), d); Add(l.glow.rectTransform, () => LineCenter(line), d);
            }
            StartCoroutine(RiseRoutine(items, duration, rise));
        }

        /// <summary>캐릭터(빛 구슬)만 남기고 모든 칸·선·지나온 길이 아래로 가라앉으며 사라진다 (튜토리얼에서 본 스테이지로 이어질 때)</summary>
        public void PlaySink(float duration = 0.6f, float drop = 150f)
        {
            if (cellSize <= 0f) return;
            var items = new List<RiseItem>();
            void Add(RectTransform rt, System.Func<Vector2> home, float delay)
            {
                var g = rt.GetComponent<CanvasGroup>();
                if (g == null) g = rt.gameObject.AddComponent<CanvasGroup>();
                items.Add(new RiseItem { rt = rt, group = g, home = home, start = delay });
            }
            Vector2 from = playerPos;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    if (!tiles[x, y].gameObject.activeSelf) continue;
                    var at = new Vector2Int(x, y);
                    Add(tiles[x, y].Rect, () => CellCenter(at), (CellPos(at) - from).magnitude / cellSize * 0.04f);
                }
            foreach (var l in squareLines)
            {
                float d = (LineCenter(l) - from).magnitude / cellSize * 0.04f;
                var line = l;
                Add(l.core.rectTransform, () => LineCenter(line), d); Add(l.glow.rectTransform, () => LineCenter(line), d);
            }
            if (constLayer != null) Add(constLayer, () => Vector2.zero, 0f);
            StartCoroutine(SinkRoutine(items, duration, drop));
        }

        System.Collections.IEnumerator SinkRoutine(List<RiseItem> items, float duration, float drop)
        {
            float t = 0f, last = 0f;
            foreach (var it in items) last = Mathf.Max(last, it.start);
            while (t < last + duration)
            {
                t += Time.deltaTime;
                foreach (var it in items)
                {
                    float k = Mathf.Clamp01((t - it.start) / duration);
                    float e = k * k;
                    it.group.alpha = 1f - k;
                    it.rt.anchoredPosition = it.home() + new Vector2(0f, -drop * e);
                }
                yield return null;
            }
            foreach (var it in items) it.group.alpha = 0f;
        }

        System.Collections.IEnumerator RiseRoutine(List<RiseItem> items, float duration, float rise)
        {
            foreach (var it in items) { it.group.alpha = 0f; it.rt.anchoredPosition = it.home() + new Vector2(0f, -rise); }
            float t = 0f, last = 0f;
            foreach (var it in items) last = Mathf.Max(last, it.start);
            while (t < last + duration)
            {
                t += Time.deltaTime;
                foreach (var it in items)
                {
                    float k = Mathf.Clamp01((t - it.start) / duration);
                    float e = 1f - Mathf.Pow(1f - k, 3f);
                    it.group.alpha = e;
                    it.rt.anchoredPosition = it.home() + new Vector2(0f, -rise * (1f - e));
                }
                yield return null;
            }
            foreach (var it in items) { it.group.alpha = 1f; it.rt.anchoredPosition = it.home(); }
        }

        /// <summary>격자 좌표의 이 자리에 이미 유리 칸이 있는지 (다리 칸이 맵 칸과 겹치지 않게 할 때 씀)</summary>
        public bool HasGlassAtLocal(Vector2 p)
        {
            if (cellSize <= 0f) return false;
            int x = Mathf.FloorToInt(p.x / cellSize), y = Mathf.FloorToInt(-p.y / cellSize);
            return IsGlass(x, y);
        }

        /// <summary>칸이 그려지는 사각형 (모던 HUD가 테두리와 좌우 자리를 맞출 때 씀)</summary>
        public RectTransform GridRect { get { return grid; } }

        public static StarBoardView Create(RectTransform area, StarMap map, StageTheme theme, StarArt art = null, bool squareGrid = false)
        {
            var view = area.gameObject.AddComponent<StarBoardView>();
            view.square = squareGrid;
            view.Build(area, map, theme, art);
            return view;
        }

        void Build(RectTransform areaRect, StarMap m, StageTheme t, StarArt a)
        {
            area = areaRect; map = m; theme = t; art = a;
            grid = UiFactory.Rect("Grid", area);
            grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(0.5f, 0.5f);
            if (square) BuildSquareBack();
            tiles = new StarTileView[map.Width, map.Height];
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var kind = map.KindAt(x, y);
                    tiles[x, y] = StarTileView.Create(grid, "Tile_" + x + "_" + y, kind, theme, art, square);
                    if (kind == CellKind.Void) tiles[x, y].gameObject.SetActive(false);
                }
            if (square) ApplyGlassLight();
            pickedBefore = new bool[map.Width, map.Height];
            BuildTravelLayer();
            if (square) BuildOrb();
            Relayout();
        }

        static Color Alpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        bool IsGlass(int x, int y) { return map.InBounds(x, y) && map.IsWalkable(map.Index(x, y)); }

        void BuildSquareBack()
        {
            // 세로 경계: x번째 세로선의 y번째 칸 높이 구간 / 가로 경계: y번째 가로선의 x번째 칸 폭 구간
            for (int x = 0; x <= map.Width; x++)
                for (int y = 0; y < map.Height; y++)
                {
                    bool a = IsGlass(x - 1, y), b = IsGlass(x, y);
                    if (a || b) AddSquareLine(true, x, y, !(a && b));
                }
            for (int y = 0; y <= map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    bool a = IsGlass(x, y - 1), b = IsGlass(x, y);
                    if (a || b) AddSquareLine(false, x, y, !(a && b));
                }
            constLayer = UiFactory.Rect("Constellation", grid);
            UiFactory.Stretch(constLayer);
            playerGlow = UiFactory.Img("PlayerGlow", grid, SpriteFactory.SoftCircle(), Alpha(theme.ringColor, 0.3f));
            playerRing = UiFactory.Img("BeatRing", grid, SpriteFactory.Ring(0.045f), theme.ringColor);
            foreach (var img in new[] { playerGlow, playerRing })
            {
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.raycastTarget = false;
            }
        }

        // 맵 전체를 덮는 한 장의 반사광: 왼쪽 위 바깥의 광원 하나에서 오는 빛, 유리 면을 가로지르는 대각선 반사 띠 두 줄,
        // 아주 옅은 얼룩(유리 두께 차이). 칸마다 자기 자리 조각만 보여 주므로 같은 타일이 반복되는 느낌이 사라진다.
        void ApplyGlassLight()
        {
            const int Per = 24;
            int tw = map.Width * Per, th = map.Height * Per;
            float aspect = map.Width / (float)map.Height;
            var px = new Color32[tw * th];
            for (int j = 0; j < th; j++)
                for (int i = 0; i < tw; i++)
                {
                    float u = (i + 0.5f) / tw, v = (j + 0.5f) / th;          // v: 아래 0 → 위 1
                    float lx = (u + 0.08f) * aspect, ly = (v - 1.18f);         // 광원: 왼쪽 위 바깥
                    float light = Mathf.Exp(-(lx * lx + ly * ly) / 1.6f);
                    float s = u * aspect * 0.55f + (1f - v);                    // 왼쪽 위 → 오른쪽 아래로 흐르는 대각선 좌표
                    float band = 0.45f * Mathf.Exp(-Mathf.Pow((s - 0.95f) / 0.10f, 2f)) + 0.30f * Mathf.Exp(-Mathf.Pow((s - 1.30f) / 0.035f, 2f));
                    bool clean = theme.cleanSpace;
                    // 깔끔한 우주: 얼룩(뿌연 느낌)을 없애고 은은한 광원 + 얇은 대각선 반사만 남긴다
                    float mottle = clean ? 0f : (Mathf.PerlinNoise(u * aspect * 2.3f + 11.7f, v * 2.3f + 3.1f) - 0.5f) * 0.25f;
                    float a = clean
                        ? Mathf.Clamp01(light * 0.40f + band * (0.25f + 0.5f * light) + 0.02f)
                        : Mathf.Clamp01(light * 0.85f + band * (0.4f + 0.6f * light) + mottle + 0.08f);
                    px[j * tw + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            var tex = new Texture2D(tw, th, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            tex.SetPixels32(px);
            tex.Apply(false, true);
            var tint = theme.cleanSpace ? new Color(0.80f, 0.82f, 1f, 0.07f) : new Color(1f, 0.95f, 0.85f, 0.10f);
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    tiles[x, y].SetSheen(tex, new Rect(x / (float)map.Width, 1f - (y + 1f) / map.Height, 1f / map.Width, 1f / map.Height), tint);
        }

        Vector2 LineCenter(SquareLine l)
        {
            return l.vertical ? new Vector2(l.x * cellSize, -(l.y + 0.5f) * cellSize) : new Vector2((l.x + 0.5f) * cellSize, -l.y * cellSize);
        }

        // 정방형 맵의 움직이는 연출: 캐릭터 빛·박 고리, 캐릭터 가까운 유리 경계선이 밝아짐
        void UpdateSquare(float dt)
        {
            if (cellSize <= 0f) return;
            float pulse = PulseSource != null ? PulseSource() : 0f;
            StarTileView.Pulse = pulse;
            // 별자리 점은 박마다 살짝 반짝인다
            for (int i = 0; i < constShown && i < constDots.Count; i++)
            {
                float s = 1f + 0.35f * pulse + 0.08f * Mathf.Sin(Time.time * 2.3f + i * 1.7f);
                constDots[i].rectTransform.localScale = new Vector3(s, s, 1f);
            }
            float g = theme.glowStrength;
            Vector2 target = PlayerOverride ?? (travelPlan != null ? CellPos(travelPlan.PoseAt(travelTime).Cell) : CellPos(playerCell));
            if (!playerPlaced) { playerPos = target; playerPlaced = true; }
            playerPos = Vector2.Lerp(playerPos, target, 1f - Mathf.Exp(-dt * 20f));
            var glowRt = playerGlow.rectTransform; var ringRt = playerRing.rectTransform;
            glowRt.anchoredPosition = playerPos; ringRt.anchoredPosition = playerPos;
            glowRt.sizeDelta = Vector2.one * cellSize * OrbScale * (theme.cleanSpace ? 2.1f : 3.4f);
            ringRt.sizeDelta = Vector2.one * cellSize * OrbScale * 0.62f;
            float ringScale = 1f + (1f - pulse) * 0.9f;
            ringRt.localScale = new Vector3(ringScale, ringScale, 1f);
            playerRing.color = Alpha(theme.ringColor, orbLayer != null ? 0f : pulse * 0.7f);
            // 빛 구슬일 때: 유리 아래로 번지는 빛도 구슬과 같은 차가운 흰빛
            playerGlow.color = orbLayer != null ? Alpha(OrbColor, (0.10f + 0.10f * pulse) * g) : Alpha(theme.ringColor, (0.22f + 0.20f * pulse) * g);
            UpdateOrb(dt, pulse);
            foreach (var l in squareLines)
            {
                // 깨진 칸 둘레 선은 유리와 함께 스러지고, 복구되면 다시 켜진다
                l.shown = Mathf.MoveTowards(l.shown, l.target, dt * 5f);
                bool on = l.shown > 0.001f;
                if (l.core.enabled != on) { l.core.enabled = on; l.glow.enabled = on; }
                if (!on) continue;
                // 캐릭터 둘레로 빛이 고인 웅덩이처럼, 가까운 경계선일수록 환하게
                float d = Vector2.Distance(playerPos, LineCenter(l));
                float boost = Mathf.Exp(-Mathf.Pow(d / (cellSize * 1.8f), 2f));
                float k = (l.edge ? 1f + 0.3f * boost + 0.1f * pulse : l.fade * (0.65f + 0.7f * boost)) * l.shown;
                l.core.color = Alpha(l.coreColor, l.coreColor.a * k);
                l.glow.color = Alpha(l.glowColor, l.glowColor.a * k * g * (0.8f + 0.8f * boost));
            }
        }

        void AddSquareLine(bool vertical, int x, int y, bool edge)
        {
            var l = new SquareLine { vertical = vertical, x = x, y = y };
            StyleLine(l, edge);
            l.glow = ModernGlow.Line(grid, "GridGlow", l.glowColor);
            l.core = UiFactory.Img("GridLine", grid, null, l.coreColor);
            foreach (var img in new[] { l.glow, l.core })
            {
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.raycastTarget = false;
            }
            squareLines.Add(l);
        }

        // 유리 안쪽 이음매는 옅게, 유리와 빈 공간(벽·깨진 칸)이 만나는 테두리는 또렷하게 (한 장의 유리판처럼 보이도록)
        void StyleLine(SquareLine l, bool edge)
        {
            l.edge = edge;
            l.glowColor = Alpha(theme.mapLine, theme.mapLine.a * (edge ? 0.9f : 0.3f));
            l.coreColor = Alpha(Color.Lerp(theme.mapLine, Color.white, 0.25f), edge ? 0.75f : theme.mapLine.a * 0.55f);
        }

        void PlaceLine(SquareLine l)
        {
            int w = map.Width, h = map.Height;
            float away = l.vertical ? Mathf.Abs(l.x - w * 0.5f) / (w * 0.5f) : Mathf.Abs(l.y - h * 0.5f) / (h * 0.5f);
            l.fade = l.edge ? 1f : 1f - 0.5f * away;
            float core = l.edge ? 3f : 1.5f;
            Vector2 coreSize = l.vertical ? new Vector2(core, cellSize + core) : new Vector2(cellSize + core, core);
            Vector2 center = LineCenter(l);
            l.core.rectTransform.anchoredPosition = center; l.core.rectTransform.sizeDelta = coreSize;
            l.glow.rectTransform.anchoredPosition = center; l.glow.rectTransform.sizeDelta = coreSize + Vector2.one * cellSize * 0.32f;
        }

        // 칸의 유리 상태가 바뀐 뒤: 경계선을 다시 정하고(깨진 칸 둘레는 사라지거나 테두리가 됨) 별자리 선을 다시 그린다
        void RefreshGlass()
        {
            foreach (var l in squareLines)
            {
                bool a = l.vertical ? GlassAt(l.x - 1, l.y) : GlassAt(l.x, l.y - 1);
                bool b = GlassAt(l.x, l.y);
                l.target = a || b ? 1f : 0f;
                bool edge = a != b;
                if ((a || b) && edge != l.edge) { StyleLine(l, edge); if (cellSize > 0f) PlaceLine(l); }
            }
            DrawConstellation();
        }

        bool GlassAt(int x, int y) { return map.InBounds(x, y) && tiles[x, y].IsGlass; }

        UnityEngine.UI.Image ConstImage(List<UnityEngine.UI.Image> pool, int i, string name, Sprite sprite, UnityEngine.UI.Image.Type type = UnityEngine.UI.Image.Type.Simple)
        {
            while (pool.Count <= i)
            {
                var img = UiFactory.Img(name, constLayer, sprite, Color.clear, type);
                img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                pool.Add(img);
            }
            pool[i].gameObject.SetActive(true);
            return pool[i];
        }

        void DrawConstellation()
        {
            if (constLayer == null || cellSize <= 0f) return;
            var pts = new List<Vector2Int>();
            foreach (var c in pathCells) if (!tiles[c.x, c.y].Rewound) pts.Add(c);
            int segs = Mathf.Max(0, pts.Count - 1);
            for (int i = 0; i < segs; i++)
            {
                Vector2 a = CellPos(pts[i]), b = CellPos(pts[i + 1]);
                Color col; if (!pathColors.TryGetValue(pts[i + 1], out col)) col = theme.ringColor;
                var glow = ConstImage(constGlows, i, "ConstGlow", ModernGlow.SoftRect(), UnityEngine.UI.Image.Type.Sliced);
                SetTravelLine(glow.rectTransform, a, b, cellSize * 0.22f);
                glow.rectTransform.sizeDelta += new Vector2(cellSize * 0.22f, 0f);
                glow.color = Alpha(col, 0.22f * theme.glowStrength);
                var line = ConstImage(constLines, i, "ConstLine", null);
                SetTravelLine(line.rectTransform, a, b, 2.5f);
                line.color = Alpha(Color.Lerp(col, Color.white, 0.35f), 0.85f);
            }
            for (int i = segs; i < constLines.Count; i++) { constLines[i].gameObject.SetActive(false); constGlows[i].gameObject.SetActive(false); }
            for (int i = 0; i < pts.Count; i++)
            {
                Color col; if (!pathColors.TryGetValue(pts[i], out col)) col = theme.ringColor;
                var halo = ConstImage(constHalos, i, "ConstHalo", SpriteFactory.SoftCircle());
                halo.rectTransform.anchoredPosition = CellPos(pts[i]);
                halo.rectTransform.sizeDelta = Vector2.one * cellSize * 0.42f;
                halo.color = Alpha(col, 0.45f * theme.glowStrength);
                var dot = ConstImage(constDots, i, "ConstStar", SpriteFactory.Circle());
                dot.rectTransform.anchoredPosition = CellPos(pts[i]);
                dot.rectTransform.sizeDelta = Vector2.one * Mathf.Max(6f, cellSize * 0.1f);
                dot.color = Alpha(Color.Lerp(col, Color.white, 0.6f), 0.95f);
            }
            for (int i = pts.Count; i < constDots.Count; i++) { constDots[i].gameObject.SetActive(false); constHalos[i].gameObject.SetActive(false); }
            constShown = pts.Count;
        }

        void LayoutSquareBack(float cell)
        {
            foreach (var l in squareLines)
            {
                PlaceLine(l);
                l.core.color = Alpha(l.coreColor, l.coreColor.a * l.fade * l.shown);
                l.glow.color = Alpha(l.glowColor, l.glowColor.a * l.fade * l.shown * theme.glowStrength);
            }
            DrawConstellation();
        }

        // ---------------- 캐릭터: 빛 구슬 ----------------
        // 먹는 별(금빛 다섯 꼭짓점)과 헷갈리지 않게 둥근 모양 + 차가운 흰빛. 숨 쉬듯 부풀고, 박마다 고리가 퍼지며, 움직이면 짧은 빛 꼬리가 남는다.
        static readonly Color OrbColor = new Color(0.86f, 0.94f, 1f);
        RectTransform orbLayer;
        UnityEngine.UI.Image orbHalo, orbInner, orbCore, orbRing, orbBeat;
        readonly List<UnityEngine.UI.Image> orbTrail = new List<UnityEngine.UI.Image>();
        readonly List<float> orbTrailLife = new List<float>();
        Vector2 orbLastTrail;
        bool orbTrailPlaced;
        int orbTrailNext;

        void BuildOrb()
        {
            orbLayer = UiFactory.Rect("PlayerOrb", grid);
            orbLayer.anchorMin = orbLayer.anchorMax = new Vector2(0f, 1f);
            orbLayer.pivot = new Vector2(0f, 1f);
            orbLayer.anchoredPosition = Vector2.zero;
            UnityEngine.UI.Image Make(string n, Sprite sp)
            {
                var img = UiFactory.Img(n, orbLayer, sp, Color.clear);
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.raycastTarget = false;
                return img;
            }
            for (int i = 0; i < 14; i++) { orbTrail.Add(Make("Trail", SpriteFactory.SoftCircle())); orbTrailLife.Add(0f); }
            orbHalo = Make("Halo", SpriteFactory.SoftCircle());
            orbBeat = Make("BeatRing", SpriteFactory.Ring(0.04f));
            orbRing = Make("Ring", SpriteFactory.Ring(0.05f));
            orbInner = Make("Inner", SpriteFactory.SoftCircle());
            orbCore = Make("Core", SpriteFactory.Circle());
            // 예전 캐릭터(칸 위 흰 동그라미, 이동 연출용 동그라미)는 빛 구슬이 대신한다
            if (travelPlayer != null) { travelPlayer.gameObject.SetActive(false); travelShine.gameObject.SetActive(false); }
        }

        void UpdateOrb(float dt, float pulse)
        {
            if (orbLayer == null) return;
            orbLayer.SetAsLastSibling();   // 지금 칸이 맨 위로 올라와도 구슬이 가려지지 않게
            float cs = cellSize * OrbScale;
            Vector2 pos = playerPos;
            float breath = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.2f);
            float g = Mathf.Max(0.4f, theme.glowStrength);
            void Put(UnityEngine.UI.Image img, float size, Color c) { img.rectTransform.anchoredPosition = pos; img.rectTransform.sizeDelta = Vector2.one * size; img.color = c; }
            var guide = Guide != null && Guide.enabled ? Guide : null;
            if (guide != null)
            {
                // 박자 가이드: 매 박 살짝(beatScale), 격자 박에는 조금 더(accentScale) 커졌다 작아진다. 고리도 격자 박에 더 밝고 멀리 퍼진다
                float accent = AccentSource != null ? AccentSource() : 0f;
                float k = 1f + guide.beatScale * pulse + guide.accentScale * accent;
                Put(orbHalo, cs * (1.7f + 0.14f * breath) * k, Alpha(OrbColor, (0.16f + guide.glow * pulse) * g));
                Put(orbInner, cs * (0.66f + 0.06f * breath) * k, Alpha(OrbColor, 0.6f));
                Put(orbCore, cs * 0.27f * k, Color.white);
                Put(orbRing, cs * (0.56f + 0.05f * breath) * k, Alpha(OrbColor, 0.55f + 0.2f * breath));
                bool strong = accent > 0.0001f;
                float reach = strong ? guide.accentRingSpread : guide.beatRingSpread;
                float ringAlpha = strong ? guide.accentRing * accent : guide.beatRing * pulse;
                Put(orbBeat, cs * (0.56f + reach * (1f - pulse)), Alpha(OrbColor, ringAlpha));
            }
            else
            {
                Put(orbHalo, cs * (1.7f + 0.14f * breath + 0.24f * pulse), Alpha(OrbColor, (0.16f + 0.08f * pulse) * g));
                Put(orbInner, cs * (0.66f + 0.06f * breath), Alpha(OrbColor, 0.6f));
                Put(orbCore, cs * (0.27f + 0.04f * pulse), Color.white);
                Put(orbRing, cs * (0.56f + 0.05f * breath), Alpha(OrbColor, 0.55f + 0.2f * breath));
                // 박마다 고리가 퍼지며 사라진다
                float spread = 1f - pulse;
                Put(orbBeat, cs * (0.56f + 0.55f * spread), Alpha(OrbColor, 0.6f * pulse));
            }

            // 빛 꼬리: 움직인 거리마다 지난 자리에 작은 빛을 남긴다
            if (!orbTrailPlaced) { orbLastTrail = pos; orbTrailPlaced = true; }
            if ((pos - orbLastTrail).magnitude > cs * 0.16f)
            {
                int i = orbTrailNext; orbTrailNext = (orbTrailNext + 1) % orbTrail.Count;
                orbTrail[i].rectTransform.anchoredPosition = orbLastTrail;
                orbTrailLife[i] = 1f;
                orbLastTrail = pos;
            }
            for (int i = 0; i < orbTrail.Count; i++)
            {
                if (orbTrailLife[i] <= 0f) { orbTrail[i].color = Color.clear; continue; }
                orbTrailLife[i] = Mathf.Max(0f, orbTrailLife[i] - dt / 0.7f);
                float l = orbTrailLife[i];
                orbTrail[i].rectTransform.sizeDelta = Vector2.one * cs * (0.16f + 0.3f * l);
                orbTrail[i].color = Alpha(OrbColor, 0.55f * l * l);
            }
        }

        void BuildTravelLayer()
        {
            fxLayer = UiFactory.Rect("ItemFx", grid);
            UiFactory.Stretch(fxLayer);
            fx = new StarBoardFx(fxLayer);
            if (square) StarTileView.ShardLayer = fxLayer;
            travelLayer = UiFactory.Rect("ItemTravel", grid);
            UiFactory.Stretch(travelLayer);
            travelGlow = TravelImage("TravelGlow", SpriteFactory.SoftCircle(), Color.clear);
            for (int i = 0; i < comet.Length; i++) comet[i] = TravelImage("Comet_" + i, SpriteFactory.Circle(), Color.clear);
            landingRing = TravelImage("Landing", SpriteFactory.Ring(0.08f), StarVisuals.AimTarget);
            travelPlayer = TravelImage("TravelPlayer", SpriteFactory.Circle(), theme.playerBody);
            travelShine = TravelImage("TravelShine", SpriteFactory.Circle(), theme.playerShine);
            if (PlayerArt != null)
            {
                // 이동하는 중에도 캐릭터 그림을 쓴다 (반짝임 점은 끔)
                var body = travelPlayer.GetComponent<UnityEngine.UI.Image>();
                body.sprite = PlayerArt; body.color = Color.white; body.preserveAspect = true;
                travelShine.gameObject.SetActive(false);
            }
            travelLayer.gameObject.SetActive(false);
        }

        RectTransform TravelImage(string name, Sprite sprite, Color color)
        {
            var rect = UiFactory.Img(name, travelLayer, sprite, color).rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            return rect;
        }

        void LateUpdate()
        {
            if (square && glassDirty) { glassDirty = false; RefreshGlass(); }
            if ((area.rect.size - lastAreaSize).sqrMagnitude > 0.01f) Relayout();
            // 칸이 스스로 맨 위로 올라오므로, 효과 층과 이동 층을 매 프레임 가장 위로 모아 둔다 (이동 층이 맨 위)
            int top = grid.childCount - 1;
            if (fxLayer.GetSiblingIndex() != top - 1 || travelLayer.GetSiblingIndex() != top)
            {
                fxLayer.SetAsLastSibling();
                travelLayer.SetAsLastSibling();
            }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (square) UpdateSquare(dt);
            UpdateTether(dt);
            fx.Update(dt);
            if (punchTime >= 0f)
            {
                punchTime += dt;
                float k = punchTime / PunchDuration;
                float scale = k >= 1f ? 1f : 1f + punchAmp * Mathf.Sin(k * Mathf.PI) * (1f - k);
                grid.localScale = new Vector3(scale, scale, 1f);
                if (k >= 1f) punchTime = -1f;
            }
        }

        // 도돌이표 나들이 중에는 복귀 지점에서 몸까지 고무줄이 이어진다. 몸이 한 칸 갈 때마다 부드럽게 늘어난다.
        void UpdateTether(float dt)
        {
            if (cellSize <= 0f) return;
            Vector2 a = CellPos(tetherCell);
            Vector2 target = travelPlan != null ? CellPos(travelPlan.PoseAt(travelTime).Cell) : CellPos(tetherCurrent);
            if (travelPlan != null) tetherEnd = target;
            else tetherEnd = Vector2.Lerp(tetherEnd, target, 1f - Mathf.Exp(-16f * dt));
            fx.SetTether(tetherOn, a, tetherEnd, StarVisuals.ReturnPoint);
        }

        void Relayout()
        {
            Vector2 s = area.rect.size;
            lastAreaSize = s;
            if (s.x <= 0f || s.y <= 0f) return;
            float cell = Mathf.Floor(Mathf.Min(s.x / map.Width, s.y / map.Height));
            float gap = square ? 0f : cell * (art != null ? art.cellGap : 0.08f);
            grid.sizeDelta = new Vector2(cell * map.Width, cell * map.Height);
            grid.anchoredPosition = Vector2.zero;
            cellSize = cell;
            fx.CellSize = cell;
            if (square) LayoutSquareBack(cell);
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    tiles[x, y].SetPosition(CellCenter(new Vector2Int(x, y)));
                    tiles[x, y].SetSize(cell - gap);
                }
            LayoutTravel();
        }

        Vector2 CellCenter(Vector2Int cell) => new Vector2(cell.x + 0.5f, -cell.y - 0.5f) * cellSize;

        Vector2 CellPos(Vector2 cell) => new Vector2(cell.x + 0.5f, -cell.y - 0.5f) * cellSize;

        // ---------------- 아이템 이동 연출 ----------------

        public void BeginTravel(TravelPlan plan)
        {
            EndTravel();
            travelPlan = plan;
            unlightDone = 0; flashDone = 1; pingDone = 1;
            fxClock = plan.StartTime;
            planArcs = new StarBoardFx.Arc[plan.Segments];
            for (int i = 0; i < plan.Segments; i++)
                if (plan.Styles[i] == TravelStyle.Hop) planArcs[i] = fx.NewArc(CellPos(plan.Cells[i]), CellPos(plan.Cells[i + 1]), plan.Color);
            if (cellSize > 0f)
            {
                Vector2 start = CellPos(plan.Cells[0]);
                fx.Ring(start, plan.Color, 0.3f, 1.5f, 0.4f);
                fx.Burst(start, plan.Color, 6, 1.6f, 0.22f);
            }
            while (routeLines.Count < plan.Segments)
            {
                var line = TravelImage("Route_" + routeLines.Count, null, Color.clear);
                line.SetAsFirstSibling();
                routeLines.Add(line);
            }
            travelLayer.gameObject.SetActive(true);
            SetTravelTime(plan.StartTime);
        }

        /// <summary>time 시각의 모습으로 그립니다 (계획에 쓴 시계 기준). 지나간 칸의 표시 끄기·번쩍임도 여기서 합니다.</summary>
        public void SetTravelTime(double time)
        {
            if (travelPlan == null) return;
            travelTime = time;
            var plan = travelPlan;
            var pose = plan.PoseAt(time);
            int count = plan.Cells.Length;
            // 되감기: 칸을 떠나는 순간(구간의 절반을 지나면) "지나온 칸" 표시를 끈다
            for (int i = unlightDone; i < count - 1; i++)
            {
                bool passed = time >= plan.EndTime || pose.Segment > i || (pose.Segment == i && pose.Progress >= 0.5f);
                if (!passed) break;
                if (plan.Unlight[i]) { TileAt(plan.Cells[i]).SetRewound(true); TileAt(plan.Cells[i]).Flash(plan.Color); glassDirty = true; }
                unlightDone = i + 1;
            }
            // 글리산도: 닿는 순간 그 칸이 번쩍
            for (int i = flashDone; i < count; i++)
            {
                if (time < plan.Times[i]) break;
                if (plan.Flash[i]) TileAt(plan.Cells[i]).Flash(plan.Color);
                flashDone = i + 1;
            }
            // 칸에 닿을 때마다: 빛 자국, 잔상, 고리
            for (int i = pingDone; i < count; i++)
            {
                if (time < plan.Times[i]) break;
                if (i < count - 1) OnReached(plan, i);
                pingDone = i + 1;
            }
            // 붙임줄 곡선은 몸이 뛰는 만큼 그려진다
            for (int i = 0; i < planArcs.Length; i++)
            {
                var arc = planArcs[i];
                if (arc == null) continue;
                if (time >= plan.Times[i + 1]) { arc.Reveal = 1f; arc.Release(); }
                else if (time > plan.Times[i])
                    arc.Reveal = Mathf.Min(1f, (float)((time - plan.Times[i]) / (plan.Times[i + 1] - plan.Times[i])) + 0.06f);
            }
            EmitTrail(plan, time);
            LayoutTravel();
        }

        // 지나는 길에 별 가루를 일정한 시간 간격으로 흘린다 (프레임 수와 상관없이 같은 모양)
        void EmitTrail(TravelPlan plan, double time)
        {
            const double step = 0.016;
            if (time - fxClock > 0.7) fxClock = time - 0.7;
            Color color = Color.Lerp(plan.Color, theme.dustColor, 0.3f);
            while (fxClock + step <= time)
            {
                fxClock += step;
                if (fxClock < plan.StartTime || fxClock > plan.EndTime) continue;
                var pose = plan.PoseAt(fxClock);
                var at = CellPos(pose.Cell) + Vector2.up * (pose.Lift * cellSize);
                fx.Dust(at, color);
                fx.Dust(at, color, 0.8f);
            }
        }

        void OnReached(TravelPlan plan, int i)
        {
            if (cellSize <= 0f) return;
            Vector2 a = CellPos(plan.Cells[i - 1]), b = CellPos(plan.Cells[i]);
            Color c = plan.Color;
            switch (plan.Styles[i - 1])
            {
                case TravelStyle.Hop:
                    fx.Ring(b, c, 0.3f, 1.6f, 0.45f);
                    fx.Burst(b, c, 12, 2.6f);
                    break;
                case TravelStyle.Glide:
                    fx.Streak(a, b, c, 0.15f, 1.2f);          // 지나온 길에 빛이 한동안 남는다
                    fx.Ring(b, c, 0.25f, 1.4f, 0.5f);
                    fx.Burst(b, c, 6, 1.8f, 0.34f);
                    break;
                default:
                    fx.Streak(a, b, c, 0.10f, 0.6f, 0.85f);
                    fx.Ghost(b, c, 0.5f, 0.55f);               // 되감기: 지난 자리마다 잔상
                    break;
            }
        }

        /// <summary>연출이 끝나 도착했을 때: 충격파 고리, 별빛 터짐, 칸 물결, 맵 박동</summary>
        public void PlayArrival(TravelPlan plan)
        {
            if (cellSize <= 0f || plan == null) return;
            var last = plan.Cells[plan.Cells.Length - 1];
            bool rewind = plan.Item == ItemKind.DaCapo || plan.Item == ItemKind.Repeat;
            float strength = rewind ? 1.5f : plan.Item == ItemKind.Glissando ? 1.15f : 1f;
            Vector2 pos = CellPos(last);
            Color c = plan.Color;
            fx.Ring(pos, c, 0.5f, 7f * strength, 0.8f);
            fx.Ring(pos, Color.Lerp(c, Color.white, 0.6f), 0.3f, 4.5f * strength, 0.6f, 0.08f, 0.8f);
            fx.Burst(pos, c, Mathf.RoundToInt(22 * strength), 4.0f);
            TileAt(last).Flash(c);
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    float dist = Vector2.Distance(new Vector2(x, y), new Vector2(last.x, last.y));
                    if (dist > 0.5f && dist < 8f) tiles[x, y].Ripple(dist * 0.045f);
                }
            punchTime = 0f;
            punchAmp = 0.03f * strength;
        }

        /// <summary>연출을 멈추고 되감은 칸 표시를 원래대로 돌립니다 (퍼즐 상태는 따로 그려집니다).</summary>
        public void EndTravel()
        {
            if (travelPlan == null) return;
            foreach (var c in travelPlan.Cells) TileAt(c).SetRewound(false);
            glassDirty = true;
            if (planArcs != null) foreach (var arc in planArcs) if (arc != null) arc.Release();
            planArcs = null;
            travelPlan = null;
            travelLayer.gameObject.SetActive(false);
        }

        StarTileView TileAt(Vector2Int c) { return tiles[c.x, c.y]; }

        void LayoutTravel()
        {
            if (travelPlan == null || cellSize <= 0f) return;
            var plan = travelPlan;
            var pose = plan.PoseAt(travelTime);
            Color color = plan.Color;

            // 가야 할 길 (글리산도): 희미한 선
            for (int i = 0; i < routeLines.Count; i++)
            {
                bool show = i < plan.Segments && plan.Styles[i] == TravelStyle.Glide;
                routeLines[i].gameObject.SetActive(show);
                if (!show) continue;
                SetTravelLine(routeLines[i], CellPos(plan.Cells[i]), CellPos(plan.Cells[i + 1]), cellSize * 0.06f);
                routeLines[i].GetComponent<UnityEngine.UI.Image>().color = new Color(color.r, color.g, color.b, 0.35f);
            }

            // 꼬리: 조금 전 위치들을 점으로 (시각만의 함수라 프레임에 상관없이 같은 모양)
            double tail = plan.Styles.Length > 0 && plan.Styles[Mathf.Clamp(pose.Segment, 0, plan.Styles.Length - 1)] == TravelStyle.Rewind ? 0.010 : 0.030;
            for (int j = 0; j < comet.Length; j++)
            {
                double tj = travelTime - (j + 1) * tail;
                var image = comet[j].GetComponent<UnityEngine.UI.Image>();
                if (tj < plan.StartTime) { image.color = Color.clear; continue; }
                var p = plan.PoseAt(tj);
                float k = 1f - (j + 1f) / (comet.Length + 1f);
                comet[j].anchoredPosition = CellPos(p.Cell) + Vector2.up * (p.Lift * cellSize);
                comet[j].sizeDelta = Vector2.one * (cellSize * 0.30f * k);
                image.color = new Color(color.r, color.g, color.b, 0.75f * Mathf.Pow(k, 1.4f));
            }

            Vector2 position = CellPos(pose.Cell) + Vector2.up * (pose.Lift * cellSize);
            float grow = 1f + pose.Lift * 0.5f;
            float pulse = 0.8f + 0.2f * Mathf.Sin((float)travelTime * 18f);
            travelGlow.anchoredPosition = position;
            travelGlow.sizeDelta = Vector2.one * (cellSize * 0.95f * grow);
            travelGlow.GetComponent<UnityEngine.UI.Image>().color = new Color(color.r, color.g, color.b, 0.38f * pulse);

            double total = plan.EndTime - plan.StartTime;
            float overall = total > 1e-6 ? Mathf.Clamp01((float)((travelTime - plan.StartTime) / total)) : 1f;
            var ringImage = landingRing.GetComponent<UnityEngine.UI.Image>();
            ringImage.color = new Color(color.r, color.g, color.b, Mathf.Lerp(0.35f, 1f, overall));
            landingRing.anchoredPosition = CellPos(plan.Cells[plan.Cells.Length - 1]);
            landingRing.sizeDelta = Vector2.one * (cellSize * 0.63f);

            travelPlayer.anchoredPosition = position;
            travelPlayer.sizeDelta = Vector2.one * (cellSize * (PlayerArt != null ? StarTileView.PlayerArtScale : 0.40f) * grow);
            travelShine.anchoredPosition = position + new Vector2(-0.06f, 0.06f) * cellSize * grow;
            travelShine.sizeDelta = Vector2.one * (cellSize * 0.12f * grow);
        }

        static void SetTravelLine(RectTransform line, Vector2 from, Vector2 to, float width)
        {
            Vector2 delta = to - from;
            line.anchoredPosition = (from + to) * 0.5f;
            line.sizeDelta = new Vector2(delta.magnitude, width);
            line.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }

        /// <summary>화면 좌표가 어느 칸인지. 맵 밖이면 false</summary>
        public bool TryGetCell(Vector2 screenPoint, out Vector2Int cell)
        {
            cell = default;
            if (cellSize <= 0f) return false;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screenPoint, null, out local)) return false;
            Vector2 size = grid.rect.size;
            float gx = local.x + size.x * 0.5f, gy = size.y * 0.5f - local.y;
            if (gx < 0f || gy < 0f || gx >= size.x || gy >= size.y) return false;
            cell = new Vector2Int(Mathf.FloorToInt(gx / cellSize), Mathf.FloorToInt(gy / cellSize));
            return true;
        }

        public void PlayEnter(Vector2Int c) { if (map.InBounds(c.x, c.y)) tiles[c.x, c.y].PlayEnter(); }
        /// <summary>칸 테두리를 color로 번쩍 (도돌이표를 놓을 때)</summary>
        public void PlayPulse(Vector2Int c, Color color)
        {
            if (!map.InBounds(c.x, c.y)) return;
            tiles[c.x, c.y].Flash(color);
            if (cellSize <= 0f) return;
            Vector2 pos = CellPos(c);                     // 도돌이표를 놓는 자리: 고리가 번지고 별빛이 터진다
            fx.Ring(pos, color, 0.4f, 3.2f, 0.6f);
            fx.Burst(pos, color, 8, 1.8f, 0.22f);
        }

        // 별을 먹었을 때: 그 자리에서 별빛이 터진다
        void StarPicked(Vector2Int c)
        {
            if (cellSize <= 0f) return;
            Vector2 pos = CellPos(c);
            fx.Ring(pos, StarVisuals.StarColor, 0.4f, 2.4f, 0.5f);
            fx.Burst(pos, StarVisuals.StarColor, 10, 2.2f, 0.26f);
        }
        public void PlayReject(Vector2Int c) { if (map.InBounds(c.x, c.y)) tiles[c.x, c.y].Shake(); }

        /// <summary>퍼즐 상태와 조준 강조를 그립니다. chordName이 null이면 코드 이름을 숨깁니다.</summary>
        public void Render(StarPuzzle puzzle, AimState aimState, Func<Vector2Int, string> chordName)
        {
            // 칸마다 마지막으로 들어간 시점의 예산 사용량
            lastEntry.Clear();
            int used = 0;
            foreach (var r in puzzle.Records)
            {
                if (r.Kind == ActionKind.Move || r.Kind == ActionKind.Tie || r.Kind == ActionKind.Syncopation || r.Kind == ActionKind.Glissando) used++;
                foreach (var c in r.Cells) lastEntry[c] = used;
            }
            aimTargets.Clear(); aimPath.Clear();
            if (aimState != null && aimState.Active)
            {
                // 하나를 골랐으면 그 칸만 진하게, 나머지 후보는 흐리게 보여 준다
                var chosen = aimState.Selected;
                foreach (var t in aimState.VisibleTargets)
                    if (!chosen.HasValue || t == chosen.Value) aimTargets.Add(t); else aimPath.Add(t);
                foreach (var p in aimState.Path) aimPath.Add(p);
            }
            var current = puzzle.Current;
            playerCell = current;
            var ret = puzzle.ReturnPoint;
            tetherCurrent = current;
            if (ret.HasValue) tetherCell = ret.Value;
            bool tetherWas = tetherOn;
            tetherOn = puzzle.InExcursion && ret.HasValue;
            if (tetherOn && !tetherWas) tetherEnd = CellPos(tetherCell);
            float total = Mathf.Max(1, map.Budget);
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var c = new Vector2Int(x, y);
                    int index = map.Index(c);
                    bool visited = puzzle.IsVisited(c);
                    int at;
                    if (!lastEntry.TryGetValue(index, out at)) at = 0;
                    var color = theme.PathColor(at / total);
                    var mark = aimTargets.Contains(c) ? AimMark.Target : aimPath.Contains(c) ? AimMark.Path : AimMark.None;
                    bool isCurrent = c == current;
                    tiles[x, y].SetState(visited, isCurrent, puzzle.IsPicked(c), color, mark, ret.HasValue && ret.Value == c,
                        isCurrent && travelPlan != null);
                    tiles[x, y].SetChordLabel(chordName != null ? chordName(c) : "");
                    bool pickedNow = puzzle.IsPicked(c);
                    if (renderedOnce && pickedNow && !pickedBefore[x, y]) StarPicked(c);
                    pickedBefore[x, y] = pickedNow;
                }
            renderedOnce = true;
            if (travelPlan != null) travelLayer.SetAsLastSibling();
            if (square)
            {
                // 지나온 순서: 기록에서 칸에 마지막으로 들어간 차례, 출발 칸은 맨 앞
                var order = new Dictionary<int, int>();
                order[map.StartIndex] = -1;
                int n = 0;
                foreach (var r in puzzle.Records) foreach (var c in r.Cells) order[c] = n++;
                pathCells.Clear(); pathColors.Clear();
                for (int y = 0; y < map.Height; y++)
                    for (int x = 0; x < map.Width; x++)
                    {
                        var c = new Vector2Int(x, y);
                        if (!puzzle.IsVisited(c) && c != current) continue;
                        pathCells.Add(c);
                        int at; if (!lastEntry.TryGetValue(map.Index(c), out at)) at = 0;
                        pathColors[c] = theme.PathColor(at / total);
                    }
                pathCells.Sort((a, b) =>
                {
                    int oa, ob;
                    if (!order.TryGetValue(map.Index(a), out oa)) oa = -1;
                    if (!order.TryGetValue(map.Index(b), out ob)) ob = -1;
                    if (a == current) oa = int.MaxValue; if (b == current) ob = int.MaxValue;
                    return oa.CompareTo(ob);
                });
                glassDirty = true;
            }
        }
    }
}
