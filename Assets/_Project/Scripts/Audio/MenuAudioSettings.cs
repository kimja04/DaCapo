using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo
{
    /// <summary>
    /// 메인 화면 음악과 UI 효과음 설정 (docs/sound-design.md "메인 음악과 UI 효과음").
    /// Resources/MenuAudioSettings 에 하나 두면 게임 시작 때 MenuAudio가 읽습니다. 없으면 메인 음악·UI 효과음 모두 꺼짐.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/Menu Audio Settings", fileName = "MenuAudioSettings")]
    public sealed class MenuAudioSettings : ScriptableObject
    {
        [Header("메인 음악")]
        [Tooltip("시작 화면·허브·스테이지 선택·스토리 컷신에서 이어서 재생 (가져오기: Streaming, Normalize 끔)")]
        public AudioClip music;
        [Tooltip("메인 음악 볼륨 (AudioSource 볼륨). 게임 음악보다 조금 작게")]
        [Range(0f, 1f)] public float musicVolume = 0.6f;
        [Tooltip("게임을 켜고 처음 틀 때 페이드인(초). 곡 첫 음(파일 1.4초)이 시작 화면과 함께 들리도록 짧게")]
        [Min(0f)] public float firstFadeInSeconds = 0.2f;
        [Tooltip("스테이지에서 나와 다시 틀 때 페이드인(초)")]
        [Min(0f)] public float returnFadeInSeconds = 2f;
        [Tooltip("튜토리얼·스테이지에 들어갈 때 페이드아웃(초). 스테이지 음악은 이 페이드가 끝난 뒤 시작")]
        [Min(0.05f)] public float fadeOutSeconds = 1.5f;
        [Tooltip("스테이지에서 나가는 화면 전환(목차로·맵 선택 등)이 시작될 때 스테이지 음악을 줄여 멈추는 시간(초). 메인 음악은 도착한 화면에서 페이드인")]
        [Min(0.05f)] public float stageMusicFadeOutSeconds = 1.5f;
        [Tooltip("다시 틀 때 멈췄던 위치부터 (끄면 반복 시작 위치부터)")]
        public bool resumeFromStop = true;

        [Header("반복")]
        [Tooltip("반복할 때 돌아갈 위치(초). 파일 앞 무음을 건너뜀 (My Foolish Heart: 첫 소리 약 1.4초)")]
        [Min(0f)] public float loopStartSeconds = 1.2f;
        [Tooltip("곡 끝과 반복 시작을 겹치는 길이(초). 끝은 이 시간 동안 줄어들고 처음은 바로 들어옴")]
        [Range(0.1f, 10f)] public float loopCrossfadeSeconds = 3f;

        [Header("메인 음악을 끄는 씬")]
        [Tooltip("씬 이름이 이 중 하나로 시작하면 메인 음악을 끔 (튜토리얼·본 스테이지). 나머지 씬에서는 재생")]
        public string[] musicOffScenePrefixes = { "BrainTutorial", "BrainStage" };

        [Header("UI 효과음")]
        public UiSfxSet uiSfx;
        [Range(0f, 1f)] public float uiVolume = 1f;
        [Tooltip("UI 효과음 음높이 무작위 폭 (0.03 = ±3%). 같은 소리가 반복되는 티를 줄임")]
        [Range(0f, 0.2f)] public float uiPitchRandom = 0.03f;

        [Header("믹서")]
        public AudioMixer mixer;
        [Tooltip("메인 음악 그룹 이름 (Dacapo > Audio > Create Or Repair Mixer가 만듦). 없으면 믹서 없이 출력")]
        public string musicGroupName = "Menu";
        [Tooltip("UI 효과음 그룹 이름. 없으면 믹서 없이 출력")]
        public string uiGroupName = "UI";

        public bool IsMusicOff(string sceneName)
        {
            if (string.IsNullOrEmpty(sceneName) || musicOffScenePrefixes == null) return false;
            foreach (var p in musicOffScenePrefixes)
                if (!string.IsNullOrEmpty(p) && sceneName.StartsWith(p, System.StringComparison.Ordinal)) return true;
            return false;
        }

        public AudioMixerGroup Group(string name)
        {
            if (mixer == null || string.IsNullOrEmpty(name)) return null;
            foreach (var g in mixer.FindMatchingGroups(name))
                if (g != null && g.name == name) return g;
            return null;
        }
    }
}
