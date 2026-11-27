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
        // 정방형 맵 모양 (1차 모던 화면의 맵): 바닥 판 + 빛 + 가장자리 어둠 + 빛나는 격자선, 칸 사이 틈 없음
        bool square;
        UnityEngine.UI.Image mapPanel, mapLight, mapEdge;
        readonly List<SquareLine> squareLines = new List<SquareLine>();
        sealed class SquareLine { public UnityEngine.UI.Image core, glow; public bool vertical, edge; public int index; public float fade = 1f; public Color coreColor, glowColor; }
        // 캐릭터 둘레의 빛과 박마다 퍼지는 고리 (1차 모던 화면과 같은 연출). 칸 뒤에 그려져 캐릭터 몸을 가리지 않는다.
        UnityEngine.UI.Image playerGlow, playerRing;
        Vector2 playerPos; bool playerPlaced;
        Vector2Int playerCell;
        /// <summary>박마다 1에서 0으로 줄어드는 값을 주는 곳 (반주가 재생 중일 때). 비어 있으면 박동 없이 그린다.</summary>
        public System.Func<float> PulseSource;

        public bool Traveling { get { return travelPlan != null; } }

        /// <summary>칸이 그려지는 사각형 (모던 HUD가 테두리와 좌우 자리를 맞출 때 씀)</summary>
        public RectTransform GridRect { get { return grid; } }

        public static StarBoardView Create(RectTransform area, StarMap map, StageTheme theme, bool squareGrid = false)
        {
            var view = area.gameObject.AddComponent<StarBoardView>();
            view.square = squareGrid;
            view.Build(area, map, theme);
            return view;
        }

        void Build(RectTransform areaRect, StarMap m, StageTheme t)
        {
            area = areaRect; map = m; theme = t;
            grid = UiFactory.Rect("Grid", area);
            grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(0.5f, 0.5f);
            if (square) BuildSquareBack();
            tiles = new StarTileView[map.Width, map.Height];
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    tiles[x, y] = StarTileView.Create(grid, "Tile_" + x + "_" + y, map.KindAt(x, y), theme, square);
            pickedBefore = new bool[map.Width, map.Height];
            BuildTravelLayer();
            Relayout();
        }

        static Color Alpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        void BuildSquareBack()
        {
            mapPanel = UiFactory.Img("MapPanel", grid, SpriteFactory.RoundedRect(24), theme.mapBase, UnityEngine.UI.Image.Type.Sliced);
            mapLight = UiFactory.Img("MapLight", grid, SpriteFactory.SoftCircle(), Alpha(theme.ringColor, 0.13f));
            mapEdge = UiFactory.Img("MapEdge", grid, ModernGlow.Vignette(), Alpha(theme.background, 0.5f));
            for (int i = 0; i <= map.Width; i++) AddSquareLine(true, i, i == 0 || i == map.Width);
            for (int j = 0; j <= map.Height; j++) AddSquareLine(false, j, j == 0 || j == map.Height);
            playerGlow = UiFactory.Img("PlayerGlow", grid, SpriteFactory.SoftCircle(), Alpha(theme.ringColor, 0.3f));
            playerRing = UiFactory.Img("BeatRing", grid, SpriteFactory.Ring(0.045f), theme.ringColor);
            foreach (var img in new[] { playerGlow, playerRing })
            {
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                img.raycastTarget = false;
            }
        }

        // 정방형 맵의 움직이는 연출: 캐릭터 빛·박 고리, 캐릭터 가까운 격자선이 밝아짐, 맵 안쪽 빛의 숨쉬기
        void UpdateSquare(float dt)
        {
            if (cellSize <= 0f) return;
            float pulse = PulseSource != null ? PulseSource() : 0f;
            StarTileView.Pulse = pulse;
            float g = theme.glowStrength;
            Vector2 target = travelPlan != null ? CellPos(travelPlan.PoseAt(travelTime).Cell) : CellPos(playerCell);
            if (!playerPlaced) { playerPos = target; playerPlaced = true; }
            playerPos = Vector2.Lerp(playerPos, target, 1f - Mathf.Exp(-dt * 20f));
            var glowRt = playerGlow.rectTransform; var ringRt = playerRing.rectTransform;
            glowRt.anchoredPosition = playerPos; ringRt.anchoredPosition = playerPos;
            glowRt.sizeDelta = Vector2.one * cellSize * 3.4f;
            ringRt.sizeDelta = Vector2.one * cellSize * 0.62f;
            float ringScale = 1f + (1f - pulse) * 0.9f;
            ringRt.localScale = new Vector3(ringScale, ringScale, 1f);
            playerRing.color = Alpha(theme.ringColor, pulse * 0.7f);
            playerGlow.color = Alpha(theme.ringColor, (0.22f + 0.20f * pulse) * g);
            mapLight.color = Alpha(theme.ringColor, (0.11f + 0.06f * pulse) * Mathf.Clamp01(theme.atmosphere));
            foreach (var l in squareLines)
            {
                float d = l.vertical ? Mathf.Abs(playerPos.x - l.index * cellSize) : Mathf.Abs(playerPos.y + l.index * cellSize);
                float boost = Mathf.Exp(-Mathf.Pow(d / (cellSize * 1.4f), 2f));
                float k = l.edge ? 1f + 0.3f * boost : l.fade * (0.65f + 0.7f * boost);
                l.core.color = Alpha(l.coreColor, l.coreColor.a * k);
                l.glow.color = Alpha(l.glowColor, l.glowColor.a * k * g * (0.8f + 0.8f * boost));
            }
        }

        void AddSquareLine(bool vertical, int index, bool edge)
        {
            var l = new SquareLine { vertical = vertical, index = index, edge = edge };
            l.glowColor = Alpha(theme.mapLine, theme.mapLine.a * (edge ? 0.9f : 0.55f));
            l.coreColor = Alpha(Color.Lerp(theme.mapLine, Color.white, 0.25f), edge ? 0.75f : theme.mapLine.a);
            l.glow = ModernGlow.Line(grid, "GridGlow", l.glowColor);
            l.core = UiFactory.Img("GridLine", grid, null, l.coreColor);
            foreach (var img in new[] { l.glow, l.core })
            {
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            squareLines.Add(l);
        }

        void LayoutSquareBack(float cell)
        {
            int w = map.Width, h = map.Height;
            float pad = cell * 0.10f;
            foreach (var img in new[] { mapPanel, mapEdge })
            {
                var rt = img.rectTransform;
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = new Vector2(-pad, -pad); rt.offsetMax = new Vector2(pad, pad);
            }
            var light = mapLight.rectTransform;
            light.anchorMin = light.anchorMax = new Vector2(0.5f, 0.5f);
            light.anchoredPosition = Vector2.zero;
            light.sizeDelta = new Vector2(cell * w * 1.05f, cell * h * 1.05f);
            float spread = cell * 0.16f;
            foreach (var l in squareLines)
            {
                // 가장자리 쪽 선일수록 옅게: 가운데가 빛나고 바깥은 어둠으로 번진다
                int count = l.vertical ? w : h;
                float away = Mathf.Abs(l.index - count * 0.5f) / (count * 0.5f);
                l.fade = l.edge ? 1f : 1f - 0.5f * away;
                l.core.color = Alpha(l.coreColor, l.coreColor.a * l.fade);
                l.glow.color = Alpha(l.glowColor, l.glowColor.a * l.fade * theme.glowStrength);
                float core = l.edge ? 3f : 1.5f;
                float length = (l.vertical ? h : w) * cell;
                Vector2 center = l.vertical ? new Vector2(l.index * cell, -length * 0.5f) : new Vector2(length * 0.5f, -l.index * cell);
                Vector2 coreSize = l.vertical ? new Vector2(core, length) : new Vector2(length, core);
                l.core.rectTransform.anchoredPosition = center; l.core.rectTransform.sizeDelta = coreSize;
                l.glow.rectTransform.anchoredPosition = center; l.glow.rectTransform.sizeDelta = coreSize + Vector2.one * spread * 2f;
            }
        }

        void BuildTravelLayer()
        {
            fxLayer = UiFactory.Rect("ItemFx", grid);
            UiFactory.Stretch(fxLayer);
            fx = new StarBoardFx(fxLayer);
            travelLayer = UiFactory.Rect("ItemTravel", grid);
            UiFactory.Stretch(travelLayer);
            travelGlow = TravelImage("TravelGlow", SpriteFactory.SoftCircle(), Color.clear);
            for (int i = 0; i < comet.Length; i++) comet[i] = TravelImage("Comet_" + i, SpriteFactory.Circle(), Color.clear);
            landingRing = TravelImage("Landing", SpriteFactory.Ring(0.08f), StarVisuals.AimTarget);
            travelPlayer = TravelImage("TravelPlayer", SpriteFactory.Circle(), theme.playerBody);
            travelShine = TravelImage("TravelShine", SpriteFactory.Circle(), theme.playerShine);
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
            float gap = square ? 0f : cell * 0.08f;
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
                if (plan.Unlight[i]) { TileAt(plan.Cells[i]).SetRewound(true); TileAt(plan.Cells[i]).Flash(plan.Color); }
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
            travelPlayer.sizeDelta = Vector2.one * (cellSize * 0.40f * grow);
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
        }
    }
}
