using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    public enum SfxKind { Star, Item, ItemUse, Soft, Hard }

    /// <summary>
    /// 효과음 (docs/prototype-v2.md 6-2). 음악과 별도의 AudioSource로 재생합니다.
    /// 같은 효과음은 MinInterval 안에 다시 울리지 않습니다. 클립이 비어 있으면 아무 소리 없이 넘어갑니다.
    /// </summary>
    public sealed class StarSfx : MonoBehaviour
    {
        const float MinInterval = 0.12f;
        AudioSource source;
        readonly AudioClip[] clips = new AudioClip[5];
        readonly float[] last = { -1f, -1f, -1f, -1f, -1f };

        public int[] Counts { get; } = new int[5];

        public void Init(StarSoundSettings s, AudioMixerGroup group)
        {
            clips[(int)SfxKind.Star] = s.sfxStar;
            clips[(int)SfxKind.Item] = s.sfxItem;
            clips[(int)SfxKind.ItemUse] = s.sfxItemUse;
            clips[(int)SfxKind.Soft] = s.sfxSoft;
            clips[(int)SfxKind.Hard] = s.sfxHard;
            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = false; source.spatialBlend = 0f; source.priority = 32;
            source.outputAudioMixerGroup = group;
            foreach (var c in clips) if (c != null) c.LoadAudioData();
        }

        public void Play(SfxKind kind)
        {
            var clip = clips[(int)kind];
            if (clip == null || source == null) return;
            float now = Time.unscaledTime;
            if (last[(int)kind] >= 0f && now - last[(int)kind] < MinInterval) return;
            last[(int)kind] = now;
            Counts[(int)kind]++;
            source.PlayOneShot(clip);
        }
    }
}
