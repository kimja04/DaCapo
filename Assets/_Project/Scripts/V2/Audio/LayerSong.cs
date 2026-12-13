using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 악기 층 모드의 곡 (docs/sound-design.md "악기 층 모드").
    /// 스테이지가 시작되면 모든 스템을 같은 시각에 동시에 재생하고 계속 반복합니다 (멈추지 않음).
    /// 처음엔 "Audible At Start"를 켠 스템만 들리고, 체크포인트(StarStage.checkpoints)에 도달할 때마다 적힌 스템을
    /// 다음 마디 첫 박부터 Fade In Bars마디 동안 키웁니다.
    /// 스템 파일은 0초부터 같은 위치에서 시작해야 합니다 (한 곡에서 한꺼번에 뽑은 파일). 따로 뽑아 시작이 어긋난 파일은 스템의 Start Offset Seconds로 맞춥니다.
    /// 길이가 달라도 위치로 맞추므로 어긋나지 않고, 가장 짧은 스템 길이(UsableSeconds) 안에서 재생·반복합니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Layer Song", fileName = "LayerSong")]
    public class LayerSong : ScriptableObject
    {
        [System.Serializable]
        public class Stem
        {
            [Tooltip("스템 이름. 체크포인트의 Stems 칸에 이 이름을 똑같이 적습니다 (예: Piano, Bass, Drums, Brass)")]
            public string name = "";
            [Tooltip("음원. 모든 스템이 같은 길이여야 합니다. 가져오기: Normalize 끔, 긴 파일은 Streaming")]
            public AudioClip clip;
            [Tooltip("켜면 처음부터 들림. 끄면 처음엔 음소거이고 체크포인트에서 켜짐")]
            public bool audibleAtStart;
            [Tooltip("이 스템의 볼륨 (믹스 균형)")]
            [Range(0f, 1f)] public float volume = 1f;
            [Tooltip("믹서 그룹. 비우면 믹서 없이 바로 출력 (드럼·베이스는 Master/Backing, 멜로디 악기는 Master/Melody 권장)")]
            public AudioMixerGroup group;
            [Tooltip("이 스템 파일이 다른 스템보다 늦게 시작하는 만큼(초). 재생 위치에 이만큼 더해 읽어 다른 스템과 맞춥니다 (음수면 앞당겨진 파일). " +
                     "같은 프로젝트에서 한꺼번에 뽑았으면 0")]
            public float startOffsetSeconds;
        }

        [Header("박자")]
        [Min(1f)] public float bpm = 120f;
        [Tooltip("한 마디의 박 수 (4/4면 4, 3/4면 3)")]
        [Min(1)] public int beatsPerBar = 4;
        [Tooltip("음원에서 1마디 첫 박의 위치(초). 0초가 첫 박이면 0")]
        [Min(0f)] public float firstBeatSeconds = 0f;

        [Header("스템 (모두 같은 길이, 동시에 시작해 계속 반복)")]
        public List<Stem> stems = new List<Stem>();

        [Header("시작 구간과 반복 (마디 번호는 1부터, 첫 박 위치 기준)")]
        [Tooltip("반복을 시작할 마디. 두 바퀴째부터는 이 마디 첫 박부터 이어집니다. 1이면 파일 처음부터")]
        [Min(1)] public int loopStartBar = 1;
        [Tooltip("반복 끝 마디. 이 마디의 첫 박에 닿으면 반복 시작 마디로 돌아갑니다 (이 마디는 울리지 않음). 0이면 파일 끝")]
        [Min(0)] public int loopEndBar = 0;
        [Tooltip("시작 구간: 반복 시작 마디보다 이 마디 수만큼 앞에서 재생을 시작합니다 (처음 한 번만). " +
                 "이 동안 화면에 카운트다운을 띄우고 입력을 잠그며, 반복 시작 마디 첫 박에서 잠금을 풉니다. 0이면 시작 구간 없음(잠금 없음)")]
        [Min(0)] public int leadInBars = 0;
        [Tooltip("시작 구간 끝에 띄울 카운트다운 박 수 (4면 마지막 4박에 4, 3, 2, 1)")]
        [Min(0)] public int countdownBeats = 4;
        [Tooltip("반복 이음매를 박보다 이만큼(초) 앞에 둡니다. 반복 시작 박 바로 앞에 당겨 치는 음이 있을 때 (Caravan 피아노 72ms → 0.09). " +
                 "두 바퀴째에도 그 음이 잘리지 않습니다. 박자 격자는 그대로")]
        [Range(0f, 0.5f)] public float loopSeamLeadSeconds = 0f;
        [Tooltip("반복 이음매에서 앞 바퀴와 다음 바퀴를 겹쳐 바꾸는 시간(초)")]
        [Range(0.002f, 0.05f)] public float loopCrossfadeSeconds = 0.01f;

        [Header("템포 고정 아님 (녹음 연주처럼 템포가 변하는 곡: 마디 대신 초로)")]
        [Tooltip("켜면 BPM·마디 대신 아래 초 값을 씁니다. 시작 구간·반복은 초, 스템은 체크포인트에서 바로 Free Fade In Seconds 동안 켜지고, " +
                 "캐릭터 박자 가이드와 박에 맞춘 이동 연출은 꺼집니다. 위의 마디 칸(Loop Start/End Bar, Lead In Bars, Loop Seam Lead, Fade In/Out Bars)은 쓰지 않음")]
        public bool freeTempo;
        [Tooltip("입력 잠금을 푸는 시각(초). 보통 피아노가 처음 들어오는 시각")]
        [Min(0f)] public float unlockSeconds;
        [Tooltip("시작 구간 길이(초): 잠금 해제보다 이만큼 앞에서 재생 시작. 파일 처음보다 앞이면 그만큼 무음 뒤에 시작. 0이면 시작 구간·잠금 없음")]
        [Min(0f)] public float leadInSeconds;
        [Tooltip("카운트다운 한 박의 길이(초). 잠금 해제 근처의 실제 박 간격 (60 / 그 근처 BPM)")]
        [Min(0.05f)] public float countdownBeatSeconds = 0.5f;
        [Tooltip("반복 시작 위치(초). 두 바퀴째부터 여기서 이어짐. 반복 끝과 곡 형식상 같은 자리(프레이즈 경계), 소리가 조용한 곳")]
        [Min(0f)] public float loopStartSeconds;
        [Tooltip("반복 끝 위치(초). 여기서 반복 시작으로 넘어감. 0이면 파일 끝")]
        [Min(0f)] public float loopEndSeconds;
        [Tooltip("체크포인트·완주에서 스템을 켤 때 바로 이 시간(초) 동안 키움")]
        [Range(0.05f, 8f)] public float freeFadeInSeconds = 1f;
        [Tooltip("처음부터 다시 할 때 켜 둔 스템을 바로 이 시간(초) 동안 줄임")]
        [Range(0.05f, 8f)] public float freeFadeOutSeconds = 1f;

        [Header("스템을 켜고 끌 때")]
        [Tooltip("스템을 켤 때 다음 마디 첫 박부터 이 마디 수 동안 키웁니다 (0.5 = 반 마디)")]
        [Range(0.05f, 4f)] public float fadeInBars = 0.5f;
        [Tooltip("처음부터 다시 할 때 켜 둔 스템을 다음 마디 첫 박부터 이 마디 수 동안 줄여 처음 상태로 돌립니다")]
        [Range(0.05f, 4f)] public float fadeOutBars = 0.5f;
        [Tooltip("완주하면 모든 스템을 켭니다 (다음 마디 첫 박부터)")]
        public bool enableAllOnClear = true;

        [Header("체크포인트 효과음 (체크포인트에 따로 넣은 효과음이 없을 때)")]
        public AudioClip checkpointSfx;
        [Range(0f, 1f)] public float checkpointSfxVolume = 0.8f;
        [Tooltip("효과음 믹서 그룹 (Master/SFX 권장). 비우면 스테이지 사운드 팩의 SFX 그룹")]
        public AudioMixerGroup sfxGroup;

        [Header("아이템 효과음 (쓰는 순간 바로)")]
        [Tooltip("공용 아이템 효과음 세트 (Assets/_Project/Audio/Songs/ItemSfxSet.asset, 조각 재생 모드와 같은 소리). " +
                 "그 아이템 칸에 음원이 있으면 그것, 비어 있으면 스테이지 사운드 팩의 공통 아이템 사용 효과음. 이 칸을 비우면 모두 사운드 팩 것")]
        public ItemSfxSet itemSfx;

        [Header("박자 가이드 (캐릭터가 박에 맞춰 뜀. 강조는 마디 첫 박)")]
        public BeatGuide beatGuide = new BeatGuide();

        public double BeatSeconds { get { return 60.0 / bpm; } }
        public double BarSeconds { get { return BeatSeconds * Mathf.Max(1, beatsPerBar); } }

        /// <summary>n마디 첫 박의 음원 위치(초)</summary>
        public double BarStartSeconds(int bar) { return firstBeatSeconds + (bar - 1) * BarSeconds; }

        /// <summary>
        /// 재생 구간 (초). fileSeconds = 스템 길이.
        /// start = 처음 재생 위치(시작 구간 포함, 템포 고정 아님이면 음수 = 그만큼 무음 뒤 시작), loopStart·loopEnd = 반복 구간,
        /// unlock = 잠금 해제 위치 (마디 방식은 loopStart)
        /// </summary>
        public void Region(double fileSeconds, out double start, out double unlock, out double loopStart, out double loopEnd)
        {
            if (freeTempo)
            {
                loopStart = System.Math.Min(loopStartSeconds, fileSeconds);
                loopEnd = loopEndSeconds > 0 ? System.Math.Min(loopEndSeconds, fileSeconds) : fileSeconds;
                if (loopEnd <= loopStart + 0.01) { loopStart = 0.0; loopEnd = fileSeconds; }
                unlock = System.Math.Min(unlockSeconds, loopEnd);
                start = leadInSeconds > 0 ? unlock - leadInSeconds : unlock;
                return;
            }
            Region(fileSeconds, out start, out loopStart, out loopEnd);
            unlock = loopStart;
        }

        /// <summary>시작 구간이 있는지 (카운트다운·입력 잠금)</summary>
        public bool HasLeadIn { get { return freeTempo ? leadInSeconds > 0f : leadInBars > 0; } }

        /// <summary>카운트다운 한 박(초)</summary>
        public double CountdownBeat { get { return freeTempo ? countdownBeatSeconds : BeatSeconds; } }

        public void Region(double fileSeconds, out double start, out double loopStart, out double loopEnd)
        {
            loopStart = loopStartBar <= 1 ? 0.0 : System.Math.Min(BarStartSeconds(loopStartBar), fileSeconds);
            loopEnd = loopEndBar > 0 ? System.Math.Min(BarStartSeconds(loopEndBar), fileSeconds) : fileSeconds;
            if (loopEnd <= loopStart + 0.01) { loopStart = 0.0; loopEnd = fileSeconds; }   // 잘못 적었으면 파일 전체
            int startBar = loopStartBar - System.Math.Max(0, leadInBars);
            start = leadInBars <= 0 ? loopStart : startBar <= 1 ? 0.0 : BarStartSeconds(startBar);
        }

        /// <summary>공용 세트에서 이 아이템의 효과음 (음원이 없으면 null → 사운드 팩 효과음). up = 글리산도가 오른쪽·위로</summary>
        public ItemSfxSlot ItemSfxOf(ItemKind item, bool up)
        {
            var slot = itemSfx != null ? itemSfx.SfxOf(item, up) : null;
            return slot != null && slot.clip != null ? slot : null;
        }

        /// <summary>
        /// 모든 스템이 함께 쓸 수 있는 길이(초) = 스템마다 (파일 길이 - Start Offset) 중 가장 짧은 값.
        /// 재생은 위치로 맞추므로 길이가 달라도 어긋나지 않고, 이 길이 안에서만 재생·반복합니다. 음원이 비면 0
        /// </summary>
        public double UsableSeconds
        {
            get
            {
                double min = double.MaxValue;
                if (stems != null)
                    foreach (var s in stems)
                        if (s != null && s.clip != null) min = System.Math.Min(min, s.clip.samples / (double)s.clip.frequency - s.startOffsetSeconds);
                return min == double.MaxValue ? 0.0 : System.Math.Max(0.0, min);
            }
        }

        /// <summary>재생할 수 있는지: 스템이 하나 이상이고, 모든 스템에 이름과 음원이 있음</summary>
        public bool IsPlayable
        {
            get
            {
                if (stems == null || stems.Count == 0) return false;
                foreach (var s in stems) if (s == null || s.clip == null || string.IsNullOrWhiteSpace(s.name)) return false;
                return true;
            }
        }

        /// <summary>이름으로 스템 번호 찾기 (대소문자·앞뒤 공백 무시). 없으면 -1</summary>
        public int IndexOf(string stemName)
        {
            if (stems == null || string.IsNullOrWhiteSpace(stemName)) return -1;
            string key = stemName.Trim();
            for (int i = 0; i < stems.Count; i++)
                if (stems[i] != null && string.Equals((stems[i].name ?? "").Trim(), key, System.StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }
    }
}
