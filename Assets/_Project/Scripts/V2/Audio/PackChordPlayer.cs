using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 칸 코드 재생 (docs/prototype-v2.md 6-2). 기존 ChordCellPlayer의 재생 방식을 이어받은 새 클래스입니다.
    /// - 코드는 파일 그대로 시작하고(어택 없음), 새 코드가 들어올 때 이전 코드를 fadeSeconds 동안 줄입니다 (ChordGain).
    /// - 이동 즉시: 예약 없이 바로 재생. 다음 박 / 다음 마디 / 다음 코드 박: 백킹의 경계 시각에 예약 (여유는 오디오 블록 2개).
    /// - 아직 울리기 전인 예약 코드는 같거나 더 이른 시각의 새 코드가 들어오면 취소됩니다 (마지막 칸이 우선).
    /// - 같은 코드에 패턴이 여러 개면 무작위로 고르되 직전에 쓴 패턴은 피합니다.
    /// - main/fill 팩: 코드를 울리면 main 하나를 고르고, fillOffsetBeats 뒤에 fill 하나를 예약합니다 (fillSkipChance 확률로 넣지 않음).
    ///   fill은 main을 줄이지 않고 겹쳐 울립니다. fill이 울리기 전에 새 코드가 들어오면 fill 예약을 취소합니다.
    ///   그래서 글리산도처럼 빠르게 이어지는 소리는 저절로 main만 울립니다 (다음 칸 코드가 fill보다 먼저 예약됨).
    /// 음원은 IChordSource(+IChordFillSource)에서 가져옵니다.
    /// </summary>
    public sealed class PackChordPlayer : MonoBehaviour
    {
        const int VoiceCount = 8;
        const double MinSilenceFade = 0.15;
        const double PendingMargin = 1e-4;
        const double MinScheduleLead = 0.01;

        sealed class Voice
        {
            public AudioSource source;
            public ChordGain gain;
            public bool fill;
            public double start = double.NegativeInfinity;
            public double silentAt = double.NegativeInfinity;
        }

        IChordSource chords;
        IChordFillSource fills;
        PackBackingPlayer backing;
        readonly Voice[] voices = new Voice[VoiceCount];
        System.Random random, fillRandom;
        float fadeSeconds;
        string lastPattern, lastFillName;
        double blockSeconds = 0.02, scheduleLead = 0.04;
        float fillSkipChance, fillOffsetBeats = 1f, stepBeats = 4f;

        public int PlayCount { get; private set; }
        public int LastDegree { get; private set; }
        public string LastPattern { get { return lastPattern; } }
        /// <summary>마지막으로 울린 코드에 고른 fill 번호 (넣지 않았거나 fill이 없으면 -1). 경로 기록용</summary>
        public int LastFill { get; private set; }
        public IChordSource Source { get { return chords; } }
        /// <summary>"다음 코드 박" 타이밍의 박 수 (팩의 chordStepBeats)</summary>
        public float StepBeats { get { return stepBeats; } }
        public bool HasFills { get { return fills != null; } }

        public void Init(IChordSource source, PackBackingPlayer backingPlayer, AudioMixerGroup group, float fade, int seed)
        {
            backing = backingPlayer; fadeSeconds = fade;
            random = new System.Random(seed);
            fillRandom = new System.Random(seed * 7919 + 1); // main 고르기 순서를 바꾸지 않도록 따로 둔다
            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            blockSeconds = bufferLength / (double)outputRate;
            scheduleLead = Math.Max(MinScheduleLead, 2.0 * blockSeconds);
            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Chord" + (i + 1));
                go.transform.SetParent(transform, false);
                var s = go.AddComponent<AudioSource>();
                s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.pitch = 1f; s.volume = 1f;
                s.priority = 16; s.dopplerLevel = 0f;
                s.outputAudioMixerGroup = group; // 비어 있으면 믹서 없이 바로 출력
                voices[i] = new Voice { source = s, gain = go.AddComponent<ChordGain>() };
            }
            LastDegree = -1;
            LastFill = -1;
            UseSource(source);
        }

        /// <summary>팩의 코드 간격과 fill 설정 (SoundPack.chordStepBeats, fillOffsetBeats, fillSkipChance)</summary>
        public void Configure(float chordStepBeats, float offsetBeats, float skipChance)
        {
            stepBeats = Mathf.Max(0.25f, chordStepBeats);
            fillOffsetBeats = Mathf.Max(0f, offsetBeats);
            fillSkipChance = Mathf.Clamp01(skipChance);
        }

        void UseSource(IChordSource source)
        {
            chords = source;
            var f = source as IChordFillSource;
            bool any = false;
            if (f != null) for (int d = 1; d <= source.DegreeCount && !any; d++) any = f.FillCount(d) > 0;
            fills = any ? f : null;
        }

        /// <summary>음원 목록을 바꿉니다 (악기 전환). 울리던 코드는 짧게 줄입니다.</summary>
        public void SetSource(IChordSource source)
        {
            Silence();
            UseSource(source);
            lastPattern = null; lastFillName = null;
        }

        /// <summary>timing에 맞춰 도수의 코드를 울리고, 고른 패턴 번호를 돌려줍니다. 코드가 없으면 -1. 고른 fill은 LastFill</summary>
        public int Play(int degree, bool high, StarChordTiming timing)
        {
            if (timing == StarChordTiming.Immediate) return PlayNow(degree, high);
            return PlayAt(degree, high, BoundaryAt(timing, scheduleLead));
        }

        /// <summary>지금 시각 이후 lead초 뒤 첫 박/마디/코드 박 경계 (자동 복귀 코드 같은 두 번째 소리용)</summary>
        public double BoundaryAfterNow(StarChordTiming timing)
        {
            if (timing == StarChordTiming.Immediate) return AudioSettings.dspTime + scheduleLead;
            return BoundaryAt(timing, scheduleLead + blockSeconds);
        }

        double BoundaryAt(StarChordTiming timing, double lead)
        {
            switch (timing)
            {
                case StarChordTiming.NextBeat: return backing.NextBeatTime(lead);
                case StarChordTiming.NextBar: return backing.NextBarTime(lead);
                default: return backing.NextBeatsTime(lead, Mathf.Max(1, Mathf.RoundToInt(stepBeats)));
            }
        }

        int ChoosePattern(int degree)
        {
            int count = chords.PatternCount(degree);
            if (count <= 0) return -1;
            int last = -1;
            for (int i = 0; i < count; i++) if (chords.PatternName(degree, i) == lastPattern) last = i;
            return PatternPicker.Pick(random, count, last);
        }

        /// <summary>fill 고르기: fill이 없거나 fillSkipChance에 걸리면 -1. 직전 fill은 피함</summary>
        int ChooseFill(int degree)
        {
            if (fills == null) return -1;
            int count = fills.FillCount(degree);
            if (count <= 0) return -1;
            if (fillRandom.NextDouble() < fillSkipChance) return -1;
            int last = -1;
            for (int i = 0; i < count; i++) if (fills.FillName(degree, i) == lastFillName) last = i;
            return PatternPicker.Pick(fillRandom, count, last);
        }

        double FillOffsetSeconds { get { return fillOffsetBeats * (backing != null && backing.Clock != null ? backing.Clock.BeatSeconds : 60.0 / 110.0); } }

        /// <summary>예약 없이 바로 재생합니다 (다음 오디오 블록에서 시작). fill은 fillOffsetBeats 뒤에 예약</summary>
        public int PlayNow(int degree, bool high)
        {
            int pattern = ChoosePattern(degree);
            var clip = pattern >= 0 ? chords.Clip(degree, pattern, high) : null;
            if (clip == null) { LastFill = -1; return -1; } // 코드가 없는 칸: 울리던 코드는 그대로 둔다
            double now = AudioSettings.dspTime;
            CancelPendingFills(now);
            foreach (var v in voices)
            {
                if (v.silentAt <= now) continue;
                if (v.start > now) Cancel(v);
                else FadeOut(v, double.NegativeInfinity, fadeSeconds, now);
            }
            var voice = FreeVoice(now);
            Prepare(voice, clip, now, degree, pattern, false);
            voice.source.Play();
            LastFill = ScheduleFill(degree, ChooseFill(degree), high, now + FillOffsetSeconds);
            return pattern;
        }

        /// <summary>time(dspTime)에 맞춰 예약합니다. fill은 fillOffsetBeats 뒤에 예약</summary>
        public int PlayAt(int degree, bool high, double time)
        {
            int pattern = ChoosePattern(degree);
            double at;
            if (!StartMain(degree, pattern, high, time, out at)) { LastFill = -1; return -1; }
            LastFill = ScheduleFill(degree, ChooseFill(degree), high, at + FillOffsetSeconds);
            return pattern;
        }

        /// <summary>정한 패턴(main)만 time에 예약합니다. fill은 넣지 않습니다 (완주 재생은 PlayFillAt으로 따로 넣음).</summary>
        public int PlayPatternAt(int degree, int pattern, bool high, double time)
        {
            double at;
            LastFill = -1;
            return StartMain(degree, pattern, high, time, out at) ? pattern : -1;
        }

        /// <summary>정한 fill을 time에 예약합니다. 울리던 코드는 줄이지 않습니다. 예약했으면 true</summary>
        public bool PlayFillAt(int degree, int fill, bool high, double time)
        {
            return ScheduleFill(degree, fill, high, time) >= 0;
        }

        bool StartMain(int degree, int pattern, bool high, double time, out double at)
        {
            at = time;
            var clip = chords.Clip(degree, pattern, high);
            if (clip == null) return false;
            double now = AudioSettings.dspTime;
            time = Math.Max(time, now + MinScheduleLead);
            at = time;
            CancelPendingFills(now);
            foreach (var v in voices)
            {
                if (v.silentAt <= now) continue;
                if (v.start > now && v.start >= time - PendingMargin) Cancel(v);
                else FadeOut(v, time, fadeSeconds, now);
            }
            var voice = FreeVoice(now);
            Prepare(voice, clip, time, degree, pattern, false);
            voice.source.PlayScheduled(time);
            return true;
        }

        int ScheduleFill(int degree, int fill, bool high, double time)
        {
            if (fills == null || fill < 0) return -1;
            var clip = fills.FillClip(degree, fill, high);
            if (clip == null) return -1;
            double now = AudioSettings.dspTime;
            time = Math.Max(time, now + MinScheduleLead);
            var voice = FreeVoice(now);
            voice.source.Stop();
            voice.source.clip = clip;
            voice.source.timeSamples = 0;
            voice.gain.Clear();
            voice.fill = true;
            voice.start = time;
            voice.silentAt = time + clip.length + blockSeconds;
            voice.source.PlayScheduled(time);
            lastFillName = fills.FillName(degree, fill);
            return fill;
        }

        // 아직 울리기 전인 fill 예약을 지운다 (새 코드가 들어옴)
        void CancelPendingFills(double now)
        {
            foreach (var v in voices) if (v.fill && v.start > now && v.silentAt > now) Cancel(v);
        }

        void Prepare(Voice voice, AudioClip clip, double start, int degree, int pattern, bool fill)
        {
            voice.source.Stop();
            voice.source.clip = clip;
            voice.source.timeSamples = 0;
            voice.gain.Clear();
            voice.fill = fill;
            voice.start = start;
            voice.silentAt = start + clip.length + blockSeconds;
            PlayCount++;
            LastDegree = degree;
            lastPattern = chords.PatternName(degree, pattern);
        }

        static void Cancel(Voice v) { v.source.Stop(); v.silentAt = double.NegativeInfinity; }

        void FadeOut(Voice v, double start, double seconds, double now)
        {
            double begins = double.IsNegativeInfinity(start) ? now + 2.0 * blockSeconds : start;
            if (begins + seconds >= v.silentAt) return;
            v.gain.Fade(start, seconds);
            v.silentAt = begins + seconds;
        }

        Voice FreeVoice(double now)
        {
            Voice best = voices[0];
            foreach (var v in voices)
            {
                if (v.silentAt <= now) return v;
                if (v.silentAt < best.silentAt) best = v;
            }
            return best;
        }

        /// <summary>되돌리기·처음부터: 울리기 전인 코드(fill 포함)는 취소하고, 울리는 코드는 짧게 줄입니다.</summary>
        public void Silence()
        {
            double now = AudioSettings.dspTime;
            foreach (var v in voices)
            {
                if (v == null || v.silentAt <= now) continue;
                if (v.start > now) Cancel(v);
                else FadeOut(v, double.NegativeInfinity, Math.Max(fadeSeconds, MinSilenceFade), now);
            }
        }

        public void StopAll()
        {
            foreach (var v in voices)
            {
                if (v == null || v.source == null) continue;
                v.source.Stop();
                v.silentAt = double.NegativeInfinity;
            }
        }

        void OnDisable() { StopAll(); }
    }
}
