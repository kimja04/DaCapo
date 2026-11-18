using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// BoardView의 모던 UI 부분: 정방형 맵을 깔끔한 격자로 그린다.
    ///  - 맵 바닥 판 위에 빛나는 격자선(중심선 + 번지는 빛), 지나온 길은 은은한 색 면
    ///  - 먹을 수 있는 별(★, 둘레에 빛무리), 출발 칸 표시, 캐릭터(점) + 박마다 퍼지는 링
    /// 규칙 쪽은 기존과 똑같이 ShowState / PlayEnter / PlayReject / SetPulse 만 부릅니다.
    /// </summary>
    public partial class BoardView
    {
        bool modern;

        sealed class MTile
        {
            public RectTransform rt;
            public Image fill, trail, star, flare, mark;
            public TileKind kind;
            public TileState state, prevState;
            public Color trailColor;
            public bool collected;
            public float phase;
            public float flash;                 // 새로 지나간 칸이 밝게 번쩍였다가 가라앉는 잔상 (1 → 0)
        }

        sealed class MFx
        {
            public Image img;
            public float t, dur, angle, dist, size, rise;
            public Vector2 at;
            public bool ring;
            public Color color;
        }

        sealed class GridLine
        {
            public Image core, glow;
            public bool vertical, edge;
            public int index;
            public float fade = 1f;                 // 맵 가장자리로 갈수록 옅어지는 정도
            public Color coreColor, glowColor;
        }

        MTile[,] mtiles;
        Image mapPanel, mapLight, mapEdge;
        readonly List<GridLine> gridLines = new List<GridLine>();
        RectTransform playerRt;
        Image playerGlow, playerBody, playerRing;
        Vector2 playerPos, playerTarget;
        bool playerPlaced;
        float shake;
        RectTransform mfxLayer;
        readonly List<MFx> mfxList = new List<MFx>();
        readonly HashSet<Vector2Int> shownCollected = new HashSet<Vector2Int>();

        float Glow { get { return theme.glowStrength; } }

        // 보석 면 별은 면의 명암만 가진 그림이라, 밝은 면이 별 색 그대로 나오도록 색을 살짝 밝게 곱한다.
        Color StarTint { get { return Color.Lerp(theme.starColor, Color.white, 0.2f); } }

        static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        void BuildModern()
        {
            modern = true;
            grid = UiFactory.Rect("Grid", area);
            grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(0.5f, 0.5f);

            mapPanel = UiFactory.Img("MapPanel", grid, SpriteFactory.RoundedRect(24), theme.mapBase, Image.Type.Sliced);
            // 유리판 안쪽의 빛: 가운데는 따뜻하게 밝고 가장자리는 어둡게
            mapLight = UiFactory.Img("MapLight", grid, SpriteFactory.SoftCircle(), WithAlpha(theme.ringColor, 0.13f));
            mapEdge = UiFactory.Img("MapEdge", grid, ModernGlow.Vignette(), WithAlpha(theme.background, 0.5f));

            // 격자선: 맵 전체를 가로지르는 선 (칸마다 따로 그리지 않아 선이 겹치지 않는다)
            for (int i = 0; i <= stage.Width; i++) AddGridLine(true, i, i == 0 || i == stage.Width);
            for (int j = 0; j <= stage.Height; j++) AddGridLine(false, j, j == 0 || j == stage.Height);

            mtiles = new MTile[stage.Width, stage.Height];
            for (int y = 0; y < stage.Height; y++)
                for (int x = 0; x < stage.Width; x++)
                    mtiles[x, y] = MakeModernTile(x, y);

            // 캐릭터는 모든 칸 위에 그린다.
            playerRt = UiFactory.Rect("Player", grid);
            playerRt.anchorMin = playerRt.anchorMax = new Vector2(0f, 1f);
            playerRt.pivot = new Vector2(0.5f, 0.5f);
            playerGlow = UiFactory.Img("Glow", playerRt, SpriteFactory.SoftCircle(), WithAlpha(theme.ringColor, 0.3f));
            playerRing = UiFactory.Img("BeatRing", playerRt, SpriteFactory.Ring(0.045f), theme.ringColor);
            playerBody = UiFactory.Img("Body", playerRt, SpriteFactory.Circle(), theme.textPrimary);

            mfxLayer = UiFactory.Rect("Effects", grid);
            mfxLayer.anchorMin = mfxLayer.anchorMax = mfxLayer.pivot = new Vector2(0f, 1f);
            mfxLayer.sizeDelta = Vector2.zero;

            RelayoutModern();
        }

        void AddGridLine(bool vertical, int index, bool edge)
        {
            var line = new GridLine { vertical = vertical, index = index, edge = edge };
            line.glowColor = WithAlpha(theme.mapLine, theme.mapLine.a * (edge ? 0.9f : 0.55f));
            line.coreColor = WithAlpha(Color.Lerp(theme.mapLine, Color.white, 0.25f), edge ? 0.75f : theme.mapLine.a);
            line.glow = ModernGlow.Line(grid, "GridGlow", line.glowColor);
            line.core = UiFactory.Img("GridLine", grid, null, line.coreColor);
            foreach (var img in new[] { line.glow, line.core })
            {
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
                img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            gridLines.Add(line);
        }

        MTile MakeModernTile(int x, int y)
        {
            var kind = stage.GetKind(x, y);
            var t = new MTile { kind = kind, phase = Hash(x * 7 + y, 3f) * 6.28f };
            t.rt = UiFactory.Rect("Tile_" + x + "_" + y, grid);
            t.rt.anchorMin = t.rt.anchorMax = new Vector2(0f, 1f);
            t.rt.pivot = new Vector2(0.5f, 0.5f);

            t.fill = UiFactory.Img("Fill", t.rt, SpriteFactory.RoundedRect(8), Color.clear, Image.Type.Sliced);
            UiFactory.Stretch(t.fill.rectTransform);
            t.trail = UiFactory.Img("Trail", t.rt, SpriteFactory.RoundedRect(8), Color.clear, Image.Type.Sliced);
            UiFactory.Stretch(t.trail.rectTransform);
            t.mark = UiFactory.Img("Mark", t.rt, SpriteFactory.Ring(0.07f), Color.clear);
            t.star = UiFactory.Img("Star", t.rt, ModernGlow.GemStar(), StarTint);
            t.flare = UiFactory.Img("Flare", t.rt, ModernGlow.Sparkle(), Color.clear);

            if (kind == TileKind.Wall) t.fill.color = theme.wallFill;
            return t;
        }

        void RelayoutModern()
        {
            Vector2 areaSize = area.rect.size;
            lastAreaSize = areaSize;
            if (areaSize.x <= 0f || areaSize.y <= 0f) return;

            int w = stage.Width, h = stage.Height;
            float cell = Mathf.Floor(Mathf.Min(areaSize.x / w, areaSize.y / h));
            cellSize = cell;
            grid.sizeDelta = new Vector2(cell * w, cell * h);
            grid.anchoredPosition = Vector2.zero;

            float pad = cell * 0.10f;
            var panel = mapPanel.rectTransform;
            panel.anchorMin = Vector2.zero;
            panel.anchorMax = Vector2.one;
            panel.offsetMin = new Vector2(-pad, -pad);
            panel.offsetMax = new Vector2(pad, pad);

            var light = mapLight.rectTransform;
            light.anchorMin = light.anchorMax = new Vector2(0.5f, 0.5f);
            light.anchoredPosition = Vector2.zero;
            light.sizeDelta = new Vector2(cell * w * 1.05f, cell * h * 1.05f);
            var edgeRt = mapEdge.rectTransform;
            edgeRt.anchorMin = Vector2.zero;
            edgeRt.anchorMax = Vector2.one;
            edgeRt.offsetMin = new Vector2(-pad, -pad);
            edgeRt.offsetMax = new Vector2(pad, pad);

            // 격자선: 중심선(가는 선) + 그 둘레로 번지는 빛
            float glowSpread = cell * 0.16f;
            foreach (var line in gridLines)
            {
                // 가장자리 쪽 선일수록 옅게 (가운데가 빛나고 바깥은 어둠으로 번져 사라지는 느낌)
                int count = line.vertical ? w : h;
                float away = Mathf.Abs(line.index - count * 0.5f) / (count * 0.5f);
                line.fade = line.edge ? 1f : 1f - 0.5f * away;
                float core = line.edge ? 3f : 1.5f;
                float length = (line.vertical ? h : w) * cell;
                Vector2 center = line.vertical
                    ? new Vector2(line.index * cell, -length * 0.5f)
                    : new Vector2(length * 0.5f, -line.index * cell);
                Vector2 coreSize = line.vertical ? new Vector2(core, length) : new Vector2(length, core);
                line.core.rectTransform.anchoredPosition = center;
                line.core.rectTransform.sizeDelta = coreSize;
                line.glow.rectTransform.anchoredPosition = center;
                line.glow.rectTransform.sizeDelta = coreSize + Vector2.one * glowSpread * 2f;
            }

            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var t = mtiles[x, y];
                    t.rt.anchoredPosition = new Vector2(x * cell + cell * 0.5f, -(y * cell + cell * 0.5f));
                    t.rt.sizeDelta = new Vector2(cell, cell);
                    t.star.rectTransform.sizeDelta = Vector2.one * cell * 0.64f;
                    t.flare.rectTransform.sizeDelta = Vector2.one * cell * 1.15f;
                    t.mark.rectTransform.sizeDelta = Vector2.one * cell * (t.kind == TileKind.Goal ? 0.62f : 0.46f);
                }

            playerBody.rectTransform.sizeDelta = Vector2.one * cell * 0.40f;
            playerGlow.rectTransform.sizeDelta = Vector2.one * cell * 3.4f;
            playerRing.rectTransform.sizeDelta = Vector2.one * cell * 0.62f;
        }

        void ShowStateModern(PuzzleState state)
        {
            playerTarget = CellCenter(state.Current);
            if (!playerPlaced) { playerPos = playerTarget; playerPlaced = true; }

            for (int y = 0; y < stage.Height; y++)
                for (int x = 0; x < stage.Width; x++)
                {
                    var cell = new Vector2Int(x, y);
                    var t = mtiles[x, y];
                    t.prevState = t.state;
                    t.state = TileState.Normal;
                    bool collected = state.IsCollected(cell);
                    if (collected && !shownCollected.Contains(cell)) { shownCollected.Add(cell); SpawnCollectFx(cell); }
                    else if (!collected) shownCollected.Remove(cell);
                    t.collected = collected;
                }

            float total = Mathf.Max(1, stage.totalBeats);
            var path = state.Path;
            int last = path.Count - 1;
            for (int i = 0; i < last; i++)
            {
                var c = path[i].Cell;
                var t = mtiles[c.x, c.y];
                t.state = TileState.Visited;
                t.trailColor = state.IsRepeatSegment(c) ? theme.repeatPathColor : theme.PathColor(path[i].Beat / total);
            }
            if (last >= 0)
            {
                var cur = path[last].Cell;
                var t = mtiles[cur.x, cur.y];
                t.state = TileState.Current;
                t.trailColor = state.IsRepeatSegment(cur) ? theme.repeatPathColor : theme.PathColor(state.BeatsUsed / total);
            }

            foreach (var t in mtiles)
            {
                // 새로 지나간 칸은 번쩍였다가 서서히 가라앉는다. (되돌리기로 빠진 칸은 바로 꺼진다)
                if (t.state != TileState.Normal && t.prevState == TileState.Normal) t.flash = 1f;
                else if (t.state == TileState.Normal) t.flash = 0f;
                RefreshModernTile(t);
            }
        }

        // 지나온 길의 면: 평소 은은한 색, 새로 지나간 직후에는 밝게 번쩍이는 잔상이 얹힌다.
        void ApplyTrail(MTile t)
        {
            if (t.state == TileState.Normal) { t.trail.color = Color.clear; return; }
            float baseAlpha = t.state == TileState.Current ? 0.30f : 0.20f;
            float fl = t.flash * t.flash;
            t.trail.color = WithAlpha(Color.Lerp(t.trailColor, Color.white, fl * 0.55f), baseAlpha + 0.38f * fl);
        }

        void RefreshModernTile(MTile t)
        {
            ApplyTrail(t);

            bool item = StageData.IsItem(t.kind);
            t.star.enabled = item;
            if (item) t.star.color = WithAlpha(StarTint, t.collected ? 0.16f : 1f);

            bool start = t.kind == TileKind.Start && t.state == TileState.Normal;
            bool goal = t.kind == TileKind.Goal;
            t.mark.enabled = start || goal;
            if (start || goal) t.mark.color = WithAlpha(theme.ringColor, goal ? 0.9f : 0.35f);
        }

        void SpawnCollectFx(Vector2Int cell)
        {
            Vector2 at = CellCenter(cell);
            AddMFx(SpriteFactory.Ring(0.05f), theme.starColor, 0.7f, at, true, 0f, 0f, 0f);
            // 터져 나간 별가루는 번지는 점이 되어, 천천히 위로 흩날리며 사라진다.
            for (int i = 0; i < 14; i++)
            {
                float angle = (i / 14f + Hash(i, 41f) * 0.06f) * Mathf.PI * 2f;
                AddMFx(SpriteFactory.SoftCircle(), theme.starColor, 1.2f + 0.4f * Hash(i, 53f), at, false, angle,
                    cellSize * (0.45f + 0.5f * Hash(i, 43f)), cellSize * (0.26f + 0.16f * Hash(i, 47f)),
                    cellSize * (0.45f + 0.9f * Hash(i, 57f)));
            }
        }

        void AddMFx(Sprite sprite, Color color, float dur, Vector2 at, bool ring, float angle, float dist, float size, float rise = 0f)
        {
            var img = UiFactory.Img("Fx", mfxLayer, sprite, color);
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
            mfxLayer.SetAsLastSibling();
            mfxList.Add(new MFx { img = img, dur = dur, at = at, ring = ring, angle = angle, dist = dist, size = size, rise = rise, color = color });
        }

        void PlayEnterModern(Vector2Int cell)
        {
            AddMFx(SpriteFactory.Ring(0.05f), WithAlpha(theme.ringColor, 0.35f), 0.5f, CellCenter(cell), true, 0f, 0f, 0f);
        }

        void PlayRejectModern(Vector2Int cell) { shake = 1f; }

        void UpdateModern()
        {
            float dt = Time.deltaTime;
            float pulse = pulseValue;
            float g = Glow;

            if (playerRt != null)
            {
                playerPos = Vector2.Lerp(playerPos, playerTarget, 1f - Mathf.Exp(-dt * 20f));
                var p = playerPos;
                if (shake > 0f)
                {
                    shake = Mathf.Max(0f, shake - dt * 4f);
                    p.x += Mathf.Sin(shake * 40f) * shake * cellSize * 0.08f;
                }
                playerRt.anchoredPosition = p;

                // 박이 시작될 때 링이 퍼져 나가며 사라진다.
                float ringScale = 1f + (1f - pulse) * 0.9f;
                playerRing.rectTransform.localScale = new Vector3(ringScale, ringScale, 1f);
                playerRing.color = WithAlpha(theme.ringColor, pulse * 0.7f);
                playerGlow.color = WithAlpha(theme.ringColor, (0.22f + 0.20f * pulse) * g);
            }

            // 유리판 안쪽의 빛은 박마다 살짝 숨 쉰다.
            mapLight.color = WithAlpha(theme.ringColor, (0.11f + 0.06f * pulse) * Mathf.Clamp01(theme.atmosphere));

            // 격자선: 캐릭터와 가까운 선일수록 환하게 (빛이 고인 웅덩이처럼)
            foreach (var l in gridLines)
            {
                float d = l.vertical ? Mathf.Abs(playerPos.x - l.index * cellSize) : Mathf.Abs(playerPos.y + l.index * cellSize);
                float boost = Mathf.Exp(-Mathf.Pow(d / (cellSize * 1.4f), 2f));
                float k = l.edge ? 1f + 0.3f * boost : l.fade * (0.65f + 0.7f * boost);
                l.core.color = WithAlpha(l.coreColor, l.coreColor.a * k);
                l.glow.color = WithAlpha(l.glowColor, l.glowColor.a * k * g * (0.8f + 0.8f * boost));
            }

            // 지나간 칸의 잔상: 번쩍임이 1.4초에 걸쳐 가라앉는다.
            foreach (var t in mtiles)
                if (t.flash > 0f)
                {
                    t.flash = Mathf.Max(0f, t.flash - dt / 1.4f);
                    ApplyTrail(t);
                }

            float motion = Time.time * theme.motion;
            foreach (var t in mtiles)
            {
                if (!t.star.enabled) continue;
                float s = 1f + 0.10f * pulse + 0.04f * Mathf.Sin(Time.time * 2f + t.phase);
                // 먹을 별은 제자리에서 둥실 떠 있다.
                var bob = new Vector2(0f, Mathf.Sin(motion * 1.3f + t.phase) * cellSize * 0.035f);
                t.star.rectTransform.localScale = new Vector3(s, s, 1f);
                t.star.rectTransform.anchoredPosition = bob;
                // 가끔 십자로 반짝인다 (별마다 시간이 어긋나 있다)
                bool shine = !t.collected;
                t.flare.enabled = shine;
                if (shine)
                {
                    float peak = Mathf.Max(0f, Mathf.Sin(Time.time * 0.8f + t.phase * 1.7f));
                    peak = peak * peak * peak * peak * peak * peak;
                    t.flare.color = WithAlpha(Color.Lerp(theme.starColor, Color.white, 0.5f), peak * 0.95f * Mathf.Clamp01(g));
                    float fs = 0.7f + 0.5f * peak;
                    t.flare.rectTransform.localScale = new Vector3(fs, fs, 1f);
                    t.flare.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(motion * 0.5f + t.phase) * 12f);
                    t.flare.rectTransform.anchoredPosition = bob;
                }
            }

            for (int i = mfxList.Count - 1; i >= 0; i--)
            {
                var f = mfxList[i];
                f.t += dt;
                float p = Mathf.Clamp01(f.t / f.dur);
                float e = 1f - (1f - p) * (1f - p);
                var rt = f.img.rectTransform;
                var c = f.color;
                c.a = f.color.a * (1f - p);
                if (f.ring)
                {
                    rt.anchoredPosition = f.at;
                    rt.sizeDelta = Vector2.one * cellSize * Mathf.Lerp(0.5f, 2.4f, e);
                }
                else
                {
                    rt.anchoredPosition = f.at + new Vector2(Mathf.Cos(f.angle), Mathf.Sin(f.angle)) * f.dist * e + new Vector2(0f, f.rise * p);
                    rt.sizeDelta = Vector2.one * f.size * (1f - 0.6f * p);
                }
                f.img.color = c;
                if (p >= 1f) { Destroy(f.img.gameObject); mfxList.RemoveAt(i); }
            }
        }
    }
}
