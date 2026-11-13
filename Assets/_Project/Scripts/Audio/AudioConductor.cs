using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 소리 담당. 기본 이동은 MovementMusic으로 곡을 이어 재생합니다.
    /// 기존 조각 재생과 경로 연주 기능도 비교/복원용으로 유지합니다.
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
        public bool ContinuousMusicEnabled { get { return movement != null || stems != null; } }
        public MovementMusic Movement { get { return movement; } }
        /// <summary>스템 방식(StageData.stemSong)일 때의 재생기. 기존 방식이면 null</summary>
        public StemMusicPlayer Stems { get { return stems; } }
        /// <summary>칸별 코드 테스트(StageData.chordTest)가 켜져 있을 때의 코드 재생기. 꺼져 있으면 null</summary>
        public ChordCellPlayer Chords { get { return chords; } }
        public float RoutePitch { get; private set; }
        /// <summary>박 시작 순간 1, 다음 박까지 0으로 줄어드는 값 (배경 이펙트용)</summary>
        public float Pulse { get; private set; }
        public float BeatLength { get { return stems != null ? (float)stems.Song.BeatSeconds : movement != null && !performing ? musicBeatLength : beatLength; } }

        StageTheme theme;
        AudioSource source;
        AudioClip clip;
        MovementMusic movement;
        StemMusicPlayer stems;
        ChordCellPlayer chords;
        FeedbackSfx sfx;
        float musicBeatLength;

        // 스템 방식의 아이템 상태. 이동마다 이동 전 상태를 쌓아 두고 되돌리기 때 꺼낸다.
        struct StemFrame
        {
            public int savedBar;
            public bool markerHeld;
            public StemMusicPlayer.JumpRequest jump;
        }
        readonly Stack<StemFrame> stemHistory = new Stack<StemFrame>();
        int savedBar;        // 도돌이표 첫 기호에서 저장한 마디 (0이면 없음)
        bool markerHeld;     // 이동 전 PuzzleState.HasRepeatMarker
        readonly Dictionary<float, AudioClip> pitchClips = new Dictionary<float, AudioClip>();
        float beatLength = 0.625f;

        // 조각 하나를 바로 들려주는 중 (볼륨을 살짝 올렸다 내려 "톡" 소리를 막는다)
        bool previewing;
        double envStart, envEnd;

        // 연주 중
        bool performing;
        double perfStart;
        int perfBeat, prevSlice, prevPitch;
        readonly List<BeatSlot> perfBeats = new List<BeatSlot>();

        public void Init(StageData stage)
        {
            theme = stage.theme;
            LogAudioSettings();

            // 스템 방식: 두 스템을 바로 재생하고(반주는 항상 들림), 기존 곡·음높이 버전은 만들지 않는다.
            // 이 방식에서는 StageData.bpm 대신 StemSong.bpm을 쓴다.
            if (stage.stemSong != null)
            {
                // 칸별 코드 테스트: 켜져 있을 때만 드럼 스템과 코드 재생기를 만든다. 꺼져 있으면 아래는 기존과 똑같다.
                var chordTest = stage.chordTest;
                bool chordMode = chordTest != null && chordTest.enabled && chordTest.chords != null && chordTest.chords.Count > 0;
                stems = gameObject.AddComponent<StemMusicPlayer>();
                if (stems.Init(stage.stemSong, chordMode))
                {
                    sfx = gameObject.AddComponent<FeedbackSfx>();
                    sfx.Init(stage.stemSong.sfxSoft, stage.stemSong.sfxHard, stage.stemSong.sfxGroup);
                    if (chordMode)
                    {
                        // 곡을 시작하기 전에 멜로디를 끄고 백킹 종류를 정한다.
                        chords = gameObject.AddComponent<ChordCellPlayer>();
                        chords.Init(stage, chordTest, stems);
                    }
                    stems.Play();
                    return;
                }
                Destroy(stems); stems = null;
                Debug.LogWarning("AudioConductor: StemSong을 쓸 수 없어 기존 방식으로 재생합니다.");
            }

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
            musicBeatLength = 60f / Mathf.Max(1, stage.bpm);
            if (stage.continuousMusic)
            {
                GetPitchClip(0);
                // 이동 중 변환 비용이 생기지 않도록 원곡의 하강 버전을 시작 시 준비한다.
                if(stage.routeFeedback&&stage.routeMap!=null)
                {
                    float drop=Mathf.Max(.1f,stage.feedbackDropPerMove);
                    // 실제 박 예산에서 도달할 수 없는 하강 버전은 만들지 않는다.
                    int maxDrops=Mathf.Max(0,stage.totalBeats)/Mathf.Max(1,stage.feedbackMovesPerDrop);
                    float max=Mathf.Min(Mathf.Max(0,stage.feedbackMaxDrop),maxDrops*drop);
                    for(int i=1;i<=Mathf.CeilToInt(max/drop);i++)GetPitchClip(-Mathf.Min(i*drop,max));
                }
                movement = gameObject.AddComponent<MovementMusic>();
                movement.Init(stage, clip, semitones=>GetPitchClip(semitones+RoutePitch));
            }
        }

        // 입력 지연을 따질 때 필요한 실제 오디오 설정을 한 줄로 남긴다.
        static void LogAudioSettings()
        {
            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int rate = AudioSettings.outputSampleRate;
            if (rate <= 0) return;
            Debug.Log("[오디오] DSP 버퍼 " + bufferLength + "샘플 × " + bufferCount + "개, 출력 " + rate + "Hz  →  블록 하나 "
                + (bufferLength * 1000.0 / rate).ToString("F1") + "ms, 버퍼 전체 " + (bufferLength * bufferCount * 1000.0 / rate).ToString("F1") + "ms");
        }

        public void SetRoutePitch(float semitones)
        {
            semitones=Mathf.Round(Mathf.Clamp(semitones,-12f,0f)*10000f)/10000f;
            if(Mathf.Approximately(RoutePitch,semitones))return;
            RoutePitch=semitones;
            // 스템 방식에서는 값만 기록하고 소리에는 반영하지 않는다 (피치 변경 금지).
            if(stems!=null)return;
            if(movement!=null)movement.RefreshRoutePitch();
        }

        public void HandleMovement(PuzzleState state, int previousBeats)
        {
            StopPerformance(false);
            if (stems != null) { HandleStemMovement(state, previousBeats); return; }
            if (movement == null) { PlayBeat(state.Beats[previousBeats]); return; }
            movement.OnMove(state, previousBeats);
            if (state.Status != Outcome.Playing) movement.Finish(state.Status == Outcome.Success);
        }

        // 스템 방식 이동 처리: 기록 저장 → 아이템 → 멜로디 재생 시간 → 결과 판정
        void HandleStemMovement(PuzzleState state, int previousBeats)
        {
            if (state.BeatsUsed <= previousBeats) return;
            stemHistory.Push(new StemFrame { savedBar = savedBar, markerHeld = markerHeld, jump = stems.SaveJump() });

            bool rest = false, repeat = false, daCapo = false;
            for (int i = previousBeats; i < state.BeatsUsed; i++)
            {
                var slot = state.Beats[i];
                if (slot.Kind == BeatKind.Rest) rest = true;
                if (slot.Return == ReturnKind.Repeat) repeat = true;
                if (slot.Return == ReturnKind.DaCapo) daCapo = true;
            }

            // 도돌이표 첫 기호: 지금 곡 위치를 마디 시작으로 맞춰 저장
            if (!markerHeld && state.HasRepeatMarker) savedBar = stems.CurrentBar;
            // 도돌이표 발동: 다음 마디 경계에서 저장 위치로 / 다카포: 곡 1마디로
            bool jumped = repeat && savedBar > 0 || daCapo;
            if (repeat && savedBar > 0) stems.RequestJumpToBar(savedBar);
            if (daCapo) stems.RequestJumpToBar(1);
            if (repeat || daCapo) savedBar = 0;
            markerHeld = state.HasRepeatMarker;

            // 칸별 코드: 밟은 칸의 코드. 순간 이동이면 스템이 이동하는 마디 경계에 도착 칸의 코드도 울린다.
            if (chords != null)
            {
                var moved = state.Beats[previousBeats];
                chords.OnMove(moved.EntryCell, moved.Cell, jumped ? stems.JumpRequestTime : -1.0);
            }

            stems.AddMove();
            if (rest) stems.BeginRest();

            switch (state.Status)
            {
                case Outcome.Success: stems.Clear(); break;
                case Outcome.MissingItems: sfx.PlaySoft(); stems.CloseMelody(); break;
                case Outcome.Stuck:
                case Outcome.OutOfBeats:
                case Outcome.EarlyArrival: sfx.PlayHard(); stems.CloseMelody(); break;
            }
        }

        /// <summary>이동이 거부됐을 때 약한 효과음 (스템 방식에서만)</summary>
        public void PlayMoveRejected()
        {
            if (sfx != null) sfx.PlaySoft();
        }

        public void UndoMovement()
        {
            StopPerformance(false);
            // 스템 방식: 곡 위치는 되감지 않는다. 반주는 계속, 멜로디만 닫는다.
            // 도돌이표 저장 위치를 이동 전으로 되돌리고, 그 이동이 만든 아직 확정 전인 위치 이동은 취소한다.
            if (stems != null)
            {
                if (stemHistory.Count > 0)
                {
                    var before = stemHistory.Pop();
                    savedBar = before.savedBar; markerHeld = before.markerHeld;
                    stems.RestoreJump(before.jump);
                }
                if (chords != null) chords.Silence();
                if (stems.IsCleared) stems.CancelClear();
                else stems.CloseMelody();
                return;
            }
            if (movement != null) movement.UndoMove();
            else StopAll();
        }
        public void ResetMovement()
        {
            if (stems != null)
            {
                RoutePitch = 0f;
                stemHistory.Clear(); savedBar = 0; markerHeld = false;
                stems.CancelJump();
                if (chords != null) chords.Silence();
                if (stems.IsCleared) stems.CancelClear();
                else stems.CloseMelody();
                return;
            }
            StopAll();
            RoutePitch=0f;
            if (movement != null) movement.ResetMusic();
        }

        /// <summary>곡의 slice번째 조각(1부터) 하나를 한 박 길이만큼 들려줍니다.</summary>
        public void PlaySlice(int slice)
        {
            PlayBeat(new BeatSlot(default, BeatKind.Move, slice));
        }

        public void PlayBeat(BeatSlot slot)
        {
            if (stems != null) return;
            StopAll();
            if (clip == null || slot.Kind == BeatKind.Rest || slot.Slice <= 0) return;
            StartSliceAt(slot.Slice, 0f, slot.PitchSemitones);
            previewing = true;
            double now = AudioSettings.dspTime;
            envStart = now;
            envEnd = now + beatLength;
            source.SetScheduledEndTime(envEnd);
        }

        /// <summary>지금까지의 박(악보)을 처음부터 박자에 맞춰 연주합니다.</summary>
        public void StartPerformance(IReadOnlyList<BeatSlot> beats)
        {
            // 스템 방식에서는 ▶ 연주를 눌러도 아무 동작도 하지 않는다 (버튼 표시는 UI에서 결정).
            if (stems != null) return;
            if (clip == null || beats == null || beats.Count == 0) return;
            if (movement != null) movement.Suspend();
            source.Stop();
            previewing = false;
            perfBeats.Clear();
            for (int i = 0; i < beats.Count; i++)
            {
                perfBeats.Add(beats[i]);
                if (beats[i].Slice > 0) GetPitchClip(beats[i].PitchSemitones);
            }
            performing = true;
            perfStart = AudioSettings.dspTime + 0.15; // 시작 준비를 위한 아주 짧은 여유
            perfBeat = 0;
            prevSlice = -1;
            prevPitch = -1;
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
            if (movement != null) movement.Suspend();
            if (stems != null) stems.StopAll();
            if (chords != null) chords.StopAll();
        }

        void StartSliceAt(int slice, float volume, int semitones)
        {
            source.Stop();
            var pitched = GetPitchClip(semitones+RoutePitch);
            source.clip = pitched;
            source.pitch = 1f;
            source.timeSamples = Mathf.Clamp(Mathf.RoundToInt((slice - 1) * beatLength * pitched.frequency), 0, pitched.samples - 1);
            source.volume = volume;
            source.Play();
        }

        AudioClip GetPitchClip(float semitones)
        {
            semitones=Mathf.Round(semitones*10000f)/10000f;
            if (!pitchClips.TryGetValue(semitones, out var pitched))
            {
                pitched = PitchAudio.CreateVariant(clip, semitones);
                pitchClips[semitones] = pitched;
            }
            return pitched;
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
            if (stems != null)
            {
                bool playing = stems.IsPlaying;
                double beats = (stems.PositionSeconds - stems.Song.firstBeatSeconds) / stems.Song.BeatSeconds;
                float beatPhase = playing ? (float)(beats - Math.Floor(beats)) : Mathf.Repeat(Time.time / BeatLength, 1f);
                Pulse = Mathf.Pow(1f - beatPhase, 3f) * (playing ? 1f : theme.idlePulse);
                return;
            }
            double t = performing ? Math.Max(0.0, AudioSettings.dspTime - perfStart) : Time.timeAsDouble;
            bool live = movement != null && movement.IsPlaying;
            if (live) t = movement.PositionSeconds;
            float phase = Mathf.Repeat((float)(t / (live ? musicBeatLength : beatLength)), 1f);
            float strength = performing || live ? 1f : theme.idlePulse;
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
                    if (slot.Slice != prevSlice + 1 || slot.PitchSemitones != prevPitch || !source.isPlaying)
                        StartSliceAt(slot.Slice, 1f, slot.PitchSemitones);
                    prevSlice = slot.Slice;
                    prevPitch = slot.PitchSemitones;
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

        void OnDestroy()
        {
            StopAll();
            foreach (var pitched in pitchClips.Values) if (pitched != null && pitched != clip) Destroy(pitched);
            pitchClips.Clear();
        }
    }
}
