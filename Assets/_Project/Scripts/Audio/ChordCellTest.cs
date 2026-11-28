using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo
{
    public enum ChordBacking { DrumsAndBass, DrumsOnly }
    public enum ChordTiming { Immediate, NextBeat, NextBar }
    public enum ChordLayoutMode { Random, Designed }

    /// <summary>
    /// 칸별 코드 테스트 설정 (docs/sound-design.md "칸별 코드 테스트").
    /// StageData.chordTest에 연결합니다. 비어 있거나 enabled가 꺼져 있으면 기존 스템 방식 그대로 동작합니다.
    /// 직접 설계한 배치는 스테이지마다 다르므로 StageData.chordLayout에 적습니다.
    /// 플레이 중 F5~F8로 바꾼 값은 그 플레이에만 적용되고 이 파일에는 저장되지 않습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Chord Cell Test", fileName = "ChordCellTest")]
    public class ChordCellTest : ScriptableObject
    {
        [Tooltip("끄면 기존 스템 방식(멜로디 열림, 아이템 소리)으로 동작합니다.")]
        public bool enabled = true;

        [Header("코드")]
        public ChordSet chords;
        [Tooltip("사용할 패턴 이름 (예: a). 그 패턴이 없는 코드는 첫 번째 패턴으로 재생합니다.")]
        public string pattern = "a";
        [Tooltip("코드가 나가는 믹서 그룹 (DacapoMixer의 Chords). 음량·로우컷·리버브는 Audio Mixer 창에서 조절합니다. 비우면 믹서 없이 재생합니다.")]
        public AudioMixerGroup chordsGroup;

        [Header("비교할 설정 (플레이 중 F5 / F6 / F7로도 전환)")]
        [Tooltip("백킹 종류. 드럼만은 StemSong의 drums 칸에 음원이 있어야 합니다.")]
        public ChordBacking backing = ChordBacking.DrumsAndBass;
        [Tooltip("코드가 울리는 시점: 이동 즉시 / 다음 박 / 다음 마디")]
        public ChordTiming timing = ChordTiming.Immediate;
        [Tooltip("칸 배치: 무작위 / 직접 설계(StageData의 Chord Layout)")]
        public ChordLayoutMode layoutMode = ChordLayoutMode.Random;
        [Tooltip("무작위 배치의 시드. 같은 값이면 항상 같은 배치입니다.")]
        public int randomSeed = 1;

        [Header("재생")]
        [Tooltip("새 코드가 들어올 때 이전 코드를 줄이는 시간(초). 이 시간만큼 두 코드가 겹칩니다.")]
        [Range(0.005f, 0.5f)] public float fadeSeconds = 0.08f;

        [Header("화면")]
        [Tooltip("칸 위에 코드 이름을 표시합니다 (플레이 중 F8로도 전환).")]
        public bool showLabels = true;
    }
}
