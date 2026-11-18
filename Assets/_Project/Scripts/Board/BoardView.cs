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
    public partial class BoardView : MonoBehaviour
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
        // 키 큰 가구: 칸 단위 조각으로 잘라 두고, 캐릭터가 가까우면 조각별로 흐리게 한다.
        sealed class FurnStrip { public Vector2Int cell; public Image gray, color; public float occ = 1f; }
        readonly List<FurnStrip> strips = new List<FurnStrip>();
        RectTransform furnLayer, overlayLayer;
        Vector2Int playerCell = new Vector2Int(-99, -99);
        public float ColorAmount { get { return colorCurrent; } }

        // ---- 연출 (도돌이표 점프 / 클리어 / 박자 펄스) ----
        sealed class Fx { public Image img; public float t, dur; public System.Action<Image, float> step; }
        readonly List<Fx> fxList = new List<Fx>();
        RectTransform fxLayer;
        Image boardGlow;
        float pulseValue;
        int shownBeats; bool shownSuccess;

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
            if (theme.modernUi) { BuildModern(); return; }   // 모던 UI: BoardView.Modern.cs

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

                // 맵 아래에 깔리는 은은한 푸른 빛. 박마다 살짝 커졌다 가라앉는다.
                boardGlow = UiFactory.Img("BoardGlow", grid, SpriteFactory.SoftCircle(), new Color(0.55f, 0.65f, 1f, 0.1f));
                boardGlow.rectTransform.anchorMin = boardGlow.rectTransform.anchorMax = new Vector2(0f, 1f);
                boardGlow.transform.SetSiblingIndex(0);
            }

            if (dream)
            {
                furnLayer = UiFactory.Rect("Furniture", grid);
                furnLayer.anchorMin = furnLayer.anchorMax = new Vector2(0f, 1f);
                furnLayer.pivot = new Vector2(0f, 1f);
                overlayLayer = UiFactory.Rect("TileTops", grid);
                overlayLayer.anchorMin = overlayLayer.anchorMax = new Vector2(0f, 1f);
                overlayLayer.pivot = new Vector2(0f, 1f);
                overlayLayer.sizeDelta = Vector2.zero;
            }

            tiles = new TileView[stage.Width, stage.Height];
            for (int y = 0; y < stage.Height; y++)
                for (int x = 0; x < stage.Width; x++)
                    tiles[x, y] = TileView.Create(grid, "Tile_" + x + "_" + y, stage.GetKind(x, y), theme, stage.art, overlayLayer);

            if (dream)
            {
                BuildFurniture();
                // 그리는 순서: 바닥 → (칸의 길 표시) → 키 큰 가구 → 아이템·힌트·캐릭터
                furnLayer.SetAsLastSibling();
                overlayLayer.SetAsLastSibling();
            }

            Relayout();
        }

        // LateUpdate는 매 프레임 마지막에 Unity가 불러 줍니다.
        // 화면 크기가 바뀌었을 때만 칸 크기를 다시 계산합니다.
        void LateUpdate()
        {
            if (modern)
            {
                if ((area.rect.size - lastAreaSize).sqrMagnitude > 0.01f) RelayoutModern();
                return;
            }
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
                float padTop = stage.art.boardPadTop * cell;
                boardLayer.sizeDelta = new Vector2(cell * w + 2f * pad, cell * (h + stage.art.boardSlab) + pad + padTop);
                boardLayer.anchoredPosition = new Vector2(-pad, padTop);
                LayoutFurniture(cell);
                boardGlow.rectTransform.sizeDelta = new Vector2(cell * w * 1.35f, cell * h * 1.45f);
                boardGlow.rectTransform.anchoredPosition = new Vector2(cell * w * 0.5f, -cell * h * 0.5f);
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

        // 가구 그림을 칸 단위 조각(위쪽 칸 침범 부분 포함)으로 잘라 이미지를 만든다.
        void BuildFurniture()
        {
            var art = stage.art;
            if (art.furnColor == null || art.furnGray == null) return;
            var texC = art.furnColor.texture; var texG = art.furnGray.texture;
            float ppu = texC.width / (84f * (stage.Width + 2f * art.boardPad)); // 칸 84단위 기준 텍스처 픽셀/단위
            float cellPx = 84f * ppu, extPx = 84f * art.furnExtend * ppu;
            for (int y = 0; y < stage.Height; y++)
                for (int x = 0; x < stage.Width; x++)
                {
                    if (stage.GetKind(x, y) != TileKind.Wall) continue;
                    bool northFree = y == 0 || stage.GetKind(x, y - 1) != TileKind.Wall;
                    float ext = northFree ? extPx : 0f;
                    float px0 = (x * 84f + art.boardPad * 84f) * ppu;
                    float py0 = (y * 84f + art.boardPadTop * 84f) * ppu - ext;
                    float h = cellPx + ext;
                    var strip = new FurnStrip { cell = new Vector2Int(x, y) };
                    strip.gray = MakeStrip(texG, px0, py0, cellPx, h, art);
                    strip.color = MakeStrip(texC, px0, py0, cellPx, h, art);
                    strip.color.color = new Color(1f, 1f, 1f, 0f);
                    strips.Add(strip);
                }
        }

        Image MakeStrip(Texture2D tex, float px0, float py0, float w, float h, StageArt art)
        {
            var sprite = Sprite.Create(tex, new Rect(px0, tex.height - (py0 + h), w, h), new Vector2(0f, 1f), 100f, 0, SpriteMeshType.FullRect);
            var img = UiFactory.Img("Furn", furnLayer, sprite, Color.white);
            img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
            img.rectTransform.pivot = new Vector2(0f, 1f);
            return img;
        }

        void LayoutFurniture(float cell)
        {
            var art = stage.art;
            if (furnLayer == null) return;
            float pad = art.boardPad * cell, padTop = art.boardPadTop * cell;
            furnLayer.sizeDelta = Vector2.zero;
            furnLayer.anchoredPosition = new Vector2(-pad, padTop);
            foreach (var s in strips)
            {
                bool northFree = s.cell.y == 0 || stage.GetKind(s.cell.x, s.cell.y - 1) != TileKind.Wall;
                float ext = northFree ? art.furnExtend * cell : 0f;
                var pos = new Vector2(pad + s.cell.x * cell, -(padTop + s.cell.y * cell - ext));
                foreach (var img in new[] { s.gray, s.color })
                {
                    img.rectTransform.anchoredPosition = pos;
                    img.rectTransform.sizeDelta = new Vector2(cell, cell + ext);
                }
            }
        }

        void UpdateFurniture()
        {
            float k = 1f - Mathf.Exp(-Time.deltaTime * 9f);
            foreach (var s in strips)
            {
                int d = Mathf.Max(Mathf.Abs(s.cell.x - playerCell.x), Mathf.Abs(s.cell.y - playerCell.y));
                float target = d <= 1 ? 0.30f : d == 2 ? 0.70f : 1f; // 가까울수록 흐려져 뒤 칸이 비쳐 보인다
                s.occ = Mathf.Lerp(s.occ, target, k);
                s.gray.color = new Color(1f, 1f, 1f, s.occ);
                s.color.color = new Color(1f, 1f, 1f, s.occ * colorCurrent);
            }
        }

        void Update()
        {
            if (modern) { UpdateModern(); return; }
            if (!dream) return;
            UpdateFx();
            UpdateFurniture();
            colorCurrent = Mathf.Abs(colorTarget - colorCurrent) < 0.0005f
                ? colorTarget
                : Mathf.Lerp(colorCurrent, colorTarget, 1f - Mathf.Exp(-Time.deltaTime * 7f));
            boardColorImg.color = new Color(1f, 1f, 1f, colorCurrent);
        }

        /// <summary>색 복원 정도를 즉시 맞춥니다(시작할 때나 검사용). 평소에는 부드럽게 따라갑니다.</summary>
        public void SnapColor() { colorCurrent = colorTarget; if (dream) boardColorImg.color = new Color(1f, 1f, 1f, colorCurrent); }

        public void PlayEnter(Vector2Int cell) { if (modern) { PlayEnterModern(cell); return; } tiles[cell.x, cell.y].PlayEnter(); }
        public void PlayReject(Vector2Int cell) { if (modern) { PlayRejectModern(cell); return; } tiles[cell.x, cell.y].Shake(); }

        public void ShowState(PuzzleState state)
        {
            if (modern) { ShowStateModern(state); return; }
            for(int y=0;y<stage.Height;y++)for(int x=0;x<stage.Width;x++)
                tiles[x,y].SetCollected(state.IsCollected(new Vector2Int(x,y)));
            ShowPath(state.Path, state.BeatsUsed,state);
            DetectEffects(state);
            playerCell = state.Current;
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

        /// <summary>박자 신호(1→0)를 받아 맵 아래 빛을 뛰게 한다.</summary>
        public void SetPulse(float value) { pulseValue = value; }

        RectTransform FxLayer()
        {
            if (fxLayer == null)
            {
                fxLayer = UiFactory.Rect("Effects", grid);
                fxLayer.anchorMin = fxLayer.anchorMax = fxLayer.pivot = new Vector2(0f, 1f);
                fxLayer.sizeDelta = Vector2.zero;
            }
            fxLayer.SetAsLastSibling(); // 이동 연출로 칸이 위로 올라와도 효과가 항상 가장 위
            return fxLayer;
        }

        Vector2 CellCenter(Vector2Int c) { return new Vector2(c.x * cellSize + cellSize * 0.5f, -(c.y * cellSize + cellSize * 0.5f)); }

        Fx AddFx(Sprite sprite, Color color, float dur, float delay, System.Action<Image, float> step)
        {
            var img = UiFactory.Img("Fx", FxLayer(), sprite, color);
            img.raycastTarget = false;
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
            var fx = new Fx { img = img, t = -delay, dur = dur, step = step };
            img.enabled = delay <= 0f;
            fxList.Add(fx);
            return fx;
        }

        void ClearFx()
        {
            foreach (var fx in fxList) if (fx.img != null) Destroy(fx.img.gameObject);
            fxList.Clear();
        }

        void UpdateFx()
        {
            if (boardGlow != null)
            {
                var c = boardGlow.color; c.a = 0.10f + 0.30f * pulseValue; boardGlow.color = c;
            }
            for (int i = fxList.Count - 1; i >= 0; i--)
            {
                var fx = fxList[i];
                fx.t += Time.deltaTime;
                if (fx.t < 0f) continue;
                fx.img.enabled = true;
                float p = Mathf.Clamp01(fx.t / fx.dur);
                fx.step(fx.img, p);
                if (p >= 1f) { Destroy(fx.img.gameObject); fxList.RemoveAt(i); }
            }
        }

        void DetectEffects(PuzzleState state)
        {
            if (!dream) { shownBeats = state.BeatsUsed; return; }
            if (state.BeatsUsed < shownBeats) ClearFx();                 // 되돌리기/처음부터
            for (int i = Mathf.Max(0, shownBeats); i < state.BeatsUsed; i++)
            {
                var slot = state.Beats[i];
                if (slot.Return != ReturnKind.None) PlayJump(slot);
            }
            bool success = state.Status == Outcome.Success;
            if (success && !shownSuccess) PlayClear(state);
            shownSuccess = success;
            shownBeats = state.BeatsUsed;
        }

        // 도돌이표/D.C. 발동: 들어간 칸에서 돌아갈 칸까지 빛줄기가 쏜 뒤, 두 칸에 파동이 퍼진다.
        void PlayJump(BeatSlot slot)
        {
            Color c = slot.Return == ReturnKind.DaCapo ? new Color(1f, 0.5f, 0.42f) : new Color(0.74f, 0.62f, 1f);
            Vector2 a = CellCenter(slot.EntryCell), b = CellCenter(slot.Cell);
            Vector2 mid = (a + b) * 0.5f, d = b - a;
            float len = d.magnitude, angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
            float thick = cellSize * 0.55f;
            AddFx(SpriteFactory.SoftCircle(), c, 0.75f, 0f, (img, p) =>
            {
                var rt = img.rectTransform;
                rt.anchoredPosition = mid; rt.localRotation = Quaternion.Euler(0f, 0f, angle);
                rt.sizeDelta = new Vector2(len + cellSize, thick * (1f - 0.5f * p));
                var col = c; col.a = 0.95f * (1f - p) * (1f - p); img.color = col;
            });
            AddFx(SpriteFactory.Circle(), Color.white, 0.35f, 0f, (img, p) =>
            {
                var rt = img.rectTransform; rt.anchoredPosition = a; rt.sizeDelta = Vector2.one * cellSize * Mathf.Lerp(0.4f, 1.0f, p);
                var col = Color.Lerp(Color.white, c, p); col.a = 0.9f * (1f - p); img.color = col;
            });
            for (int k = 0; k < 2; k++)
            {
                Vector2 at = k == 0 ? a : b; float delay = k == 0 ? 0f : 0.18f;
                for (int r = 0; r < 2; r++)
                    AddFx(SpriteFactory.Ring(0.05f), c, 0.7f, delay + r * 0.16f, (img, p) =>
                    {
                        var rt = img.rectTransform; rt.anchoredPosition = at;
                        rt.sizeDelta = Vector2.one * cellSize * Mathf.Lerp(0.6f, 2.6f, 1f - (1f - p) * (1f - p));
                        var col = c; col.a = 0.85f * (1f - p); img.color = col;
                    });
            }
        }

        // 클리어: 금빛 번쩍임 + 도착 칸의 파동 + 아래에서 위로 떠오르는 음표들
        void PlayClear(PuzzleState state)
        {
            var gold = new Color(1f, 0.88f, 0.55f);
            float gw = cellSize * stage.Width, gh = cellSize * stage.Height;
            AddFx(null, gold, 1.1f, 0f, (img, p) =>
            {
                var rt = img.rectTransform; rt.anchoredPosition = new Vector2(gw * 0.5f, -gh * 0.5f);
                rt.sizeDelta = new Vector2(gw * 1.6f, gh * 1.6f);
                var col = gold; col.a = 0.45f * (1f - p) * (1f - p); img.color = col;
            });
            Vector2 goal = CellCenter(state.Current);
            for (int r = 0; r < 3; r++)
                AddFx(SpriteFactory.Ring(0.05f), gold, 1.0f, r * 0.22f, (img, p) =>
                {
                    var rt = img.rectTransform; rt.anchoredPosition = goal;
                    rt.sizeDelta = Vector2.one * cellSize * Mathf.Lerp(0.8f, 5.5f, 1f - (1f - p) * (1f - p));
                    var col = gold; col.a = 0.9f * (1f - p); img.color = col;
                });
            var glyphs = stage.art.noteGlyphs;
            if (glyphs == null || glyphs.Length == 0) return;
            Color[] palette = { new Color(1f, .85f, .63f), new Color(1f, .61f, .81f), new Color(.62f, .9f, 1f), new Color(.8f, .74f, 1f) };
            for (int i = 0; i < 30; i++)
            {
                float rx = Hash(i, 3), ry = Hash(i, 5), rs = Hash(i, 7), rp = Hash(i, 9);
                Vector2 start = new Vector2(rx * gw, -gh * (0.45f + 0.5f * ry));
                float rise = cellSize * (3.2f + 3f * rs), size = cellSize * (0.7f + 0.8f * rs), sway = cellSize * (0.3f + 0.4f * rp);
                var col0 = palette[i % palette.Length]; float delay = 0.05f * (i % 10) + 0.1f * Hash(i, 11);
                AddFx(glyphs[i % glyphs.Length], col0, 2.0f, delay, (img, p) =>
                {
                    var rt = img.rectTransform;
                    rt.sizeDelta = new Vector2(1.375f, 1f) * size;
                    rt.anchoredPosition = start + new Vector2(Mathf.Sin(p * 6f + rp * 6.28f) * sway, rise * (1f - (1f - p) * (1f - p)));
                    rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(p * 5f + rp * 6.28f) * 14f);
                    var col = col0; col.a = Mathf.Sin(p * Mathf.PI) * 0.95f; img.color = col;
                });
            }
        }

        static float Hash(float a, float b) { float t = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f; return t - Mathf.Floor(t); }

        public void PlayRouteWarning(Vector2Int cell,Color color){if(modern)return;tiles[cell.x,cell.y].PlayFeedback(color);}

        public void ShowRouteWeights(PuzzleState state, Reachability[] choices, bool visible)
        {
            if(modern)return;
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
