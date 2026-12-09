using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 조각 재생 모드의 곡 (docs/sound-design.md "조각 재생 모드").
    /// 예산을 1 쓸 때마다 다음 번호의 조각을 드럼과 같은 박자 격자에 맞춰 울립니다.
    /// 조각은 "연주 + 꼬리(페이드아웃 포함)"이고 0초가 첫 박이어야 합니다. 마지막 조각은 곡의 마무리라 더 길어도 됩니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Fragment Song", fileName = "FragmentSong")]
    public class FragmentSong : ScriptableObject
    {
        [Header("박자")]
        [Min(1f)] public float bpm = 117f;
        [Min(1)] public int beatsPerBar = 4;

        [Header("음원 (조각·인트로는 Decompress On Load, 드럼은 Streaming)")]
        [Tooltip("스테이지 시작에 한 번 울리는 인트로. 0초가 첫 박")]
        public AudioClip intro;
        [Tooltip("인트로의 연주 박 수. 이 박이 끝나는 순간 드럼 루프가 시작되고 이동 잠금이 풀립니다. 꼬리는 그대로 겹쳐 울림")]
        [Min(1)] public int introPlayBeats = 16;
        [Tooltip("인트로 끝에 화면에 띄우는 카운트다운 박 수 (4면 13~16박에 4, 3, 2, 1)")]
        [Min(0)] public int countdownBeats = 4;
        [Tooltip("이동 잠금을 드럼 시작보다 이만큼(초) 일찍 풉니다. 이때 들어온 입력은 드럼 시작 박에 맞춰 첫 조각을 울립니다")]
        [Range(0f, 0.3f)] public float earlyUnlockSeconds = 0.1f;
        [Tooltip("인트로 이어 듣기(박). 연주 박이 끝난 뒤 인트로를 이만큼 더 울립니다 (1번 조각은 원곡에서 인트로 바로 다음 부분). " +
                 "이 안에 첫 이동이 들어오면 인트로를 끄고 1번 조각을 연주 박 끝(정박)부터 지난 시간만큼 건너뛴 위치에서 이어 붙입니다. " +
                 "첫 이동이 없으면 이 길이가 끝날 때 인트로를 멈춥니다. 0이면 연주 박 끝에서 바로 멈춤")]
        [Range(0f, 4f)] public float introJoinBeats = 1f;
        [Tooltip("인트로 이어 듣기가 끝날 때(첫 이동이 없을 때) 인트로를 멈추는 페이드(초)")]
        [Range(0.005f, 0.2f)] public float introStopFadeSeconds = 0.02f;
        [Tooltip("인트로에서 1번 조각으로 이어 붙일 때 크로스페이드(초)")]
        [Range(0.005f, 0.05f)] public float introJoinCrossfadeSeconds = 0.015f;
        [Tooltip("드럼. 파일 길이 그대로 반복 재생합니다")]
        public AudioClip drumsLoop;
        [Tooltip("조각 1, 2, 3 … 순서. 조각 번호 = 쓴 예산. 마지막 조각은 곡의 마무리")]
        public List<AudioClip> fragments = new List<AudioClip>();

        [Header("박자 격자")]
        [Tooltip("조각이 시작하는 격자 (박). 기본 2박, 1이면 1박 경계")]
        [Range(1, 2)] public int gridBeats = 2;
        [Tooltip("조각 길이 검사 기준: 마지막 조각을 뺀 조각의 박 수 (연주 2박 + 꼬리 1박). 선행 시작(픽업) 박은 빼고 셉니다")]
        [Min(1)] public int fragmentBeats = 3;
        [Tooltip("입력 허용 구간(초). 격자 경계를 이 시간 안으로 지나서 들어온 입력은 다음 격자까지 기다리지 않고 바로 재생합니다. " +
                 "대기열에 밀린 조각이 있을 때와 선행 시작이 있는 조각에는 쓰지 않습니다. 0이면 끔")]
        [Range(0f, 0.3f)] public float lateInputSeconds = 0.1f;
        [Tooltip("조각별 선행 시작(픽업, 박). n번째 값 = n번 조각이 격자보다 몇 박 일찍 시작하는지. " +
                 "값이 있는 조각은 파일 0초가 아니라 이 길이만큼 뒤가 정박입니다. 비어 있거나 모자라면 0")]
        public List<float> pickupBeats = new List<float>();

        [Header("페이드")]
        [Tooltip("모든 조각·인트로의 시작에 거는 페이드인 (틱 소리 방지). 음원 데이터에 직접 적용합니다")]
        [Range(0f, 0.02f)] public float fadeInSeconds = 0.003f;
        [Tooltip("새 조각이 시작될 때 앞 조각을 줄이는 시간")]
        [Range(0.005f, 0.5f)] public float handoverFadeSeconds = 0.06f;
        [Tooltip("되돌리기·처음부터에서 울리던 조각을 줄이는 시간")]
        [Range(0.005f, 0.5f)] public float cancelFadeSeconds = 0.08f;

        [Header("완주 후 다시 듣기")]
        [Tooltip("다시 듣기 전 기다리는 시간(초). 게임 중 드럼은 이 동안 줄어듭니다")]
        [Min(0.1f)] public float replayDelaySeconds = 1f;
        [Tooltip("다시 듣기가 끝날 때 드럼을 줄이는 시간(초)")]
        [Min(0.05f)] public float replayDrumFadeSeconds = 1.5f;

        [Header("믹서 그룹 (비우면 믹서 없이 재생)")]
        [Tooltip("드럼 (기본 Master/Backing)")]
        public AudioMixerGroup drumsGroup;
        [Tooltip("인트로와 조각 (기본 Master/Melody). 경로 이탈 필터·볼륨이 이 그룹의 믹서에 걸립니다")]
        public AudioMixerGroup fragmentsGroup;

        [Header("경로 이탈 효과 (스테이지의 Answer Route와 비교, 조각이 울릴 때 적용)")]
        public OffRouteEffect offRoute = new OffRouteEffect();

        [Header("박자 가이드 (캐릭터가 박에 맞춰 움직임)")]
        public BeatGuide beatGuide = new BeatGuide();

        public double BeatSeconds { get { return 60.0 / bpm; } }
        public int Count { get { return fragments != null ? fragments.Count : 0; } }

        /// <summary>number번 조각(1부터)의 선행 시작 박. 없으면 0</summary>
        public double PickupBeatsOf(int number)
        {
            int i = number - 1;
            if (pickupBeats == null || i < 0 || i >= pickupBeats.Count) return 0;
            return System.Math.Max(0f, pickupBeats[i]);
        }
    }

    /// <summary>
    /// 경로 이탈 효과 (docs/sound-design.md "경로 이탈 효과"). 정답 경로에서 벗어난 걸음 수에 따라 조각 그룹(Melody)의
    /// 로우패스·볼륨을 바꾸고, 많이 벗어나면 다음 조각 대신 같은 곡의 다른 조각을 무작위로 울립니다.
    /// 값은 그 걸음의 조각이 실제로 울리기 시작할 때 적용합니다 (대기열에 밀린 조각은 그 조각 차례에).
    /// 믹서에 아래 이름의 노출 파라미터가 있어야 합니다 (DacapoMixer: Melody 그룹의 Lowpass Cutoff freq, Melody 볼륨).
    /// </summary>
    [System.Serializable]
    public class OffRouteEffect
    {
        [Tooltip("끄면 경로를 벗어나도 소리가 그대로")]
        public bool enabled = true;

        [Header("단계 기준 (벗어난 걸음 수)")]
        [Tooltip("이 걸음 수부터 약한 단계 (로우패스 약하게 + 볼륨 살짝 낮춤)")]
        [Min(1)] public int mildFromSteps = 1;
        [Tooltip("이 걸음 수부터 센 단계 (필터 더 세게)")]
        [Min(1)] public int strongFromSteps = 3;
        [Tooltip("이 걸음 수부터 다음 순서 조각 대신 같은 곡의 다른 조각을 무작위로 (필터·볼륨은 아래 '무작위 단계' 값)")]
        [Min(1)] public int randomFromSteps = 4;

        [Header("약한 단계")]
        [Range(200f, 22000f)] public float mildCutoffHz = 3500f;
        [Tooltip("원래 볼륨에 더하는 값 (dB, 음수 = 작게)")]
        [Range(-24f, 0f)] public float mildVolumeDb = -2f;

        [Header("센 단계")]
        [Range(200f, 22000f)] public float strongCutoffHz = 1200f;
        [Range(-24f, 0f)] public float strongVolumeDb = -3f;

        [Header("무작위 단계")]
        [Range(200f, 22000f)] public float randomCutoffHz = 1200f;
        [Range(-24f, 0f)] public float randomVolumeDb = -3f;
        [Tooltip("무작위 조각에서 마지막 조각(곡의 마무리)을 뺄지")]
        public bool randomExcludesLast = true;

        [Header("전환")]
        [Tooltip("단계가 바뀔 때 필터·볼륨이 옮겨 가는 시간(초). 너무 짧으면 '딱' 소리가 날 수 있음")]
        [Range(0.01f, 0.5f)] public float rampSeconds = 0.06f;
        [Tooltip("경로 위일 때 로우패스 값 (22000 = 필터 없음)")]
        [Range(200f, 22000f)] public float neutralCutoffHz = 22000f;

        [Header("믹서 노출 파라미터 이름")]
        public string cutoffParameter = "MelodyCutoff";
        public string volumeParameter = "MelodyVolume";

        /// <summary>벗어난 걸음 수 → 단계 (0 경로 위, 1 약함, 2 셈, 3 무작위)</summary>
        public int LevelOf(int offSteps)
        {
            if (!enabled || offSteps <= 0) return 0;
            if (offSteps >= randomFromSteps) return 3;
            if (offSteps >= strongFromSteps) return 2;
            if (offSteps >= mildFromSteps) return 1;
            return 0;
        }

        public float CutoffOf(int level)
        {
            return level == 1 ? mildCutoffHz : level == 2 ? strongCutoffHz : level == 3 ? randomCutoffHz : neutralCutoffHz;
        }

        public float VolumeDbOf(int level)
        {
            return level == 1 ? mildVolumeDb : level == 2 ? strongVolumeDb : level == 3 ? randomVolumeDb : 0f;
        }
    }

    /// <summary>
    /// 박자 가이드: 정방형 맵의 캐릭터(빛 구슬)가 박마다 살짝 커지고, 조각이 시작될 수 있는 박(격자 박)에는 조금 더 크게 커지며 고리가 퍼집니다.
    /// 인트로(카운트다운 포함)부터 같은 박으로 이어집니다. 값은 은은하게 시작합니다.
    /// </summary>
    [System.Serializable]
    public class BeatGuide
    {
        [Tooltip("끄면 기존 박 표시(박마다 같은 고리)로 돌아감")]
        public bool enabled = true;
        [Tooltip("매 박 캐릭터가 커지는 비율 (0.05 = 5%)")]
        [Range(0f, 0.3f)] public float beatScale = 0.05f;
        [Tooltip("격자 박(조각이 시작될 수 있는 박)에 더 커지는 비율")]
        [Range(0f, 0.3f)] public float accentScale = 0.05f;
        [Tooltip("매 박 고리 밝기")]
        [Range(0f, 1f)] public float beatRing = 0.15f;
        [Tooltip("격자 박 고리 밝기")]
        [Range(0f, 1f)] public float accentRing = 0.5f;
        [Tooltip("매 박 고리가 퍼지는 거리 (칸 크기 배)")]
        [Range(0f, 2f)] public float beatRingSpread = 0.35f;
        [Tooltip("격자 박 고리가 퍼지는 거리 (칸 크기 배)")]
        [Range(0f, 2f)] public float accentRingSpread = 0.8f;
        [Tooltip("박마다 캐릭터 후광이 밝아지는 정도")]
        [Range(0f, 0.5f)] public float glow = 0.08f;
    }
}
