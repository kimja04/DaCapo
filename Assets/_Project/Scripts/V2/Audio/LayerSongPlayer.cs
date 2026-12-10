using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 악기 층 모드 재생 (docs/sound-design.md "악기 층 모드").
    ///  - 모든 스템을 같은 dspTime에 PlayScheduled로 시작하고 AudioSource.loop로 계속 반복합니다. 멈추지 않습니다.
    ///  - 볼륨은 스템마다 StemGain(샘플 단위 엔벨로프). 처음엔 Audible At Start인 스템만 1, 나머지는 0.
    ///  - Enable: 지금(+ 오디오 지연) 뒤 첫 마디 첫 박부터 Fade In Bars마디 동안 1로. 이미 켜진 스템은 그대로.
    ///  - 마디·박 격자는 반복 구간(파일 길이) 안에서 셉니다. 파일 길이가 마디로 딱 안 떨어져도 반복이 시작될 때 격자가 다시 맞춰집니다.
    ///  - 경로 이탈 효과(먹먹해짐·끊김·불협화음)는 쓰지 않습니다.
    /// </summary>
    public sealed class LayerSongPlayer : MonoBehaviour
    {
        const double StartDelay = 0.3;   // 첫 예약 여유 (초)
        const double MinLead = 0.02;

        sealed class Layer
        {
            public LayerSong.Stem stem;
            public AudioSource source;
            public StemGain gain;
            public GainEnvelope env;
            public bool on;          // 켜짐(켜지는 중 포함)
        }

        LayerSong song;
        readonly List<Layer> layers = new List<Layer>();
        AudioSource sfxSource;
        double audioLead = MinLead;
        double beat, bar, loopLength;
        double origin = double.NaN;   // 스템 0초가 울리는 dspTime
        bool loading, failed;

        public LayerSong Song { get { return song; } }
        public bool Ready { get { return !failed && !double.IsNaN(origin); } }
        /// <summary>박 격자를 쓸 수 있는지 (재생 예약됨)</summary>
        public bool GridReady { get { return Ready; } }
        public double BeatSeconds { get { return beat; } }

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
            var first = song.stems[0].clip;
            loopLength = first.samples / (double)first.frequency;
            int bufferLength, bufferCount;
            AudioSettings.GetDSPBufferSize(out bufferLength, out bufferCount);
            int outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            audioLead = Math.Max(MinLead, bufferLength * (double)Math.Max(1, bufferCount) / outputRate);

            for (int i = 0; i < song.stems.Count; i++)
            {
                var stem = song.stems[i];
                double len = stem.clip.samples / (double)stem.clip.frequency;
                if (Math.Abs(len - loopLength) > 0.001)
                    Debug.LogWarning("LayerSongPlayer: 스템 '" + stem.name + "' 길이(" + len.ToString("F3") + "초)가 첫 스템(" + loopLength.ToString("F3") +
                        "초)과 달라 반복할수록 어긋납니다. 같은 길이로 다시 뽑으세요.", song);
                var l = new Layer { stem = stem, source = CreateSource("Stem_" + stem.name, stem.group) };
                l.source.clip = stem.clip;
                l.source.loop = true;
                l.source.volume = stem.volume;
                l.gain = l.source.gameObject.AddComponent<StemGain>();
                l.on = stem.audibleAtStart;
                l.env = new GainEnvelope(l.on ? 1f : 0f);
                l.gain.Envelope = l.env;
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

        void Update()
        {
            if (!loading) return;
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
                l.source.timeSamples = 0;
                l.source.PlayScheduled(origin);
            }
            Debug.Log("[악기 층] " + song.name + ": 스템 " + layers.Count + "개, BPM " + song.bpm + ", " + song.beatsPerBar + "박자, 반복 " +
                loopLength.ToString("F3") + "초 (" + ((loopLength - song.firstBeatSeconds) / bar).ToString("0.##") + "마디). 처음 들림: " + OnNames());
        }

        // ---------------- 박자 격자 (반복 구간 안에서) ----------------

        /// <summary>after 이후(같은 시각 포함) 처음 오는 step초 간격 경계. 반복 구간마다 첫 박부터 다시 셈</summary>
        double NextBoundary(double after, double step)
        {
            if (double.IsNaN(origin)) return after;
            double fb = song.firstBeatSeconds;
            double t = after - origin;
            if (t <= fb) return origin + fb;
            double n = Math.Floor(t / loopLength);
            double local = t - n * loopLength;
            double k = Math.Ceiling((local - fb) / step - 1e-6);
            if (k < 0) k = 0;
            double b = fb + k * step;
            if (b > loopLength - 1e-4) return origin + (n + 1) * loopLength + fb;
            return origin + n * loopLength + b;
        }

        /// <summary>반복 구간 첫 박부터 지난 step 수 (첫 박 전이면 false)</summary>
        bool UnitsSince(double step, out double units)
        {
            units = 0;
            if (double.IsNaN(origin)) return false;
            double t = AudioSettings.dspTime - origin;
            if (t < 0) return false;
            double local = t - Math.Floor(t / loopLength) * loopLength - song.firstBeatSeconds;
            if (local < 0) return false;
            units = local / step;
            return true;
        }

        /// <summary>after 이후 처음 오는 박 분할 경계 (divisions: 1 박, 2 8분음표, 4 16분음표). 이동 연출용</summary>
        public double GridTime(double after, int divisions) { return NextBoundary(after, beat / Math.Max(1, divisions)); }

        /// <summary>박마다 1에서 0으로 줄어드는 값 (화면 박동)</summary>
        public float Pulse
        {
            get
            {
                double u;
                if (!UnitsSince(beat, out u)) return 0f;
                return Mathf.Pow(1f - (float)(u - Math.Floor(u)), 3f);
            }
        }

        /// <summary>마디 첫 박에서만 1에서 0으로 줄어드는 값 (박자 가이드 강조)</summary>
        public float AccentPulse
        {
            get
            {
                double u;
                if (!UnitsSince(beat, out u)) return 0f;
                int per = Math.Max(1, song.beatsPerBar);
                double within = u - Math.Floor(u / per) * per;
                return within < 1.0 ? Mathf.Pow(1f - (float)within, 3f) : 0f;
            }
        }

        // ---------------- 스템 켜고 끄기 ----------------

        /// <summary>다음 마디 첫 박 (지금 + 오디오 지연 이후)</summary>
        double NextBar() { return NextBoundary(AudioSettings.dspTime + audioLead, bar); }

        /// <summary>이름의 스템을 다음 마디 첫 박부터 페이드인. 이미 켜졌으면 그대로. 이름이 없으면 경고</summary>
        public void Enable(IEnumerable<string> names)
        {
            if (names == null || failed) return;
            double at = NextBar();
            foreach (var n in names)
            {
                int i = song.IndexOf(n);
                if (i < 0) { Debug.LogWarning("LayerSongPlayer: 스템 '" + n + "'이 곡 '" + song.name + "'에 없습니다 (체크포인트의 Stems 칸 확인).", song); continue; }
                SetOn(layers[i], true, at, song.fadeInBars * bar);
            }
        }

        /// <summary>모든 스템을 다음 마디 첫 박부터 켬 (완주)</summary>
        public void EnableAll()
        {
            if (failed) return;
            double at = NextBar();
            foreach (var l in layers) SetOn(l, true, at, song.fadeInBars * bar);
        }

        /// <summary>처음 상태로: Audible At Start가 아닌 스템을 다음 마디 첫 박부터 줄임 (처음부터 다시 하기). 재생은 계속</summary>
        public void ResetToInitial()
        {
            if (failed) return;
            double at = NextBar();
            foreach (var l in layers) SetOn(l, l.stem.audibleAtStart, at, (l.stem.audibleAtStart ? song.fadeInBars : song.fadeOutBars) * bar);
        }

        void SetOn(Layer l, bool on, double at, double seconds)
        {
            if (l.on == on) return;
            l.on = on;
            double now = AudioSettings.dspTime;
            // 아직 시작 전(첫 예약 전)이면 처음 볼륨을 바로 바꾼다
            if (double.IsNaN(origin) || at <= origin) { l.env = new GainEnvelope(on ? 1f : 0f); l.gain.Envelope = l.env; return; }
            l.env = l.env.Pruned(now).WithRamp(at, seconds, on ? 1f : 0f);
            l.gain.Envelope = l.env;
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
            return "악기 층: " + song.name + "  ·  " + string.Join("  ", parts) + state;
        }

        void OnDestroy()
        {
            foreach (var l in layers) if (l.source != null) l.source.Stop();
        }
    }
}
