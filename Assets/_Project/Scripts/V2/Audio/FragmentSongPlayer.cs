using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 조각 재생 모드 (docs/sound-design.md "조각 재생 모드").
    ///
    /// - 시작: 인트로를 울리고, introPlayBeats박이 끝나는 순간 드럼 루프를 시작합니다. 그때까지 InputLocked.
    ///   인트로는 그 뒤 introJoinBeats박만 더 울립니다. 그 안의 첫 이동은 1번 조각을 지난 시간만큼 건너뛰어 이어 붙이고(JoinFromIntro),
    ///   첫 이동이 없으면 그 끝에서 인트로를 멈춥니다.
    ///   드럼이 시작하는 시각이 박자 격자의 0점입니다 (드럼 루프 길이가 짝수 박이라 반복해도 2박 격자가 유지됨).
    /// - 조각: SyncTo(쓴 예산, 벗어난 걸음 수)로 번호를 맞춥니다. 늘면 대기열에 넣고, 줄면 되돌린 번호만 대기열에서 빼고
    ///   울리던 소리를 짧게 줄입니다. 조각은 하나도 빼지 않고 순서대로, 직전 조각 다음의 gridBeats박 경계에 시작합니다
    ///   (빨리 움직이면 대기열에 쌓이고 음악은 자기 속도로 따라감). 시각은 시작 직전에 확정합니다.
    ///   입력 허용 구간과 인트로 이어 붙이기는 대기열이 비어 있을 때(그 조각 하나뿐일 때)만 씁니다.
    /// - 경로 이탈 효과: 조각마다 요청할 때의 벗어난 걸음 수를 기억했다가, 그 조각이 실제로 울리기 시작할 때
    ///   믹서(조각 그룹)의 로우패스·볼륨을 그 단계로 옮깁니다. 무작위 단계면 다른 조각을 울립니다 (FragmentSong.offRoute).
    /// - 새 조각이 시작되면 앞 조각은 handoverFadeSeconds 동안 줄입니다. 멈추면 마지막 조각은 꼬리까지 울립니다.
    /// - 3ms 페이드인은 불러올 때 음원 데이터 복사본에 직접 넣습니다 (재생 시각과 무관하게 정확함).
    /// - 다시 듣기: 울리던 조각이 다 끝나기를 기다린 뒤 드럼을 0박부터 다시 시작하고 조각 1~N을 연주 박 간격으로 잇습니다.
    /// AudioSource.pitch는 바꾸지 않습니다.
    /// </summary>
    public sealed class FragmentSongPlayer : MonoBehaviour
    {
        const double StartDelay = 0.3;      // 처음 시작·드럼 재시작 예약 여유
        const double CommitWindow = 0.12;   // 조각 시각을 확정하는 시점 (오디오 지연 + 이만큼 전)
        const double MinLead = 0.02;
        const int VoiceCount = 6;

        sealed class Voice
        {
            public AudioSource source;
            public StemGain gain;
            public GainEnvelope env = new GainEnvelope(1f);
            public int number;                                // 조각 번호 (0 = 비어 있음)
            public double start = double.NegativeInfinity;
            public double end = double.NegativeInfinity;      // 소리가 끝나는 시각 (페이드로 당겨질 수 있음)
            public double naturalEnd = double.NegativeInfinity;   // 페이드 없이 파일 끝까지 울릴 때 끝나는 시각
            public double downbeat = double.NegativeInfinity;     // 이 조각이 차지한 격자 경계
            public int offSteps;                              // 요청할 때 벗어난 걸음 수 (경로 이탈 효과)
        }

        enum ReplayPhase { None, Waiting, Playing }

        FragmentSong song;
        AudioClip introClip;
        AudioClip[] clips = new AudioClip[0];
        readonly List<AudioClip> created = new List<AudioClip>();
        AudioSource introSource;
        StemGain introGain;
        // 인트로 이어 듣기: 연주 박이 끝난 뒤 introJoinBeats박 동안 열려 있다. 그 안의 첫 이동은 1번 조각을 이어 붙인다
        bool introJoinOpen;
        readonly AudioSource[] drumSources = new AudioSource[2];
        readonly StemGain[] drumGains = new StemGain[2];
        readonly GainEnvelope[] drumEnv = { new GainEnvelope(1f), new GainEnvelope(1f) };
        int drumCurrent;
        readonly Voice[] voices = new Voice[VoiceCount];
        double audioLead = MinLead;
        double beat = 60.0 / 117.0;

        bool loading, ready, failed;
        double introStart = double.NaN;
        double unlockAt = double.NaN;       // 첫 드럼 시작 = 이동 잠금 해제 시각
        double origin = double.NaN;         // 박자 격자 0점 (지금 드럼이 0박부터 시작한 시각)
        bool drumsLive;                     // 게임 중 드럼이 줄지 않고 울리는 중

        int requested;                      // 요청한 조각 수 (대기 + 예약 + 울린 것) = 마지막으로 맞춘 쓴 예산
        struct Request { public int Number; public double Time; public int OffSteps; }   // Time = 요청한 dspTime (입력 허용 판단)
        readonly List<Request> queue = new List<Request>();
        double lastDownbeat = double.NegativeInfinity;   // 마지막으로 예약한 조각의 정박 (격자 경계)

        ReplayPhase replayPhase;
        int replayCount, replayNext;
        double replayStart, replayEnd = double.PositiveInfinity, replayDrumFadeAt;
        Action<double> replayStarted;
        Action replayEnded;

        /// <summary>확장 자리 (아이템 리버브 등). 비어 있으면 아무 일도 없음. 경로 이탈 필터·볼륨은 이 클래스가 직접 처리</summary>
        public ISongMood Mood;

        // 경로 이탈 효과 (믹서 노출 파라미터)
        UnityEngine.Audio.AudioMixer moodMixer;
        bool moodCutoffOk, moodVolumeOk;
        float moodBaseVolume;
        float moodCutoff, moodVolume;                       // 지금 믹서에 넣은 값
        float moodFromCutoff, moodFromVolume, moodToCutoff, moodToVolume;
        double moodRampStart = double.NegativeInfinity;
        double moodAppliedStart = double.NaN;                // 마지막으로 단계를 적용한 조각의 시작 시각
        int moodLevel;
        int lastRandomIndex = -1;
        readonly System.Random random = new System.Random();
        /// <summary>지금 울리는 조각 기준의 경로 이탈 단계 (0 경로 위, 1 약함, 2 셈, 3 무작위)</summary>
        public int MoodLevel { get { return moodLevel; } }

        public FragmentSong Song { get { return song; } }
        public bool Ready { get { return ready; } }
        public int Requested { get { return requested; } }
        public int Queued { get { return queue.Count; } }
        public double BeatSeconds { get { return beat; } }
        /// <summary>박자 격자를 쓸 수 있는지 (게임 중 드럼이 울리는 중)</summary>
        public bool GridReady { get { return ready && drumsLive && !double.IsNaN(origin); } }
        /// <summary>인트로가 끝나기 전(불러오는 중 포함)이면 true. 음원 문제로 시작하지 못하면 잠그지 않음</summary>
        /// (잠금은 earlyUnlockSeconds만큼 일찍 푼다: 그때 들어온 입력은 다음 격자 = 드럼 시작 박에 맞춰 울림)
        public bool InputLocked
        {
            get { return !failed && (double.IsNaN(unlockAt) || AudioSettings.dspTime < unlockAt - (song != null ? song.earlyUnlockSeconds : 0f)); }
        }
        public bool IsReplaying { get { return replayPhase != ReplayPhase.None; } }
        /// <summary>다시 듣기에서 조각 사이 간격(초) = 조각의 연주 박</summary>
        public double ReplaySpacing { get { return beat * Math.Max(1, (song != null ? song.fragmentBeats : 3) - 1); } }

        // ---------------- 준비 ----------------

        public bool Init(FragmentSong fragmentSong)
        {
            song = fragmentSong;
            failed = true;
            if (song == null) { Debug.LogWarning("FragmentSongPlayer: 곡(FragmentSong)이 비어 있습니다."); return false; }
            if (song.intro == null || song.drumsLoop == null || song.Count == 0)
            {
                Debug.LogWarning("FragmentSongPlayer: 곡 '" + song.name + "'에 인트로·드럼·조각 중 비어 있는 것이 있습니다.", song);
                return false;
            }
            for (int i = 0; i < song.Count; i++)
                if (song.fragments[i] == null) { Debug.LogWarning("FragmentSongPlayer: 조각 " + (i + 1) + "번이 비어 있습니다.", song); return false; }
            beat = song.BeatSeconds;

            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            audioLead = Math.Max(MinLead, bufferLength * (double)Math.Max(1, bufferCount) / outputRate);

            introSource = CreateSource("Intro", song.fragmentsGroup);
            introGain = introSource.gameObject.AddComponent<StemGain>();
            for (int i = 0; i < 2; i++)
            {
                drumSources[i] = CreateSource("Drums" + (i == 0 ? "A" : "B"), song.drumsGroup);
                drumSources[i].clip = song.drumsLoop;
                drumSources[i].loop = true;     // 파일 길이 그대로 반복
                drumGains[i] = drumSources[i].gameObject.AddComponent<StemGain>();
            }
            for (int i = 0; i < VoiceCount; i++)
            {
                var v = new Voice { source = CreateSource("Fragment" + (i + 1), song.fragmentsGroup) };
                v.gain = v.source.gameObject.AddComponent<StemGain>();
                voices[i] = v;
            }
            InitMood();
            song.intro.LoadAudioData();
            song.drumsLoop.LoadAudioData();
            foreach (var c in song.fragments) c.LoadAudioData();
            failed = false;
            loading = true;
            return true;
        }

        // ---------------- 경로 이탈 효과 (믹서) ----------------

        void InitMood()
        {
            var fx = song.offRoute;
            moodMixer = song.fragmentsGroup != null ? song.fragmentsGroup.audioMixer : null;
            if (fx == null || !fx.enabled) return;
            if (moodMixer == null) { Debug.LogWarning("FragmentSongPlayer: Fragments Group이 비어 있어 경로 이탈 필터·볼륨을 쓰지 않습니다 (무작위 조각은 동작).", song); return; }
            float v;
            moodCutoffOk = !string.IsNullOrEmpty(fx.cutoffParameter) && moodMixer.GetFloat(fx.cutoffParameter, out v);
            moodVolumeOk = !string.IsNullOrEmpty(fx.volumeParameter) && moodMixer.GetFloat(fx.volumeParameter, out moodBaseVolume);
            if (!moodCutoffOk || !moodVolumeOk)
                Debug.LogWarning("FragmentSongPlayer: 믹서 '" + moodMixer.name + "'에 노출 파라미터 " +
                    (moodCutoffOk ? "" : "'" + fx.cutoffParameter + "' ") + (moodVolumeOk ? "" : "'" + fx.volumeParameter + "' ") +
                    "가 없어 그 효과는 쓰지 않습니다 (docs/sound-design.md \"경로 이탈 효과\").", moodMixer);
            moodCutoff = moodFromCutoff = moodToCutoff = fx.neutralCutoffHz;
            moodVolume = moodFromVolume = moodToVolume = 0f;
            WriteMood();
        }

        void WriteMood()
        {
            if (moodMixer == null) return;
            if (moodCutoffOk) moodMixer.SetFloat(song.offRoute.cutoffParameter, moodCutoff);
            if (moodVolumeOk) moodMixer.SetFloat(song.offRoute.volumeParameter, moodBaseVolume + moodVolume);
        }

        void SetMoodLevel(int level, double now)
        {
            moodLevel = level;
            var fx = song.offRoute;
            moodFromCutoff = moodCutoff; moodFromVolume = moodVolume;
            moodToCutoff = fx.CutoffOf(level); moodToVolume = fx.VolumeDbOf(level);
            moodRampStart = now;
        }

        /// <summary>시작한 조각 중 가장 늦게 시작한 조각의 단계로 옮기고, 옮기는 중이면 값을 이어서 바꿉니다</summary>
        void UpdateMood(double now)
        {
            if (song.offRoute == null) return;
            Voice latest = null;
            foreach (var v in voices)
                if (v != null && v.number != 0 && v.start <= now + 0.005 && (latest == null || v.start > latest.start)) latest = v;
            if (latest != null && latest.start != moodAppliedStart)
            {
                moodAppliedStart = latest.start;
                int level = song.offRoute.LevelOf(latest.offSteps);
                if (level != moodLevel || moodToCutoff != song.offRoute.CutoffOf(level)) SetMoodLevel(level, now);
            }
            if (double.IsNegativeInfinity(moodRampStart) || moodMixer == null || !(moodCutoffOk || moodVolumeOk)) return;
            float k = Mathf.Clamp01((float)((now - moodRampStart) / Math.Max(0.001, song.offRoute.rampSeconds)));
            // 주파수는 로그 눈금으로 옮겨야 고르게 들림
            moodCutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(20f, moodFromCutoff)), Mathf.Log(Mathf.Max(20f, moodToCutoff)), k));
            moodVolume = Mathf.Lerp(moodFromVolume, moodToVolume, k);
            WriteMood();
            if (k >= 1f) moodRampStart = double.NegativeInfinity;
        }

        /// <summary>무작위 단계: number번 대신 울릴 다른 조각 (번호는 그대로 두고 소리만 바꿈). 고를 수 없으면 null</summary>
        AudioClip RandomClipInstead(int number)
        {
            int last = clips.Length - 1;
            int pool = song.offRoute.randomExcludesLast ? last : clips.Length;   // 0 ~ pool-1 에서 고름
            var choices = new List<int>();
            for (int i = 0; i < pool; i++) if (i != number - 1 && i != lastRandomIndex) choices.Add(i);
            if (choices.Count == 0) for (int i = 0; i < pool; i++) if (i != number - 1) choices.Add(i);
            if (choices.Count == 0) return null;
            lastRandomIndex = choices[random.Next(choices.Count)];
            return clips[lastRandomIndex];
        }

        AudioSource CreateSource(string name, UnityEngine.Audio.AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.pitch = 1f; s.volume = 1f;
            s.priority = 0; s.dopplerLevel = 0f;
            s.outputAudioMixerGroup = group; // 비어 있으면 믹서 없이 바로 출력
            return s;
        }

        bool AllLoaded()
        {
            if (song.intro.loadState != AudioDataLoadState.Loaded) return false;
            foreach (var c in song.fragments) if (c.loadState != AudioDataLoadState.Loaded) return false;
            if (song.drumsLoop.loadState == AudioDataLoadState.Failed) return false;
            return true;
        }

        void FinishLoading()
        {
            loading = false;
            var started = Time.realtimeSinceStartup;
            introClip = WithFadeIn(song.intro);
            clips = new AudioClip[song.Count];
            for (int i = 0; i < clips.Length; i++) clips[i] = WithFadeIn(song.fragments[i]);
            introSource.clip = introClip;
            ready = true;

            // 인트로 → introPlayBeats박 뒤 드럼 + 잠금 해제
            introStart = AudioSettings.dspTime + StartDelay;
            introSource.timeSamples = 0;
            introSource.PlayScheduled(introStart);
            unlockAt = introStart + song.introPlayBeats * beat;
            StartDrums(unlockAt);
            // 인트로는 연주 박 뒤 introJoinBeats박만 더 울리고 멈춘다 (그 안에 첫 이동이 오면 JoinFromIntro가 이 예약을 바꿈)
            double joinEnd = IntroJoinEnd;
            introGain.Envelope = new GainEnvelope(1f).WithRamp(joinEnd, song.introStopFadeSeconds, 0f);
            introSource.SetScheduledEndTime(joinEnd + song.introStopFadeSeconds + 0.02);
            introJoinOpen = true;
            Debug.Log("[조각 재생] " + song.name + ": 조각 " + clips.Length + "개, BPM " + song.bpm + ", 격자 " + song.gridBeats + "박, 인트로 " +
                song.introPlayBeats + "박 뒤 드럼 시작 (" + (song.introPlayBeats * beat).ToString("F3") + "초). 페이드인 준비 " +
                ((Time.realtimeSinceStartup - started) * 1000f).ToString("F0") + "ms");
        }

        /// <summary>시작에 페이드인을 넣은 복사본. 데이터를 읽을 수 없으면(Decompress On Load가 아님) 원본 그대로</summary>
        AudioClip WithFadeIn(AudioClip source)
        {
            int fade = Mathf.Min(source.samples, Mathf.RoundToInt(song.fadeInSeconds * source.frequency));
            if (fade <= 0) return source;
            var data = new float[source.samples * source.channels];
            if (!source.GetData(data, 0))
            {
                Debug.LogWarning("FragmentSongPlayer: '" + source.name + "'의 데이터를 읽지 못해 페이드인 없이 재생합니다. 가져오기 설정을 Decompress On Load로 하세요.", source);
                return source;
            }
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                for (int c = 0; c < source.channels; c++) data[i * source.channels + c] *= g;
            }
            var copy = AudioClip.Create(source.name + "_fadein", source.samples, source.channels, source.frequency, false);
            copy.SetData(data, 0);
            created.Add(copy);
            return copy;
        }

        // ---------------- 박자 격자 ----------------

        /// <summary>after 이후(같은 시각 포함) 처음 오는 "beats박 경계". 격자 0점 = 드럼 시작</summary>
        double BoundaryAtOrAfter(double after, double beats)
        {
            if (double.IsNaN(origin)) return after;
            double step = beat * beats;
            double k = Math.Ceiling((after - origin) / step - 1e-6);
            return origin + k * step;
        }

        /// <summary>after 이후 처음 오는 박 분할 경계 (divisions: 1 박, 2 8분음표, 4 16분음표). 이동 연출용</summary>
        public double GridTime(double after, int divisions) { return BoundaryAtOrAfter(after, 1.0 / Math.Max(1, divisions)); }

        /// <summary>박마다 1에서 0으로 줄어드는 값 (화면 박동). 인트로 동안에도 같은 격자로 뜀</summary>
        public float Pulse
        {
            get
            {
                double beats;
                if (!BeatsSinceGrid(out beats)) return 0f;
                double phase = beats - Math.Floor(beats);
                return Mathf.Pow(1f - (float)phase, 3f);
            }
        }

        /// <summary>
        /// 격자 박(조각이 시작될 수 있는 gridBeats박 경계)에서만 1에서 0으로 줄어드는 값. 그 밖의 박에서는 0.
        /// 격자 박에서는 Pulse와 같은 곡선이라 박자 가이드가 "매 박 + 격자 박 강조"로 겹쳐 쓸 수 있다
        /// </summary>
        public float AccentPulse
        {
            get
            {
                double beats;
                if (!BeatsSinceGrid(out beats)) return 0f;
                int grid = Math.Max(1, song.gridBeats);
                double within = beats - Math.Floor(beats / grid) * grid;   // 격자 박부터 지난 박 (0 ~ grid)
                return within < 1.0 ? Mathf.Pow(1f - (float)within, 3f) : 0f;
            }
        }

        // 격자 0점부터 지난 박 수 (인트로 동안은 음수. 드럼 시작이 0점이라 인트로 박과 같은 격자). 박 표시를 하지 않을 때면 false
        bool BeatsSinceGrid(out double beats)
        {
            beats = 0;
            if (!ready || double.IsNaN(introStart)) return false;
            double now = AudioSettings.dspTime;
            if (now < introStart || (!drumsLive && replayPhase != ReplayPhase.Playing && now >= unlockAt)) return false;
            double grid = double.IsNaN(origin) ? unlockAt : origin;
            beats = (now - grid) / beat;
            return true;
        }

        /// <summary>인트로 끝 카운트다운 숫자 (예: 4, 3, 2, 1). 카운트다운 중이 아니면 0. phase = 그 박 안의 진행 0~1</summary>
        public int CountdownNumber(out float phase)
        {
            phase = 0f;
            if (!ready || double.IsNaN(unlockAt) || song.countdownBeats <= 0) return 0;
            double now = AudioSettings.dspTime;
            double from = unlockAt - song.countdownBeats * beat;
            if (now < from || now >= unlockAt) return 0;
            double b = (now - from) / beat;
            int index = (int)Math.Floor(b);
            phase = (float)(b - index);
            return song.countdownBeats - index;
        }

        // ---------------- 드럼 ----------------

        /// <summary>at 시각에 드럼을 0박부터 시작합니다 (다른 소스를 써서 지금 소리와 겹쳐 예약). 격자 0점이 at으로 바뀝니다.</summary>
        void StartDrums(double at)
        {
            int next = double.IsNaN(origin) ? drumCurrent : 1 - drumCurrent;
            var s = drumSources[next];
            s.Stop();
            s.timeSamples = 0;
            drumEnv[next] = new GainEnvelope(1f);
            drumGains[next].Envelope = drumEnv[next];
            s.PlayScheduled(at);
            drumCurrent = next;
            origin = at;
            lastDownbeat = double.NegativeInfinity;
            drumsLive = true;
        }

        /// <summary>지금 드럼을 at부터 seconds 동안 줄이고 멈춥니다</summary>
        void FadeDrums(double at, double seconds)
        {
            int i = drumCurrent;
            at = Math.Max(at, AudioSettings.dspTime + audioLead);
            drumEnv[i] = drumEnv[i].Pruned(AudioSettings.dspTime).WithRamp(at, seconds, 0f);
            drumGains[i].Envelope = drumEnv[i];
            drumSources[i].SetScheduledEndTime(at + seconds + 0.02);
            drumsLive = false;
        }

        // ---------------- 조각 ----------------

        /// <summary>
        /// 쓴 예산에 맞춥니다. 늘었으면 다음 번호들을 대기열에(offSteps = 지금 벗어난 걸음 수, 그 조각이 울릴 때 효과에 씀),
        /// 줄었으면 되돌린 번호만 대기열에서 빼고(되돌리기: 아직 안 울린 마지막 조각) 이미 울리는 그 번호는 짧게 줄입니다.
        /// 처음부터(0)는 대기열을 모두 비우고 울리던 조각을 모두 줄입니다.
        /// </summary>
        public void SyncTo(int count, int offSteps = 0)
        {
            count = Math.Max(0, count);
            if (count == requested) return;
            if (count > requested)
            {
                double now = AudioSettings.dspTime;
                for (int n = requested + 1; n <= count; n++) queue.Add(new Request { Number = n, Time = now, OffSteps = offSteps });
                requested = count;
                return;
            }
            // 되돌린 번호(count보다 큰 번호)만 취소한다. 그보다 앞 번호는 아직 유효하므로 대기·울림을 그대로 둔다
            queue.RemoveAll(r => r.Number > count);
            requested = count;
            CancelSounding(song != null ? song.cancelFadeSeconds : 0.08, count);
            if (Mood != null) Mood.OnRewound(count);
        }

        /// <summary>번호가 above보다 큰 조각을 짧게 줄입니다 (아직 시작 전이면 바로 취소). above = 0이면 전부</summary>
        void CancelSounding(double fade, int above = 0)
        {
            double now = AudioSettings.dspTime;
            double t = now + audioLead;
            bool cancelledBeforeStart = false;
            foreach (var v in voices)
            {
                if (v == null || v.number == 0 || v.number <= above || now >= v.end) continue;
                if (v.start > t) { v.source.Stop(); v.number = 0; v.end = now; cancelledBeforeStart = true; continue; }
                FadeVoice(v, t, fade);
            }
            if (!cancelledBeforeStart) return;
            // 취소한 조각이 차지했던 격자 경계를 비운다 (다음 조각이 한 칸 건너뛰지 않도록)
            lastDownbeat = double.NegativeInfinity;
            foreach (var v in voices)
                if (v != null && v.number != 0 && v.number <= above) lastDownbeat = Math.Max(lastDownbeat, v.downbeat);
            // 시작 전에 취소한 조각 때문에 예약해 둔 앞 조각의 페이드아웃을 되돌린다 (앞 조각은 꼬리까지 울림)
            foreach (var v in voices)
            {
                if (v == null || v.number == 0 || v.number > above || now >= v.end) continue;
                v.env = v.env.WithoutRampsAfter(t);
                v.gain.Envelope = v.env;
                if (v.env.Evaluate(t) < 0.999f) continue;   // 이미 줄어드는 중이면 그대로 둔다
                v.source.SetScheduledEndTime(v.naturalEnd);
                v.end = v.naturalEnd;
            }
        }

        void FadeVoice(Voice v, double at, double seconds)
        {
            v.env = v.env.Pruned(AudioSettings.dspTime).WithRamp(at, seconds, 0f);
            v.gain.Envelope = v.env;
            double stop = at + seconds + 0.02;
            v.source.SetScheduledEndTime(stop);
            v.end = Math.Min(v.end, stop);
        }

        int WaitingVoices(double now)
        {
            int n = 0;
            foreach (var v in voices) if (v != null && v.number != 0 && v.start > now) n++;
            return n;
        }

        Voice FreeVoice(double at)
        {
            Voice best = null;
            foreach (var v in voices)
            {
                if (v.end <= at) return v;
                if (best == null || v.end < best.end) best = v;
            }
            return best;
        }

        /// <summary>number번 조각의 선행 시작 길이(초)</summary>
        double PickupSeconds(int number) { return song.PickupBeatsOf(number) * beat; }

        /// <summary>
        /// 조각 number를 예약합니다. downbeat = 이 조각이 차지하는 격자 경계(정박), start = 파일 0초를 울릴 시각
        /// (보통 downbeat - 선행 시작. 입력 허용으로 바로 울릴 때는 지금). 그때 울리는 다른 조각은 짧게 줄입니다.
        /// </summary>
        void Commit(int number, double downbeat, double start, int offSteps = 0, AudioClip clipOverride = null)
        {
            lastDownbeat = downbeat;
            if (number < 1 || number > clips.Length) return;   // 예산이 조각 수보다 많은 스테이지: 소리 없이 박만 씀
            var clip = clipOverride;
            if (clip == null && song.offRoute != null && song.offRoute.LevelOf(offSteps) >= 3) clip = RandomClipInstead(number);
            if (clip == null) clip = clips[number - 1];
            foreach (var other in voices)
                if (other.number != 0 && other.end > start) FadeVoice(other, start, song.handoverFadeSeconds);
            var v = FreeVoice(start);
            v.source.Stop();
            v.source.clip = clip;
            v.source.timeSamples = 0;
            v.env = new GainEnvelope(1f);
            v.gain.Envelope = v.env;
            v.source.PlayScheduled(start);
            v.number = number;
            v.start = start;
            v.end = v.naturalEnd = start + clip.samples / (double)clip.frequency;
            v.downbeat = downbeat;
            v.offSteps = offSteps;
            if (Mood != null && replayPhase == ReplayPhase.None) Mood.OnStep(number, offSteps);
        }

        void UpdateQueue(double now)
        {
            if (queue.Count == 0 || !GridReady) return;
            int pending = queue.Count + WaitingVoices(now);
            var head = queue[0];
            double pickup = PickupSeconds(head.Number);
            double earliest = now + audioLead + 0.01;

            // 인트로 이어 듣기: 연주 박 끝(정박) ~ introJoinBeats박 안의 첫 이동은 인트로에서 1번 조각으로 이어 붙인다.
            // 잠금을 일찍 푼 동안 들어온 입력도 여기서 처리한다 (정박에 이어 붙임, 건너뛰기 0). 대기열에 다른 조각이 있으면 격자를 따름
            if (introJoinOpen)
            {
                double joinEnd = IntroJoinEnd;
                if (earliest >= joinEnd) introJoinOpen = false;   // 이어 붙일 수 있는 시간이 지났다 → 아래 격자 규칙
                else if (pending == 1 && head.Number == 1 && head.Time < joinEnd && lastDownbeat < unlockAt - 1e-3)
                {
                    double join = Math.Max(unlockAt, earliest);
                    if (join - now > audioLead + CommitWindow) return;   // 정박 직전까지 기다렸다가 확정
                    queue.RemoveAt(0);
                    JoinFromIntro(join, head.OffSteps);
                    return;
                }
            }

            // 입력 허용: 격자 경계를 조금 지나서 들어온 입력은 다음 격자까지 기다리지 않고 바로 울린다.
            // 대기열에 밀린 조각이 있을 때, 그 경계를 이미 다른 조각이 썼을 때, 선행 시작이 있는 조각은 제외 (격자를 따름)
            if (song.lateInputSeconds > 0f && pending == 1 && pickup <= 0.0)
            {
                double boundary = BoundaryAtOrBefore(head.Time, song.gridBeats);
                if (boundary > lastDownbeat + 1e-3 && head.Time - boundary <= song.lateInputSeconds)
                {
                    queue.RemoveAt(0);
                    Commit(head.Number, boundary, earliest, head.OffSteps);
                    return;
                }
            }

            // 따라잡기 없음: 밀려도 늘 gridBeats박 간격으로 하나씩 순서대로
            // 정박이 격자에 오도록: 선행 시작이 있으면 파일은 그만큼 먼저 울리므로 정박은 earliest + 선행 이후여야 한다
            double downbeat = BoundaryAtOrAfter(Math.Max(earliest + pickup, lastDownbeat + 1e-3), song.gridBeats);
            double start = downbeat - pickup;
            if (start - now > audioLead + CommitWindow) return;
            queue.RemoveAt(0);
            Commit(head.Number, downbeat, start, head.OffSteps);
        }

        /// <summary>인트로 이어 듣기가 끝나는 시각 (연주 박 끝 + introJoinBeats박)</summary>
        double IntroJoinEnd { get { return unlockAt + Math.Max(0f, song.introJoinBeats) * beat; } }

        /// <summary>
        /// join 시각에 인트로를 끄고 1번 조각을 이어 붙입니다. 1번 조각은 "정박부터 지난 시간"만큼 건너뛴 위치부터 울리고,
        /// 두 소리는 introJoinCrossfadeSeconds 동안 크로스페이드합니다 (1번 조각의 3ms 페이드인은 쓰지 않음).
        /// </summary>
        void JoinFromIntro(double join, int offSteps)
        {
            introJoinOpen = false;
            double xfade = song.introJoinCrossfadeSeconds;
            // 1번 조각: 건너뛴 위치부터 자른 복사본에 크로스페이드의 올라가는 쪽을 직접 넣는다 (재생 시각과 무관하게 정확)
            var source = song.fragments[0];
            double skip = PickupSeconds(1) + (join - unlockAt);
            int offset = Mathf.Clamp((int)Math.Round(skip * source.frequency), 0, Math.Max(0, source.samples - 1));
            var clip = Slice(source, offset, xfade);
            // 인트로: 같은 시각부터 내려가는 쪽 (앞서 예약한 멈춤을 이것으로 바꾼다)
            introGain.Envelope = new GainEnvelope(1f).WithRamp(join, xfade, 0f);
            introSource.SetScheduledEndTime(join + xfade + 0.02);
            if (clip == null) { Commit(1, unlockAt, join, offSteps); return; }   // 데이터를 못 읽으면 처음부터
            Commit(1, unlockAt, join, offSteps, clip);
            Debug.Log("[조각 재생] 인트로 → 1번 조각 이어 붙임: 정박부터 " + ((join - unlockAt) * 1000.0).ToString("F0") + "ms 건너뜀, 크로스페이드 " +
                (xfade * 1000.0).ToString("F0") + "ms");
        }

        /// <summary>source를 offset 샘플부터 자르고 시작에 fadeSeconds 페이드인을 넣은 복사본. 읽지 못하면 null</summary>
        AudioClip Slice(AudioClip source, int offset, double fadeSeconds)
        {
            int frames = source.samples - offset;
            if (frames <= 0) return null;
            var data = new float[frames * source.channels];
            if (!source.GetData(data, offset)) return null;
            int fade = Mathf.Min(frames, (int)Math.Round(fadeSeconds * source.frequency));
            for (int i = 0; i < fade; i++)
            {
                float g = i / (float)fade;
                for (int c = 0; c < source.channels; c++) data[i * source.channels + c] *= g;
            }
            var copy = AudioClip.Create(source.name + "_join", frames, source.channels, source.frequency, false);
            copy.SetData(data, 0);
            created.Add(copy);
            return copy;
        }

        /// <summary>t 이전(같은 시각 포함) 마지막 "beats박 경계"</summary>
        double BoundaryAtOrBefore(double t, double beats)
        {
            if (double.IsNaN(origin)) return double.NegativeInfinity;
            double step = beat * beats;
            return origin + Math.Floor((t - origin) / step + 1e-6) * step;
        }

        /// <summary>예약·대기·울림이 모두 끝났는지</summary>
        bool Quiet(double now)
        {
            if (queue.Count > 0) return false;
            foreach (var v in voices) if (v != null && v.number != 0 && now < v.end) return false;
            return true;
        }

        // ---------------- 다시 듣기 ----------------

        /// <summary>
        /// 조각 1~count를 이어서 다시 듣습니다. 울리던 조각(마지막 조각 포함)이 끝날 때까지 기다린 뒤 시작합니다.
        /// started(시작 dspTime)는 실제로 시작 시각이 정해질 때, ended는 끝날 때 불립니다.
        /// </summary>
        public bool BeginReplay(int count, Action<double> started, Action ended)
        {
            if (!ready || replayPhase != ReplayPhase.None) return false;
            replayCount = Math.Min(Math.Max(0, count), clips.Length);
            replayStarted = started; replayEnded = ended;
            replayPhase = ReplayPhase.Waiting;
            return true;
        }

        /// <summary>다시 듣기를 건너뜁니다. 기다리는 중이면 게임 중 소리(마지막 조각, 드럼)는 그대로 둡니다.</summary>
        public void SkipReplay()
        {
            if (replayPhase == ReplayPhase.None) return;
            bool playing = replayPhase == ReplayPhase.Playing;
            replayPhase = ReplayPhase.None;
            replayStarted = null; replayEnded = null;
            if (!playing) return;
            CancelSounding(0.25);
            FadeDrums(AudioSettings.dspTime, 0.25);
        }

        /// <summary>되돌리기·처음부터로 게임에 돌아올 때: 다시 듣기를 멈추고, 드럼이 멈췄으면 다시 시작합니다.</summary>
        public void ResumeGameplay()
        {
            if (!ready) return;
            SkipReplay();
            if (!drumsLive) StartDrums(AudioSettings.dspTime + StartDelay);
        }

        void UpdateReplay(double now)
        {
            if (replayPhase == ReplayPhase.Waiting)
            {
                if (!Quiet(now)) return;      // 마지막 조각은 끝까지 울린다
                double delay = Math.Max(0.3, song.replayDelaySeconds);
                if (replayCount > 0) delay = Math.Max(delay, PickupSeconds(1) + 0.3);   // 1번에 선행 시작이 있으면 그만큼 여유
                if (drumsLive) FadeDrums(now, delay * 0.7);
                replayStart = now + delay;
                StartDrums(replayStart);
                drumsLive = false;            // 다시 듣기 드럼: 게임 격자로 쓰지 않음
                replayNext = 1;
                replayEnd = double.PositiveInfinity;
                replayDrumFadeAt = double.PositiveInfinity;
                replayPhase = ReplayPhase.Playing;
                replayStarted?.Invoke(replayStart);
                return;
            }
            if (replayPhase != ReplayPhase.Playing) return;
            while (replayNext <= replayCount)
            {
                double at = replayStart + (replayNext - 1) * ReplaySpacing;   // 정박
                double fileStart = at - PickupSeconds(replayNext);
                if (fileStart - now > audioLead + CommitWindow) break;
                Commit(replayNext, at, Math.Max(fileStart, now + audioLead));
                if (replayNext == replayCount)
                {
                    var last = clips[replayNext - 1];
                    replayEnd = Math.Max(fileStart, now + audioLead) + last.samples / (double)last.frequency;
                    replayDrumFadeAt = Math.Max(at, replayEnd - song.replayDrumFadeSeconds);
                }
                replayNext++;
            }
            if (replayCount == 0 && double.IsPositiveInfinity(replayEnd)) { replayEnd = replayStart; replayDrumFadeAt = replayStart; }
            if (!double.IsPositiveInfinity(replayDrumFadeAt) && replayDrumFadeAt - now <= audioLead + CommitWindow)
            {
                FadeDrums(replayDrumFadeAt, Math.Max(0.05, replayEnd - replayDrumFadeAt));
                replayDrumFadeAt = double.PositiveInfinity;
            }
            if (now >= replayEnd)
            {
                replayPhase = ReplayPhase.None;
                var ended = replayEnded;
                replayStarted = null; replayEnded = null;
                ended?.Invoke();
            }
        }

        // ---------------- 매 프레임 ----------------

        void Update()
        {
            if (failed || song == null) return;
            if (loading)
            {
                if (AllLoaded()) FinishLoading();
                else if (song.intro.loadState == AudioDataLoadState.Failed) { failed = true; Debug.LogWarning("FragmentSongPlayer: 음원을 불러오지 못했습니다.", song); }
                return;
            }
            double now = AudioSettings.dspTime;
            // 다시 듣기를 기다리는 동안에도 대기열은 처리한다 (완주 순간 마지막 조각이 아직 대기 중일 수 있음)
            if (replayPhase != ReplayPhase.Playing) UpdateQueue(now);
            if (replayPhase != ReplayPhase.None) UpdateReplay(now);
            UpdateMood(now);
        }

        /// <summary>테스트 정보 줄</summary>
        public string StatusText()
        {
            if (song == null) return "조각 재생: 곡 없음";
            if (failed) return "조각 재생: 음원 문제로 소리 없음 (" + song.name + ")";
            if (!ready) return "조각 재생: 불러오는 중";
            return "조각 재생: " + song.name + "  ·  조각 " + requested + " / " + clips.Length + (queue.Count > 0 ? " (대기 " + queue.Count + ")" : "") +
                "  ·  격자 " + song.gridBeats + "박" + (moodLevel > 0 ? "  ·  이탈 효과 " + MoodLevelName(moodLevel) : "");
        }

        static string MoodLevelName(int level) { return level == 1 ? "약함" : level == 2 ? "셈" : level == 3 ? "무작위 조각" : "없음"; }

        void OnDisable()
        {
            if (introSource != null) introSource.Stop();
            foreach (var s in drumSources) if (s != null) s.Stop();
            foreach (var v in voices) if (v != null && v.source != null) v.source.Stop();
        }

        void OnDestroy()
        {
            // 노출 파라미터를 스냅샷 값으로 되돌린다 (다음 스테이지·에디터에 필터가 남지 않도록)
            if (moodMixer != null && song != null && song.offRoute != null)
            {
                if (moodCutoffOk) moodMixer.ClearFloat(song.offRoute.cutoffParameter);
                if (moodVolumeOk) moodMixer.ClearFloat(song.offRoute.volumeParameter);
            }
            foreach (var c in created) if (c != null) Destroy(c);
            created.Clear();
        }
    }
}
