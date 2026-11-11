using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 스템 방식 음악 재생 (docs/sound-design.md "방식 A").
    ///
    /// - 반주·멜로디 두 스템을 같은 dspTime에 동시에 시작하고, 항상 같은 위치를 재생합니다.
    ///   AudioSource.pitch는 쓰지 않습니다. 멜로디는 MelodyGain 엔벨로프로 볼륨만 바꿉니다.
    /// - 스템마다 AudioSource 2개를 번갈아 씁니다. 위치를 옮길 때(루프 끝 → 루프 시작)는
    ///   지금 소스를 그 시각에 멈추고(SetScheduledEndTime), 다른 소스를 새 위치에서 같은 시각에 시작해(PlayScheduled)
    ///   끊김 없이 이어 붙입니다. 두 스템 모두 같은 시각을 씁니다.
    /// - 전환은 실제 시각보다 Lookahead만큼 앞서 예약합니다. 그 전까지는 계획만 하므로 취소할 수 있습니다.
    /// - 곡 위치는 "마지막 전환의 dspTime과 그때의 샘플 위치"에서 흐른 시간으로 계산합니다.
    /// </summary>
    public sealed class StemMusicPlayer : MonoBehaviour
    {
        const double StartDelay = 0.15;   // 처음 시작할 때 두 스템을 함께 예약하는 여유
        const double Lookahead = 1.0;     // 전환을 실제로 예약하는 시점 (전환 시각 기준 몇 초 전)
        const double MinLead = 0.02;      // 이보다 촉박하면 예약하지 않고 다음 마디 경계로 미룸

        StemSong song;
        readonly AudioSource[] backing = new AudioSource[2];
        readonly AudioSource[] melody = new AudioSource[2];
        readonly MelodyGain[] gains = new MelodyGain[2];
        int current;
        int rate;

        bool ready, started;
        // 지금 재생 중인 구간: segDsp 시각에 segSample 위치에서 시작
        double segDsp;
        int segSample;
        // 예약이 끝난(취소할 수 없는) 전환
        bool hasPending;
        double pendingDsp;
        int pendingSample;
        bool loopEnabled = true;

        // 멜로디 열림
        GainEnvelope envelope = new GainEnvelope(0f);
        bool melodyOpen;
        double creditEnd, releaseAt;

        public StemSong Song { get { return song; } }
        public bool IsReady { get { return ready; } }
        public bool IsPlaying { get { return started && (backing[0].isPlaying || backing[1].isPlaying); } }
        public bool LoopEnabled { get { return loopEnabled; } set { loopEnabled = value; } }
        public int LoopCount { get; private set; }
        public bool MelodyOpen { get { return melodyOpen; } }
        /// <summary>멜로디가 닫히기 시작하는(릴리즈가 시작되는) 마디 경계의 dspTime. 닫혀 있으면 음수</summary>
        public double ReleaseAt { get { return melodyOpen ? releaseAt : -1.0; } }
        public float MelodyGainNow { get { return envelope.Evaluate(AudioSettings.dspTime); } }

        public int PositionSamples { get { return PositionAt(AudioSettings.dspTime); } }
        public double PositionSeconds { get { return PositionSamples / (double)rate; } }
        public int CurrentBar { get { return song.BarAtSample(PositionSamples); } }

        public bool Init(StemSong stemSong)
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
            for (int i = 0; i < 2; i++)
            {
                backing[i] = CreateSource("Backing" + (i == 0 ? "A" : "B"), song.backing);
                melody[i] = CreateSource("Melody" + (i == 0 ? "A" : "B"), song.melody);
                gains[i] = melody[i].gameObject.AddComponent<MelodyGain>();
                gains[i].Envelope = envelope;
            }
            // Preload Audio Data를 켜 두었더라도 확실히 불러온 뒤 시작한다.
            song.backing.LoadAudioData();
            song.melody.LoadAudioData();
            ready = true;
            return true;
        }

        AudioSource CreateSource(string name, AudioClip clip)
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
            return source;
        }

        bool ClipsLoaded
        {
            get { return song.backing.loadState == AudioDataLoadState.Loaded && song.melody.loadState == AudioDataLoadState.Loaded; }
        }

        /// <summary>곡을 startBar부터 두 스템 동시에 시작합니다. 불러오기가 끝나지 않았으면 끝난 뒤 시작합니다.</summary>
        public void Play()
        {
            if (!ready) return;
            StopAll();
            wantStart = true;
            TryStart();
        }
        bool wantStart;

        void TryStart()
        {
            if (!wantStart || !ClipsLoaded) return;
            wantStart = false;
            current = 0;
            segDsp = AudioSettings.dspTime + StartDelay;
            segSample = Mathf.Clamp(song.BarStartSample(song.startBar), 0, song.TotalSamples - 1);
            backing[0].timeSamples = segSample; melody[0].timeSamples = segSample;
            backing[0].PlayScheduled(segDsp); melody[0].PlayScheduled(segDsp);
            hasPending = false;
            started = true;
            LoopCount = 0;
        }

        public void StopAll()
        {
            wantStart = false;
            started = hasPending = false;
            for (int i = 0; i < 2; i++)
            {
                if (backing[i] != null) backing[i].Stop();
                if (melody[i] != null) melody[i].Stop();
            }
            melodyOpen = false;
            SetEnvelope(new GainEnvelope(0f));
        }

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

        // ---------------- 전환 (루프) ----------------

        bool NextTransition(out double dsp, out int target)
        {
            dsp = 0; target = 0;
            int loopEnd = song.LoopEndSample;
            if (loopEnabled && segSample < loopEnd)
            {
                dsp = segDsp + (loopEnd - segSample) / (double)rate;
                target = song.LoopStartSample;
                return true;
            }
            return false;
        }

        void PlanTransitions(double now)
        {
            if (hasPending) return;
            double dsp; int target;
            if (!NextTransition(out dsp, out target) || dsp - now > Lookahead) return;
            if (dsp - now < MinLead)
            {
                // 프레임이 크게 밀려 루프 끝을 놓쳤다. 곡은 조금 더 진행되고 다음 마디 경계에서 이어진다.
                dsp = NextBarBoundary(now + MinLead);
                Debug.LogWarning("StemMusicPlayer: 전환 예약이 늦어 다음 마디 경계로 미뤘습니다.");
            }
            Commit(dsp, target);
        }

        void Commit(double dsp, int target)
        {
            int next = 1 - current;
            target = Mathf.Clamp(target, 0, song.TotalSamples - 1);
            Schedule(backing[current], backing[next], dsp, target);
            Schedule(melody[current], melody[next], dsp, target);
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
            LoopCount++;
        }

        // ---------------- 멜로디 열림 ----------------

        /// <summary>이동 1번: 멜로디 재생 시간을 barsPerMove 마디만큼 늘립니다 (상한 maxQueuedMoves).</summary>
        public void AddMove()
        {
            if (!started) return; // 음원을 불러오는 중이면 무시
            double now = AudioSettings.dspTime;
            double startFrom = System.Math.Max(now, segDsp);
            double perMove = song.barsPerMove * song.BarSeconds;
            bool releasing = melodyOpen && startFrom >= releaseAt;
            if (!melodyOpen || releasing)
            {
                // 닫혀 있거나 닫히는 중이면 지금부터 다시 연다.
                SetEnvelope(envelope.WithRamp(startFrom, song.attackSeconds, 1f));
                melodyOpen = true;
                creditEnd = startFrom + perMove;
            }
            else
            {
                creditEnd = System.Math.Min(creditEnd + perMove, startFrom + song.maxQueuedMoves * perMove);
            }
            ScheduleRelease(startFrom);
        }

        /// <summary>멜로디를 지금부터 releaseSeconds 동안 닫습니다 (되돌리기·처음부터).</summary>
        public void CloseMelody()
        {
            if (!melodyOpen) return;
            double now = AudioSettings.dspTime;
            if (releaseAt > now) SetEnvelope(envelope.WithRamp(now, song.releaseSeconds, 0f));
            releaseAt = now;
        }

        void ScheduleRelease(double now)
        {
            // 재생 시간이 끝나는 시각에서 가장 가까운 마디 경계. 이미 지났거나 너무 촉박하면 다음 경계.
            // 위치 이동은 마디 경계에서 마디 시작으로만 일어나므로 마디 간격은 루프를 지나도 그대로 이어진다.
            double bar = song.BarSeconds;
            double reference = NextBarBoundary(now);
            double k = System.Math.Round((creditEnd - reference) / bar);
            double at = reference + System.Math.Max(0.0, k) * bar;
            if (at < now + MinLead) at += bar;
            releaseAt = at;
            // 이전에 예약해 둔 릴리즈를 지우고 새 시각에 다시 예약한다. (now에 시작한 어택은 유지)
            SetEnvelope(envelope.WithoutRampsAfter(now).WithRamp(releaseAt, song.releaseSeconds, 0f));
        }

        void SetEnvelope(GainEnvelope next)
        {
            envelope = next;
            for (int i = 0; i < 2; i++) if (gains[i] != null) gains[i].Envelope = next;
        }

        void Update()
        {
            if (!ready) return;
            if (wantStart) TryStart();
            if (!started) return;
            double now = AudioSettings.dspTime;
            AdvanceSegment(now);
            PlanTransitions(now);
            if (melodyOpen && now >= releaseAt + song.releaseSeconds) melodyOpen = false;
            // 오디오 스레드가 아직 읽고 있을 수 있는 구간은 남기고 정리한다.
            var pruned = envelope.Pruned(now - 0.5);
            if (pruned != envelope) SetEnvelope(pruned);
        }

        void OnDisable() { StopAll(); }
    }
}
