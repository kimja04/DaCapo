using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>일반 이동은 이어 재생하고, 복귀는 정전력 교차 전환, 쉼은 감쇠→한 박 무음→재개.</summary>
    public sealed class MovementMusic : MonoBehaviour
    {
        struct Snapshot
        {
            public int sample, pitch, marker;
            public bool held, started;
        }
        struct TailFade
        {
            public int voice;
            public float volume;
            public double start, end;
        }
        readonly Stack<Snapshot> history = new Stack<Snapshot>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        readonly List<TailFade> tails = new List<TailFade>();
        Func<int, AudioClip> pitchClip;
        AudioClip original;
        int active, pitch, savedSample, markerSample, restBeats;
        bool started, heldMarker, paused, ready, finishing, failed, resting, silenceStarted, suspended = true;
        bool volumeFade, pauseAfterFade, powerFade, waitingForBoundary;
        double idleDeadline, boundaryDeadline, restUntil, fadeStart, fadeEnd;
        float fadeSeconds, repeatFadeSeconds, pitchFadeSeconds, restFadeSeconds, idleDelay, beatSeconds, fadeFrom, fadeTo;
        bool preparingPitch;
        int pitchStartSample;
        double pitchDuration;
        bool pauseOnBeat, smoothPause;

        public int SourceStarts { get; private set; }
        public int EffectTransitions { get; private set; }
        public int PauseCount { get; private set; }
        public int CurrentPitch { get { return pitch; } }
        public int? MarkerSample { get { return heldMarker ? markerSample : (int?)null; } }
        public bool IsPaused { get { return paused; } }
        public bool IsResting { get { return resting; } }
        public bool IsRestSilent { get { return resting && silenceStarted; } }
        public int ActiveTailCount { get { return tails.Count; } }
        public int VoiceCount { get { return voices.Count; } }
        public bool IsPreparingPitch { get { return preparingPitch; } }
        public float ActiveVolume { get { return voices.Count == 0 ? 0f : voices[active].volume; } }
        public float TotalVoicePower
        {
            get { float sum = 0; foreach (var voice in voices) if (voice.isPlaying) sum += voice.volume * voice.volume; return sum; }
        }
        public bool IsPlaying { get { return ready && voices.Count > active && voices[active].isPlaying; } }
        public int PositionSamples { get { return IsPlaying ? voices[active].timeSamples : savedSample; } }
        public float PositionSeconds { get { return original == null ? 0f : PositionSamples / (float)original.frequency; } }

        public void Init(StageData stage, AudioClip clip, Func<int, AudioClip> getPitchClip)
        {
            original = clip; pitchClip = getPitchClip;
            idleDelay = Mathf.Max(0.1f, stage.musicIdleDelay);
            fadeSeconds = Mathf.Clamp(stage.musicFadeSeconds, 0.02f, 0.3f);
            repeatFadeSeconds = Mathf.Clamp(stage.musicRepeatFadeSeconds > 0 ? stage.musicRepeatFadeSeconds : 0.18f, 0.04f, 0.4f);
            pitchFadeSeconds = Mathf.Clamp(stage.musicPitchFadeSeconds > 0 ? stage.musicPitchFadeSeconds : 0.22f, 0.08f, 0.4f);
            restFadeSeconds = Mathf.Clamp(stage.musicRestFadeSeconds > 0 ? stage.musicRestFadeSeconds : 0.12f, 0.02f, 0.3f);
            beatSeconds = 60f / Mathf.Max(1, stage.bpm);
            pauseOnBeat = stage.pauseMusicOnBeat; smoothPause = stage.smoothMusicPause;
            AddVoice(); AddVoice();
        }

        int AddVoice()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f;
            source.priority = 64;
            source.volume = 0f; source.pitch = 1f;
            voices.Add(source); return voices.Count - 1;
        }

        int IdleVoice()
        {
            for (int i = 0; i < voices.Count; i++)
                if (i != active && !voices[i].isPlaying && !tails.Exists(t => t.voice == i)) return i;
            // 연속 전환 중인 이전 꼬리를 갑자기 자르지 않고, 필요한 소스를 재사용 풀에 추가한다.
            return AddVoice();
        }

        public void OnMove(PuzzleState state, int previousBeats)
        {
            if (original == null || state.BeatsUsed <= previousBeats) return;
            double now = AudioSettings.dspTime;
            UpdatePitchPreparation(now);
            UpdateFades(now);
            history.Push(new Snapshot { sample = PositionSamples, pitch = pitch, marker = markerSample, held = heldMarker, started = started });
            suspended = false;
            bool wasHolding = heldMarker;
            int sample = PositionSamples;
            BeatSlot move = state.Beats[previousBeats];
            bool teleport = move.IsTeleport;
            if (move.Return == ReturnKind.DaCapo) sample = 0;
            else if (teleport && wasHolding) sample = markerSample;
            bool changed = state.PitchSemitones != pitch || teleport;
            finishing = failed = false;
            idleDeadline = now + idleDelay; waitingForBoundary = false;
            if (changed)
            {
                pitch = state.PitchSemitones;
                Transition(sample, pitch, started && !paused && !resting, teleport ? repeatFadeSeconds : pitchFadeSeconds, now, !teleport);
                EffectTransitions++;
            }
            if (!resting) Resume();
            if (!wasHolding && state.HasRepeatMarker) markerSample = PositionSamples;
            heldMarker = state.HasRepeatMarker;
            if (state.BeatsUsed > previousBeats + 1 && state.Beats[state.BeatsUsed - 1].Kind == BeatKind.Rest)
                BeginRest(now);
        }

        void Resume(float resumeFade = -1f)
        {
            if (original == null || failed) return;
            var source = voices[active];
            if (!ready)
            {
                source.clip = pitchClip(pitch);
                source.timeSamples = ClampSample(savedSample);
                source.loop = !finishing; source.volume = 0f; source.Play();
                SourceStarts++; ready = true;
            }
            else if (paused) source.UnPause();
            started = true; paused = false;
            if (!preparingPitch && (!volumeFade || fadeTo != 1f || pauseAfterFade))
            {
                // 부드러운 멈춤을 쓰면 다시 시작이 항상 박의 머리라서, 첫 음의 어택이 죽지 않게 짧게만 올린다.
                // 사라지는 도중에 다시 움직이면 곧바로 키우지 않고 부드럽게 되살린다(음량이 갑자기 튀면 어색하다).
                bool fadingOut = volumeFade && fadeTo == 0f;
                float fadeIn = resumeFade > 0f ? resumeFade : (smoothPause ? (fadingOut ? 0.3f : Mathf.Min(fadeSeconds, 0.03f)) : fadeSeconds);
                FadeTo(1f, fadeIn, false, false, AudioSettings.dspTime);
            }
        }

        void Transition(int sample, int semitones, bool play, float duration, double now, bool pitchOnly)
        {
            // 클립 준비가 필요하더라도 현재 들리는 소스는 그대로 둔다.
            var nextClip = pitchClip(semitones);
            now = AudioSettings.dspTime;
            // 준비 중 다시 이동하면 가장 최근 음악 위치를 사용한다. 복귀 목표는 바꾸지 않는다.
            if (pitchOnly) sample = PositionSamples;
            bool hadPreparation = preparingPitch;
            if (play && pitchOnly)
            {
                // 연속 아이템에서도 이미 들리는 꼬리 전체를 보존한다.
                for (int i = 0; i < tails.Count; i++)
                {
                    var tail = tails[i]; tail.volume = voices[tail.voice].volume;
                    tail.start = tail.end = double.PositiveInfinity; tails[i] = tail;
                }
            }
            int old = active;
            active = IdleVoice();
            var incoming = voices[active]; incoming.Stop();
            incoming.clip = nextClip; incoming.pitch = 1f;
            savedSample = ClampSample(sample); incoming.timeSamples = savedSample;
            incoming.loop = !finishing; incoming.volume = 0f;
            ready = false; paused = false; volumeFade = pauseAfterFade = false; preparingPitch = false;
            if (voices[old].isPlaying && voices[old].volume > 0f)
                tails.Add(new TailFade { voice = old, volume = voices[old].volume, start = play && pitchOnly ? double.PositiveInfinity : now, end = play && pitchOnly ? double.PositiveInfinity : now + duration });
            else voices[old].Stop();
            // 이전 준비를 취소한 도돌이표/쉼에서는 보류 중인 꼬리도 정상적으로 마무리한다.
            if (hadPreparation && (!pitchOnly || !play)) ReleasePreparedTails(now, duration);
            if (play)
            {
                incoming.Play(); ready = true; SourceStarts++;
                if (pitchOnly)
                {
                    // isPlaying은 Play 직후에도 true일 수 있다. 샘플 시계가 실제 진행할 때까지
                    // 이전 음을 유지해 오디오 버퍼 준비가 짧은 무음으로 들리지 않게 한다.
                    pitchStartSample = incoming.timeSamples; pitchDuration = duration; preparingPitch = true;
                }
                else FadeTo(1f, duration, false, true, now);
            }
        }

        void ReleasePreparedTails(double now, double duration)
        {
            for (int i = 0; i < tails.Count; i++)
            {
                var tail = tails[i];
                if (!double.IsPositiveInfinity(tail.start)) continue;
                tail.start = now; tail.end = now + duration; tails[i] = tail;
            }
        }

        void UpdatePitchPreparation(double now)
        {
            if (!preparingPitch || !ready || paused || resting) return;
            if (voices[active].timeSamples == pitchStartSample) return;
            preparingPitch = false;
            ReleasePreparedTails(now, pitchDuration);
            FadeTo(1f, (float)pitchDuration, false, true, now);
        }

        int ClampSample(int sample) { return original == null ? 0 : Mathf.Clamp(sample, 0, original.samples - 1); }

        public void RefreshRoutePitch()
        {
            if(original==null)return;
            double now=AudioSettings.dspTime;
            UpdatePitchPreparation(now);UpdateFades(now);
            Transition(PositionSamples,pitch,started&&!paused&&!resting&&!suspended,pitchFadeSeconds,now,true);
        }

        void FadeTo(float target, float duration, bool pauseAfter, bool equalPower, double now)
        {
            if (!ready) return;
            fadeStart = now; fadeEnd = now + duration;
            fadeFrom = voices[active].volume; fadeTo = target;
            volumeFade = true; pauseAfterFade = pauseAfter; powerFade = equalPower;
        }

        void FadeTailsToZero(double now, float duration)
        {
            for (int i = 0; i < tails.Count; i++)
            {
                var tail = tails[i];
                tail.volume = voices[tail.voice].volume; tail.start = now; tail.end = now + duration;
                tails[i] = tail;
            }
        }

        void BeginRest(double now)
        {
            if (resting)
            {
                if (silenceStarted) restUntil += beatSeconds;
                else restBeats++;
                return;
            }
            restBeats = 1;
            preparingPitch = false;
            resting = true; silenceStarted = false; restUntil = double.PositiveInfinity;
            FadeTailsToZero(now, restFadeSeconds);
            if (ready)
            {
                if (voices[active].volume <= 0.0001f)
                {
                    volumeFade = false;
                    PauseActive(); // 첫 이동이 쉼표라 아직 들리는 소리가 없으면 바로 쉰다.
                }
                else FadeTo(0f, restFadeSeconds, true, false, now);
            }
            UpdateRest(now);
        }

        void PauseActive()
        {
            if (!ready || paused) return;
            savedSample = voices[active].timeSamples;
            if (smoothPause && original != null)
            {
                // 가장 가까운 박의 머리로 맞춘다: 다음 이동에서 곡이 박 시작부터 흘러나온다.
                int beatSamples = Mathf.Max(1, Mathf.RoundToInt(beatSeconds * original.frequency));
                savedSample = Mathf.RoundToInt(savedSample / (float)beatSamples) * beatSamples;
                if (savedSample >= original.samples) savedSample = 0;
            }
            voices[active].volume = 0f; voices[active].Pause(); paused = true; PauseCount++;
            if (smoothPause) voices[active].timeSamples = ClampSample(savedSample);
        }

        void UpdateFades(double now)
        {
            for (int i = tails.Count - 1; i >= 0; i--)
            {
                var tail = tails[i];
                if (now < tail.start) continue;
                float t = Mathf.Clamp01((float)((now - tail.start) / (tail.end - tail.start)));
                voices[tail.voice].volume = tail.volume * Mathf.Cos(t * Mathf.PI * 0.5f);
                if (now >= tail.end) { voices[tail.voice].volume = 0f; voices[tail.voice].Stop(); tails.RemoveAt(i); }
            }
            if (!volumeFade) return;
            float phase = Mathf.Clamp01((float)((now - fadeStart) / (fadeEnd - fadeStart)));
            float blend = powerFade ? Mathf.Sin(phase * Mathf.PI * 0.5f) : Mathf.SmoothStep(0f, 1f, phase);
            voices[active].volume = Mathf.Lerp(fadeFrom, fadeTo, blend);
            if (now >= fadeEnd)
            {
                voices[active].volume = fadeTo; volumeFade = false;
                if (pauseAfterFade) PauseActive();
            }
        }

        void UpdateRest(double now)
        {
            if (!resting) return;
            if (!silenceStarted && !volumeFade && tails.Count == 0 && (!ready || paused))
            {
                silenceStarted = true;
                // 페이드 시간과 분리해 실제 무음이 시작된 뒤 BPM 기준 한 박을 보장.
                restUntil = now + beatSeconds * restBeats;
            }
            if (!silenceStarted || now < restUntil) return;
            resting = silenceStarted = false; restBeats = 0;
            if (!failed)
            {
                // 유휴 대기보다 쉼이 길어도 한 번은 자연스럽게 이어지고, 이후 대기 시간을 새로 센다.
                idleDeadline = now + idleDelay; waitingForBoundary = false;
                Resume(restFadeSeconds);
            }
        }

        void Update()
        {
            if (original == null || suspended) return;
            double now = AudioSettings.dspTime;
            UpdatePitchPreparation(now);
            UpdateFades(now);
            UpdateRest(now);
            if (!started || finishing || failed || resting || paused || (volumeFade && pauseAfterFade)) return;
            if (now < idleDeadline) return;
            if (!waitingForBoundary)
            {
                float phase = Mathf.Repeat(PositionSeconds, beatSeconds);
                boundaryDeadline = now + (pauseOnBeat ? beatSeconds - phase : 0.0);
                waitingForBoundary = true;
            }
            if (now >= boundaryDeadline)
            {
                // 부드러운 멈춤: 박의 머리에서 한 박 길이에 걸쳐 줄어들어, 울림이 자연스럽게 사라진다.
                float releaseSeconds = smoothPause ? beatSeconds : fadeSeconds;
                FadeTo(0f, releaseSeconds, true, false, now);
                FadeTailsToZero(now, releaseSeconds);
            }
        }

        public void Finish(bool success)
        {
            finishing = success; failed = !success; waitingForBoundary = false;
            foreach (var voice in voices) voice.loop = false;
            if (!success)
            {
                preparingPitch = false;
                resting = silenceStarted = false;
                double now = AudioSettings.dspTime;
                FadeTo(0f, fadeSeconds, true, false, now); FadeTailsToZero(now, fadeSeconds);
            }
        }

        public void Suspend()
        {
            suspended = true;
            if (original == null || voices.Count == 0) return;
            if (ready && !paused) savedSample = voices[active].timeSamples;
            foreach (var voice in voices) { voice.Stop(); voice.volume = 0f; }
            tails.Clear(); ready = false; paused = started;
            preparingPitch = false;
            volumeFade = pauseAfterFade = resting = silenceStarted = false;
            restBeats = 0;
        }

        public void UndoMove()
        {
            if (history.Count == 0) return;
            var before = history.Pop(); Suspend();
            savedSample = before.sample; pitch = before.pitch; markerSample = before.marker;
            heldMarker = before.held; started = before.started; paused = before.started;
            finishing = failed = waitingForBoundary = false;
        }

        public void ResetMusic()
        {
            Suspend(); history.Clear(); savedSample = markerSample = pitch = 0;
            started = heldMarker = paused = finishing = failed = waitingForBoundary = false;
            SourceStarts = EffectTransitions = PauseCount = 0;
        }
        void OnDisable() { Suspend(); }
    }
}
