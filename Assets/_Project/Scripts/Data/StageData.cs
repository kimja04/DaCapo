using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>칸의 종류. 맵 글자(layout)와 1:1로 대응합니다.</summary>
    public enum TileKind { Floor, Wall, Start, Goal, ItemRest }

    /// <summary>
    /// 스테이지 하나의 "설계도" 파일. 맵 모양, 박자, 곡, 테마가 들어 있습니다.
    /// 새 스테이지를 만들 때는 이 파일만 복제해서 값을 바꾸면 됩니다. (코드 수정 없음)
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Stage Data", fileName = "Stage")]
    public class StageData : ScriptableObject
    {
        [Header("표시")]
        public string stageLabel = "STAGE 1";
        public string title = "첫 합주의 기억";

        [Header("맵  (맨 윗줄이 맵의 맨 위)   #=벽   .=빈칸   S=출발   G=도착   r=쉼표 아이템")]
        [TextArea(6, 14)]
        public string layout =
            "#..#..##....\n" +
            ".#..#.....rG\n" +
            "#.##......#.\n" +
            ".........#.#\n" +
            ".#....##..#.\n" +
            "S....#..#...";

        [Header("박자")]
        public int totalBeats = 16;
        public int bpm = 96;

        [Header("소리 (M5에서 사용)")]
        public AudioClip song;

        [Header("이 스테이지의 테마(색, 글꼴)")]
        public StageTheme theme;

        // ---- 아래는 layout 글자를 해석한 결과 (파일에 저장되지 않고 필요할 때 계산) ----
        TileKind[,] grid;
        string parsedLayout;
        int width, height;
        Vector2Int start = new Vector2Int(-1, -1);
        Vector2Int goal = new Vector2Int(-1, -1);

        public int Width { get { EnsureParsed(); return width; } }
        public int Height { get { EnsureParsed(); return height; } }
        public Vector2Int Start { get { EnsureParsed(); return start; } }
        public Vector2Int Goal { get { EnsureParsed(); return goal; } }

        /// <summary>x = 가로 칸(왼쪽이 0), y = 세로 칸(맨 윗줄이 0)</summary>
        public TileKind GetKind(int x, int y)
        {
            EnsureParsed();
            if (x < 0 || y < 0 || x >= width || y >= height) return TileKind.Wall;
            return grid[x, y];
        }

        /// <summary>맵에 있는 해당 종류의 칸 개수 (예: 아이템 칸이 몇 개인지)</summary>
        public int CountTiles(TileKind kind)
        {
            EnsureParsed();
            int count = 0;
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    if (grid[x, y] == kind) count++;
            return count;
        }

        void EnsureParsed()
        {
            if (grid != null && parsedLayout == layout) return;

            var lines = new List<string>();
            foreach (var raw in (layout ?? "").Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length > 0) lines.Add(line);
            }

            height = lines.Count;
            width = 0;
            foreach (var line in lines) width = Mathf.Max(width, line.Length);

            grid = new TileKind[Mathf.Max(width, 1), Mathf.Max(height, 1)];
            start = new Vector2Int(-1, -1);
            goal = new Vector2Int(-1, -1);

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    char ch = x < lines[y].Length ? lines[y][x] : '.';
                    switch (ch)
                    {
                        case '#': grid[x, y] = TileKind.Wall; break;
                        case 'S': grid[x, y] = TileKind.Start; start = new Vector2Int(x, y); break;
                        case 'G': grid[x, y] = TileKind.Goal; goal = new Vector2Int(x, y); break;
                        case 'r':
                        case 'R': grid[x, y] = TileKind.ItemRest; break;
                        default: grid[x, y] = TileKind.Floor; break;
                    }
                }
            }
            parsedLayout = layout;
        }

#if UNITY_EDITOR
        // Inspector에서 값을 고칠 때마다 실행되어, 흔한 실수를 Console에 알려 줍니다.
        void OnValidate()
        {
            grid = null;
            EnsureParsed();
            if (start.x < 0) Debug.LogWarning($"[{name}] 맵에 출발점 S가 없습니다.", this);
            if (goal.x < 0) Debug.LogWarning($"[{name}] 맵에 도착점 G가 없습니다.", this);
            var rows = (layout ?? "").Split('\n');
            int firstLen = -1;
            foreach (var r in rows)
            {
                var t = r.Trim();
                if (t.Length == 0) continue;
                if (firstLen < 0) firstLen = t.Length;
                else if (t.Length != firstLen) { Debug.LogWarning($"[{name}] 맵의 줄 길이가 서로 다릅니다.", this); break; }
            }
        }
#endif
    }
}
