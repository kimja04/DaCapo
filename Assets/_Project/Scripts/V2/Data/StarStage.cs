using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>스테이지 음악 재생 방식 (docs/sound-design.md). SoundPack = 칸마다 코드, Fragments = 예산마다 곡의 다음 조각</summary>
    public enum StageMusicMode { SoundPack, Fragments }

    /// <summary>
    /// 프로토타입 v2 스테이지 (docs/prototype-v2.md). 기존 StageData와 별개의 에셋입니다.
    /// 맵 기호: # 벽  _ 공백(벽처럼 막히고 그리지 않음)  . 바닥  S 출발  * 별  D 다카포  ~ 붙임줄  N 당김음  > 글리산도  @ 도돌이표  ^ 음높이
    /// 조정할 값은 모두 여기에 있습니다. 규칙 코드는 이 값을 StarMap으로 한 번 해석해 씁니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Star Stage", fileName = "StarStage")]
    public class StarStage : ScriptableObject
    {
        [Header("표시")]
        public string stageLabel = "PROTOTYPE V2";
        public string title = "경로가 곧 음악";
        [Tooltip("켜면 맵을 1차 모던 화면처럼 정방형 격자(칸 사이 틈 없이 빛나는 격자선)로 그립니다.")]
        public bool squareGrid;
        [Tooltip("스테이지의 테마로 배경·보드·아이템을 그립니다. 씬에 연결된 그림은 기존 스타일로 돌아갈 때 쓸 수 있습니다.")]
        public bool useThemeArtwork;

        [TextArea] public string playHint;
        [TextArea, Tooltip("본 스테이지 시작 시 첫 이동 전까지 표시하는 안내")]
        public string startHint;

        [Header("아이템 연습")]
        public bool isItemLesson;
        public ItemKind lessonItem;
        public string lessonTerm;
        [TextArea] public string lessonMeaning;
        [TextArea] public string lessonEffect;
        [TextArea] public string lessonGoal;
        [TextArea] public string heldHint;
        [TextArea] public string usedHint;

        [Header("맵: # 벽  _ 공백  . 바닥  S 출발  * 별  D 다카포  ~ 붙임줄  N 당김음  > 글리산도  @ 도돌이표  ^ 음높이")]
        [TextArea(7, 14)]
        public string layout =
            ".............\n" +
            ".............\n" +
            ".............\n" +
            "......S......\n" +
            ".............\n" +
            ".............\n" +
            ".............";

        [Header("예산과 완주")]
        [Tooltip("최대 이동 횟수. 상한이며 다 쓸 필요는 없습니다.")]
        [Min(1)] public int budget = 40;
        [Tooltip("이 개수 이상 별을 얻으면 완주하기 버튼이 나타납니다.")]
        [Min(1)] public int minStarsToFinish = 2;
        [Tooltip("이 개수의 별을 모으면 자동 완주합니다. 0이면 수동 완주만 가능합니다.")]
        [Min(0)] public int autoFinishAtStars;
        [Tooltip("결과 별점 기준. 얻은 별이 n번째 값 이상이면 ★ n개. 기본: 2개 ★, 3개 ★★, 4개 ★★★")]
        public int[] starRatingThresholds = { 2, 3, 4 };

        [Header("도돌이표")]
        [Tooltip("나들이 동안 할 수 있는 최대 행동 수")]
        [Min(1)] public int repeatMaxMoves = 8;
        [Tooltip("켜면 복귀할 때 나들이 중 밟은 칸을 다시 밟을 수 있게 됩니다.")]
        public bool repeatClearsExcursion = false;

        [Header("음높이 (^)")]
        [Tooltip("^를 밟은 뒤로 코드를 이만큼 높게 울립니다 (반음). 기본 12 = 한 옥타브")]
        public int pitchUpSemitones = 12;

        [Header("화면과 소리")]
        [Tooltip("색과 글꼴 (기존 StageTheme을 그대로 씀)")]
        public StageTheme theme;
        [Tooltip("재생 설정")]
        public StarSoundSettings sound;
        [Tooltip("이 스테이지의 사운드 팩 (Assets/_Project/Audio/Packs/팩이름/). 조각 재생 모드에서도 효과음은 이 팩에서 가져옵니다")]
        public SoundPack soundPack;
        [Tooltip("음악 재생 방식. 사운드 팩: 칸마다 코드 (기존). 조각: 예산을 1 쓸 때마다 곡의 다음 조각 (Fragment Song)")]
        public StageMusicMode musicMode = StageMusicMode.SoundPack;
        [Tooltip("조각 재생 모드의 곡 (Assets/_Project/Audio/Songs/곡이름/)")]
        public FragmentSong fragmentSong;
        [Tooltip("정답 경로. 플레이어의 행동과 비교해 벗어난 걸음 수를 셉니다 (F1 정보 줄, 조각 재생 모드의 경로 이탈 효과). " +
                 "예: ← ← ↑ → 붙임↓ 글리← ↓  (아이템: 붙임 글리 당김 + 화살표, 다카포 도돌이 복귀). 비우면 세지 않음")]
        public string answerRoute = "";

        [Header("코드 배치 (docs/prototype-v2.md 5장)")]
        [Tooltip("규칙 기반 배치의 값 (친화도 표 등). 비우면 문서의 기본값")]
        public ChordPlacementRules chordRules;
        [Tooltip("규칙 배치의 시드. 같은 시드는 항상 같은 배치. 플레이 중 F11로 다시 뽑고 F12로 여기에 저장")]
        public int chordSeed = 1;
        [Tooltip("직접 적은 배치. 맵과 같은 크기로 칸마다 도수(1~9)를 적습니다 (벽 자리는 아무 글자). 있으면 규칙 배치보다 우선합니다 (F7로 전환).")]
        [TextArea(7, 14)]
        public string chordLayout = "";

        StarMap map;
        string mapSource;
        int mapBudget, mapMinStars, mapAutoFinishAtStars, mapRepeatMax;
        bool mapClears;
        string mapThresholds;

        /// <summary>현재 값으로 해석한 맵. 값이 바뀌면 다시 해석합니다.</summary>
        public StarMap Map
        {
            get
            {
                string thresholds = starRatingThresholds == null ? "" : string.Join(",", starRatingThresholds);
                if (map == null || mapSource != layout || mapBudget != budget || mapMinStars != minStarsToFinish ||
                    mapAutoFinishAtStars != autoFinishAtStars || mapRepeatMax != repeatMaxMoves ||
                    mapClears != repeatClearsExcursion || mapThresholds != thresholds)
                {
                    map = StarMap.Parse(layout, new StarSettings
                    {
                        budget = budget,
                        minStarsToFinish = minStarsToFinish,
                        autoFinishAtStars = autoFinishAtStars,
                        repeatMaxMoves = repeatMaxMoves,
                        repeatClearsExcursion = repeatClearsExcursion,
                        starRatingThresholds = starRatingThresholds,
                    });
                    mapSource = layout; mapBudget = budget; mapMinStars = minStarsToFinish;
                    mapAutoFinishAtStars = autoFinishAtStars;
                    mapRepeatMax = repeatMaxMoves; mapClears = repeatClearsExcursion; mapThresholds = thresholds;
                }
                return map;
            }
        }

#if UNITY_EDITOR
        void OnValidate()
        {
            map = null;
            var m = Map;
            foreach (var problem in m.Problems) Debug.LogWarning($"[{name}] {problem}", this);
            if (m.StarsTotal < minStarsToFinish)
                Debug.LogWarning($"[{name}] 별({m.StarsTotal}개)이 minStarsToFinish({minStarsToFinish})보다 적습니다.", this);
            if (musicMode == StageMusicMode.Fragments)
            {
                if (fragmentSong == null) Debug.Log($"[{name}] 조각 재생 모드인데 Fragment Song이 비어 있어 사운드 팩으로 대신 재생합니다.", this);
                else if (!fragmentSong.IsPlayable)
                    Debug.Log($"[{name}] Fragment Song '{fragmentSong.name}'에 비어 있는 음원 칸이 있어 사운드 팩으로 대신 재생합니다.", this);
                if (fragmentSong != null && fragmentSong.Count != budget)
                    Debug.LogWarning($"[{name}] 조각 수({fragmentSong.Count})와 예산({budget})이 다릅니다. 조각 번호 = 쓴 예산입니다.", this);
            }
            var answer = AnswerRoute.Parse(answerRoute);
            if (answer.Problem != null) Debug.LogWarning($"[{name}] Answer Route: {answer.Problem}", this);
            else if (!answer.IsEmpty && musicMode == StageMusicMode.Fragments && fragmentSong != null && answer.Count > fragmentSong.Count)
                Debug.LogWarning($"[{name}] Answer Route 걸음({answer.Count})이 조각 수({fragmentSong.Count})보다 많습니다.", this);
            if (!string.IsNullOrWhiteSpace(chordLayout))
            {
                int[,] d; string problem, note;
                int degrees = soundPack != null && soundPack.DegreeCount > 0 ? soundPack.DegreeCount : 9;
                if (!ChordPlacement.TryDesigned(m, chordLayout, degrees, out d, out problem, out note))
                    Debug.LogWarning($"[{name}] 코드 직접 배치: {problem}", this);
                else if (note != null) Debug.LogWarning($"[{name}] 코드 직접 배치: {note}", this);
            }
        }
#endif
    }
}
