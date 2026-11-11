using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 맵 전체를 그리는 컴포넌트. StageData의 칸 정보를 읽어 TileView를 가로 x 세로 개수만큼 만들고,
    /// 주어진 영역(area)에 꽉 차도록 칸 크기를 자동으로 계산합니다.
    /// 그래서 맵이 12x6이든 10x7이든, 화면 비율이 바뀌든 코드를 고칠 필요가 없습니다.
    /// </summary>
    public class BoardView : MonoBehaviour
    {
        StageData stage;
        StageTheme theme;
        RectTransform area;   // 맵이 들어갈 영역
        RectTransform grid;   // 칸들을 담는 상자
        TileView[,] tiles;
        Vector2 lastAreaSize = new Vector2(-1f, -1f);
        float cellSize;       // 칸 하나가 차지하는 크기 (틈 포함)

        // ---- 꿈속 연습실: 통짜 맵 그림(회색 + 컬러) ----
        // 회색 그림 위에 컬러 그림을 겹치고, 컬러의 투명도 = 사용한 박 / 전체 박.
        // 투명도가 곧 "맵 전체의 채도"가 되므로 1박 움직일 때마다 맵 전체가 같은 만큼 색을 되찾는다.
        bool dream;
        RectTransform boardLayer;
        Image boardGrayImg, boardColorImg;
        float colorTarget, colorCurrent;
        public float ColorAmount { get { return colorCurrent; } }

        public static BoardView Create(RectTransform area, StageData stage)
        {
            var view = area.gameObject.AddComponent<BoardView>();
            view.Build(area, stage);
            return view;
        }

        void Build(RectTransform areaRect, StageData stageData)
        {
            area = areaRect;
            stage = stageData;
            theme = stageData.theme;

            grid = UiFactory.Rect("Grid", area);
            grid.anchorMin = grid.anchorMax = grid.pivot = new Vector2(0.5f, 0.5f);

            dream = stage.art != null && stage.art.Dream;
            if (dream)
            {
                boardLayer = UiFactory.Rect("DreamBoard", grid);
                boardLayer.anchorMin = boardLayer.anchorMax = new Vector2(0f, 1f);
                boardLayer.pivot = new Vector2(0f, 1f);
                boardGrayImg = UiFactory.Img("Gray", boardLayer, stage.art.boardGray, Color.white);
                UiFactory.Stretch(boardGrayImg.rectTransform);
                boardColorImg = UiFactory.Img("Color", boardLayer, stage.art.boardColor, new Color(1f, 1f, 1f, 0f));
                UiFactory.Stretch(boardColorImg.rectTransform);
                boardGrayImg.raycastTarget = boardColorImg.raycastTarget = false;
            }

            tiles = new TileView[stage.Width, stage.Height];
            for (int y = 0; y < stage.Height; y++)
                for (int x = 0; x < stage.Width; x++)
                    tiles[x, y] = TileView.Create(grid, "Tile_" + x + "_" + y, stage.GetKind(x, y), theme, stage.art);

            Relayout();
        }

        // LateUpdate는 매 프레임 마지막에 Unity가 불러 줍니다.
        // 화면 크기가 바뀌었을 때만 칸 크기를 다시 계산합니다.
        void LateUpdate()
        {
            if ((area.rect.size - lastAreaSize).sqrMagnitude > 0.01f) Relayout();
        }

        void Relayout()
        {
            Vector2 areaSize = area.rect.size;
            lastAreaSize = areaSize;
            if (areaSize.x <= 0f || areaSize.y <= 0f) return;

            int w = stage.Width, h = stage.Height;
            float cell = Mathf.Floor(Mathf.Min(areaSize.x / w, areaSize.y / h));
            float gap = dream ? 0f : cell * 0.08f;
            if (dream)
            {
                float pad = stage.art.boardPad * cell;
                boardLayer.sizeDelta = new Vector2(cell * w + 2f * pad, cell * (h + stage.art.boardSlab) + 2f * pad);
                boardLayer.anchoredPosition = new Vector2(-pad, pad);
            }

            grid.sizeDelta = new Vector2(cell * w, cell * h);
            grid.anchoredPosition = Vector2.zero;

            cellSize = cell;
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // 칸 중심 위치 (격자 왼쪽 위 모서리 기준)
                    tiles[x, y].SetPosition(new Vector2(x * cell + cell * 0.5f, -(y * cell + cell * 0.5f)));
                    tiles[x, y].SetSize(cell - gap);
                }
            }
        }

        /// <summary>화면 좌표(마우스 위치)가 맵의 어느 칸인지 알려 줍니다. 맵 밖이면 false</summary>
        public bool TryGetCell(Vector2 screenPoint, out Vector2Int cell)
        {
            cell = default;
            if (cellSize <= 0f) return false;
            // Overlay 캔버스는 카메라 없이(null) 변환한다.
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(grid, screenPoint, null, out Vector2 local))
                return false;

            Vector2 size = grid.rect.size;                 // 격자의 기준점(pivot)이 중심이라서
            float gx = local.x + size.x * 0.5f;            // 왼쪽 위 모서리 기준으로 바꿔 준다
            float gy = size.y * 0.5f - local.y;
            if (gx < 0f || gy < 0f || gx >= size.x || gy >= size.y) return false;

            cell = new Vector2Int(Mathf.FloorToInt(gx / cellSize), Mathf.FloorToInt(gy / cellSize));
            return true;
        }

        void Update()
        {
            if (!dream) return;
            colorCurrent = Mathf.Abs(colorTarget - colorCurrent) < 0.0005f
                ? colorTarget
                : Mathf.Lerp(colorCurrent, colorTarget, 1f - Mathf.Exp(-Time.deltaTime * 7f));
            boardColorImg.color = new Color(1f, 1f, 1f, colorCurrent);
        }

        /// <summary>색 복원 정도를 즉시 맞춥니다(시작할 때나 검사용). 평소에는 부드럽게 따라갑니다.</summary>
        public void SnapColor() { colorCurrent = colorTarget; if (dream) boardColorImg.color = new Color(1f, 1f, 1f, colorCurrent); }

        public void PlayEnter(Vector2Int cell) { tiles[cell.x, cell.y].PlayEnter(); }
        public void PlayReject(Vector2Int cell) { tiles[cell.x, cell.y].Shake(); }

        public void ShowState(PuzzleState state)
        {
            for(int y=0;y<stage.Height;y++)for(int x=0;x<stage.Width;x++)
                tiles[x,y].SetCollected(state.IsCollected(new Vector2Int(x,y)));
            ShowPath(state.Path, state.BeatsUsed,state);
            colorTarget = Mathf.Clamp01(state.BeatsUsed / (float)Mathf.Max(1, stage.totalBeats));
            ShowHints(state);
            foreach (var tile in tiles) tile.SetCarryingRepeat(false);
            tiles[state.Current.x, state.Current.y].SetCarryingRepeat(state.HasRepeatMarker);
        }

        /// <summary>지금 위치에서 갈 수 있는 이웃 칸에 점선 상자와 화살표를 보여 줍니다.</summary>
        void ShowHints(PuzzleState state)
        {
            foreach (var tile in tiles) tile.SetHint(false, Vector2Int.zero);
            if (!dream || stage.art.hintBox == null) return;
            for (int i = 0; i < 4; i++)
            {
                var dir = (Direction)i;
                if (state.CheckMove(dir) != MoveResult.Moved) continue;
                var v = PuzzleState.ToVector(dir);
                var c = state.Current + v;
                tiles[c.x, c.y].SetHint(true, v);
            }
        }

        public void PlayRouteWarning(Vector2Int cell,Color color){tiles[cell.x,cell.y].PlayFeedback(color);}

        public void ShowRouteWeights(PuzzleState state, Reachability[] choices, bool visible)
        {
            foreach(var tile in tiles)tile.SetRouteLabel(null,Color.white);
            if(!visible)return;
            for(int i=0;i<4;i++)
            {
                if(state.CheckMove((Direction)i)!=MoveResult.Moved)continue;
                var cell=state.Current+PuzzleState.ToVector((Direction)i);
                var value=choices[i];
                tiles[cell.x,cell.y].SetRouteLabel(value==Reachability.Solvable?"가능":value==Reachability.Impossible?"불가":"?",
                    value==Reachability.Solvable?new Color(0.55f,1,0.7f):value==Reachability.Impossible?new Color(1,0.5f,0.45f):Color.gray);
            }
        }

        /// <summary>
        /// 지나온 길을 표시합니다. path[0]은 출발 칸, 마지막 원소는 현재 캐릭터가 있는 칸입니다.
        /// currentBeat는 지금까지 사용한 박 수입니다.
        ///
        /// 색은 "몇 번째 박인가"로 정해집니다: 1박은 보라색, 마지막 박(전체 박 수)은 주황색.
        /// 그래서 한 번 칠해진 칸의 색은 바뀌지 않고, 새 칸에 들어갈 때 켜지는 빛(간접등)도
        /// 그 박의 색을 그대로 따라갑니다. (초반엔 보랏빛, 끝으로 갈수록 주황빛)
        /// </summary>
        public void ShowPath(IReadOnlyList<PathStep> path, int currentBeat,PuzzleState state=null)
        {
            foreach (var tile in tiles) tile.SetState(TileState.Normal);
            if (path == null || path.Count == 0) return;

            float total = Mathf.Max(1, stage.totalBeats);
            int last = path.Count - 1;
            for (int i = 0; i < last; i++)
            {
                var c = path[i].Cell;
                tiles[c.x, c.y].SetState(TileState.Visited, state!=null&&state.IsRepeatSegment(c)?theme.repeatPathColor:theme.PathColor(path[i].Beat / total));
            }
            var cur = path[last].Cell;
            // 현재 칸 색은 "지금까지 쓴 박"(쉼표로 쉰 박 포함) 기준이라 쉬고 나면 색이 한 단계 더 진행된다.
            tiles[cur.x, cur.y].SetState(TileState.Current, state!=null&&state.IsRepeatSegment(cur)?theme.repeatPathColor:theme.PathColor(currentBeat / total));
        }
    }
}
