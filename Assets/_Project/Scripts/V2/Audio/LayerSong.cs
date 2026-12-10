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
    /// 스템 파일은 모두 같은 길이, 0초부터 같은 위치에서 시작해야 합니다 (한 곡에서 한꺼번에 뽑은 파일).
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
        }

        [Header("박자")]
        [Min(1f)] public float bpm = 120f;
        [Tooltip("한 마디의 박 수 (4/4면 4, 3/4면 3)")]
        [Min(1)] public int beatsPerBar = 4;
        [Tooltip("음원에서 1마디 첫 박의 위치(초). 0초가 첫 박이면 0")]
        [Min(0f)] public float firstBeatSeconds = 0f;

        [Header("스템 (모두 같은 길이, 동시에 시작해 계속 반복)")]
        public List<Stem> stems = new List<Stem>();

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

        [Header("박자 가이드 (캐릭터가 박에 맞춰 뜀. 강조는 마디 첫 박)")]
        public BeatGuide beatGuide = new BeatGuide();

        public double BeatSeconds { get { return 60.0 / bpm; } }
        public double BarSeconds { get { return BeatSeconds * Mathf.Max(1, beatsPerBar); } }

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
