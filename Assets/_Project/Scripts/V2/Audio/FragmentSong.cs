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
        [Tooltip("인트로 파일 처음부터 연주 1박째까지의 길이(박). 연주 박이 박 단위로 안 떨어질 때 그 나머지 (Hot House 99BPM: 반 박 = 0.5). " +
                 "드럼 시작·잠금 해제 = 인트로 시작 + (이 값 + 연주 박)")]
        [Range(0f, 4f)] public float introLeadBeats = 0f;
        [Tooltip("인트로 파일 앞에서 건너뛸 박 수. 8이면 9박째부터 울림 (드럼 시작·잠금 해제·이어 붙이기는 그대로 연주 박 끝 기준)")]
        [Min(0)] public int introSkipBeats = 8;
        [Tooltip("인트로를 건너뛰어 시작할 때 거는 페이드인 길이(박)")]
        [Range(0f, 4f)] public float introFadeInBeats = 1f;
        [Tooltip("인트로 끝에 화면에 띄우는 카운트다운 박 수 (4면 연주 박의 마지막 4박에 4, 3, 2, 1)")]
        [Min(0)] public int countdownBeats = 4;
        [Tooltip("이동 잠금을 드럼 시작보다 이만큼(초) 일찍 풉니다. 이때 들어온 입력은 드럼 시작 박에 맞춰 첫 조각을 울립니다")]
        [Range(0f, 0.3f)] public float earlyUnlockSeconds = 0.1f;
        [Tooltip("인트로 이어 듣기(박). 연주 박이 끝난 뒤 인트로를 이만큼 더 울립니다 (1번 조각은 원곡에서 인트로 바로 다음 부분). " +
                 "이 안에 첫 이동이 들어오면 인트로를 끄고 1번 조각을 연주 박 끝(정박)부터 지난 시간만큼 건너뛴 위치에서 이어 붙입니다. " +
                 "첫 이동이 없으면 이 길이가 끝날 때 인트로를 멈춥니다. 0이면 연주 박 끝에서 바로 멈춤")]
        [Range(0f, 8f)] public float introJoinBeats = 1f;
        [Tooltip("인트로 이어 듣기가 끝날 때(첫 이동이 없을 때) 인트로를 멈추는 페이드(초)")]
        [Range(0.005f, 0.2f)] public float introStopFadeSeconds = 0.02f;
        [Tooltip("인트로에서 1번 조각으로 이어 붙일 때 크로스페이드(초)")]
        [Range(0.005f, 0.05f)] public float introJoinCrossfadeSeconds = 0.015f;
        [Tooltip("드럼. Drums Loop Beats가 0이면 파일 길이 그대로 반복 재생합니다")]
        public AudioClip drumsLoop;
        [Tooltip("드럼을 이 박 수마다 처음으로 되감습니다 (격자 박의 배수로). 0이면 파일 길이 그대로 반복. " +
                 "파일 길이가 마디로 딱 안 떨어질 때 씀 (Hot House 99BPM: 150초 = 247.5박 → 244박 = 61마디)")]
        [Min(0)] public int drumsLoopBeats = 0;
        [Tooltip("조각 1, 2, 3 … 순서. 조각 번호 = 쓴 예산. 마지막 조각은 곡의 마무리")]
        public List<AudioClip> fragments = new List<AudioClip>();

        [Header("조각 길이와 박자 격자 (곡마다 다르게)")]
        [Tooltip("조각 연주 박 수 (Satin Doll 2, Hot House 2 (99BPM)). 다시 듣기 간격, 끊김 자리 수, 붙임줄 리버브 길이의 기준")]
        [Min(1)] public int fragmentPlayBeats = 2;
        [Tooltip("조각 꼬리 박 수 (페이드아웃 포함). 조각 파일 길이 = 연주 + 꼬리 (+ 선행 시작)")]
        [Min(0)] public int fragmentTailBeats = 1;
        [Tooltip("조각이 시작하는 격자 (박). Satin Doll 2, Hot House 2. 드럼 루프 길이가 이 박의 배수여야 반복해도 격자가 유지됨")]
        [Range(1, 8)] public int gridBeats = 2;
        [Tooltip("입력 허용 구간(박). 격자 경계를 이만큼 안으로 지나서 들어온 입력은 다음 격자까지 기다리지 않고 바로 재생합니다 (BPM을 따라감). " +
                 "대기열에 밀린 조각이 있을 때와 선행 시작이 있는 조각에는 쓰지 않습니다. 0이면 끔. 0.195박 = 117BPM에서 0.1초")]
        [Range(0f, 1f)] public float lateInputBeats = 0.195f;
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
        [Tooltip("빠른 완주: 완주했을 때 대기열에 조각이 남아 있으면 대기열을 비우고 울리던 조각을 이 시간(초) 동안 줄인 뒤 다시 듣기")]
        [Range(0.01f, 0.5f)] public float fastClearFadeSeconds = 0.1f;
        [Tooltip("빠른 완주 때 다시 듣기 전 기다리는 시간(초). 최소 0.3")]
        [Min(0.3f)] public float fastClearReplayDelaySeconds = 0.3f;

        [Header("믹서 그룹 (비우면 믹서 없이 재생)")]
        [Tooltip("드럼 (기본 Master/Backing)")]
        public AudioMixerGroup drumsGroup;
        [Tooltip("인트로와 조각 (기본 Master/Melody). 경로 이탈 필터·볼륨이 이 그룹의 믹서에 걸립니다")]
        public AudioMixerGroup fragmentsGroup;

        [Header("경로 이탈 효과 (스테이지의 Answer Route와 비교)")]
        public OffRouteEffect offRoute = new OffRouteEffect();

        [Header("아이템 효과 (그 걸음의 조각이 울릴 때 Melody 그룹에 적용)")]
        public ItemSoundEffect itemFx = new ItemSoundEffect();

        [Header("박자 가이드 (캐릭터가 박에 맞춰 움직임)")]
        public BeatGuide beatGuide = new BeatGuide();

        public double BeatSeconds { get { return 60.0 / bpm; } }
        public int Count { get { return fragments != null ? fragments.Count : 0; } }
        /// <summary>조각 파일의 기준 길이(박) = 연주 + 꼬리 (선행 시작 제외)</summary>
        public int FragmentBeats { get { return Mathf.Max(1, fragmentPlayBeats) + Mathf.Max(0, fragmentTailBeats); } }
        public int PlayBeats { get { return Mathf.Max(1, fragmentPlayBeats); } }

        /// <summary>음원이 모두 들어 있어 조각 재생을 할 수 있는지 (인트로·드럼·조각 전부)</summary>
        public bool IsPlayable
        {
            get
            {
                if (intro == null || drumsLoop == null || Count == 0) return false;
                foreach (var c in fragments) if (c == null) return false;
                return true;
            }
        }

        /// <summary>number번 조각(1부터)의 선행 시작 박. 없으면 0</summary>
        public double PickupBeatsOf(int number)
        {
            int i = number - 1;
            if (pickupBeats == null || i < 0 || i >= pickupBeats.Count) return 0;
            return System.Math.Max(0f, pickupBeats[i]);
        }
    }

    /// <summary>
    /// 경로 이탈 효과 (docs/sound-design.md "경로 이탈 효과"). 정답 경로에서 벗어난 걸음 수에 따라 단계를 나눕니다.
    ///  1단계(1걸음): 살짝 먹먹하게 / 2단계(2걸음): 더 먹먹하게 + 8분음표 끊김(게이트) 가끔
    ///  3단계(3걸음): 끊김 더 잦게 + 불협화음 효과음 섞기 / 4단계(4걸음 이상): 엉뚱한 조각 + 끊김 + 불협화음
    /// 필터는 조각이 울릴 때, 볼륨은 이탈 걸음 수가 바뀔 때 믹서에 적용합니다. 끊김·불협화음은 조각과 함께 예약합니다.
    /// 믹서에 아래 이름의 노출 파라미터가 있어야 합니다 (DacapoMixer: Melody 그룹의 Lowpass Cutoff freq, Melody 볼륨).
    /// </summary>
    [System.Serializable]
    public class OffRouteEffect
    {
        [Tooltip("끄면 경로를 벗어나도 소리가 그대로")]
        public bool enabled = true;

        [Header("단계 기준 (벗어난 걸음 수. 1단계는 1걸음부터)")]
        [Min(1)] public int level2FromSteps = 2;
        [Min(1)] public int level3FromSteps = 3;
        [Tooltip("이 걸음 수부터 4단계: 다음 순서 조각 대신 같은 곡의 다른 조각을 무작위로")]
        [Min(1)] public int randomFromSteps = 4;

        [Header("멜로디 볼륨")]
        [Tooltip("처음 경로에서 벗어났을 때 낮출 볼륨 (dB)")]
        [Range(0f, 12f)] public float initialVolumeDropDb = 2f;
        [Tooltip("이탈한 상태에서 한 걸음 더 갈 때마다 추가로 낮출 볼륨 (dB)")]
        [Range(0f, 1f)] public float volumeDropPerStepDb = 0.5f;

        [Header("단계별 값")]
        public OffRouteTier level1 = new OffRouteTier { cutoffHz = 3500f, gateChance = 0f, dissonanceChance = 0f };
        public OffRouteTier level2 = new OffRouteTier { cutoffHz = 1500f, gateChance = 0.2f, dissonanceChance = 0f };
        public OffRouteTier level3 = new OffRouteTier { cutoffHz = 1000f, gateChance = 0.4f, dissonanceChance = 0.55f };
        public OffRouteTier level4 = new OffRouteTier { cutoffHz = 1000f, gateChance = 0.4f, dissonanceChance = 0.65f };

        [Header("끊김 (게이트)")]
        [Tooltip("끊긴 동안의 길이 (8분음표에 대한 비율). 1이면 8분음표 하나 통째로 무음")]
        [Range(0.1f, 1f)] public float gateLength = 0.6f;
        [Tooltip("끊길 때·돌아올 때 볼륨이 바뀌는 시간(초). 너무 짧으면 '틱' 소리")]
        [Range(0.001f, 0.02f)] public float gateEdgeSeconds = 0.005f;

        [Header("불협화음 효과음")]
        [Tooltip("비우면 스테이지 사운드 팩의 약한 불협화음(벽에 막힐 때 나는 소리)")]
        public AudioClip dissonanceClip;
        [Range(0f, 1f)] public float dissonanceVolume = 0.5f;

        [Header("엉뚱한 조각")]
        [Tooltip("무작위 조각에서 마지막 조각(곡의 마무리)을 뺄지")]
        public bool randomExcludesLast = true;

        [Header("전환")]
        [Tooltip("필터·볼륨이 새 값으로 옮겨 가는 시간(초). 너무 짧으면 '딱' 소리가 날 수 있음")]
        [Range(0.01f, 0.5f)] public float rampSeconds = 0.06f;
        [Tooltip("경로 위일 때 로우패스 값 (22000 = 필터 없음)")]
        [Range(200f, 22000f)] public float neutralCutoffHz = 22000f;

        [Header("믹서 노출 파라미터 이름")]
        public string cutoffParameter = "MelodyCutoff";
        public string volumeParameter = "MelodyVolume";

        /// <summary>벗어난 걸음 수 → 단계 (0 경로 위, 1~3, 4 = 엉뚱한 조각)</summary>
        public int LevelOf(int offSteps)
        {
            if (!enabled || offSteps <= 0) return 0;
            if (offSteps >= randomFromSteps) return 4;
            if (offSteps >= level3FromSteps) return 3;
            if (offSteps >= level2FromSteps) return 2;
            return 1;
        }

        /// <summary>단계의 값. 0이면 null</summary>
        public OffRouteTier TierOf(int level)
        {
            return level == 1 ? level1 : level == 2 ? level2 : level == 3 ? level3 : level >= 4 ? level4 : null;
        }

        public float CutoffOf(int level) { var t = TierOf(level); return t != null ? t.cutoffHz : neutralCutoffHz; }
        public float VolumeDbForSteps(int offSteps)
        {
            if (!enabled || offSteps <= 0) return 0f;
            return -(initialVolumeDropDb + (offSteps - 1) * volumeDropPerStepDb);
        }
    }

    [System.Serializable]
    public class OffRouteTier
    {
        [Tooltip("로우패스 (22000 = 필터 없음)")]
        [Range(200f, 22000f)] public float cutoffHz = 22000f;
        [Tooltip("8분음표마다 끊길 확률 (0 = 끊김 없음)")]
        [Range(0f, 1f)] public float gateChance;
        [Tooltip("조각마다 불협화음 효과음을 섞을 확률")]
        [Range(0f, 1f)] public float dissonanceChance;
    }

    /// <summary>
    /// 아이템 효과 (docs/sound-design.md "아이템 효과"). 그 아이템을 쓴 걸음의 조각이 울리기 시작할 때 Melody 그룹에 적용합니다.
    ///  - 붙임줄: 리버브(SFX Reverb의 Room)를 빠르게 올렸다가 tieReleaseBeats박에 걸쳐 원래대로. 그 조각은 다음 조각이 와도 길게 줄어듦(꼬리 길게)
    ///  - 글리산도: 짧은 에코(Echo의 Wetmix)를 올렸다가 내림
    ///  - 아이템 효과음: 아이템을 쓰는 순간 바로(격자를 기다리지 않음) SFX 그룹으로. 칸이 비면 소리 없음
    /// 믹서 노출 파라미터: MelodyReverbRoom(mB), MelodyEchoWet(0~1)
    /// </summary>
    [System.Serializable]
    public class ItemSoundEffect
    {
        public bool enabled = true;

        [Header("붙임줄: 리버브")]
        [Tooltip("올렸을 때 리버브 양 (SFX Reverb Room, mB. -10000 꺼짐, 0 최대). 0 = 처음 값(-600)의 진폭 2배. 과하면 줄이세요 (-600이 절반)")]
        [Range(-10000f, 0f)] public float tieReverbRoomMb = 0f;
        [Tooltip("평소 리버브 양 (mB, -10000 = 꺼짐)")]
        [Range(-10000f, 0f)] public float reverbOffRoomMb = -10000f;
        [Tooltip("올라가는 시간(초)")]
        [Range(0.005f, 0.5f)] public float tieAttackSeconds = 0.03f;
        [Tooltip("원래대로 돌아가는 길이(박). 0이면 조각 연주 박 수 (두 곡 모두 2박)")]
        [Range(0f, 8f)] public float tieReleaseBeats = 0f;
        [Tooltip("붙임줄 조각은 다음 조각이 와도 이 시간(초) 동안 천천히 줄어듦 (평소 0.06초). 꼬리가 길게 울림")]
        [Range(0.05f, 3f)] public float tieTailSeconds = 1.2f;

        [Header("글리산도: 에코")]
        [Tooltip("올렸을 때 에코 양 (Echo Wetmix, 0~1)")]
        [Range(0f, 1f)] public float glissEchoWet = 0.45f;
        [Tooltip("올라가는 시간(초)")]
        [Range(0.005f, 0.5f)] public float glissAttackSeconds = 0.02f;
        [Tooltip("올린 채 유지하는 길이(박). 0이면 조각 연주 박 수의 3/4 (Satin Doll 1.5박)")]
        [Range(0f, 8f)] public float glissHoldBeats = 0f;
        [Tooltip("내려가는 길이(박). 0이면 조각 연주 박 수의 3/4")]
        [Range(0f, 8f)] public float glissReleaseBeats = 0f;
        [Header("아이템 효과음 (쓰는 순간 바로, SFX 그룹). 칸이 비면 공용 세트 것, 거기도 비면 소리 없음")]
        [Tooltip("공용 아이템 효과음 세트 (Assets/_Project/Audio/Songs/ItemSfxSet.asset). 아래 칸에 넣은 게 있으면 그게 우선")]
        public ItemSfxSet sharedSet;
        public ItemSfxSlot tieSfx = new ItemSfxSlot();
        [Tooltip("글리산도: 오른쪽·위로 갈 때 (올라가는 글리산도)")]
        public ItemSfxSlot glissandoUpSfx = new ItemSfxSlot();
        [Tooltip("글리산도: 왼쪽·아래로 갈 때 (내려가는 글리산도)")]
        public ItemSfxSlot glissandoDownSfx = new ItemSfxSlot();
        public ItemSfxSlot syncopationSfx = new ItemSfxSlot();
        [Tooltip("도돌이표: 놓을 때와 조기 복귀할 때 (자동 복귀는 소리 없음)")]
        public ItemSfxSlot repeatSfx = new ItemSfxSlot();
        public ItemSfxSlot daCapoSfx = new ItemSfxSlot();

        [Header("믹서 노출 파라미터 이름")]
        public string reverbParameter = "MelodyReverbRoom";
        public string echoParameter = "MelodyEchoWet";

        /// <summary>이 곡 에셋의 아이템 효과음 칸 (비어 있을 수 있음). up = 글리산도가 오른쪽·위로 가는지</summary>
        public ItemSfxSlot SfxOf(ItemKind item, bool up)
        {
            return ItemSfxSet.Pick(item, up, tieSfx, glissandoUpSfx, glissandoDownSfx, syncopationSfx, repeatSfx, daCapoSfx);
        }

        /// <summary>실제로 쓸 효과음: 곡 에셋 칸에 음원이 있으면 그것, 없으면 공용 세트 것. 둘 다 없으면 null</summary>
        public ItemSfxSlot ResolveSfx(ItemKind item, bool up)
        {
            var own = SfxOf(item, up);
            if (own != null && own.clip != null) return own;
            var shared = sharedSet != null ? sharedSet.SfxOf(item, up) : null;
            return shared != null && shared.clip != null ? shared : null;
        }
    }

    [System.Serializable]
    public class ItemSfxSlot
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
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
