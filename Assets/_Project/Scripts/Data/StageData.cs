using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>칸의 종류. 맵 글자(layout)와 1:1로 대응합니다.</summary>
    // 기존 값의 순서를 유지해야 저장된 스테이지와 호환됩니다.
    public enum TileKind { Floor, Wall, Start, Goal, ItemRest, ItemRepeatStart, ItemRepeatEnd, ItemPitchUp, ItemDaCapo }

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

        [Header("맵: #=벽 .=빈칸 S=출발 G=도착 r=쉼표 [=도돌이표 시작 ]=끝 D=다카포")]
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

        [Header("이동 중 음악")]
        [Tooltip("켜면 이동마다 곡을 자르지 않고 이어 재생합니다. 끄면 기존 한 박 조각 재생으로 돌아갑니다.")]
        public bool continuousMusic = true;
        [Min(0.1f)] public float musicIdleDelay = 1f;
        [Range(0.02f, 0.3f)] public float musicFadeSeconds = 0.1f;
        [Tooltip("도돌이표/D.C. 복귀 때 이전 구간과 저장 구간을 겹치는 시간")]
        [Range(0.04f, 0.4f)] public float musicRepeatFadeSeconds = 0.18f;
        [Tooltip("경로 피드백: 원곡의 음높이를 바꿀 때 이전 음과 겹쳐 전환하는 시간")]
        [Range(0.08f, 0.4f)] public float musicPitchFadeSeconds = 0.22f;
        [Tooltip("쉼표로 소리를 줄이고 다시 키우는 시간. 무음 한 박과 별도입니다.")]
        [Range(0.02f, 0.3f)] public float musicRestFadeSeconds = 0.12f;
        [Tooltip("입력 대기 시간이 지나면 다음 음악 박 경계에서 부드럽게 멈춥니다.")]
        public bool pauseMusicOnBeat = true;
        [Tooltip("켜면 입력이 멈췄을 때 음악이 '한 박 길이'에 걸쳐 서서히 사라지고, 다음 이동은 항상 박의 머리부터 다시 시작합니다. (끄면 기존 짧은 페이드)")]
        public bool smoothMusicPause = false;

        // 기존 저장 데이터 호환용. 음높이 상승 아이템은 더 이상 사용하지 않는다.
        [HideInInspector] public int pitchUpSemitones = 1;

        [Header("소리 (M5에서 사용)")]
        public AudioClip song;
        [Tooltip("스템 방식 곡 (docs/sound-design.md). 넣으면 song·bpm·이동 중 음악 설정 대신 이 곡 설정을 씁니다.")]
        public StemSong stemSong;

        [Header("칸별 코드 테스트 (docs/sound-design.md)")]
        [Tooltip("연결하고 그 설정의 Enabled를 켜면, 이동할 때 도착한 칸의 코드가 울립니다 (stemSong 필요). 비우면 기존 방식 그대로입니다.")]
        public ChordCellTest chordTest;
        [Tooltip("직접 설계한 코드 배치. 위 맵과 같은 크기로, 칸마다 코드 기호(1~6)를 적습니다. 그 외 글자는 코드 없음. 비어 있으면 무작위 배치를 씁니다.")]
        [TextArea(6, 14)]
        public string chordLayout = "";

        [Header("이 스테이지의 테마(색, 글꼴)")]
        public StageTheme theme;

        [Header("교체용 이미지 에셋 (비어 있으면 임시 그래픽)")]
        public StageArt art;
        [Tooltip("최종 스테이지: 쉼표·도돌이표·D.C.를 전부 모아야 클리어 (음높이는 제외)")]
        public bool requireAllItems;
        [Header("청음 피드백 프로토타입")]
        public bool routeFeedback = true;
        [Tooltip("편집기에서 미리 생성한 정답 분기. 플레이 중 경로 탐색 없이 조회합니다.")]
        public RouteMap routeMap;
        [HideInInspector] public float feedbackVolume = 0.35f;
        [Tooltip("완주 불가능한 길을 아래 이동 간격만큼 진행했을 때 원곡을 낮추는 반음 수. 재생 속도와 점수는 유지합니다.")]
        [Range(0.1f,1f)] public float feedbackDropPerMove = 0.1f;
        [Tooltip("잘못된 길에서 몇 칸 이동할 때마다 음높이를 낮출지 설정. 기본 1칸마다 0.1반음입니다.")]
        [Range(1,6)] public int feedbackMovesPerDrop = 1;
        [Tooltip("원곡이 낮아지는 최대 반음 수")]
        [Range(1f,12f)] public float feedbackMaxDrop = 6f;
        [Range(1000,100000)] public int routeSearchNodes = 30000;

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

        public static bool IsItem(TileKind kind)
        {
            return kind == TileKind.ItemRest || kind == TileKind.ItemRepeatStart ||
                kind == TileKind.ItemRepeatEnd || kind == TileKind.ItemDaCapo;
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
                        case '[': grid[x, y] = TileKind.ItemRepeatStart; break;
                        case ']': grid[x, y] = TileKind.ItemRepeatEnd; break;
                        case '^': grid[x, y] = TileKind.Floor; break; // 이전 맵의 삭제된 아이템은 일반 바닥
                        case 'D': grid[x, y] = TileKind.ItemDaCapo; break;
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
            if (CountTiles(TileKind.ItemRepeatStart) != CountTiles(TileKind.ItemRepeatEnd))
                Debug.LogWarning($"[{name}] 도돌이표 시작 [ 와 끝 ] 의 수가 다릅니다.", this);
            var rows = (layout ?? "").Split('\n');
            int firstLen = -1;
            foreach (var r in rows)
            {
                var t = r.Trim();
                if (t.Length == 0) continue;
                if (firstLen < 0) firstLen = t.Length;
                else if (t.Length != firstLen) { Debug.LogWarning($"[{name}] 맵의 줄 길이가 서로 다릅니다.", this); break; }
            }
            if (!string.IsNullOrWhiteSpace(chordLayout))
            {
                string problem = ChordCellTest.CheckDesigned(this, chordTest != null ? chordTest.chords : null);
                if (problem != null) Debug.LogWarning($"[{name}] 코드 배치: {problem}", this);
            }
        }
#endif
    }
}
