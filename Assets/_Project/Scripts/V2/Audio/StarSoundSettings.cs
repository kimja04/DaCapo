using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 소리 설정 (docs/prototype-v2.md 6장). StarStage.sound에 연결합니다.
    /// 3단계에서는 기존 음원 에셋(ChordSet, StemSong)을 읽기만 해서 씁니다. 4단계에서 사운드 팩으로 바뀝니다.
    /// 플레이 중 F5·F6·F8로 바꾼 값은 그 플레이에만 적용되고 이 파일에는 저장되지 않습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Star Sound Settings", fileName = "StarSoundSettings")]
    public class StarSoundSettings : ScriptableObject
    {
        [Header("임시 음원 (4단계 사운드 팩 전까지, 읽기만 함)")]
        [Tooltip("코드 음원. 기호 1~6이 도수 1~6입니다.")]
        public ChordSet chords;
        [Tooltip("백킹 음원과 박자·루프 값을 가져올 곡. backing(드럼+베이스), drums(드럼만), bpm, 루프 마디를 씁니다. 멜로디는 쓰지 않습니다.")]
        public StemSong backingSong;

        [Header("믹서 그룹 (비우면 믹서 없이 재생)")]
        public AudioMixerGroup backingGroup;
        public AudioMixerGroup chordsGroup;
        public AudioMixerGroup sfxGroup;

        [Header("재생")]
        [Tooltip("새 코드가 들어올 때 이전 코드를 줄이는 시간(초)")]
        [Range(0.005f, 0.5f)] public float fadeSeconds = 0.08f;
        [Tooltip("코드가 울리는 시점 (플레이 중 F6)")]
        public ChordTiming timing = ChordTiming.Immediate;
        [Tooltip("자동 복귀 때 복귀 지점 코드를 울리는 시점. 이동 즉시면 밟은 칸 코드를 바로 덮습니다.")]
        public ChordTiming autoReturnTiming = ChordTiming.NextBeat;
        [Tooltip("백킹 종류 (플레이 중 F5)")]
        public ChordBacking backing = ChordBacking.DrumsAndBass;
        [Tooltip("패턴 무작위 선택의 시드")]
        public int patternSeed = 1;

        [Header("효과음 (비어 있으면 소리 없이 넘어감)")]
        public AudioClip sfxStar;
        public AudioClip sfxItem;
        public AudioClip sfxItemUse;
        [Tooltip("이동이나 아이템 사용 거부")]
        public AudioClip sfxSoft;
        [Tooltip("실패 (더 진행할 수 없고 별이 모자람)")]
        public AudioClip sfxHard;

        [Header("화면")]
        [Tooltip("칸 위에 코드 이름 표시 (플레이 중 F8)")]
        public bool showLabels = true;

        [Header("임시 코드 배치 (5단계 규칙 기반 배치 전까지)")]
        public int chordSeed = 1;
    }
}
