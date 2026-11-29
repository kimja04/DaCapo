using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// V2 코드 타이밍 (기존 ChordCellTest.ChordTiming과 같은 순서에 "다음 코드 박"을 더함. 저장된 값 0~2는 그대로 읽힘).
    /// NextChord = 팩의 코드 간격(SoundPack.chordStepBeats)마다 오는 경계. HomeJazz는 4박(= 다음 마디), Dominant7은 2박.
    /// </summary>
    public enum StarChordTiming { Immediate, NextBeat, NextBar, NextChord }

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
        // 코드가 울리는 시점은 팩마다 정한다 (SoundPack.chordTiming, 플레이 중 F6)
        [Tooltip("자동 복귀 때 복귀 지점 코드를 울리는 시점. 이동 즉시면 밟은 칸 코드를 바로 덮습니다.")]
        public StarChordTiming autoReturnTiming = StarChordTiming.NextBeat;
        [Tooltip("백킹 종류 (플레이 중 F5)")]
        public ChordBacking backing = ChordBacking.DrumsAndBass;
        [Tooltip("패턴 무작위 선택의 시드")]
        public int patternSeed = 1;

        [Header("화면")]
        [Tooltip("칸 위에 코드 이름 표시 (플레이 중 F8)")]
        public bool showLabels = true;
        [Tooltip("테스트 정보 줄과 F5~F12 키를 켠 채로 시작 (플레이 중 F1로 켜고 끔. 스테이지에 들어갈 때마다 이 값으로 시작)")]
        public bool testKeysOnStart = true;
    }
}
