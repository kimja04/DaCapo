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
    /// - 경로 이탈 효과: 멜로디 볼륨은 현재 이탈 걸음 수에 따라 낮춥니다. 로우패스와 조각별 효과는
    ///   조각을 요청했을 때의 이탈 단계로 적용합니다 (FragmentSong.offRoute).
    /// - 새 조각이 시작되면 앞 조각은 handoverFadeSeconds 동안 줄입니다. 멈추면 마지막 조각은 꼬리까지 울립니다.
    /// - 3ms 페이드인은 불러올 때 음원 데이터 복사본에 직접 넣습니다 (재생 시각과 무관하게 정확함).
    /// - 다시 듣기: 울리던 조각이 다 끝나기를 기다린 뒤 드럼을 0박부터 다시 시작하고 조각 1~N을 연주 박 간격으로 잇습니다.
    /// AudioSource.pitch는 바꾸지 않습니다.
    /// </summary>
    public sealed class FragmentSongPlayer : MonoBehaviour, ICountdownSource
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
            public ItemKind? item;                            // 이 걸음에 쓴 아이템 (붙임줄·글리산도 효과)
            public double handover;                           // 다음 조각이 올 때 이 조각을 줄이는 시간 (붙임줄은 길게)
            public AudioSource extra; public double extraAt;  // 이 조각과 함께 예약한 효과음 (불협화음·글리산도 샘플)
        }

        /// <summary>믹서 파라미터 한 번 올렸다 내리기 (붙임줄 리버브, 글리산도 에코)</summary>
        struct ParamPulse
        {
            public bool active;
            public double start, attack, hold, release;
            public float from, off, peak;   // from = 올라가기 시작하는 값 (보통 off)
            public float Evaluate(double now, out bool done)
            {
                done = false;
                double t = now - start;
                if (t < 0) return from;
                if (t < attack) return Mathf.Lerp(from, peak, (float)(t / attack));
                t -= attack;
                if (t < hold) return peak;
                t -= hold;
                if (t < release) return Mathf.Lerp(peak, off, (float)(t / release));
                done = true;
                return off;
            }
        }

        enum ReplayPhase { None, Waiting, Playing }

        FragmentSong song;
        AudioClip introClip;
        AudioClip[] clips = new AudioClip[0];
        int fragmentCount;
        readonly List<AudioClip> created = new List<AudioClip>();
        AudioSource introSource;
        StemGain introGain;
        // 인트로 이어 듣기: 연주 박이 끝난 뒤 introJoinBeats박 동안 열려 있다. 그 안의 첫 이동은 1번 조각을 이어 붙인다
        bool introJoinOpen;
        readonly AudioSource[] drumSources = new AudioSource[2];
        readonly StemGain[] drumGains = new StemGain[2];
        readonly GainEnvelope[] drumEnv = { new GainEnvelope(1f), new GainEnvelope(1f) };
        int drumCurrent;
        double drumLoopAt = double.NaN;     // 드럼을 처음으로 되감을 시각 (drumsLoopBeats > 0일 때)
        readonly Voice[] voices = new Voice[VoiceCount];
        double audioLead = MinLead;
        double beat = 60.0 / 117.0;

        bool loading, ready, failed;
        double introStart = double.NaN;
        double unlockAt = double.NaN;       // 첫 드럼 시작 = 이동 잠금 해제 시각
        double origin = double.NaN;         // 박자 격자 0점 (지금 드럼이 0박부터 시작한 시각)
        bool drumsLive;                     // 게임 중 드럼이 줄지 않고 울리는 중

        int requested;                      // 요청한 조각 수 (대기 + 예약 + 울린 것) = 마지막으로 맞춘 쓴 예산
        struct Request { public int Number; public double Time; public int OffSteps; public ItemKind? Item; }   // Time = 요청한 dspTime (입력 허용 판단)
        readonly List<Request> queue = new List<Request>();
        double lastDownbeat = double.NegativeInfinity;   // 마지막으로 예약한 조각의 정박 (격자 경계)

        ReplayPhase replayPhase;
        bool replayFast;                    // 빠른 완주: 대기열을 비우고 바로 다시 듣기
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
        int moodLevel, routeOffSteps;
        int forcedLevel = -1;                                // F2 디버그: 이탈 단계 강제 (-1 = 끔)
        double debugLogAt = double.NaN;                      // F2 뒤 믹서 값을 찍을 시각
        int lastRandomIndex = -1;
        readonly System.Random random = new System.Random();
        /// <summary>지금 울리는 조각 기준의 경로 이탈 단계 (0 경로 위, 1~3, 4 엉뚱한 조각)</summary>
        public int MoodLevel { get { return moodLevel; } }

        // 아이템 효과 (믹서 노출 파라미터)
        bool reverbOk, echoOk;
        ParamPulse reverbPulse, echoPulse;
        // 조각과 함께 예약하는 불협화음 (SFX 그룹)
        AudioClip dissonanceClip;
        readonly AudioSource[] dissonanceSources = new AudioSource[3];
        int dissonanceNext;
        // 아이템 효과음: 쓰는 순간 바로 (SFX 그룹)
        AudioSource itemSfxSource;

        /// <summary>경로 이탈 3단계부터 섞는 불협화음 효과음 (곡 에셋에 따로 없으면 이것). group = SFX 그룹 (아이템 효과음도 이 그룹)</summary>
        public void SetDissonance(AudioClip clip, UnityEngine.Audio.AudioMixerGroup group)
        {
            dissonanceClip = clip;
            if (clip != null) clip.LoadAudioData();
            for (int i = 0; i < dissonanceSources.Length; i++)
                if (dissonanceSources[i] != null) dissonanceSources[i].outputAudioMixerGroup = group;
            if (itemSfxSource != null) itemSfxSource.outputAudioMixerGroup = group;
        }

        /// <summary>아이템 효과음을 지금 바로 울립니다 (격자를 기다리지 않음). up = 글리산도가 오른쪽·위로. 칸이 비면 아무 소리 없음</summary>
        public void PlayItemSfx(ItemKind item, bool up)
        {
            var fx = song != null ? song.itemFx : null;
            if (fx == null || itemSfxSource == null) return;
            var slot = song.itemFx.ResolveSfx(item, up);   // 곡 에셋 칸 → 공용 세트
            if (slot == null || slot.clip == null) return;
            itemSfxSource.PlayOneShot(slot.clip, slot.volume);
        }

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
        public double ReplaySpacing { get { return beat * (song != null ? song.PlayBeats : 2); } }

        // ---------------- 준비 ----------------

        public bool Init(FragmentSong fragmentSong, int stageBudget = 0)
        {
            song = fragmentSong;
            failed = true;
            if (song == null) { Debug.LogWarning("FragmentSongPlayer: 곡(FragmentSong)이 비어 있습니다."); return false; }
            fragmentCount = Math.Max(song.Count, stageBudget);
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
                drumSources[i].loop = song.drumsLoopBeats <= 0;     // 0이면 파일 길이 그대로 반복, 아니면 UpdateDrumLoop가 되감음
                drumGains[i] = drumSources[i].gameObject.AddComponent<StemGain>();
            }
            for (int i = 0; i < VoiceCount; i++)
            {
                var v = new Voice { source = CreateSource("Fragment" + (i + 1), song.fragmentsGroup) };
                v.gain = v.source.gameObject.AddComponent<StemGain>();
                voices[i] = v;
            }
            for (int i = 0; i < dissonanceSources.Length; i++) dissonanceSources[i] = CreateSource("Dissonance" + (i + 1), null);
            itemSfxSource = CreateSource("ItemSfx", null);
            if (song.offRoute != null && song.offRoute.dissonanceClip != null) song.offRoute.dissonanceClip.LoadAudioData();
            if (song.itemFx != null)
                foreach (ItemKind k in Enum.GetValues(typeof(ItemKind)))
                    for (int u = 0; u < 2; u++)
                    {
                        var slot = song.itemFx.ResolveSfx(k, u == 0);
                        if (slot != null && slot.clip != null) slot.clip.LoadAudioData();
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
            InitItemFx();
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

        void SetMoodTarget(int level, double now)
        {
            var fx = song.offRoute;
            float cutoff = fx.CutoffOf(level);
            int offSteps = forcedLevel switch
            {
                1 => 1,
                2 => fx.level2FromSteps,
                3 => fx.level3FromSteps,
                4 => fx.randomFromSteps,
                _ => routeOffSteps,
            };
            float volume = fx.VolumeDbForSteps(offSteps);
            if (level == moodLevel && cutoff == moodToCutoff && volume == moodToVolume) return;

            moodLevel = level;
            moodFromCutoff = moodCutoff;
            moodFromVolume = moodVolume;
            moodToCutoff = cutoff;
            moodToVolume = volume;
            moodRampStart = now;
        }

        /// <summary>시작한 조각 중 가장 늦게 시작한 조각의 단계로 옮기고, 옮기는 중이면 값을 이어서 바꿉니다</summary>
        void UpdateMood(double now)
        {
            if (song.offRoute == null) return;
            int level = moodLevel;
            Voice latest = null;
            foreach (var v in voices)
                if (v != null && v.number != 0 && v.start <= now + 0.005 && (latest == null || v.start > latest.start)) latest = v;
            if (latest != null && latest.start != moodAppliedStart)
            {
                moodAppliedStart = latest.start;
                level = forcedLevel >= 0 ? forcedLevel : song.offRoute.LevelOf(latest.offSteps);
                StartItemFx(latest.item, now);
            }
            SetMoodTarget(level, now);
            UpdateItemFx(now);
            if (double.IsNegativeInfinity(moodRampStart) || moodMixer == null || !(moodCutoffOk || moodVolumeOk)) return;
            float k = Mathf.Clamp01((float)((now - moodRampStart) / Math.Max(0.001, song.offRoute.rampSeconds)));
            // 주파수는 로그 눈금으로 옮겨야 고르게 들림
            moodCutoff = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(20f, moodFromCutoff)), Mathf.Log(Mathf.Max(20f, moodToCutoff)), k));
            moodVolume = Mathf.Lerp(moodFromVolume, moodToVolume, k);
            WriteMood();
            if (k >= 1f) moodRampStart = double.NegativeInfinity;
        }

        /// <summary>
        /// F2 디버그: 이탈 단계를 끔 → 1 → 2 → 3 → 4 → 끔 순서로 강제합니다. 필터·볼륨은 바로 옮기고,
        /// 끊김·불협화음·엉뚱한 조각은 다음에 예약하는 조각부터 그 단계로 울립니다. 옮긴 뒤 믹서 값을 Console에 찍습니다.
        /// </summary>
        public void DebugCycleOffRoute()
        {
            if (song == null || song.offRoute == null || !ready) return;
            forcedLevel = forcedLevel < 0 ? 1 : forcedLevel >= 4 ? -1 : forcedLevel + 1;
            double now = AudioSettings.dspTime;
            int level = forcedLevel;
            if (level < 0)
            {
                // 끔: 지금 울리는 조각의 실제 단계로
                level = 0;
                foreach (var v in voices)
                    if (v != null && v.number != 0 && v.start <= now && v.start == moodAppliedStart) level = song.offRoute.LevelOf(v.offSteps);
            }
            SetMoodTarget(level, now);
            Debug.Log("[조각 재생] F2 이탈 단계 강제: " + (forcedLevel < 0 ? "끔 (실제 단계 " + level + ")" : forcedLevel + "단계 " + MoodLevelName(forcedLevel)));
            debugLogAt = now + song.offRoute.rampSeconds + 0.05;
        }

        void LogMixerValues()
        {
            if (moodMixer == null) { Debug.Log("[조각 재생] 믹서 없음"); return; }
            float cutoff, volume, echo = 0f, reverb = 0f;
            bool c = moodMixer.GetFloat(song.offRoute.cutoffParameter, out cutoff);
            bool v = moodMixer.GetFloat(song.offRoute.volumeParameter, out volume);
            bool e = song.itemFx != null && moodMixer.GetFloat(song.itemFx.echoParameter, out echo);
            bool r = song.itemFx != null && moodMixer.GetFloat(song.itemFx.reverbParameter, out reverb);
            Debug.Log("[조각 재생] 믹서 값 (단계 " + moodLevel + "): 컷오프 " + (c ? cutoff.ToString("F0") + "Hz" : "없음") +
                ", 볼륨 " + (v ? volume.ToString("F2") + "dB" : "없음") +
                ", 에코 웨트 " + (e ? echo.ToString("F3") : "없음") +
                ", 리버브 룸 " + (r ? reverb.ToString("F0") + "mB" : "없음") +
                "  ·  끊김 확률 " + song.offRoute.TierOf(moodLevel)?.gateChance.ToString("F2") +
                ", 불협화음 확률 " + song.offRoute.TierOf(moodLevel)?.dissonanceChance.ToString("F2"));
        }

        // ---------------- 아이템 효과 (믹서) ----------------

        void InitItemFx()
        {
            var fx = song.itemFx;
            if (fx == null || !fx.enabled) return;
            if (moodMixer == null) { Debug.LogWarning("FragmentSongPlayer: Fragments Group이 비어 있어 아이템 리버브·에코를 쓰지 않습니다.", song); return; }
            float v;
            reverbOk = !string.IsNullOrEmpty(fx.reverbParameter) && moodMixer.GetFloat(fx.reverbParameter, out v);
            echoOk = !string.IsNullOrEmpty(fx.echoParameter) && moodMixer.GetFloat(fx.echoParameter, out v);
            if (!reverbOk || !echoOk)
                Debug.LogWarning("FragmentSongPlayer: 믹서 '" + moodMixer.name + "'에 노출 파라미터 " +
                    (reverbOk ? "" : "'" + fx.reverbParameter + "' ") + (echoOk ? "" : "'" + fx.echoParameter + "' ") +
                    "가 없어 그 아이템 효과는 쓰지 않습니다 (docs/sound-design.md \"아이템 효과\").", moodMixer);
            if (reverbOk) moodMixer.SetFloat(fx.reverbParameter, fx.reverbOffRoomMb);
            if (echoOk) moodMixer.SetFloat(fx.echoParameter, 0f);
        }

        /// <summary>아이템을 쓴 걸음의 조각이 울리기 시작할 때: 붙임줄 리버브, 글리산도 에코</summary>
        void StartItemFx(ItemKind? item, double now)
        {
            var fx = song.itemFx;
            if (fx == null || !fx.enabled || !item.HasValue) return;
            if (item.Value == ItemKind.Tie && reverbOk)
            {
                // 지금 값(앞 붙임줄의 잔향 중일 수 있음)에서 다시 올린다
                bool dummy;
                float from = reverbPulse.active ? reverbPulse.Evaluate(now, out dummy) : MbToAmp(fx.reverbOffRoomMb);   // 리버브는 진폭 눈금으로 옮김 (mB로 옮기면 너무 빨리 사라짐)
                reverbPulse = new ParamPulse
                {
                    active = true, start = now, attack = fx.tieAttackSeconds, hold = 0, release = (fx.tieReleaseBeats > 0f ? fx.tieReleaseBeats : song.PlayBeats) * beat,
                    from = from, off = MbToAmp(fx.reverbOffRoomMb), peak = MbToAmp(fx.tieReverbRoomMb),
                };
            }
            else if (item.Value == ItemKind.Glissando && echoOk)
            {
                bool dummy;
                float from = echoPulse.active ? echoPulse.Evaluate(now, out dummy) : 0f;
                echoPulse = new ParamPulse
                {
                    active = true, start = now, attack = fx.glissAttackSeconds, hold = (fx.glissHoldBeats > 0f ? fx.glissHoldBeats : song.PlayBeats * 0.75) * beat, release = (fx.glissReleaseBeats > 0f ? fx.glissReleaseBeats : song.PlayBeats * 0.75) * beat,
                    from = from, off = 0f, peak = fx.glissEchoWet,
                };
            }
        }

        void UpdateItemFx(double now)
        {
            if (moodMixer == null || song.itemFx == null) return;
            bool done;
            if (reverbPulse.active)
            {
                moodMixer.SetFloat(song.itemFx.reverbParameter, AmpToMb(reverbPulse.Evaluate(now, out done)));
                if (done) reverbPulse.active = false;
            }
            if (echoPulse.active)
            {
                moodMixer.SetFloat(song.itemFx.echoParameter, echoPulse.Evaluate(now, out done));
                if (done) echoPulse.active = false;
            }
        }

        static float MbToAmp(float mb) { return mb <= -10000f ? 0f : Mathf.Pow(10f, mb / 2000f); }
        static float AmpToMb(float amp) { return amp <= 1e-5f ? -10000f : Mathf.Max(-10000f, 2000f * Mathf.Log10(amp)); }

        /// <summary>조각과 함께 울릴 효과음을 at에 예약합니다 (pool을 돌아가며 씀)</summary>
        AudioSource ScheduleOneShot(AudioSource[] pool, ref int next, AudioClip clip, float volume, double at)
        {
            if (clip == null) return null;
            var s = pool[next];
            next = (next + 1) % pool.Length;
            if (s == null) return null;
            s.Stop();
            s.clip = clip;
            s.volume = volume;
            s.PlayScheduled(at);
            return s;
        }

        /// <summary>무작위 단계: number번 대신 울릴 다른 조각 (번호는 그대로 두고 소리만 바꿈). 고를 수 없으면 null</summary>
        AudioClip RandomClipInstead(int number)
        {
            int expectedIndex = FragmentIndex(number);
            int last = clips.Length - 1;
            int pool = song.offRoute.randomExcludesLast ? last : clips.Length;   // 0 ~ pool-1 에서 고름
            var choices = new List<int>();
            for (int i = 0; i < pool; i++) if (i != expectedIndex && i != lastRandomIndex) choices.Add(i);
            if (choices.Count == 0) for (int i = 0; i < pool; i++) if (i != expectedIndex) choices.Add(i);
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
            // 인트로: 앞 introSkipBeats박을 건너뛴 복사본 + introFadeInBeats박 페이드인 (데이터를 못 읽으면 처음부터, 3ms 페이드인)
            int skipBeats = Mathf.Clamp(song.introSkipBeats, 0, Math.Max(0, song.introPlayBeats - 1));
            double introFade = Math.Max(song.fadeInSeconds, song.introFadeInBeats * beat);
            // 연주 1박째 앞의 나머지(introLeadBeats)는 건너뛸 때 같이 건너뛴다
            double lead = Math.Max(0f, song.introLeadBeats);
            int skipOffset = skipBeats > 0 ? (int)Math.Round((lead + skipBeats) * beat * song.intro.frequency) : 0;
            introClip = Slice(song.intro, skipOffset, introFade, "_intro");
            if (introClip == null) { introClip = WithFadeIn(song.intro); skipBeats = 0; }
            double untilDrums = (skipBeats > 0 ? 0 : lead) + song.introPlayBeats - skipBeats;   // 인트로 시작 → 드럼 시작 (박)
            clips = new AudioClip[song.Count];
            for (int i = 0; i < clips.Length; i++) clips[i] = WithFadeIn(song.fragments[i]);
            introSource.clip = introClip;
            ready = true;

            // 인트로 → 남은 연주 박(introPlayBeats - 건너뛴 박) 뒤 드럼 + 잠금 해제. 카운트다운은 그 마지막 countdownBeats박
            // 메인 음악이 줄어드는 중이면 다 줄어든 뒤에 시작 (겹치지 않게)
            introStart = Math.Max(AudioSettings.dspTime + StartDelay, MenuAudio.QuietAtDsp);
            introSource.timeSamples = 0;
            introSource.PlayScheduled(introStart);
            unlockAt = introStart + untilDrums * beat;
            StartDrums(unlockAt);
            // 인트로는 연주 박 뒤 introJoinBeats박만 더 울리고 멈춘다 (그 안에 첫 이동이 오면 JoinFromIntro가 이 예약을 바꿈)
            double joinEnd = IntroJoinEnd;
            introGain.Envelope = new GainEnvelope(1f).WithRamp(joinEnd, song.introStopFadeSeconds, 0f);
            introSource.SetScheduledEndTime(joinEnd + song.introStopFadeSeconds + 0.02);
            introJoinOpen = true;
            Debug.Log("[조각 재생] " + song.name + ": 조각 " + clips.Length + "개, BPM " + song.bpm + ", 격자 " + song.gridBeats + "박, 인트로 " +
                song.introPlayBeats + "박(앞 나머지 " + lead.ToString("0.###") + "박) 중 앞 " + skipBeats + "박 건너뜀 → " + untilDrums.ToString("0.###") +
                "박 뒤 드럼 시작 (" + (untilDrums * beat).ToString("F3") + "초). 페이드인 준비 " +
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
            drumLoopAt = song.drumsLoopBeats > 0 ? at + song.drumsLoopBeats * beat : double.NaN;
        }

        /// <summary>지금 드럼을 at부터 seconds 동안 줄이고 멈춥니다</summary>
        void FadeDrums(double at, double seconds)
        {
            at = Math.Max(at, AudioSettings.dspTime + audioLead);
            // 되감기를 막 예약한 참이면 앞 소스도 아직 울리므로 둘 다 줄인다
            for (int k = 0; k < 2; k++)
            {
                int i = k == 0 ? drumCurrent : 1 - drumCurrent;
                if (k == 1 && !drumSources[i].isPlaying) continue;
                drumEnv[i] = drumEnv[i].Pruned(AudioSettings.dspTime).WithRamp(at, seconds, 0f);
                drumGains[i].Envelope = drumEnv[i];
                drumSources[i].SetScheduledEndTime(at + seconds + 0.02);
            }
            drumsLive = false;
            drumLoopAt = double.NaN;
        }

        /// <summary>
        /// drumsLoopBeats > 0이면 그 박마다 다른 소스로 드럼을 처음부터 이어 붙입니다 (격자 0점은 그대로).
        /// 앞 소스는 이어 붙는 순간 5ms에 줄여 끊김 소리를 막습니다.
        /// </summary>
        void UpdateDrumLoop(double now)
        {
            if (double.IsNaN(drumLoopAt) || now + audioLead + 0.05 < drumLoopAt) return;
            double at = Math.Max(drumLoopAt, now + audioLead);
            const double edge = 0.005;
            int cur = drumCurrent, next = 1 - cur;
            drumEnv[cur] = drumEnv[cur].Pruned(now).WithRamp(at - edge, edge, 0f);
            drumGains[cur].Envelope = drumEnv[cur];
            drumSources[cur].SetScheduledEndTime(at + 0.02);
            var s = drumSources[next];
            s.Stop();
            s.timeSamples = 0;
            drumEnv[next] = new GainEnvelope(1f);
            drumGains[next].Envelope = drumEnv[next];
            s.PlayScheduled(at);
            drumCurrent = next;
            drumLoopAt = drumLoopAt + song.drumsLoopBeats * beat;
        }

        // ---------------- 조각 ----------------

        /// <summary>
        /// 쓴 예산에 맞춥니다. 늘었으면 다음 번호들을 대기열에(offSteps = 지금 벗어난 걸음 수, 그 조각이 울릴 때 효과에 씀),
        /// 줄었으면 되돌린 번호만 대기열에서 빼고(되돌리기: 아직 안 울린 마지막 조각) 이미 울리는 그 번호는 짧게 줄입니다.
        /// 처음부터(0)는 대기열을 모두 비우고 울리던 조각을 모두 줄입니다.
        /// </summary>
        public void SyncTo(int count, int offSteps = 0, ItemKind? item = null)
        {
            routeOffSteps = offSteps;
            count = Math.Max(0, count);
            if (count == requested) return;
            if (count > requested)
            {
                double now = AudioSettings.dspTime;
                // 아이템은 이번에 늘어난 마지막 번호(그 아이템을 쓴 걸음)에만 붙인다
                for (int n = requested + 1; n <= count; n++)
                    queue.Add(new Request { Number = n, Time = now, OffSteps = offSteps, Item = n == count ? item : null });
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
                // 함께 예약한 효과음(불협화음·글리산도 샘플)도 아직 안 울렸으면 취소
                if (v.extra != null && v.extraAt > t) { v.extra.Stop(); v.extra = null; }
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
        // 더 긴 스테이지에는 필요한 만큼 앞 구절을 덧붙이고 원곡 순서로 돌아와 마지막 조각으로 마무리합니다.
        int FragmentIndex(int number)
        {
            int extra = fragmentCount - clips.Length;
            if (number > extra) return number - extra - 1;
            return (number - 1) % Math.Max(1, clips.Length - 1);
        }

        double PickupSeconds(int number)
        {
            if (number < 1 || number > fragmentCount) return 0.0;
            return song.PickupBeatsOf(FragmentIndex(number) + 1) * beat;
        }

        /// <summary>
        /// 조각 number를 예약합니다. downbeat = 이 조각이 차지하는 격자 경계(정박), start = 파일 0초를 울릴 시각
        /// (보통 downbeat - 선행 시작. 입력 허용으로 바로 울릴 때는 지금). 그때 울리는 다른 조각은 짧게 줄입니다.
        /// </summary>
        void Commit(int number, double downbeat, double start, int offSteps = 0, ItemKind? item = null, AudioClip clipOverride = null)
        {
            lastDownbeat = downbeat;
            if (number < 1 || number > fragmentCount) return;
            bool game = replayPhase == ReplayPhase.None;
            var off = song.offRoute;
            int level = game && off != null ? (forcedLevel >= 0 ? forcedLevel : off.LevelOf(offSteps)) : 0;
            var tier = off != null ? off.TierOf(level) : null;
            var clip = clipOverride;
            if (clip == null && level >= 4) clip = RandomClipInstead(number);
            if (clip == null) clip = clips[FragmentIndex(number)];
            // 앞 조각은 짧게 줄인다 (붙임줄 조각은 길게 = 꼬리가 길게 울림)
            foreach (var other in voices)
                if (other.number != 0 && other.end > start) FadeVoice(other, start, other.handover > 0 ? other.handover : song.handoverFadeSeconds);
            var v = FreeVoice(start);
            v.source.Stop();
            v.source.clip = clip;
            v.source.timeSamples = 0;
            v.env = new GainEnvelope(1f);
            v.gain.Envelope = v.env;
            v.gain.Master = GateEnvelope(tier, downbeat, start);
            v.source.PlayScheduled(start);
            v.number = number;
            v.start = start;
            v.end = v.naturalEnd = start + clip.samples / (double)clip.frequency;
            v.downbeat = downbeat;
            v.offSteps = game ? offSteps : 0;
            v.item = game ? item : null;
            var fx = song.itemFx;
            bool itemFxOn = fx != null && fx.enabled;
            v.handover = itemFxOn && v.item == ItemKind.Tie ? fx.tieTailSeconds : song.handoverFadeSeconds;
            v.extra = null;

            // 경로 이탈 3단계부터: 불협화음 효과음을 조각 사이(8분음표 자리)에 섞는다
            // 동시에 최대 1개: 앞 불협화음이 아직 울리거나 예약돼 있으면 이번엔 넣지 않는다
            if (tier != null && tier.dissonanceChance > 0f && random.NextDouble() < tier.dissonanceChance && !DissonanceBusy())
            {
                var clipD = off.dissonanceClip != null ? off.dissonanceClip : dissonanceClip;
                double eighth = beat * 0.5;
                int slots = Math.Max(1, song.PlayBeats * 2 - 1);   // 연주 박의 8분음표 자리 (2박이면 1~3, 4박이면 1~7)
                double at = Math.Max(start, downbeat + eighth * (1 + random.Next(slots)));
                v.extra = ScheduleOneShot(dissonanceSources, ref dissonanceNext, clipD, off.dissonanceVolume, at);
                v.extraAt = at;
            }
            if (Mood != null && game) Mood.OnStep(number, offSteps);
        }

        bool DissonanceBusy()
        {
            foreach (var s in dissonanceSources) if (s != null && s.isPlaying) return true;   // isPlaying은 예약 중에도 true
            return false;
        }

        /// <summary>
        /// 경로 이탈 끊김(게이트): 8분음표 자리마다 gateChance 확률로 볼륨을 순간 0으로 떨어뜨렸다 돌린다.
        /// 조각 소리에 샘플 단위로 걸리는 엔벨로프 (StemGain.Master). 끊김이 없으면 늘 1
        /// </summary>
        GainEnvelope GateEnvelope(OffRouteTier tier, double downbeat, double start)
        {
            var env = new GainEnvelope(1f);
            if (tier == null || tier.gateChance <= 0f) return env;
            var off = song.offRoute;
            double eighth = beat * 0.5;
            double length = eighth * off.gateLength;
            double edge = off.gateEdgeSeconds;
            int slots = song.PlayBeats * 2;   // 연주 박의 8분음표 수 (2박 4개, 4박 8개). 첫 음(0)은 끊지 않음
            for (int k = 1; k <= slots; k++)
            {
                if (random.NextDouble() >= tier.gateChance) continue;
                double t = downbeat + k * eighth;
                if (t < start + 0.01) continue;
                env = env.WithRamp(t, edge, 0f).WithRamp(t + Math.Max(edge, length - edge), edge, 1f);
            }
            return env;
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
                    JoinFromIntro(join, head.OffSteps, head.Item);
                    return;
                }
            }

            // 입력 허용: 격자 경계를 조금 지나서 들어온 입력은 다음 격자까지 기다리지 않고 바로 울린다.
            // 대기열에 밀린 조각이 있을 때, 그 경계를 이미 다른 조각이 썼을 때, 선행 시작이 있는 조각은 제외 (격자를 따름)
            if (song.lateInputBeats > 0f && pending == 1 && pickup <= 0.0)
            {
                double boundary = BoundaryAtOrBefore(head.Time, song.gridBeats);
                if (boundary > lastDownbeat + 1e-3 && head.Time - boundary <= song.lateInputBeats * beat)
                {
                    queue.RemoveAt(0);
                    Commit(head.Number, boundary, earliest, head.OffSteps, head.Item);
                    return;
                }
            }

            // 따라잡기 없음: 밀려도 늘 gridBeats박 간격으로 하나씩 순서대로
            // 정박이 격자에 오도록: 선행 시작이 있으면 파일은 그만큼 먼저 울리므로 정박은 earliest + 선행 이후여야 한다
            double downbeat = BoundaryAtOrAfter(Math.Max(earliest + pickup, lastDownbeat + 1e-3), song.gridBeats);
            double start = downbeat - pickup;
            if (start - now > audioLead + CommitWindow) return;
            queue.RemoveAt(0);
            Commit(head.Number, downbeat, start, head.OffSteps, head.Item);
        }

        /// <summary>인트로 이어 듣기가 끝나는 시각 (연주 박 끝 + introJoinBeats박)</summary>
        double IntroJoinEnd { get { return unlockAt + Math.Min(Math.Max(0f, song.introJoinBeats), song.PlayBeats) * beat; } }   // 1번 조각 연주 박을 넘지 않음

        /// <summary>
        /// join 시각에 인트로를 끄고 1번 조각을 이어 붙입니다. 1번 조각은 "정박부터 지난 시간"만큼 건너뛴 위치부터 울리고,
        /// 두 소리는 introJoinCrossfadeSeconds 동안 크로스페이드합니다 (1번 조각의 3ms 페이드인은 쓰지 않음).
        /// </summary>
        void JoinFromIntro(double join, int offSteps, ItemKind? item)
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
            if (clip == null) { Commit(1, unlockAt, join, offSteps, item); return; }   // 데이터를 못 읽으면 처음부터
            Commit(1, unlockAt, join, offSteps, item, clip);
            Debug.Log("[조각 재생] 인트로 → 1번 조각 이어 붙임: 정박부터 " + ((join - unlockAt) * 1000.0).ToString("F0") + "ms 건너뜀, 크로스페이드 " +
                (xfade * 1000.0).ToString("F0") + "ms");
        }

        /// <summary>source를 offset 샘플부터 자르고 시작에 fadeSeconds 페이드인을 넣은 복사본. 읽지 못하면 null</summary>
        AudioClip Slice(AudioClip source, int offset, double fadeSeconds, string suffix = "_join")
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
            var copy = AudioClip.Create(source.name + suffix, frames, source.channels, source.frequency, false);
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
            replayCount = Math.Min(Math.Max(0, count), fragmentCount);
            replayStarted = started; replayEnded = ended;
            // 빠른 완주: 마지막 걸음의 조각 말고도 아직 안 울린 조각이 있으면(플레이어가 음악보다 앞섬)
            // 대기열을 비우고 울리던 조각을 짧게 줄인 뒤 바로 다시 듣기. 아니면 지금처럼 마지막 조각이 다 울린 뒤
            double now = AudioSettings.dspTime;
            replayFast = queue.Count + WaitingVoices(now) > 1;
            if (replayFast)
            {
                Debug.Log("[조각 재생] 빠른 완주: 남은 조각 " + (queue.Count + WaitingVoices(now)) + "개를 비우고 바로 다시 듣기");
                queue.Clear();
                CancelSounding(song.fastClearFadeSeconds);
            }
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
                double delay = Math.Max(0.3, replayFast ? song.fastClearReplayDelaySeconds : song.replayDelaySeconds);
                if (replayCount > 0) delay = Math.Max(delay, PickupSeconds(1) + 0.3);   // 1번에 선행 시작이 있으면 그만큼 여유
                if (drumsLive) FadeDrums(now, delay * 0.7);
                replayStart = now + delay;
                StartDrums(replayStart);
                drumsLive = false;            // 다시 듣기 드럼: 게임 격자로 쓰지 않음
                replayNext = 1;
                replayEnd = double.PositiveInfinity;
                replayDrumFadeAt = double.PositiveInfinity;
                routeOffSteps = 0;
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
                    var last = clips[FragmentIndex(replayNext)];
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
            UpdateDrumLoop(now);
            // 다시 듣기를 기다리는 동안에도 대기열은 처리한다 (완주 순간 마지막 조각이 아직 대기 중일 수 있음)
            if (replayPhase != ReplayPhase.Playing) UpdateQueue(now);
            if (replayPhase != ReplayPhase.None) UpdateReplay(now);
            UpdateMood(now);
            if (!double.IsNaN(debugLogAt) && now >= debugLogAt) { debugLogAt = double.NaN; LogMixerValues(); }
        }

        /// <summary>테스트 정보 줄</summary>
        public string StatusText()
        {
            if (song == null) return "조각 재생: 곡 없음";
            if (failed) return "조각 재생: 음원 문제로 소리 없음 (" + song.name + ")";
            if (!ready) return "조각 재생: 불러오는 중";
            return "조각 재생: " + song.name + "  ·  조각 " + requested + " / " + fragmentCount + (queue.Count > 0 ? " (대기 " + queue.Count + ")" : "") +
                "  ·  조각 " + song.PlayBeats + "+" + song.fragmentTailBeats + "박, 격자 " + song.gridBeats + "박" + (moodLevel > 0 ? "  ·  이탈 효과 " + MoodLevelName(moodLevel) : "") + (forcedLevel >= 0 ? "  ·  F2 강제 " + forcedLevel + "단계" : "");
        }

        static string MoodLevelName(int level) { return level == 1 ? "1단계(먹먹)" : level == 2 ? "2단계(끊김)" : level == 3 ? "3단계(끊김+불협)" : level >= 4 ? "4단계(엉뚱한 조각)" : "없음"; }

        void OnDisable()
        {
            if (introSource != null) introSource.Stop();
            foreach (var s in drumSources) if (s != null) s.Stop();
            foreach (var v in voices) if (v != null && v.source != null) v.source.Stop();
            foreach (var s in dissonanceSources) if (s != null) s.Stop();
            if (itemSfxSource != null) itemSfxSource.Stop();
        }

        void OnDestroy()
        {
            // 노출 파라미터를 스냅샷 값으로 되돌린다 (다음 스테이지·에디터에 필터가 남지 않도록)
            if (moodMixer != null && song != null && song.offRoute != null)
            {
                if (moodCutoffOk) moodMixer.ClearFloat(song.offRoute.cutoffParameter);
                if (moodVolumeOk) moodMixer.ClearFloat(song.offRoute.volumeParameter);
            }
            if (moodMixer != null && song != null && song.itemFx != null)
            {
                if (reverbOk) moodMixer.ClearFloat(song.itemFx.reverbParameter);
                if (echoOk) moodMixer.ClearFloat(song.itemFx.echoParameter);
            }
            foreach (var c in created) if (c != null) Destroy(c);
            created.Clear();
        }
    }
}
