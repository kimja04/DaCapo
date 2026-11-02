using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 게임 이동 횟수와 별도로 흐르는 음악. 일반 이동은 타이머만 갱신합니다.
    /// 음높이/도돌이표 전환에는 두 AudioSource를 짧게 겹칩니다.
    /// 첫 도돌이표에서는 실제 샘플 위치를 저장하고, 되돌리기는 이동 직전 상태를 복원합니다.
    /// </summary>
    public sealed class MovementMusic : MonoBehaviour
    {
        struct Snapshot
        {
            public int sample, pitch, marker;
            public bool held, started;
        }
        readonly Stack<Snapshot> history = new Stack<Snapshot>();
        readonly AudioSource[] voices = new AudioSource[2];
        Func<int, AudioClip> pitchClip;
        AudioClip original;
        int active, pitch, savedSample, markerSample;
        bool started, heldMarker, paused, ready, finishing, failed, resting, suspended = true;
        bool volumeFade, pauseAfterFade, waitingForBoundary;
        double idleDeadline, boundaryDeadline, restUntil, fadeStart, fadeEnd, tailEnd;
        float fadeSeconds, idleDelay, beatSeconds, fadeFrom, fadeTo, tailVolume;
        bool pauseOnBeat;
        int tail = -1;

        public int SourceStarts { get; private set; }
        public int EffectTransitions { get; private set; }
        public int PauseCount { get; private set; }
        public int CurrentPitch { get { return pitch; } }
        public int? MarkerSample { get { return heldMarker ? markerSample : (int?)null; } }
        public bool IsPaused { get { return paused; } }
        public bool IsPlaying { get { return ready && voices[active] != null && voices[active].isPlaying; } }
        public int PositionSamples { get { return IsPlaying ? voices[active].timeSamples : savedSample; } }
        public float PositionSeconds { get { return original == null ? 0f : PositionSamples / (float)original.frequency; } }

        public void Init(StageData stage, AudioClip clip, Func<int, AudioClip> getPitchClip)
        {
            original = clip; pitchClip = getPitchClip;
            idleDelay = Mathf.Max(0.1f, stage.musicIdleDelay);
            fadeSeconds = Mathf.Clamp(stage.musicFadeSeconds, 0.02f, 0.3f);
            beatSeconds = 60f / Mathf.Max(1, stage.bpm);
            pauseOnBeat = stage.pauseMusicOnBeat;
            for (int i = 0; i < voices.Length; i++)
            {
                var source = gameObject.AddComponent<AudioSource>();
                source.playOnAwake = false; source.loop = true; source.spatialBlend = 0f;
                source.volume = 0f; source.pitch = 1f; voices[i] = source;
            }
        }

        public void OnMove(PuzzleState state, int previousBeats)
        {
            if (original == null || state.BeatsUsed <= previousBeats) return;
            history.Push(new Snapshot { sample = PositionSamples, pitch = pitch, marker = markerSample, held = heldMarker, started = started });
            suspended = false;
            double now = AudioSettings.dspTime;
            bool wasHolding = heldMarker;
            int sample = PositionSamples;
            BeatSlot move = state.Beats[previousBeats];
            bool teleport = move.IsTeleport;
            if (teleport && wasHolding) sample = markerSample;
            bool changed = state.PitchSemitones != pitch || teleport;
            finishing = failed = false;
            idleDeadline = now + idleDelay; waitingForBoundary = false;
            if (changed)
            {
                pitch = state.PitchSemitones;
                Transition(sample, pitch, started && !paused && !resting);
                EffectTransitions++;
            }
            if (!resting) Resume();
            if (!wasHolding && state.HasRepeatMarker) markerSample = PositionSamples;
            heldMarker = state.HasRepeatMarker;
            if (state.BeatsUsed > previousBeats + 1 && state.Beats[state.BeatsUsed - 1].Kind == BeatKind.Rest)
            {
                resting = true; restUntil = now + beatSeconds;
                FadeTo(0f, Mathf.Min(0.03f, fadeSeconds), true);
            }
        }

        void Resume()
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
            if (!volumeFade || fadeTo != 1f || pauseAfterFade) FadeTo(1f, fadeSeconds, false);
        }

        void Transition(int sample, int semitones, bool play)
        {
            if (tail >= 0) { voices[tail].Stop(); tail = -1; }
            int old = active; active = 1 - active;
            var incoming = voices[active]; incoming.Stop();
            incoming.clip = pitchClip(semitones); incoming.pitch = 1f;
            savedSample = ClampSample(sample); incoming.timeSamples = savedSample;
            incoming.loop = !finishing; incoming.volume = 0f;
            ready = false; paused = false; volumeFade = pauseAfterFade = false;
            if (voices[old].isPlaying)
            {
                tail = old; tailVolume = voices[old].volume;
                tailEnd = AudioSettings.dspTime + fadeSeconds;
            }
            else voices[old].Stop();
            if (play)
            {
                incoming.Play(); ready = true; SourceStarts++;
                FadeTo(1f, fadeSeconds, false);
            }
        }

        int ClampSample(int sample) { return original == null ? 0 : Mathf.Clamp(sample, 0, original.samples - 1); }
        void FadeTo(float target, float duration, bool pauseAfter)
        {
            if (!ready) return;
            fadeStart = AudioSettings.dspTime; fadeEnd = fadeStart + duration;
            fadeFrom = voices[active].volume; fadeTo = target;
            volumeFade = true; pauseAfterFade = pauseAfter;
        }

        void Update()
        {
            if (original == null || suspended) return;
            double now = AudioSettings.dspTime;
            if (tail >= 0)
            {
                float remain = Mathf.Clamp01((float)((tailEnd - now) / fadeSeconds));
                voices[tail].volume = tailVolume * Mathf.Sin(remain * Mathf.PI * 0.5f);
                if (now >= tailEnd) { voices[tail].Stop(); tail = -1; }
            }
            if (volumeFade)
            {
                float t = Mathf.Clamp01((float)((now - fadeStart) / (fadeEnd - fadeStart)));
                voices[active].volume = Mathf.Lerp(fadeFrom, fadeTo, Mathf.SmoothStep(0f, 1f, t));
                if (now >= fadeEnd)
                {
                    volumeFade = false;
                    if (pauseAfterFade)
                    {
                        savedSample = voices[active].timeSamples;
                        voices[active].Pause(); paused = true; PauseCount++;
                    }
                }
            }
            if (resting && now >= restUntil)
            {
                resting = false;
                if (!failed && (finishing || now < idleDeadline)) Resume();
            }
            if (!started || finishing || failed || resting || paused || (volumeFade && pauseAfterFade)) return;
            if (now < idleDeadline) return;
            if (!waitingForBoundary)
            {
                float phase = Mathf.Repeat(PositionSeconds, beatSeconds);
                boundaryDeadline = now + (pauseOnBeat ? beatSeconds - phase : 0.0);
                waitingForBoundary = true;
            }
            if (now >= boundaryDeadline) FadeTo(0f, fadeSeconds, true);
        }

        public void Finish(bool success)
        {
            finishing = success; failed = !success; waitingForBoundary = false;
            for (int i = 0; i < voices.Length; i++) voices[i].loop = false;
            if (!success) { resting = false; FadeTo(0f, fadeSeconds, true); }
            // 성공하면 현재 곡의 남은 부분을 재생하고 자연스럽게 끝냅니다.
        }
        public void Suspend()
        {
            suspended = true;
            if (original == null || voices[active] == null) return;
            if (ready && !paused) savedSample = voices[active].timeSamples;
            foreach (var voice in voices) if (voice != null) voice.Stop();
            ready = false; paused = started; volumeFade = pauseAfterFade = false; tail = -1;
        }
        public void UndoMove()
        {
            if (history.Count == 0) return;
            var before = history.Pop(); Suspend();
            savedSample = before.sample; pitch = before.pitch; markerSample = before.marker;
            heldMarker = before.held; started = before.started; paused = before.started;
            finishing = failed = resting = waitingForBoundary = false;
        }
        public void ResetMusic()
        {
            Suspend(); history.Clear(); savedSample = markerSample = pitch = 0;
            started = heldMarker = paused = finishing = failed = resting = waitingForBoundary = false;
            SourceStarts = EffectTransitions = PauseCount = 0;
        }
        void OnDisable() { Suspend(); }
    }
}
