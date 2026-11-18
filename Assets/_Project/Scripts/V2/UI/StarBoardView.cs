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
        RectTransform travelLayer, travelPlayer, travelShine, landingRing;
        readonly RectTransform[] travelRoute = new RectTransform[AimState.SyncopationSteps];
        readonly RectTransform[] travelTrail = new RectTransform[AimState.SyncopationSteps];
        Vector2Int[] travelCells;
        float travelProgress;

        /// <summary>칸이 그려지는 사각형 (모던 HUD가 테두리와 좌우 자리를 맞출 때 씀)</summary>
        public RectTransform GridRect { get { return grid; } }

        public static StarBoardView Create(RectTransform area, StarMap map, StageTheme theme)
        {
            var view = area.gameObject.AddComponent<StarBoardView>();
            view.Build(area, map, theme);
            return view;
        }

        void Build(RectTransform areaRect, StarMap m, StageTheme t)
        {
            area = areaRect; map = m; theme = t;
            grid = UiFactory.Rect("Grid", area);
            grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(0.5f, 0.5f);
            tiles = new StarTileView[map.Width, map.Height];
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                    tiles[x, y] = StarTileView.Create(grid, "Tile_" + x + "_" + y, map.KindAt(x, y), theme);
            BuildTravelLayer();
            Relayout();
        }

        void BuildTravelLayer()
        {
            travelLayer = UiFactory.Rect("SyncopationTravel", grid);
            UiFactory.Stretch(travelLayer);
            Color route = StarVisuals.ItemColor(ItemKind.Syncopation);
            for (int i = 0; i < travelRoute.Length; i++)
                travelRoute[i] = TravelImage("Route_" + i, null, new Color(route.r, route.g, route.b, 0.4f));
            for (int i = 0; i < travelTrail.Length; i++)
                travelTrail[i] = TravelImage("Trail_" + i, null, route);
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
        }

        void Relayout()
        {
            Vector2 s = area.rect.size;
            lastAreaSize = s;
            if (s.x <= 0f || s.y <= 0f) return;
            float cell = Mathf.Floor(Mathf.Min(s.x / map.Width, s.y / map.Height));
            float gap = cell * 0.08f;
            grid.sizeDelta = new Vector2(cell * map.Width, cell * map.Height);
            grid.anchoredPosition = Vector2.zero;
            cellSize = cell;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    tiles[x, y].SetPosition(CellCenter(new Vector2Int(x, y)));
                    tiles[x, y].SetSize(cell - gap);
                }
            LayoutTravel();
        }

        Vector2 CellCenter(Vector2Int cell) => new Vector2(cell.x + 0.5f, -cell.y - 0.5f) * cellSize;

        public void BeginSyncopationTravel(Vector2Int[] cells)
        {
            travelCells = cells;
            travelLayer.gameObject.SetActive(true);
            SetSyncopationProgress(0f);
        }

        public void SetSyncopationProgress(float progress)
        {
            travelProgress = Mathf.Clamp01(progress);
            LayoutTravel();
        }

        public void EndSyncopationTravel()
        {
            travelCells = null;
            travelLayer.gameObject.SetActive(false);
        }

        void LayoutTravel()
        {
            if (travelCells == null) return;
            float distance = travelProgress * travelRoute.Length;
            int segment = Mathf.Min(Mathf.FloorToInt(distance), travelRoute.Length - 1);
            for (int i = 0; i < travelRoute.Length; i++)
            {
                Vector2 from = CellCenter(travelCells[i]);
                Vector2 to = CellCenter(travelCells[i + 1]);
                SetTravelLine(travelRoute[i], from, to, cellSize * 0.06f);
                SetTravelLine(travelTrail[i], from, Vector2.Lerp(from, to, distance - i), cellSize * 0.09f);
            }
            Vector2 position = Vector2.Lerp(CellCenter(travelCells[segment]), CellCenter(travelCells[segment + 1]), distance - segment);
            landingRing.anchoredPosition = CellCenter(travelCells[travelRoute.Length]);
            landingRing.sizeDelta = Vector2.one * (cellSize * 0.63f);
            travelPlayer.anchoredPosition = position;
            travelPlayer.sizeDelta = Vector2.one * (cellSize * 0.40f);
            travelShine.anchoredPosition = position + new Vector2(-0.06f, 0.06f) * cellSize;
            travelShine.sizeDelta = Vector2.one * (cellSize * 0.12f);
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
                foreach (var t in aimState.VisibleTargets) aimTargets.Add(t);
                foreach (var p in aimState.Path) aimPath.Add(p);
            }
            var current = puzzle.Current;
            var ret = puzzle.ReturnPoint;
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
                        isCurrent && travelCells != null);
                    tiles[x, y].SetChordLabel(chordName != null ? chordName(c) : "");
                }
            if (travelCells != null) travelLayer.SetAsLastSibling();
        }
    }
}
