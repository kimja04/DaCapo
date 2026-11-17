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
            Relayout();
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
                    tiles[x, y].SetPosition(new Vector2(x * cell + cell * 0.5f, -(y * cell + cell * 0.5f)));
                    tiles[x, y].SetSize(cell - gap);
                }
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
                foreach (var t in aimState.Targets) aimTargets.Add(t);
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
                    tiles[x, y].SetState(visited, c == current, puzzle.IsPicked(c), color, mark, ret.HasValue && ret.Value == c);
                    tiles[x, y].SetChordLabel(chordName != null ? chordName(c) : "");
                }
        }
    }
}
