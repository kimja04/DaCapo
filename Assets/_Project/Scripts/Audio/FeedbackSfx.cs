using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 피드백 효과음 (docs/sound-design.md "피드백"). 음악과 별도의 AudioSource로 재생합니다.
    ///  - 약한 불협화음: 이동 불가, 아이템 미수집 도착
    ///  - 강한 불협화음: 실패 확정 (막힘, 박 소진, 일찍 도착)
    /// 같은 효과음은 MinInterval 안에 다시 울리지 않습니다. 클립이 비어 있으면 아무 소리 없이 넘어갑니다.
    /// </summary>
    public sealed class FeedbackSfx : MonoBehaviour
    {
        const float MinInterval = 0.25f;

        AudioSource source;
        AudioClip soft, hard;
        float lastSoft = float.NegativeInfinity, lastHard = float.NegativeInfinity;

        public int SoftCount { get; private set; }
        public int HardCount { get; private set; }

        public void Init(AudioClip softClip, AudioClip hardClip, UnityEngine.Audio.AudioMixerGroup group = null)
        {
            soft = softClip; hard = hardClip;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.priority = 32;
            source.outputAudioMixerGroup = group; // 비어 있으면 믹서 없이 바로 출력
            if (soft != null) soft.LoadAudioData();
            if (hard != null) hard.LoadAudioData();
        }

        public void PlaySoft() { if (Play(soft, ref lastSoft)) SoftCount++; }
        public void PlayHard() { if (Play(hard, ref lastHard)) HardCount++; }

        bool Play(AudioClip clip, ref float last)
        {
            if (clip == null || source == null) return false;
            float now = Time.unscaledTime;
            if (now - last < MinInterval) return false;
            last = now;
            source.PlayOneShot(clip);
            return true;
        }
    }
}
