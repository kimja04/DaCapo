using System;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 칸 코드 재생 (docs/prototype-v2.md 6-2). 기존 ChordCellPlayer의 재생 방식을 이어받은 새 클래스입니다.
    /// - 코드는 파일 그대로 시작하고(어택 없음), 새 코드가 들어올 때 이전 코드를 fadeSeconds 동안 줄입니다 (ChordGain).
    /// - 이동 즉시: 예약 없이 바로 재생. 다음 박 / 다음 마디: 백킹의 경계 시각에 예약 (여유는 오디오 블록 2개).
    /// - 아직 울리기 전인 예약 코드는 같거나 더 이른 시각의 새 코드가 들어오면 취소됩니다 (마지막 칸이 우선).
    /// - 같은 코드에 패턴이 여러 개면 무작위로 고르되 직전에 쓴 패턴은 피합니다.
    /// 음원은 IChordSource에서 가져오므로 4단계 사운드 팩으로 바뀌어도 이 클래스는 그대로입니다.
    /// </summary>
    public sealed class PackChordPlayer : MonoBehaviour
    {
        const int VoiceCount = 6;
        const double MinSilenceFade = 0.15;
        const double PendingMargin = 1e-4;
        const double MinScheduleLead = 0.01;

        sealed class Voice
        {
            public AudioSource source;
            public ChordGain gain;
            public double start = double.NegativeInfinity;
            public double silentAt = double.NegativeInfinity;
        }

        IChordSource chords;
        PackBackingPlayer backing;
        readonly Voice[] voices = new Voice[VoiceCount];
        System.Random random;
        float fadeSeconds;
        string lastPattern;
        double blockSeconds = 0.02, scheduleLead = 0.04;

        public int PlayCount { get; private set; }
        public int LastDegree { get; private set; }
        public string LastPattern { get { return lastPattern; } }
        public IChordSource Source { get { return chords; } }

        public void Init(IChordSource source, PackBackingPlayer backingPlayer, AudioMixerGroup group, float fade, int seed)
        {
            chords = source; backing = backingPlayer; fadeSeconds = fade;
            random = new System.Random(seed);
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
        }

        /// <summary>음원 목록을 바꿉니다 (악기 전환). 울리던 코드는 짧게 줄입니다.</summary>
        public void SetSource(IChordSource source)
        {
            Silence();
            chords = source;
            lastPattern = null;
        }

        /// <summary>timing에 맞춰 도수의 코드를 울리고, 고른 패턴 번호를 돌려줍니다. 코드가 없으면 -1</summary>
        public int Play(int degree, bool high, ChordTiming timing)
        {
            if (timing == ChordTiming.Immediate) return PlayNow(degree, high);
            double at = timing == ChordTiming.NextBeat ? backing.NextBeatTime(scheduleLead) : backing.NextBarTime(scheduleLead);
            return PlayAt(degree, high, at);
        }

        /// <summary>지금 시각 이후 lead초 뒤 첫 박/마디 경계 (자동 복귀 코드 같은 두 번째 소리용)</summary>
        public double BoundaryAfterNow(ChordTiming timing)
        {
            if (timing == ChordTiming.NextBar) return backing.NextBarTime(scheduleLead + blockSeconds);
            if (timing == ChordTiming.NextBeat) return backing.NextBeatTime(scheduleLead + blockSeconds);
            return AudioSettings.dspTime + scheduleLead;
        }

        int ChoosePattern(int degree)
        {
            int count = chords.PatternCount(degree);
            if (count <= 0) return -1;
            int last = -1;
            for (int i = 0; i < count; i++) if (chords.PatternName(degree, i) == lastPattern) last = i;
            return PatternPicker.Pick(random, count, last);
        }

        /// <summary>예약 없이 바로 재생합니다 (다음 오디오 블록에서 시작).</summary>
        public int PlayNow(int degree, bool high)
        {
            int pattern = ChoosePattern(degree);
            var clip = pattern >= 0 ? chords.Clip(degree, pattern, high) : null;
            if (clip == null) return -1; // 코드가 없는 칸: 울리던 코드는 그대로 둔다
            double now = AudioSettings.dspTime;
            foreach (var v in voices)
            {
                if (v.silentAt <= now) continue;
                if (v.start > now) Cancel(v);
                else FadeOut(v, double.NegativeInfinity, fadeSeconds, now);
            }
            var voice = FreeVoice(now);
            Prepare(voice, clip, now, degree, pattern);
            voice.source.Play();
            return pattern;
        }

        /// <summary>time(dspTime)에 맞춰 예약합니다.</summary>
        public int PlayAt(int degree, bool high, double time)
        {
            return PlayPatternAt(degree, ChoosePattern(degree), high, time);
        }

        public int PlayPatternAt(int degree, int pattern, bool high, double time)
        {
            var clip = chords.Clip(degree, pattern, high);
            if (clip == null) return -1;
            double now = AudioSettings.dspTime;
            time = Math.Max(time, now + MinScheduleLead);
            foreach (var v in voices)
            {
                if (v.silentAt <= now) continue;
                if (v.start > now && v.start >= time - PendingMargin) Cancel(v);
                else FadeOut(v, time, fadeSeconds, now);
            }
            var voice = FreeVoice(now);
            Prepare(voice, clip, time, degree, pattern);
            voice.source.PlayScheduled(time);
            return pattern;
        }

        void Prepare(Voice voice, AudioClip clip, double start, int degree, int pattern)
        {
            voice.source.Stop();
            voice.source.clip = clip;
            voice.source.timeSamples = 0;
            voice.gain.Clear();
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

        /// <summary>되돌리기·처음부터: 울리기 전인 코드는 취소하고, 울리는 코드는 짧게 줄입니다.</summary>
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
