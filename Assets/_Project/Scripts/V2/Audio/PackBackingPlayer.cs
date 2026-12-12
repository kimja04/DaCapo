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

        // ---- 드럼 루프 모드 (backing_drums_main_* 여러 개를 loopBars마디마다 이어 붙임) ----
        // 재생 위치는 "끝없이 이어지는 하나의 곡"으로 계산한다: segDsp/segSample은 시작할 때 한 번만 정하고 바꾸지 않는다.
        // 그래서 박·마디 경계 함수(NextBeatTime, NextGridTime 등)와 SegmentStartDsp가 백킹 파일 모드와 같은 의미로 동작한다.
        // 다카포 필인을 붙일 때: 다음 루프를 고르는 PickNextLoop 대신, 그 루프의 마지막 마디 경계에 ScheduleClip으로 필인을 예약하고
        // 루프 소스의 끝 시각을 그 경계로 당기면 된다 (fills 목록은 이미 받아 둠).
        bool loopMode;
        AudioClip[] loops = new AudioClip[0], drumFills = new AudioClip[0];
        int loopBars = 4, nextLoopBar;
        double nextLoopDsp;
        int lastLoop = -1, sameRun;
        System.Random loopRandom = new System.Random(1);
        readonly AudioSource[] loopSources = new AudioSource[2];
        readonly StemGain[] loopGains = new StemGain[2];

        public bool LoopMode { get { return loopMode; } }
        /// <summary>드럼 루프 모드에서 지금 재생 중인(또는 마지막으로 예약한) 루프 번호. 루프 모드가 아니면 -1</summary>
        public int CurrentLoop { get { return loopMode ? lastLoop : -1; } }
        /// <summary>등록된 드럼 필인 (아직 재생하지 않음)</summary>
        public int FillCount { get { return drumFills.Length; } }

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

        /// <summary>
        /// 드럼 루프 모드로 초기화합니다. loopClips = backing_drums_main_* (각 barsPerLoop마디), fillClips = backing_drums_fill_* (등록만).
        /// loopStart = 완주 재생을 시작하는 마디 번호 (LoopStartBar). seed = 루프 고르기 시드
        /// </summary>
        public bool InitLoops(System.Collections.Generic.IList<AudioClip> loopClips, System.Collections.Generic.IList<AudioClip> fillClips,
            int barsPerLoop, BarClock barClock, int loopStart, AudioMixerGroup group, int seed)
        {
            var list = new System.Collections.Generic.List<AudioClip>();
            if (loopClips != null) foreach (var c in loopClips) if (c != null) list.Add(c);
            if (list.Count == 0 || barClock == null) { Debug.LogError("PackBackingPlayer: 드럼 루프가 비어 있습니다."); enabled = false; return false; }
            loopMode = true;
            loops = list.ToArray();
            var fl = new System.Collections.Generic.List<AudioClip>();
            if (fillClips != null) foreach (var c in fillClips) if (c != null) fl.Add(c);
            drumFills = fl.ToArray();
            clock = barClock;
            loopBars = Mathf.Max(1, barsPerLoop);
            loopStartBar = Mathf.Max(1, loopStart);
            loopEndBar = loopStartBar + loopBars;
            loopRandom = new System.Random(seed);
            hasDrums = false; drums = null; full = null;

            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : clock.Frequency;
            audioLead = System.Math.Max(MinLead, bufferLength * (double)System.Math.Max(1, bufferCount) / outputRate);

            for (int i = 0; i < 2; i++)
            {
                loopSources[i] = CreateSource("DrumLoop" + (i == 0 ? "A" : "B"), loops[0], group);
                loopGains[i] = loopSources[i].gameObject.AddComponent<StemGain>();
            }
            foreach (var c in loops) c.LoadAudioData();
            foreach (var c in drumFills) c.LoadAudioData();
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
                if (loopGains[i] != null) { loopGains[i].Envelope = fullMix; loopGains[i].Master = master; }
            }
        }

        bool Loaded
        {
            get
            {
                if (loopMode)
                {
                    foreach (var c in loops) if (c.loadState != AudioDataLoadState.Loaded) return false;
                    return true;
                }
                return full.loadState == AudioDataLoadState.Loaded && (!hasDrums || drums.loadState == AudioDataLoadState.Loaded);
            }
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
            segDsp = System.Math.Max(AudioSettings.dspTime + StartDelay, MenuAudio.QuietAtDsp);   // 메인 음악 페이드가 끝난 뒤 시작
            if (loopMode)
            {
                // 가상의 곡 위치: startBar 마디 시작. 루프는 startBar, startBar + loopBars, ... 마디에서 시작한다
                segSample = clock.BarStartSample(startBar);
                lastLoop = -1; sameRun = 0;
                nextLoopBar = startBar;
                nextLoopDsp = segDsp;
                ScheduleNextLoop(AudioSettings.dspTime, true);
                started = true;
                return;
            }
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
                if (loopSources[i] != null) loopSources[i].Stop();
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
        /// 지금부터 lead초 이후 첫 "beats박 경계" (1마디 첫 박부터 beats박마다. beats = 마디 박 수면 다음 마디와 같음).
        /// "다음 코드 박" 타이밍용. 재생 전이면 지금 + lead
        /// </summary>
        public double NextBeatsTime(double lead, int beats)
        {
            double after = Now + lead;
            if (!started) return after;
            beats = System.Math.Max(1, beats);
            int beat = clock.BeatAt(clock.SampleAt(segDsp, segSample, after));
            int offset = ((beat - 1) % beats + beats) % beats;     // 1박째가 0이 되도록 (음수 박 번호도 처리)
            int b = offset == 0 ? beat : beat + (beats - offset);
            double t = segDsp + (clock.BeatStartSample(b) - segSample) / (double)clock.Frequency;
            if (t < after - 1e-9) { b += beats; t = segDsp + (clock.BeatStartSample(b) - segSample) / (double)clock.Frequency; }
            return t;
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
            if (loopMode)
            {
                if (nextLoopDsp - now <= Lookahead) ScheduleNextLoop(now, false);
                return;
            }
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

        // ---------------- 드럼 루프 ----------------

        /// <summary>다음 루프 번호: 무작위, 같은 루프가 2번 넘게 이어지지 않게 (루프가 하나뿐이면 그것)</summary>
        int PickNextLoop() { return PickLoop(loopRandom, loops.Length, lastLoop, sameRun); }

        /// <summary>루프 고르기 규칙 (검사용으로 공개). run = lastLoop가 지금까지 연속으로 나온 횟수</summary>
        public static int PickLoop(System.Random random, int count, int last, int run)
        {
            if (count <= 1) return 0;
            if (last >= 0 && run >= 2) return PatternPicker.Pick(random, count, last);
            return random.Next(count);
        }

        /// <summary>nextLoopBar 마디(시각 nextLoopDsp)에 다음 루프를 예약하고, 그다음 루프 시각으로 넘어갑니다. first = 재생 시작의 첫 루프</summary>
        void ScheduleNextLoop(double now, bool first)
        {
            int pick = PickNextLoop();
            sameRun = pick == lastLoop ? sameRun + 1 : 1;
            lastLoop = pick;
            int next = first ? current : 1 - current;   // 소스 2개를 번갈아 쓴다
            ScheduleClip(loopSources[next], loops[pick], nextLoopDsp, now);
            if (next != current) loopSources[current].SetScheduledEndTime(nextLoopDsp);
            current = next;
            nextLoopBar += loopBars;
            nextLoopDsp = segDsp + (clock.BarStartSample(nextLoopBar) - segSample) / (double)clock.Frequency;
        }

        /// <summary>
        /// clip을 at 시각에 시작하도록 예약합니다. 프레임이 밀려 이미 늦었으면 늦은 만큼 건너뛴 위치에서 시작해
        /// 곡 위치(박·마디 경계)가 어긋나지 않게 합니다. (나중에 다카포 필인 예약에도 씀)
        /// </summary>
        void ScheduleClip(AudioSource s, AudioClip clip, double at, double now)
        {
            s.Stop();
            s.clip = clip;
            double earliest = now + MinLead;
            int offset = 0;
            if (at < earliest)
            {
                offset = (int)System.Math.Round((earliest - at) * clip.frequency);
                at = earliest;
            }
            s.timeSamples = Mathf.Clamp(offset, 0, System.Math.Max(0, clip.samples - 1));
            s.PlayScheduled(at);
        }

        static void Schedule(AudioSource from, AudioSource to, double dsp, int target)
        {
            to.Stop(); to.timeSamples = target; to.PlayScheduled(dsp); from.SetScheduledEndTime(dsp);
        }

        void OnDisable() { Stop(); }
    }
}
