using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 재생 설정 (docs/prototype-v2.md 6장). StarStage.sound에 연결합니다.
    /// 음원·믹서 그룹·효과음은 사운드 팩(SoundPack)에 있고, 여기에는 재생 방식과 테스트용 팩 목록만 둡니다.
    /// 플레이 중 F5·F6·F8·F9·F10으로 바꾼 값은 그 플레이에만 적용되고 이 파일에는 저장되지 않습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Star Sound Settings", fileName = "StarSoundSettings")]
    public class StarSoundSettings : ScriptableObject
    {
        [Header("팩 전환 (플레이 중 F9)")]
        [Tooltip("전환해 볼 팩들. 스테이지의 팩이 첫 번째입니다. Dacapo > Audio > Rebuild Sound Packs가 팩 폴더의 팩을 모두 넣어 줍니다.")]
        public List<SoundPack> packs = new List<SoundPack>();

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

        [Header("화면")]
        [Tooltip("칸 위에 코드 이름 표시 (플레이 중 F8)")]
        public bool showLabels = true;

        [Header("임시 코드 배치 (5단계 규칙 기반 배치 전까지)")]
        public int chordSeed = 1;
    }
}
