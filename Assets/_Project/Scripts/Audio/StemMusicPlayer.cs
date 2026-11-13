using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 스템 방식 음악 재생 (docs/sound-design.md "방식 A").
    ///
    /// - 반주·멜로디 두 스템을 같은 dspTime에 동시에 시작하고, 항상 같은 위치를 재생합니다.
    ///   AudioSource.pitch는 쓰지 않습니다. 볼륨은 StemGain 엔벨로프로만 바꿉니다.
    /// - 스템마다 AudioSource 2개를 번갈아 씁니다. 위치를 옮길 때(루프 끝, 도돌이표, 다카포)는
    ///   지금 소스를 그 시각에 멈추고(SetScheduledEndTime), 다른 소스를 새 위치에서 같은 시각에 시작해(PlayScheduled)
    ///   끊김 없이 이어 붙입니다. 두 스템 모두 같은 시각을 씁니다.
    /// - 전환은 실제 시각보다 Lookahead만큼 앞서 확정합니다. 그 전까지는 계획(요청)만 하므로 취소할 수 있습니다.
    /// - 곡 위치는 "마지막 전환의 dspTime과 그때의 샘플 위치"에서 흐른 시간으로 계산합니다.
    /// - 위치 이동은 마디 경계에서 마디 시작으로만 일어나므로, 마디 경계의 간격은 이동을 지나도 그대로 이어집니다.
    /// </summary>
    public sealed class StemMusicPlayer : MonoBehaviour
    {
        const double StartDelay = 0.15;   // 처음 시작할 때 두 스템을 함께 예약하는 여유
        const double Lookahead = 1.0;     // 전환을 실제로 확정하는 시점 (전환 시각 기준 몇 초 전)
        const double MinLead = 0.02;      // 이보다 촉박하면 다음 마디 경계로 미룸
        const double RestoreSeconds = 0.05; // 클리어 페이드를 되돌릴 때 볼륨을 되살리는 시간
        const double MixFadeSeconds = 0.05; // 반주 종류(드럼+베이스 / 드럼만)를 바꿀 때 겹치는 시간
        static readonly GainEnvelope Silent = new GainEnvelope(0f);

        /// <summary>아직 확정되지 않은 위치 이동 요청 (되돌리기 때 저장·복원)</summary>
        public struct JumpRequest
        {
            public bool active;
            public int id;
            public double dsp;
            public int sample;
        }

        StemSong song;
        readonly AudioSource[] backing = new AudioSource[2];
        readonly AudioSource[] melody = new AudioSource[2];
        // 칸별 코드 테스트용 드럼 스템 (Init에서 요청했을 때만 만든다). 반주·멜로디와 항상 같은 위치를 재생한다.
        readonly AudioSource[] drums = new AudioSource[2];
        readonly StemGain[] gains = new StemGain[6]; // 0~1 반주, 2~3 멜로디, 4~5 드럼
        bool hasDrums, drumsOnly, melodyMuted;
        GainEnvelope backingMix = new GainEnvelope(1f), drumsMix = new GainEnvelope(0f);
        int current;
        int rate;
        // 오디오 스레드는 몇 버퍼 앞서 소리를 계산한다. 볼륨 변화는 적어도 이만큼 뒤에 시작해야 실제로 적용된다.
        double audioLead = MinLead;

        bool ready, started, wantStart;
        // 지금 재생 중인 구간: segDsp 시각에 segSample 위치에서 시작
        double segDsp;
        int segSample;
        // 확정된(취소할 수 없는) 전환
        bool hasPending;
        double pendingDsp;
        int pendingSample;
        bool loopEnabled = true;
        JumpRequest request;
        int nextRequestId = 1, lastCommittedId;

        // 멜로디 열림
        GainEnvelope envelope = new GainEnvelope(0f);
        GainEnvelope master = new GainEnvelope(1f);
        bool melodyOpen;
        double attackAt, creditEnd, releaseAt;
        // 쉼: restStart 마디 경계에서 닫고 restEnd 마디 경계까지 유지
        bool resting, queuedAfterRest;
        double restStart, restEnd;
        // 클리어: 멜로디를 계속 열고, fadeAt 마디 경계부터 페이드아웃 후 멈춤
        bool cleared;
        double fadeAt;

        public StemSong Song { get { return song; } }
        public bool IsReady { get { return ready; } }
        public bool IsStarted { get { return started; } }
        public bool HasDrums { get { return hasDrums; } }
        public bool DrumsOnly { get { return drumsOnly; } }
        public bool MelodyMuted { get { return melodyMuted; } }
        public bool IsPlaying { get { return started && (backing[0].isPlaying || backing[1].isPlaying); } }
        public bool LoopEnabled { get { return loopEnabled; } }
        public int TransitionCount { get; private set; }
        public bool MelodyOpen { get { return melodyOpen; } }
        public bool IsResting { get { return resting; } }
        public bool IsCleared { get { return cleared; } }
        public bool HasJumpRequest { get { return request.active; } }
        /// <summary>멜로디가 닫히기 시작하는(릴리즈가 시작되는) 마디 경계의 dspTime. 닫혀 있으면 음수</summary>
        public double ReleaseAt { get { return melodyOpen ? releaseAt : -1.0; } }
        public float MelodyGainNow { get { return envelope.Evaluate(AudioSettings.dspTime); } }
        public float MasterGainNow { get { return master.Evaluate(AudioSettings.dspTime); } }

        public int PositionSamples { get { return PositionAt(AudioSettings.dspTime); } }
        public double PositionSeconds { get { return PositionSamples / (double)rate; } }
        public int CurrentBar { get { return Mathf.Max(1, song.BarAtSample(PositionSamples)); } }

        /// <param name="withDrums">켜면 StemSong.drums를 세 번째 스템으로 함께 재생합니다 (SetDrumsOnly로 전환). 끄면 기존과 똑같이 동작합니다.</param>
        public bool Init(StemSong stemSong, bool withDrums = false)
        {
            song = stemSong;
            string error = null;
            if (song == null || !song.Validate(out error))
            {
                Debug.LogError("StemMusicPlayer: " + (song == null ? "StemSong이 비어 있습니다." : error), song);
                enabled = false;
                return false;
            }
            rate = song.Frequency;
            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : rate;
            audioLead = System.Math.Max(MinLead, bufferLength * (double)System.Math.Max(1, bufferCount) / outputRate);
            if (withDrums)
            {
                string drumsError;
                hasDrums = song.DrumsUsable(out drumsError);
                if (!hasDrums) Debug.LogWarning("StemMusicPlayer: 드럼 스템을 쓸 수 없습니다. " + drumsError, song);
            }
            for (int i = 0; i < 2; i++)
            {
                backing[i] = CreateSource("Backing" + (i == 0 ? "A" : "B"), song.backing, song.backingGroup);
                melody[i] = CreateSource("Melody" + (i == 0 ? "A" : "B"), song.melody, song.melodyGroup);
                gains[i] = backing[i].gameObject.AddComponent<StemGain>();       // 반주: Envelope 1, Master만 사용
                gains[2 + i] = melody[i].gameObject.AddComponent<StemGain>();
                if (hasDrums)
                {
                    drums[i] = CreateSource("Drums" + (i == 0 ? "A" : "B"), song.drums, song.backingGroup);
                    gains[4 + i] = drums[i].gameObject.AddComponent<StemGain>();
                }
            }
            ApplyEnvelopes();
            // Preload Audio Data를 켜 두었더라도 확실히 불러온 뒤 시작한다.
            song.backing.LoadAudioData();
            song.melody.LoadAudioData();
            if (hasDrums) song.drums.LoadAudioData();
            ready = true;
            return true;
        }

        AudioSource CreateSource(string name, AudioClip clip, UnityEngine.Audio.AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;          // 루프 구간은 직접 이어 붙인다
            source.spatialBlend = 0f;
            source.pitch = 1f;            // 두 스템 위치가 어긋나지 않도록 절대 바꾸지 않음
            source.volume = 1f;
            source.priority = 0;
            source.dopplerLevel = 0f;
            source.clip = clip;
            source.outputAudioMixerGroup = group; // 비어 있으면 믹서 없이 바로 출력
            return source;
        }

        bool ClipsLoaded
        {
            get
            {
                return song.backing.loadState == AudioDataLoadState.Loaded && song.melody.loadState == AudioDataLoadState.Loaded
                    && (!hasDrums || song.drums.loadState == AudioDataLoadState.Loaded);
            }
        }

        // ---------------- 시작 / 정지 ----------------

        /// <summary>곡을 startBar부터 두 스템 동시에 시작합니다. 불러오기가 끝나지 않았으면 끝난 뒤 시작합니다.</summary>
        public void Play()
        {
            if (!ready) return;
            StopAll();
            wantStart = true;
            TryStart();
        }

        void TryStart()
        {
            if (!wantStart || !ClipsLoaded) return;
            wantStart = false;
            current = 0;
            segDsp = AudioSettings.dspTime + StartDelay;
            segSample = Mathf.Clamp(song.BarStartSample(song.startBar), 0, song.TotalSamples - 1);
            backing[0].timeSamples = segSample; melody[0].timeSamples = segSample;
            backing[0].PlayScheduled(segDsp); melody[0].PlayScheduled(segDsp);
            if (hasDrums) { drums[0].timeSamples = segSample; drums[0].PlayScheduled(segDsp); }
            hasPending = false;
            started = true;
            TransitionCount = 0;

            // 곡이 1마디부터 새로 시작될 때: 첫 이동 없이 startOpenBars 마디 동안 멜로디를 열어 둔다.
            if (song.startOpenBars > 0)
            {
                attackAt = segDsp;
                creditEnd = segDsp + song.startOpenBars * song.BarSeconds;
                releaseAt = NearestBarBoundary(creditEnd, segDsp + MinLead);
                melodyOpen = true;
                SetMelody(new GainEnvelope(0f).WithRamp(attackAt, song.attackSeconds, 1f).WithRamp(releaseAt, song.releaseSeconds, 0f));
            }
        }

        /// <summary>모든 소리를 멈추고 상태를 처음으로 돌립니다.</summary>
        public void StopAll()
        {
            wantStart = false;
            started = hasPending = false;
            StopSources();
            loopEnabled = true;
            request = default;
            melodyOpen = resting = queuedAfterRest = cleared = false;
            envelope = new GainEnvelope(0f);
            master = new GainEnvelope(1f);
            ApplyEnvelopes();
        }

        void StopSources()
        {
            for (int i = 0; i < 2; i++)
            {
                if (backing[i] != null) backing[i].Stop();
                if (melody[i] != null) melody[i].Stop();
                if (drums[i] != null) drums[i].Stop();
            }
        }

        // ---------------- 위치 / 마디 경계 ----------------

        int PositionAt(double dsp)
        {
            if (!started) return song != null ? song.BarStartSample(song.startBar) : 0;
            // 전환 시각이 지났지만 아직 Update가 구간을 넘기지 않았을 때도 새 위치를 돌려준다.
            if (hasPending && dsp >= pendingDsp) return (int)System.Math.Min(pendingSample + (dsp - pendingDsp) * rate, song.TotalSamples);
            double sample = dsp <= segDsp ? segSample : segSample + (dsp - segDsp) * rate;
            return (int)System.Math.Min(sample, song.TotalSamples);
        }

        /// <summary>after 시각 이후 처음 오는 마디 경계의 dspTime (지금 구간 기준)</summary>
        double NextBarBoundary(double after)
        {
            double sample = segSample + (System.Math.Max(after, segDsp) - segDsp) * rate;
            int bar = song.BarAtSample(sample) + 1;
            return segDsp + (song.BarStartSample(bar) - segSample) / (double)rate;
        }

        /// <summary>target에서 가장 가까운 마디 경계. notBefore보다 이르면 그 이후 첫 경계</summary>
        double NearestBarBoundary(double target, double notBefore)
        {
            double bar = song.BarSeconds;
            double reference = NextBarBoundary(notBefore);
            double k = System.Math.Round((target - reference) / bar);
            return reference + System.Math.Max(0.0, k) * bar;
        }

        // ---------------- 전환 (루프, 도돌이표, 다카포) ----------------

        /// <summary>
        /// 다음 마디 경계에서 두 스템을 bar번째 마디 시작으로 옮기도록 요청합니다.
        /// 확정(전환 1초 전) 전까지는 CancelJump/RestoreJump로 취소할 수 있습니다. 새 요청은 이전 요청을 대신합니다.
        /// </summary>
        public void RequestJumpToBar(int bar)
        {
            if (!started) return;
            double now = AudioSettings.dspTime;
            request.active = true;
            request.id = nextRequestId++;
            request.dsp = NextBarBoundary(System.Math.Max(now, segDsp) + MinLead);
            request.sample = Mathf.Clamp(song.BarStartSample(Mathf.Max(1, bar)), 0, song.TotalSamples - 1);
        }

        public JumpRequest SaveJump() { return request; }

        /// <summary>요청을 저장해 둔 상태로 되돌립니다. 이미 확정됐거나 시각이 지난 요청은 되살리지 않습니다.</summary>
        public void RestoreJump(JumpRequest saved)
        {
            request = saved;
            if (!request.active) return;
            if (request.id <= lastCommittedId || request.dsp - AudioSettings.dspTime < MinLead) request = default;
        }

        public void CancelJump() { request = default; }

        bool NextTransition(out double dsp, out int target)
        {
            dsp = double.PositiveInfinity; target = 0;
            bool found = false;
            int loopEnd = song.LoopEndSample;
            if (loopEnabled && segSample < loopEnd)
            {
                dsp = segDsp + (loopEnd - segSample) / (double)rate;
                target = song.LoopStartSample;
                found = true;
            }
            // 같은 경계라면 아이템 이동이 루프를 대신한다. (반올림 차이를 감안해 반 샘플 여유)
            if (request.active && request.dsp <= dsp + 0.5 / rate)
            {
                dsp = request.dsp; target = request.sample;
                found = true;
            }
            return found;
        }

        void PlanTransitions(double now)
        {
            if (hasPending) return;
            double dsp; int target;
            if (!NextTransition(out dsp, out target) || dsp - now > Lookahead) return;
            bool fromRequest = request.active && dsp == request.dsp;
            if (dsp - now < MinLead)
            {
                // 프레임이 크게 밀려 전환 시각을 놓쳤다. 곡은 조금 더 진행되고 다음 마디 경계에서 이어진다.
                dsp = NextBarBoundary(now + MinLead);
                Debug.LogWarning("StemMusicPlayer: 전환 예약이 늦어 다음 마디 경계로 미뤘습니다.");
            }
            if (fromRequest) { lastCommittedId = request.id; request = default; }
            Commit(dsp, target);
        }

        void Commit(double dsp, int target)
        {
            int next = 1 - current;
            target = Mathf.Clamp(target, 0, song.TotalSamples - 1);
            Schedule(backing[current], backing[next], dsp, target);
            Schedule(melody[current], melody[next], dsp, target);
            if (hasDrums) Schedule(drums[current], drums[next], dsp, target);
            hasPending = true; pendingDsp = dsp; pendingSample = target;
        }

        static void Schedule(AudioSource from, AudioSource to, double dsp, int target)
        {
            to.Stop();
            to.timeSamples = target;
            to.PlayScheduled(dsp);
            from.SetScheduledEndTime(dsp);
        }

        void AdvanceSegment(double now)
        {
            if (!hasPending || now < pendingDsp) return;
            current = 1 - current;
            segDsp = pendingDsp; segSample = pendingSample;
            hasPending = false;
            TransitionCount++;
        }

        // ---------------- 멜로디 열림 ----------------

        double Now { get { return System.Math.Max(AudioSettings.dspTime, started ? segDsp : 0.0); } }

        /// <summary>
        /// 볼륨 변화를 시작할 수 있는 가장 이른 시각. 오디오 스레드가 이미 계산 중인 구간보다 뒤여야 한다.
        /// (그보다 이른 시각에 어택을 걸면 구간 전체가 이미 지나가 볼륨이 한 번에 뛴다 → '팝')
        /// </summary>
        double Soon { get { return Now + audioLead; } }

        /// <summary>멜로디를 여는 시각: Soon 이후, openOnBeat이면 그 이후 첫 박 경계</summary>
        double OpenTime()
        {
            double t = Soon;
            return song.openOnBeat ? NextBeatBoundary(t) : t;
        }

        /// <summary>t 이후 처음 오는 박 경계의 dspTime (t가 박 경계면 t)</summary>
        double NextBeatBoundary(double t)
        {
            double sample = segSample + (System.Math.Max(t, segDsp) - segDsp) * rate;
            int beat = song.BeatAtSample(sample);
            double boundary = segDsp + (song.BeatStartSample(beat) - segSample) / (double)rate;
            if (boundary < t - 1e-9) boundary = segDsp + (song.BeatStartSample(beat + 1) - segSample) / (double)rate;
            return boundary;
        }

        // ---------------- 다른 소리(칸별 코드)가 박자에 맞추기 위한 시각 ----------------

        /// <summary>새 소리나 볼륨 변화를 깨끗하게 시작할 수 있는 가장 이른 dspTime</summary>
        public double EarliestTime { get { return Soon; } }
        /// <summary>지금 이후 첫 박 경계의 dspTime. 곡이 시작 전이면 EarliestTime</summary>
        public double NextBeatTime() { return started ? NextBeatBoundary(Soon) : Soon; }
        /// <summary>지금 이후 첫 마디 경계의 dspTime. 곡이 시작 전이면 EarliestTime</summary>
        public double NextBarTime() { return started ? NextBarBoundary(Soon) : Soon; }
        /// <summary>지금부터 lead초 이후 첫 박 경계. 볼륨 변화 없이 새 소리만 예약할 때는 EarliestTime보다 짧은 여유로 충분합니다.</summary>
        public double NextBeatTime(double lead) { return started ? NextBeatBoundary(Now + lead) : Now + lead; }
        /// <summary>지금부터 lead초 이후 첫 마디 경계</summary>
        public double NextBarTime(double lead) { return started ? NextBarBoundary(Now + lead) : Now + lead; }
        /// <summary>아직 확정 전인 위치 이동(도돌이표, 다카포)이 일어날 dspTime. 없으면 음수</summary>
        public double JumpRequestTime { get { return request.active ? request.dsp : -1.0; } }

        // ---------------- 칸별 코드 테스트: 반주 종류, 멜로디 끄기 ----------------

        /// <summary>반주를 드럼만(true) / 드럼+베이스(false)로 바꿉니다. 드럼 스템이 없으면 항상 드럼+베이스입니다.</summary>
        public void SetDrumsOnly(bool on)
        {
            if (!hasDrums) on = false;
            if (on == drumsOnly) return;
            drumsOnly = on;
            if (!started)
            {
                backingMix = new GainEnvelope(on ? 0f : 1f);
                drumsMix = new GainEnvelope(on ? 1f : 0f);
            }
            else
            {
                double soon = Soon;
                backingMix = backingMix.WithoutRampsAfter(soon).WithRamp(soon, MixFadeSeconds, on ? 0f : 1f);
                drumsMix = drumsMix.WithoutRampsAfter(soon).WithRamp(soon, MixFadeSeconds, on ? 1f : 0f);
            }
            ApplyEnvelopes();
        }

        /// <summary>멜로디 스템을 들리지 않게 합니다. 재생 위치와 열림 계산은 그대로 이어집니다.</summary>
        public void SetMelodyMuted(bool muted)
        {
            if (muted == melodyMuted) return;
            melodyMuted = muted;
            ApplyEnvelopes();
        }

        /// <summary>이동 1번: 멜로디 재생 시간을 barsPerMove 마디만큼 늘립니다 (상한 maxQueuedMoves).</summary>
        public void AddMove()
        {
            if (!started || cleared) return; // 음원을 불러오는 중이거나 클리어 후면 무시
            double now = Now;
            double soon = Soon;
            double perMove = song.barsPerMove * song.BarSeconds;
            double cap = song.maxQueuedMoves * perMove;

            if (resting && now < restEnd)
            {
                // 쉬는 동안 한 이동: 열림 시간은 쉼이 끝난 뒤부터 쓴다.
                creditEnd = queuedAfterRest ? System.Math.Min(creditEnd + perMove, restEnd + cap) : restEnd + perMove;
                queuedAfterRest = true;
                PlanAfterRest(now);
                return;
            }

            // 릴리즈가 이미 시작됐거나 곧 시작돼 취소할 수 없으면 '닫히는 중'으로 보고 다시 연다.
            bool releasing = melodyOpen && soon >= releaseAt;
            GainEnvelope env;
            double from;
            if (!melodyOpen || releasing)
            {
                attackAt = OpenTime();
                env = envelope.WithoutRampsAfter(soon).WithRamp(attackAt, song.attackSeconds, 1f);
                melodyOpen = true;
                creditEnd = attackAt + perMove;
                from = attackAt;
            }
            else
            {
                // 열려 있거나 열릴 예정: 예약된 어택은 두고, 이전 릴리즈만 지운다.
                from = System.Math.Max(soon, attackAt);
                env = envelope.WithoutRampsAfter(from);
                creditEnd = System.Math.Min(creditEnd + perMove, from + cap);
            }

            // 재생 시간이 끝나는 곳에서 가장 가까운 마디 경계에 릴리즈를 다시 예약한다.
            releaseAt = NearestBarBoundary(creditEnd, from + MinLead);
            SetMelody(env.WithRamp(releaseAt, song.releaseSeconds, 0f));
        }

        /// <summary>쉼표: 다음 마디 경계에서 멜로디를 짧게 닫고 restBars 마디 동안 유지합니다.</summary>
        public void BeginRest()
        {
            if (!started || cleared) return;
            double now = Now;
            double length = song.restBars * song.BarSeconds;
            if (resting && now < restEnd)
            {
                restEnd += length; // 쉼이 이어지면 길이만 늘린다
                if (queuedAfterRest) { creditEnd += length; PlanAfterRest(now); }
                return;
            }
            double soon = Soon;
            resting = true; queuedAfterRest = false;
            restStart = NextBarBoundary(soon);
            restEnd = restStart + length;
            // 쉼 시작 전까지는 지금 열림(예약된 어택 포함)이 이어지고, 쉼 시작 경계에서 닫는다. 남은 열림 시간은 쉼이 가져간다.
            releaseAt = System.Math.Min(melodyOpen ? releaseAt : restStart, restStart);
            var env = envelope.WithoutRampsAfter(System.Math.Max(soon, melodyOpen ? attackAt : soon));
            if (releaseAt >= restStart) env = env.WithRamp(restStart, song.restFadeSeconds, 0f);
            else env = env.WithRamp(releaseAt, song.releaseSeconds, 0f); // 쉼 전에 이미 닫히기로 했으면 그대로
            SetMelody(env);
        }

        void PlanAfterRest(double now)
        {
            // 쉼 시작의 닫힘(이미 예약됨)은 두고, 쉼 끝에서 다시 열고 재생 시간 끝 근처 경계에서 닫는다.
            var env = envelope.WithoutRampsAfter(System.Math.Max(now, restStart));
            attackAt = restEnd; // 쉼 끝은 마디 경계라 박 경계이기도 하다
            env = env.WithRamp(attackAt, song.attackSeconds, 1f);
            melodyOpen = true;
            releaseAt = NearestBarBoundary(creditEnd, restEnd + MinLead);
            SetMelody(env.WithRamp(releaseAt, song.releaseSeconds, 0f));
        }

        /// <summary>멜로디를 지금부터 releaseSeconds 동안 닫습니다 (되돌리기, 처음부터, 실패). 쉼도 끝냅니다.</summary>
        public void CloseMelody()
        {
            resting = queuedAfterRest = false;
            if (cleared || !started) return; // 클리어 중에는 CancelClear가 먼저 처리
            double soon = Soon;
            SetMelody(envelope.WithoutRampsAfter(soon).WithRamp(soon, song.releaseSeconds, 0f));
            releaseAt = soon;
        }

        // ---------------- 클리어 ----------------

        /// <summary>클리어: 멜로디를 열고 루프를 끈 채, clearTailBars번째 마디 경계부터 페이드아웃 후 멈춥니다.</summary>
        public void Clear()
        {
            if (!started) return;
            double soon = Soon;
            cleared = true; loopEnabled = false;
            resting = queuedAfterRest = false;
            melodyOpen = true; releaseAt = double.PositiveInfinity;
            attackAt = OpenTime();
            SetMelody(envelope.WithoutRampsAfter(soon).WithRamp(attackAt, song.attackSeconds, 1f));
            fadeAt = NextBarBoundary(soon) + (song.clearTailBars - 1) * song.BarSeconds;
            master = master.WithoutRampsAfter(soon).WithRamp(fadeAt, song.clearFadeSeconds, 0f);
            ApplyEnvelopes();
        }

        /// <summary>클리어를 취소합니다 (되돌리기, 처음부터). 루프를 다시 켜고 멜로디를 닫습니다. 이미 멈췄으면 처음부터 다시 재생합니다.</summary>
        public void CancelClear()
        {
            if (!cleared) return;
            cleared = false;
            if (!started || !IsPlaying && !hasPending && !wantStart)
            {
                Play();
                return;
            }
            double soon = Soon;
            loopEnabled = true;
            master = master.WithoutRampsAfter(soon).WithRamp(soon, RestoreSeconds, 1f);
            ApplyEnvelopes();
            CloseMelody();
        }

        // ---------------- 엔벨로프 ----------------

        void SetMelody(GainEnvelope next)
        {
            envelope = next;
            ApplyEnvelopes();
        }

        void ApplyEnvelopes()
        {
            for (int i = 0; i < gains.Length; i++)
            {
                if (gains[i] == null) continue;
                if (i < 2) gains[i].Envelope = backingMix;
                else if (i < 4) gains[i].Envelope = melodyMuted ? Silent : envelope;
                else gains[i].Envelope = drumsMix;
                gains[i].Master = master;
            }
        }

        void Update()
        {
            if (!ready) return;
            if (wantStart) TryStart();
            if (!started) return;
            double now = AudioSettings.dspTime;
            AdvanceSegment(now);
            PlanTransitions(now);

            if (resting && now >= restEnd) { resting = false; queuedAfterRest = false; }
            if (melodyOpen && !resting && now >= releaseAt + song.releaseSeconds) melodyOpen = false;
            if (cleared && now >= fadeAt + song.clearFadeSeconds && IsPlaying)
            {
                // 클리어 페이드가 끝났다. 소리만 멈추고 클리어 상태는 유지한다 (되돌리면 다시 재생).
                hasPending = false; request = default;
                StopSources();
            }

            // 오디오 스레드가 아직 읽고 있을 수 있는 구간은 남기고 정리한다.
            var prunedMelody = envelope.Pruned(now - 0.5);
            var prunedMaster = master.Pruned(now - 0.5);
            var prunedBacking = backingMix.Pruned(now - 0.5);
            var prunedDrums = drumsMix.Pruned(now - 0.5);
            if (prunedMelody != envelope || prunedMaster != master || prunedBacking != backingMix || prunedDrums != drumsMix)
            {
                envelope = prunedMelody; master = prunedMaster; backingMix = prunedBacking; drumsMix = prunedDrums;
                ApplyEnvelopes();
            }
        }

        void OnDisable() { StopAll(); }
    }
}
