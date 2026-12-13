using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 스테이지 음악 재생 방식 (docs/sound-design.md). SoundPack = 칸마다 코드, Fragments = 예산마다 곡의 다음 조각,
    /// Layers = 스템을 모두 동시에 반복 재생하고 체크포인트마다 악기를 하나씩 켬
    /// </summary>
    public enum StageMusicMode { SoundPack, Fragments, Layers }

    /// <summary>
    /// 체크포인트 하나 (docs/sound-design.md "악기 층 모드"). 정답 경로대로 step번째 걸음에 도달하면 발동합니다.
    /// 발동하면 퍼즐 상태를 저장합니다(R로 돌아올 자리). 악기 층 모드의 stems는 걸음과 상관없이, n번째 칸의 것이 n번째 별을 먹을 때 켜집니다.
    /// </summary>
    [System.Serializable]
    public class StageCheckpoint
    {
        [Tooltip("정답 경로의 몇 번째 걸음에서 발동할지 (1부터). 이동·아이템 사용·도돌이표 놓기·복귀가 각각 한 걸음, 자동 복귀는 세지 않음")]
        [Min(1)] public int step = 1;
        [Tooltip("악기 층 모드: 이 칸이 n번째면 n번째 별을 먹을 때 켤 스템 이름 (Layer Song의 스템 Name과 똑같이, 어느 길로 먹든 켜짐). 비워도 됨")]
        public List<string> stems = new List<string>();
        [Tooltip("이 체크포인트에서 울릴 짧은 효과음. 비우면 Layer Song의 기본 체크포인트 효과음 (악기 층 모드), 그것도 비면 소리 없음")]
        public AudioClip sfx;
        [Range(0f, 1f)] public float sfxVolume = 0.8f;
    }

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
        [Tooltip("음악 재생 방식. 사운드 팩: 칸마다 코드 (기존). 조각: 예산을 1 쓸 때마다 곡의 다음 조각 (Fragment Song). " +
                 "악기 층: 스템을 모두 동시에 반복하고 체크포인트마다 악기를 켬 (Layer Song)")]
        public StageMusicMode musicMode = StageMusicMode.SoundPack;
        [Tooltip("조각 재생 모드의 곡 (Assets/_Project/Audio/Songs/곡이름/)")]
        public FragmentSong fragmentSong;
        [Tooltip("악기 층 모드의 곡 (Assets/_Project/Audio/Songs/곡이름/). 비어 있거나 스템 음원이 비면 사운드 팩으로 대신 재생")]
        public LayerSong layerSong;
        [Tooltip("정답 경로. 플레이어의 행동과 비교해 벗어난 걸음 수를 셉니다 (F1 정보 줄, 조각 재생 모드의 경로 이탈 효과, 체크포인트). " +
                 "예: ← ↑ 붙임↓ 글리←← 당김←↓↓ 다카포 도돌이 복귀. 화살표를 여러 개 쓰면 도착 칸까지 비교합니다. 비우면 세지 않음")]
        public string answerRoute = "";
        [Tooltip("다른 정답 경로들 (같은 걸음 수로 갈 수 있는 길이 여러 개일 때). Answer Route와 같은 형식. " +
                 "경로 중 하나의 앞부분과 같으면 경로 위로 칩니다")]
        [TextArea(1, 4)] public string[] extraAnswerRoutes = new string[0];

        [Header("체크포인트 (R로 돌아올 자리)")]
        [Tooltip("정답 경로의 걸음 번호 순서대로 적습니다. 정답대로 그 걸음에 도달하면 위치·지나온 칸·인벤토리·예산·별·도돌이표 상태를 저장하고, " +
                 "R을 누르면 마지막 체크포인트로, 그 자리에서 또 누르면 그 앞 체크포인트로 돌아갑니다 (더 없으면 처음으로). 악기 층 모드의 Stems는 칸 순서대로 별을 먹을 때 켭니다")]
        public List<StageCheckpoint> checkpoints = new List<StageCheckpoint>();

        /// <summary>정답 경로 글 전부 (Answer Route + Extra Answer Routes)</summary>
        public IEnumerable<string> AnswerRouteTexts
        {
            get
            {
                yield return answerRoute;
                if (extraAnswerRoutes != null) foreach (var r in extraAnswerRoutes) yield return r;
            }
        }

        /// <summary>정답 경로가 하나라도 적혀 있는지</summary>
        public bool HasAnswerRoute { get { foreach (var r in AnswerRouteTexts) if (!string.IsNullOrWhiteSpace(r)) return true; return false; } }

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

        /// <summary>체크포인트 목록의 문제 (걸음 순서, 정답 경로 길이, 스템 이름). 점검 메뉴와 OnValidate가 씀</summary>
        public List<string> CheckpointProblems(AnswerRoute answer)
        {
            var problems = new List<string>();
            if (checkpoints == null || checkpoints.Count == 0) return problems;
            if (answer == null || answer.IsEmpty) { problems.Add("정답 경로(Answer Route)가 비어 있어 체크포인트가 발동하지 않습니다."); return problems; }
            int last = 0;
            for (int i = 0; i < checkpoints.Count; i++)
            {
                var cp = checkpoints[i];
                if (cp == null) continue;
                if (cp.step <= last) problems.Add($"{i + 1}번 체크포인트의 걸음 {cp.step}이 앞 체크포인트({last})보다 크지 않습니다. 걸음 순서대로 적어 주세요.");
                if (cp.step > answer.Count) problems.Add($"{i + 1}번 체크포인트의 걸음 {cp.step}이 정답 경로 길이({answer.Count}걸음)보다 깁니다.");
                last = System.Math.Max(last, cp.step);
                if (cp.stems == null) continue;
                foreach (var stem in cp.stems)
                {
                    if (string.IsNullOrWhiteSpace(stem)) problems.Add($"{i + 1}번 체크포인트에 비어 있는 스템 이름이 있습니다.");
                    else if (musicMode == StageMusicMode.Layers && layerSong != null && layerSong.IndexOf(stem) < 0)
                        problems.Add($"{i + 1}번 체크포인트의 스템 '{stem}'이 Layer Song '{layerSong.name}'에 없습니다.");
                }
            }
            return problems;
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
                if (fragmentSong != null && fragmentSong.Count > budget)
                    Debug.LogWarning($"[{name}] 조각 수({fragmentSong.Count})가 예산({budget})보다 많아 곡의 끝까지 재생되지 않습니다.", this);
            }
            if (musicMode == StageMusicMode.Layers)
            {
                if (layerSong == null) Debug.Log($"[{name}] 악기 층 모드인데 Layer Song이 비어 있어 사운드 팩으로 대신 재생합니다.", this);
                else if (!layerSong.IsPlayable)
                    Debug.Log($"[{name}] Layer Song '{layerSong.name}'에 스템이 없거나 비어 있는 음원·이름 칸이 있어 사운드 팩으로 대신 재생합니다.", this);
            }
            var answer = AnswerRoute.ForStage(this);
            if (answer.Problem != null) Debug.LogWarning($"[{name}] Answer Route: {answer.Problem}", this);
            foreach (var problem in CheckpointProblems(answer)) Debug.LogWarning($"[{name}] 체크포인트: {problem}", this);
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
