using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 칸별 코드 테스트의 화면 표시 (docs/sound-design.md "칸별 코드 테스트").
    ///  - 칸마다 아래쪽에 코드 이름을 작게 표시합니다 (설정의 Show Labels, 플레이 중 F8).
    ///  - 화면 왼쪽 위에 지금 설정(백킹, 타이밍, 배치)과 전환 키를 한 줄로 보여 줍니다.
    /// BoardView·TileView는 고치지 않고, BoardView가 만든 칸(Grid/Tile_x_y) 아래에 글자만 덧붙입니다.
    /// </summary>
    public sealed class ChordCellOverlay
    {
        ChordCellPlayer player;
        Text status;
        readonly List<KeyValuePair<Vector2Int, Text>> labels = new List<KeyValuePair<Vector2Int, Text>>();

        public static ChordCellOverlay Create(RectTransform canvasRoot, BoardView board, StageData stage, ChordCellPlayer player)
        {
            var overlay = new ChordCellOverlay { player = player };
            overlay.Build(canvasRoot, board, stage);
            return overlay;
        }

        void Build(RectTransform root, BoardView board, StageData stage)
        {
            var theme = stage.theme;
            var labelColor = new Color(theme.textPrimary.r, theme.textPrimary.g, theme.textPrimary.b, 0.9f);
            for (int y = 0; y < stage.Height; y++)
            {
                for (int x = 0; x < stage.Width; x++)
                {
                    if (stage.GetKind(x, y) == TileKind.Wall) continue;
                    var tile = board.transform.Find("Grid/Tile_" + x + "_" + y);
                    if (tile == null) continue;
                    var label = UiFactory.Label("ChordName", tile, "", 18, labelColor, TextAnchor.LowerCenter, FontStyle.Bold);
                    UiFactory.Stretch(label.rectTransform);
                    label.rectTransform.offsetMin = new Vector2(0f, 5f);
                    labels.Add(new KeyValuePair<Vector2Int, Text>(new Vector2Int(x, y), label));
                }
            }
            if (labels.Count == 0) Debug.LogWarning("ChordCellOverlay: 칸을 찾지 못해 코드 이름을 표시할 수 없습니다.");

            // 상단 바 바로 아래, 왼쪽 (오른쪽은 청음 개발용 표시 자리)
            status = UiFactory.Label("ChordTestStatus", root, "", 20, theme.textMuted, TextAnchor.MiddleLeft);
            status.rectTransform.anchorMin = status.rectTransform.anchorMax = new Vector2(0f, 1f);
            status.rectTransform.pivot = new Vector2(0f, 1f);
            status.rectTransform.anchoredPosition = new Vector2(64f, -157f);
            status.rectTransform.sizeDelta = new Vector2(1300f, 28f);

            player.Changed += Refresh;
            Refresh();
        }

        void Refresh()
        {
            if (status == null) return; // 씬이 닫힌 뒤
            status.text = player.StatusText();
            foreach (var pair in labels)
            {
                if (pair.Value == null) continue;
                pair.Value.text = player.ShowLabels ? player.NameAt(pair.Key) : "";
            }
        }
    }
}
