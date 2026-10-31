using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 소리 담당. 스테이지의 곡 하나를 박 수(16)만큼 똑같이 나눈 "조각"으로 보고,
    /// n번째 박에 도착하면 곡의 n번째 조각을 들려줍니다.
    ///
    /// 두 가지 재생 방식
    ///  - PlaySlice   : 길을 짜는 중에 칸을 이동할 때, 그 박의 조각 하나를 바로 들려줌
    ///  - StartPerformance : 지금까지의 길(악보)을 처음부터 박자에 맞춰 연주 (연주하기/클리어 연주)
    ///
    /// 박자의 기준 시계는 이 클래스가 가집니다. 연주 중 박이 시작될 때마다 BeatStarted가 발생하고,
    /// 배경 이펙트가 쓰는 Pulse(박마다 1에서 0으로 줄어드는 값)도 여기서 만듭니다.
    ///
    /// 곡 파일: StageData.song에 넣습니다. 비어 있으면 Resources/PlaceholderSong(임시 곡)을 씁니다.
    /// 곡 길이를 전체 박 수로 나눈 값이 한 박의 길이가 되므로, 곡은 정확히 박 수만큼의 길이로 편집해 두세요.
    /// (예: 16박, 96BPM → 10초)
    /// </summary>
    public class AudioConductor : MonoBehaviour
    {
        /// <summary>연주 중 n번째 박(1부터)이 시작될 때</summary>
        public event Action<int> BeatStarted;
        /// <summary>연주가 끝까지 재생되어 끝났을 때 (중간에 멈추면 발생하지 않음)</summary>
        public event Action PerformanceFinished;

        public bool IsPerforming { get { return performing; } }
        /// <summary>박 시작 순간 1, 다음 박까지 0으로 줄어드는 값 (배경 이펙트용)</summary>
        public float Pulse { get; private set; }
        public float BeatLength { get { return beatLength; } }

        StageTheme theme;
        AudioSource source;
        AudioClip clip;
        float beatLength = 0.625f;

        // 조각 하나를 바로 들려주는 중 (볼륨을 살짝 올렸다 내려 "톡" 소리를 막는다)
        bool previewing;
        double envStart, envEnd;

        // 연주 중
        bool performing;
        double perfStart;
        int perfBeat, prevSlice;
        readonly List<BeatSlot> perfBeats = new List<BeatSlot>();

        public void Init(StageData stage)
        {
            theme = stage.theme;
            clip = stage.song != null ? stage.song : Resources.Load<AudioClip>("PlaceholderSong");

            if (clip != null) beatLength = clip.length / Mathf.Max(1, stage.totalBeats);
            else
            {
                beatLength = 60f / Mathf.Max(1, stage.bpm);
                Debug.LogWarning("AudioConductor: 곡이 없습니다. StageData의 Song 칸에 곡을 넣어 주세요. (소리 없이 진행합니다)");
            }

            source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.clip = clip;
        }

        /// <summary>곡의 slice번째 조각(1부터) 하나를 한 박 길이만큼 들려줍니다.</summary>
        public void PlaySlice(int slice)
        {
            if (clip == null || slice <= 0) return;
            StopPerformance(false);
            StartSliceAt(slice, 0f);
            previewing = true;
            double now = AudioSettings.dspTime;
            envStart = now;
            envEnd = now + beatLength;
            source.SetScheduledEndTime(envEnd);
        }

        /// <summary>지금까지의 박(악보)을 처음부터 박자에 맞춰 연주합니다.</summary>
        public void StartPerformance(IReadOnlyList<BeatSlot> beats)
        {
            if (clip == null || beats == null || beats.Count == 0) return;
            source.Stop();
            previewing = false;
            perfBeats.Clear();
            for (int i = 0; i < beats.Count; i++) perfBeats.Add(beats[i]);
            performing = true;
            perfStart = AudioSettings.dspTime + 0.15; // 시작 준비를 위한 아주 짧은 여유
            perfBeat = 0;
            prevSlice = -1;
        }

        public void StopPerformance(bool notifyFinished)
        {
            if (!performing) return;
            performing = false;
            source.Stop();
            if (notifyFinished && PerformanceFinished != null) PerformanceFinished();
        }

        public void StopAll()
        {
            previewing = false;
            StopPerformance(false);
            if (source != null) source.Stop();
        }

        void StartSliceAt(int slice, float volume)
        {
            source.Stop();
            source.time = Mathf.Clamp((slice - 1) * beatLength, 0f, Mathf.Max(0f, clip.length - 0.02f));
            source.volume = volume;
            source.Play();
        }

        void Update()
        {
            if (theme == null) return;
            UpdatePulse();
            if (performing) UpdatePerformance();
            else if (previewing) UpdatePreview();
        }

        void UpdatePulse()
        {
            double t = performing ? Math.Max(0.0, AudioSettings.dspTime - perfStart) : Time.timeAsDouble;
            float phase = Mathf.Repeat((float)(t / beatLength), 1f);
            float strength = performing ? 1f : theme.idlePulse;
            Pulse = Mathf.Pow(1f - phase, 3f) * strength;
        }

        void UpdatePreview()
        {
            double now = AudioSettings.dspTime;
            float fadeIn = Mathf.Clamp01((float)((now - envStart) / 0.01));
            float fadeOut = Mathf.Clamp01((float)((envEnd - now) / 0.04));
            source.volume = fadeIn * fadeOut;
            if (now >= envEnd) previewing = false;
        }

        void UpdatePerformance()
        {
            double elapsed = AudioSettings.dspTime - perfStart;
            int target = elapsed < 0.0 ? 0 : Mathf.FloorToInt((float)(elapsed / beatLength)) + 1;

            while (perfBeat < target && perfBeat < perfBeats.Count)
            {
                perfBeat++;
                var slot = perfBeats[perfBeat - 1];
                if (BeatStarted != null) BeatStarted(perfBeat);

                if (slot.Slice > 0)
                {
                    // 바로 앞 조각의 다음 조각이면 계속 흘러가게 두고(끊김 없음), 아니면 그 조각 위치에서 새로 시작
                    if (slot.Slice != prevSlice + 1 || !source.isPlaying) StartSliceAt(slot.Slice, 1f);
                    prevSlice = slot.Slice;
                }
                else
                {
                    // 쉼: 소리를 멈춘다
                    source.Stop();
                    prevSlice = -1;
                }
            }

            if (perfBeat >= perfBeats.Count && elapsed >= perfBeats.Count * (double)beatLength)
            {
                performing = false;
                source.Stop();
                if (PerformanceFinished != null) PerformanceFinished();
            }
        }
    }
}
