using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 악기 층 모드 재생 (docs/sound-design.md "악기 층 모드").
    ///  - 모든 스템을 같은 dspTime에 PlayScheduled로 시작하고 계속 반복합니다. 멈추지 않습니다.
    ///  - 시작 구간 (곡 에셋 Lead In Bars): 반복 시작 마디보다 그만큼 앞에서 처음 한 번만 재생. 그동안 카운트다운(IntroCountdown)과 입력 잠금,
    ///    반복 시작 마디 첫 박에서 잠금 해제.
    ///  - 반복: 반복 시작 ~ 반복 끝 마디. 스템마다 소스 2개를 번갈아 써서 이음매에서 다음 소스를 반복 시작 위치부터 예약하고 짧게 겹쳐 바꿉니다
    ///    (Loop Seam Lead Seconds만큼 박보다 앞에서 바꿈. 격자는 그대로).
    ///  - 볼륨: 스템마다 StemGain. Envelope = 켜짐/꺼짐(두 소스 같은 값), Master = 이음매 크로스페이드.
    ///  - Enable: 지금(+ 오디오 지연) 뒤 첫 마디 첫 박부터 Fade In Bars마디 동안 1로. 이미 켜진 스템은 그대로.
    ///  - 경로 이탈 효과(먹먹해짐·끊김·불협화음)는 쓰지 않습니다.
    /// </summary>
    public sealed class LayerSongPlayer : MonoBehaviour, ICountdownSource
    {
        const double StartDelay = 0.3;      // 첫 예약 여유 (초)
        const double ScheduleAhead = 2.0;   // 이음매를 이만큼 앞서 예약 (초)
        const double MinLead = 0.02;

        sealed class Layer
        {
            public LayerSong.Stem stem;
            public readonly AudioSource[] sources = new AudioSource[2];
            public readonly StemGain[] gains = new StemGain[2];
            public GainEnvelope env;  // 켜짐/꺼짐 (두 소스 같은 값)
            public bool on;           // 켜짐(켜지는 중 포함)
        }

        LayerSong song;
        readonly List<Layer> layers = new List<Layer>();
        AudioSource sfxSource;
        double audioLead = MinLead;
        double beat, bar, fileSeconds;
        double startPos, unlockPos, loopStartPos, loopEndPos, seamLead, crossfade;   // 음원 위치(초). startPos가 음수면 그만큼 무음 뒤 시작
        double origin = double.NaN;   // startPos가 울리는 dspTime
        int active;                   // 지금 울리는 소스 번호 (0, 1)
        int seamIndex;                // 다음 이음매 번호 (0 = 첫 바퀴 끝)
        bool seamScheduled;
        bool loading, failed;

        public LayerSong Song { get { return song; } }
        public bool Ready { get { return !failed && !double.IsNaN(origin); } }
        /// <summary>박 격자를 쓸 수 있는지 (재생 예약됨)</summary>
        public bool GridReady { get { return Ready && !Free; } }   // 템포 고정 아님: 박 격자 없음
        public double BeatSeconds { get { return Free ? song.countdownBeatSeconds : beat; } }
        bool Free { get { return song != null && song.freeTempo; } }
        bool HasLeadIn { get { return song != null && song.HasLeadIn; } }
        double FirstLap { get { return loopEndPos - startPos; } }
        double LoopLength { get { return loopEndPos - loopStartPos; } }
        /// <summary>시작 구간이 끝나 입력 잠금이 풀리는 dspTime (시작 구간이 없으면 시작 시각)</summary>
        public double UnlockAt { get { return origin + (unlockPos - startPos); } }

        /// <summary>시작 구간(카운트다운) 동안 true: 이동·아이템·R·완주를 받지 않는다. 음원 문제로 시작하지 못하면 false</summary>
        public bool InputLocked
        {
            get
            {
                if (failed || !HasLeadIn) return false;
                return double.IsNaN(origin) || AudioSettings.dspTime < UnlockAt;
            }
        }

        public bool Init(LayerSong layerSong)
        {
            song = layerSong;
            failed = true;
            if (song == null || !song.IsPlayable)
            {
                Debug.LogWarning("LayerSongPlayer: 곡(LayerSong)이 비어 있거나 스템의 이름·음원 칸이 비어 있습니다.", song);
                return false;
            }
            beat = song.BeatSeconds;
            bar = song.BarSeconds;
            // 길이가 다른 스템이 있으면 모두 함께 쓸 수 있는 길이(가장 짧은 스템, Start Offset 반영) 안에서만 재생·반복
            fileSeconds = song.UsableSeconds;
            song.Region(fileSeconds, out startPos, out unlockPos, out loopStartPos, out loopEndPos);
            crossfade = song.loopCrossfadeSeconds;
            seamLead = song.freeTempo ? 0.0 : Math.Min(song.loopSeamLeadSeconds, Math.Max(0.0, loopStartPos - crossfade));   // 템포 고정 아님: 반복 위치가 이미 이음매
            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            audioLead = Math.Max(MinLead, bufferLength * (double)Math.Max(1, bufferCount) / outputRate);

            for (int i = 0; i < song.stems.Count; i++)
            {
                var stem = song.stems[i];
                double len = stem.clip.samples / (double)stem.clip.frequency - stem.startOffsetSeconds;
                if (len - fileSeconds > 0.001)
                    Debug.Log("[악기 층] 스템 '" + stem.name + "' 길이 " + len.ToString("F3") + "초 중 " + fileSeconds.ToString("F3") +
                        "초까지만 씀 (가장 짧은 스템에 맞춤. 위치로 맞추므로 어긋나지 않음)", song);
                var l = new Layer { stem = stem, on = stem.audibleAtStart };
                l.env = new GainEnvelope(l.on ? 1f : 0f);
                for (int k = 0; k < 2; k++)
                {
                    var s = CreateSource("Stem_" + stem.name + (k == 0 ? "_A" : "_B"), stem.group);
                    s.clip = stem.clip;
                    s.loop = false;   // 반복은 이음매에서 소스를 바꿔 직접 한다
                    s.volume = stem.volume;
                    l.sources[k] = s;
                    l.gains[k] = s.gameObject.AddComponent<StemGain>();
                    l.gains[k].Envelope = l.env;
                    l.gains[k].Master = new GainEnvelope(k == 0 ? 1f : 0f);
                }
                layers.Add(l);
                stem.clip.LoadAudioData();
            }
            sfxSource = CreateSource("CheckpointSfx", null);
            if (song.checkpointSfx != null) song.checkpointSfx.LoadAudioData();
            failed = false;
            loading = true;
            return true;
        }

        AudioSource CreateSource(string name, UnityEngine.Audio.AudioMixerGroup group)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = false; s.spatialBlend = 0f; s.pitch = 1f; s.volume = 1f;
            s.priority = 0; s.dopplerLevel = 0f;
            s.outputAudioMixerGroup = group;
            return s;
        }

        static int SampleAt(AudioClip clip, double seconds)
        {
            return Mathf.Clamp((int)Math.Round(seconds * clip.frequency), 0, Math.Max(0, clip.samples - 1));
        }

        void Update()
        {
            if (loading) { TryStart(); return; }
            if (!Ready) return;
            double now = AudioSettings.dspTime;
            double splice = SeamTime(seamIndex) - seamLead;
            // 다음 이음매: 앞서 예약해 둔다
            if (!seamScheduled && splice - now < ScheduleAhead) ScheduleSeam(splice, now);
            // 이음매가 지나면 다음 이음매로
            if (seamScheduled && now > splice + crossfade + 0.05)
            {
                active = 1 - active;
                seamIndex++;
                seamScheduled = false;
            }
        }

        void TryStart()
        {
            foreach (var l in layers)
            {
                var state = l.stem.clip.loadState;
                if (state == AudioDataLoadState.Failed)
                {
                    loading = false; failed = true;
                    Debug.LogWarning("LayerSongPlayer: 스템 '" + l.stem.name + "' 음원을 불러오지 못했습니다.", song);
                    return;
                }
                // Streaming 음원은 재생하면서 읽으므로 기다리지 않는다
                if (state != AudioDataLoadState.Loaded && l.stem.clip.loadType != AudioClipLoadType.Streaming) return;
            }
            loading = false;
            // 메인 음악이 줄어드는 중이면 다 줄어든 뒤에 시작 (겹치지 않게)
            origin = Math.Max(AudioSettings.dspTime + StartDelay, MenuAudio.QuietAtDsp);
            foreach (var l in layers)
            {
                var s = l.sources[0];
                // 시작 위치가 파일 처음보다 앞이면(템포 고정 아님, 또는 Start Offset이 음수) 그만큼 늦게 0초부터
                double filePos = startPos + l.stem.startOffsetSeconds;
                s.timeSamples = SampleAt(s.clip, Math.Max(0.0, filePos));
                s.PlayScheduled(origin + Math.Max(0.0, -filePos));
            }
            active = 0; seamIndex = 0; seamScheduled = false;
            if (Free)
            {
                Debug.Log("[악기 층] " + song.name + ": 스템 " + layers.Count + "개, 템포 고정 아님. 재생 시작 " + startPos.ToString("F3") + "초" +
                    (startPos < 0 ? " (" + (-startPos).ToString("F3") + "초 무음 뒤 0초부터)" : "") +
                    (HasLeadIn ? ", 잠금 해제 " + unlockPos.ToString("F3") + "초, 카운트다운 " + song.countdownBeats + "박 × " + song.countdownBeatSeconds.ToString("0.###") + "초" : "") +
                    ", 반복 " + loopStartPos.ToString("F3") + "~" + loopEndPos.ToString("F3") + "초 (" + LoopLength.ToString("F3") + "초). 처음 들림: " + OnNames());
                return;
            }
            Debug.Log("[악기 층] " + song.name + ": 스템 " + layers.Count + "개, BPM " + song.bpm + ", " + song.beatsPerBar + "박자. 재생 시작 " +
                startPos.ToString("F3") + "초" + (HasLeadIn ? " (시작 구간 " + song.leadInBars + "마디, 잠금 해제 " + loopStartPos.ToString("F3") + "초)" : "") +
                ", 반복 " + loopStartPos.ToString("F3") + "~" + loopEndPos.ToString("F3") + "초 (" + (LoopLength / bar).ToString("0.##") + "마디)" +
                (seamLead > 0 ? ", 이음매 " + seamLead.ToString("0.###") + "초 앞" : "") + ". 처음 들림: " + OnNames());
        }

        /// <summary>k번째 이음매(반복 끝에 닿는 박)의 dspTime</summary>
        double SeamTime(int k) { return origin + FirstLap + k * LoopLength; }

        void ScheduleSeam(double splice, double now)
        {
            int next = 1 - active;
            foreach (var l in layers)
            {
                var a = l.sources[active];
                var b = l.sources[next];
                b.Stop();
                b.timeSamples = SampleAt(b.clip, loopStartPos - seamLead + l.stem.startOffsetSeconds);
                b.PlayScheduled(splice);
                l.gains[next].Envelope = l.env;
                l.gains[next].Master = new GainEnvelope(0f).WithRamp(splice, crossfade, 1f);
                l.gains[active].Master = l.gains[active].Master.Pruned(now).WithRamp(splice, crossfade, 0f);
                a.SetScheduledEndTime(splice + crossfade + 0.02);
            }
            seamScheduled = true;
        }

        // ---------------- 박자 격자 (음원 위치 기준) ----------------

        /// <summary>dspTime t에 울리는 음원 위치(초). 시작 전이면 시작 위치보다 앞(음수 쪽)</summary>
        double SongPos(double t)
        {
            double d = t - origin;
            if (d < FirstLap) return startPos + d;
            double lap = d - FirstLap;
            return loopStartPos + (lap - Math.Floor(lap / LoopLength) * LoopLength);
        }

        /// <summary>after 이후(같은 시각 포함) 처음 오는 step초 간격 경계 (음원 위치 기준. 반복 끝에 닿으면 그 이음매)</summary>
        double NextBoundary(double after, double step)
        {
            if (double.IsNaN(origin)) return after;
            double fb = song.firstBeatSeconds;
            double pos = SongPos(after);
            double b = fb + Math.Ceiling((pos - fb) / step - 1e-6) * step;
            if (b > loopEndPos - 1e-4) b = loopEndPos;   // 반복 시작 마디 첫 박 = 경계
            return after + (b - pos);
        }

        /// <summary>첫 박부터 지난 step 수 (시작 전이거나 첫 박 전이면 false)</summary>
        bool UnitsSince(double step, out double units)
        {
            units = 0;
            if (double.IsNaN(origin)) return false;
            double now = AudioSettings.dspTime;
            if (now < origin) return false;
            double local = SongPos(now) - song.firstBeatSeconds;
            if (local < 0) return false;
            units = local / step;
            return true;
        }

        /// <summary>after 이후 처음 오는 박 분할 경계 (divisions: 1 박, 2 8분음표, 4 16분음표). 이동 연출용</summary>
        public double GridTime(double after, int divisions) { return Free ? after : NextBoundary(after, beat / Math.Max(1, divisions)); }

        /// <summary>박마다 1에서 0으로 줄어드는 값 (화면 박동)</summary>
        public float Pulse
        {
            get
            {
                double u;
                if (Free || !UnitsSince(beat, out u)) return 0f;   // 템포 고정 아님: 박 표시 없음
                return Mathf.Pow(1f - (float)(u - Math.Floor(u)), 3f);
            }
        }

        /// <summary>마디 첫 박에서만 1에서 0으로 줄어드는 값 (박자 가이드 강조)</summary>
        public float AccentPulse
        {
            get
            {
                double u;
                if (Free || !UnitsSince(beat, out u)) return 0f;
                int per = Math.Max(1, song.beatsPerBar);
                double within = u - Math.Floor(u / per) * per;
                return within < 1.0 ? Mathf.Pow(1f - (float)within, 3f) : 0f;
            }
        }

        /// <summary>시작 구간 끝 카운트다운 숫자 (countdownBeats … 1, 아니면 0). phase = 그 박의 진행 (0 = 박 시작)</summary>
        public int CountdownNumber(out float phase)
        {
            phase = 0f;
            if (!HasLeadIn || !Ready || song.countdownBeats <= 0) return 0;
            double now = AudioSettings.dspTime;
            if (now < origin) return 0;
            double cb = song.CountdownBeat;
            double remaining = (UnlockAt - now) / cb;
            if (remaining <= 0) return 0;
            int n = (int)Math.Ceiling(remaining - 1e-9);
            if (n > song.countdownBeats) return 0;
            phase = Mathf.Clamp01((float)(n - remaining));
            return n;
        }

        // ---------------- 스템 켜고 끄기 ----------------

        /// <summary>스템을 켜고 끄기 시작할 시각: 다음 마디 첫 박 (지금 + 오디오 지연 이후). 템포 고정 아님이면 바로</summary>
        double NextBar() { double t = AudioSettings.dspTime + audioLead; return Free ? t : NextBoundary(t, bar); }
        double FadeIn { get { return Free ? song.freeFadeInSeconds : song.fadeInBars * bar; } }
        double FadeOut { get { return Free ? song.freeFadeOutSeconds : song.fadeOutBars * bar; } }

        /// <summary>이름의 스템을 다음 마디 첫 박부터 페이드인. 이미 켜졌으면 그대로. 이름이 없으면 경고</summary>
        public void Enable(IEnumerable<string> names)
        {
            if (names == null || failed) return;
            double at = NextBar();
            foreach (var n in names)
            {
                int i = song.IndexOf(n);
                if (i < 0) { Debug.LogWarning("LayerSongPlayer: 스템 '" + n + "'이 곡 '" + song.name + "'에 없습니다 (체크포인트의 Stems 칸 확인).", song); continue; }
                SetOn(layers[i], true, at, FadeIn);
            }
        }

        /// <summary>모든 스템을 다음 마디 첫 박부터 켬 (완주)</summary>
        public void EnableAll()
        {
            if (failed) return;
            double at = NextBar();
            foreach (var l in layers) SetOn(l, true, at, FadeIn);
        }

        /// <summary>처음 상태로: Audible At Start가 아닌 스템을 다음 마디 첫 박부터 줄임 (처음부터 다시 하기). 재생은 계속</summary>
        public void ResetToInitial()
        {
            if (failed) return;
            double at = NextBar();
            foreach (var l in layers) SetOn(l, l.stem.audibleAtStart, at, l.stem.audibleAtStart ? FadeIn : FadeOut);
        }

        void SetOn(Layer l, bool on, double at, double seconds)
        {
            if (l.on == on) return;
            l.on = on;
            double now = AudioSettings.dspTime;
            // 아직 시작 전(첫 예약 전)이면 처음 볼륨을 바로 바꾼다
            if (double.IsNaN(origin) || at <= origin) l.env = new GainEnvelope(on ? 1f : 0f);
            else l.env = l.env.Pruned(now).WithRamp(at, seconds, on ? 1f : 0f);
            l.gains[0].Envelope = l.env;
            l.gains[1].Envelope = l.env;
        }

        /// <summary>체크포인트 효과음 (clip이 비면 곡의 기본 효과음, 그것도 비면 소리 없음)</summary>
        public void PlayCheckpointSfx(AudioClip clip, float volume, UnityEngine.Audio.AudioMixerGroup fallbackGroup)
        {
            if (sfxSource == null) return;
            if (clip == null) { clip = song.checkpointSfx; volume = song.checkpointSfxVolume; }
            if (clip == null) return;
            sfxSource.outputAudioMixerGroup = song.sfxGroup != null ? song.sfxGroup : fallbackGroup;
            sfxSource.PlayOneShot(clip, volume);
        }

        string OnNames()
        {
            var names = new List<string>();
            foreach (var l in layers) if (l.on) names.Add(l.stem.name);
            return names.Count == 0 ? "없음" : string.Join(", ", names);
        }

        public string StatusText()
        {
            var parts = new List<string>();
            foreach (var l in layers) parts.Add(l.stem.name + (l.on ? " ●" : " ○"));
            string state = failed ? "  ※ 음원 문제로 소리 없음" : double.IsNaN(origin) ? "  (불러오는 중)" : "";
            string region = Free
                ? "  ·  템포 고정 아님, 반복 " + loopStartPos.ToString("0.###") + "~" + loopEndPos.ToString("0.###") + "초"
                : "  ·  반복 " + (song.loopStartBar <= 1 ? "처음" : song.loopStartBar + "마디") + "~" + (song.loopEndBar > 0 ? song.loopEndBar + "마디" : "끝");
            return "악기 층: " + song.name + "  ·  " + string.Join("  ", parts) + region + state;
        }

        void OnDestroy()
        {
            foreach (var l in layers)
                foreach (var s in l.sources) if (s != null) s.Stop();
        }
    }
}
