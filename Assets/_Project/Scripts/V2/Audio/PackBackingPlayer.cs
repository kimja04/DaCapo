using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 백킹 루프 재생 (docs/prototype-v2.md 6-2). 드럼+베이스(full)와 드럼만(drums, 없어도 됨)을 같은 위치로 함께 재생하고
    /// 볼륨으로 전환합니다. AudioSource.pitch는 바꾸지 않습니다.
    ///
    /// - 스템마다 AudioSource 2개를 번갈아 씁니다. 루프 끝 마디에 도달하면 지금 소스를 그 시각에 멈추고
    ///   다른 소스를 루프 시작 마디에서 같은 시각에 시작해 끊김 없이 이어 붙입니다 (StemMusicPlayer와 같은 방식).
    /// - 볼륨 변화(드럼만 전환, 페이드아웃)는 StemGain 엔벨로프로 샘플마다 적용합니다.
    /// - 칸별 코드가 박·마디에 맞출 수 있도록 다음 박/마디 경계 시각을 알려 줍니다.
    /// </summary>
    public sealed class PackBackingPlayer : MonoBehaviour
    {
        const double StartDelay = 0.15;    // 처음 시작할 때 예약 여유
        const double Lookahead = 1.0;      // 루프 전환을 확정하는 시점 (전환 몇 초 전)
        const double MinLead = 0.02;
        const double MixFadeSeconds = 0.05;

        AudioClip full, drums;
        BarClock clock;
        int loopStartBar, loopEndBar, totalSamples;
        readonly AudioSource[] fullSources = new AudioSource[2];
        readonly AudioSource[] drumSources = new AudioSource[2];
        readonly StemGain[] fullGains = new StemGain[2];
        readonly StemGain[] drumGains = new StemGain[2];
        bool hasDrums, drumsOnly, started, wantStart, hasPending;
        int current, startBar, segSample, pendingSample;
        double segDsp, pendingDsp, audioLead = MinLead;
        GainEnvelope fullMix = new GainEnvelope(1f), drumMix = new GainEnvelope(0f), master = new GainEnvelope(1f);

        public BarClock Clock { get { return clock; } }
        public double SegmentStartDsp => segDsp;
        public bool IsStarted { get { return started; } }

        /// <summary>박마다 1에서 0으로 줄어드는 값 (화면 박동 연출용, 1차 모던 화면과 같은 곡선). 재생 전이면 0</summary>
        public float Pulse
        {
            get
            {
                if (!started || clock == null) return 0f;
                double now = AudioSettings.dspTime;
                double next = NextGridTime(now, 1);
                float phase = 1f - Mathf.Clamp01((float)((next - now) / clock.BeatSeconds));
                return Mathf.Pow(1f - phase, 3f);
            }
        }
        public bool HasDrums { get { return hasDrums; } }
        public bool DrumsOnly { get { return drumsOnly; } }
        public double BarSeconds { get { return clock != null ? clock.BarSeconds : 2.0; } }
        public int LoopStartBar { get { return loopStartBar; } }

        double Now { get { return System.Math.Max(AudioSettings.dspTime, started ? segDsp : 0.0); } }
        /// <summary>볼륨 변화를 깨끗하게 시작할 수 있는 가장 이른 시각 (오디오 버퍼 뒤)</summary>
        public double EarliestTime { get { return Now + audioLead; } }

        public bool Init(AudioClip fullClip, AudioClip drumsClip, BarClock barClock, int loopStart, int loopEnd, AudioMixerGroup group)
        {
            if (fullClip == null || barClock == null) { Debug.LogError("PackBackingPlayer: 백킹 음원이 비어 있습니다."); enabled = false; return false; }
            full = fullClip; clock = barClock; totalSamples = full.samples;
            loopStartBar = Mathf.Max(1, loopStart); loopEndBar = Mathf.Max(loopStartBar + 1, loopEnd);
            if (clock.BarStartSample(loopEndBar) > totalSamples)
                Debug.LogWarning("PackBackingPlayer: 루프 끝 마디가 음원 길이를 넘습니다. 음원 끝에서 멈춥니다.");
            hasDrums = drumsClip != null && drumsClip.samples == full.samples && drumsClip.frequency == full.frequency && drumsClip.channels == full.channels;
            if (drumsClip != null && !hasDrums) Debug.LogWarning("PackBackingPlayer: 드럼 음원의 길이·샘플레이트·채널 수가 백킹과 달라 쓰지 않습니다.");
            drums = hasDrums ? drumsClip : null;

            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : clock.Frequency;
            audioLead = System.Math.Max(MinLead, bufferLength * (double)System.Math.Max(1, bufferCount) / outputRate);

            for (int i = 0; i < 2; i++)
            {
                fullSources[i] = CreateSource("Backing" + (i == 0 ? "A" : "B"), full, group);
                fullGains[i] = fullSources[i].gameObject.AddComponent<StemGain>();
                if (hasDrums)
                {
                    drumSources[i] = CreateSource("Drums" + (i == 0 ? "A" : "B"), drums, group);
                    drumGains[i] = drumSources[i].gameObject.AddComponent<StemGain>();
                }
            }
            full.LoadAudioData();
            if (hasDrums) drums.LoadAudioData();
            ApplyGains();
            return true;
        }

        AudioSource CreateSource(string name, AudioClip clip, AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.pitch = 1f; s.volume = 1f;
            s.priority = 0; s.dopplerLevel = 0f; s.clip = clip;
            s.outputAudioMixerGroup = group; // 비어 있으면 믹서 없이 바로 출력
            return s;
        }

        void ApplyGains()
        {
            for (int i = 0; i < 2; i++)
            {
                if (fullGains[i] != null) { fullGains[i].Envelope = fullMix; fullGains[i].Master = master; }
                if (drumGains[i] != null) { drumGains[i].Envelope = drumMix; drumGains[i].Master = master; }
            }
        }

        bool Loaded
        {
            get { return full.loadState == AudioDataLoadState.Loaded && (!hasDrums || drums.loadState == AudioDataLoadState.Loaded); }
        }

        // ---------------- 재생 ----------------

        /// <summary>bar번째 마디부터 재생합니다. 불러오기가 끝나지 않았으면 끝난 뒤 시작합니다.</summary>
        public void Play(int bar)
        {
            if (clock == null) return;
            Stop();
            startBar = Mathf.Max(1, bar);
            master = new GainEnvelope(1f);
            ApplyGains();
            wantStart = true;
            TryStart();
        }

        void TryStart()
        {
            if (!wantStart || !Loaded) return;
            wantStart = false;
            current = 0;
            segDsp = AudioSettings.dspTime + StartDelay;
            segSample = Mathf.Clamp(clock.BarStartSample(startBar), 0, totalSamples - 1);
            StartSource(fullSources[0], segSample, segDsp);
            if (hasDrums) StartSource(drumSources[0], segSample, segDsp);
            hasPending = false;
            started = true;
        }

        static void StartSource(AudioSource s, int sample, double dsp) { s.Stop(); s.timeSamples = sample; s.PlayScheduled(dsp); }

        public void Stop()
        {
            wantStart = false; started = false; hasPending = false;
            for (int i = 0; i < 2; i++)
            {
                if (fullSources[i] != null) fullSources[i].Stop();
                if (drumSources[i] != null) drumSources[i].Stop();
            }
        }

        /// <summary>at 시각부터 seconds 동안 줄입니다 (완주 재생 끝, 6단계).</summary>
        public void FadeOut(double at, double seconds)
        {
            master = master.WithRamp(System.Math.Max(at, EarliestTime), seconds, 0f);
            ApplyGains();
        }

        /// <summary>드럼만(true) / 드럼+베이스(false). 드럼 음원이 없으면 항상 드럼+베이스</summary>
        public void SetDrumsOnly(bool on)
        {
            if (!hasDrums) on = false;
            if (on == drumsOnly) return;
            drumsOnly = on;
            double t = EarliestTime;
            fullMix = fullMix.Pruned(AudioSettings.dspTime).WithRamp(t, MixFadeSeconds, on ? 0f : 1f);
            drumMix = drumMix.Pruned(AudioSettings.dspTime).WithRamp(t, MixFadeSeconds, on ? 1f : 0f);
            ApplyGains();
        }

        // ---------------- 박·마디 경계 ----------------

        /// <summary>지금부터 lead초 이후 첫 박 경계. 재생 전이면 지금 + lead</summary>
        public double NextBeatTime(double lead)
        {
            double after = Now + lead;
            return started ? clock.NextBeatDsp(segDsp, segSample, after) : after;
        }

        /// <summary>지금부터 lead초 이후 첫 마디 경계. 재생 전이면 지금 + lead</summary>
        public double NextBarTime(double lead)
        {
            double after = Now + lead;
            return started ? clock.NextBarDsp(segDsp, segSample, after) : after;
        }

        /// <summary>
        /// after(dspTime) 이후(같은 시각 포함) 처음 오는 박 분할 경계. divisions=1 박, 2 8분음표, 4 16분음표.
        /// 재생 전이면 after 그대로입니다.
        /// </summary>
        public double NextGridTime(double after, int divisions)
        {
            if (!started) return after;
            double beat = clock.NextBeatDsp(segDsp, segSample, after);
            double step = clock.BeatSeconds / System.Math.Max(1, divisions);
            int k = (int)System.Math.Floor((beat - after) / step + 1e-6);
            return beat - k * step;
        }

        // ---------------- 루프 ----------------

        void Update()
        {
            if (clock == null) return;
            if (wantStart) TryStart();
            if (!started) return;
            double now = AudioSettings.dspTime;
            if (hasPending && now >= pendingDsp)
            {
                current = 1 - current; segDsp = pendingDsp; segSample = pendingSample; hasPending = false;
            }
            if (hasPending) return;
            int loopEnd = clock.BarStartSample(loopEndBar);
            if (segSample >= loopEnd || loopEnd > totalSamples) return;
            double dsp = segDsp + (loopEnd - segSample) / (double)clock.Frequency;
            if (dsp - now > Lookahead) return;
            if (dsp - now < MinLead) dsp = clock.NextBarDsp(segDsp, segSample, now + MinLead); // 프레임이 크게 밀린 경우
            int target = Mathf.Clamp(clock.BarStartSample(loopStartBar), 0, totalSamples - 1);
            int next = 1 - current;
            Schedule(fullSources[current], fullSources[next], dsp, target);
            if (hasDrums) Schedule(drumSources[current], drumSources[next], dsp, target);
            hasPending = true; pendingDsp = dsp; pendingSample = target;
        }

        static void Schedule(AudioSource from, AudioSource to, double dsp, int target)
        {
            to.Stop(); to.timeSamples = target; to.PlayScheduled(dsp); from.SetScheduledEndTime(dsp);
        }

        void OnDisable() { Stop(); }
    }
}
