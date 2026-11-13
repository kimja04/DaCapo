using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Dacapo
{
    /// <summary>
    /// 칸별 코드 재생 (docs/sound-design.md "칸별 코드 테스트").
    ///
    /// - 이동하면 도착한 칸의 코드를 울립니다. 울리는 시점은 이동 즉시 / 다음 박 / 다음 마디 중에서 고릅니다.
    /// - 새 코드가 시작하는 시각에 이전 코드를 fadeSeconds 동안 줄입니다. 그 시간만큼 두 코드가 겹칩니다.
    /// - 아직 울리기 전인 예약 코드는, 같거나 더 이른 시각의 새 코드가 들어오면 취소됩니다 (마지막 칸이 우선).
    /// - 볼륨은 StemGain 엔벨로프로 샘플마다 바꿉니다 (AudioSource.volume을 프레임마다 바꾸면 딸깍 소리가 남).
    /// - 설정 파일(ChordCellTest)의 값은 시작할 때 복사해 씁니다. 플레이 중 F5~F8로 바꿔도 파일은 바뀌지 않습니다.
    ///     F5 백킹 / F6 재생 타이밍 / F7 배치 방식 / F8 칸 위 코드 이름
    /// </summary>
    public sealed class ChordCellPlayer : MonoBehaviour
    {
        const int VoiceCount = 6;
        const double MinSilenceFade = 0.15;   // 되돌리기·처음부터 때 울리던 코드를 정리하는 최소 시간
        const double PendingMargin = 1e-4;

        sealed class Voice
        {
            public AudioSource source;
            public StemGain gain;
            public GainEnvelope envelope;
            public double start = double.NegativeInfinity;   // 울리기 시작하는 dspTime
            public double silentAt = double.NegativeInfinity; // 이 시각 이후로는 소리가 없음
            public int chord = -1;
        }

        StageData stage;
        ChordSet set;
        StemMusicPlayer stems;
        readonly Voice[] voices = new Voice[VoiceCount];
        int[,] cells;
        int seed;
        float fadeSeconds, volume;
        string pattern;

        /// <summary>설정이나 배치가 바뀌었을 때 (화면 표시 갱신용)</summary>
        public event Action Changed;

        public ChordBacking Backing { get; private set; }
        public ChordTiming Timing { get; private set; }
        public ChordLayoutMode LayoutMode { get; private set; }
        /// <summary>설계 배치를 골랐지만 쓸 수 없어 무작위로 대신하고 있으면 false</summary>
        public bool UsingDesignedLayout { get; private set; }
        public bool ShowLabels { get; private set; }
        public int PlayCount { get; private set; }
        public int LastChord { get; private set; }
        public string LastChordName { get { return set != null ? set.NameOf(LastChord) : ""; } }

        public void Init(StageData stageData, ChordCellTest config, StemMusicPlayer stemPlayer)
        {
            stage = stageData; set = config.chords; stems = stemPlayer;
            Backing = config.backing; Timing = config.timing; LayoutMode = config.layoutMode;
            ShowLabels = config.showLabels;
            seed = config.randomSeed; fadeSeconds = config.fadeSeconds; volume = config.chordVolume; pattern = config.pattern;
            LastChord = -1;

            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Chord" + (i + 1));
                go.transform.SetParent(transform, false);
                var source = go.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.pitch = 1f;
                source.volume = 1f;
                source.priority = 16;
                source.dopplerLevel = 0f;
                voices[i] = new Voice { source = source, gain = go.AddComponent<StemGain>() };
            }
            // 첫 코드가 늦게 나오지 않도록 미리 불러온다.
            for (int i = 0; i < set.Count; i++)
            {
                var clip = set.ClipOf(i, pattern);
                if (clip != null) clip.LoadAudioData();
                else Debug.LogWarning("ChordCellPlayer: '" + set.NameOf(i) + "' 코드의 음원이 비어 있습니다.", set);
            }

            RebuildLayout();
            stems.SetMelodyMuted(true);
            ApplyBacking();
        }

        void RebuildLayout()
        {
            bool designed; string warning;
            cells = ChordCellTest.BuildLayout(stage, set, LayoutMode, seed, out designed, out warning);
            UsingDesignedLayout = designed;
            if (warning != null) Debug.LogWarning("ChordCellPlayer [" + stage.name + "]: " + warning, stage);
        }

        void ApplyBacking()
        {
            if (Backing == ChordBacking.DrumsOnly && !stems.HasDrums)
            {
                Debug.LogWarning("ChordCellPlayer: 드럼 스템이 없어 드럼+베이스로 재생합니다.");
                Backing = ChordBacking.DrumsAndBass;
            }
            stems.SetDrumsOnly(Backing == ChordBacking.DrumsOnly);
        }

        // ---------------- 칸 정보 ----------------

        /// <summary>칸의 코드 번호. 코드가 없으면 -1</summary>
        public int ChordAt(Vector2Int cell)
        {
            if (cells == null || cell.x < 0 || cell.y < 0 || cell.x >= cells.GetLength(0) || cell.y >= cells.GetLength(1)) return -1;
            return cells[cell.x, cell.y];
        }

        public string NameAt(Vector2Int cell) { return set.NameOf(ChordAt(cell)); }

        // ---------------- 이동 ----------------

        /// <summary>
        /// 이동 1번. entry는 밟은 칸, destination은 이동이 끝난 칸입니다 (도돌이표·다카포면 서로 다름).
        /// 순간 이동이면 밟은 칸의 코드를 평소 시점에 울리고, 스템이 이동하는 마디 경계(jumpTime)에 도착 칸의 코드를 울립니다.
        /// 두 시점이 겹치면 도착 칸의 코드만 울립니다.
        /// </summary>
        public void OnMove(Vector2Int entry, Vector2Int destination, double jumpTime)
        {
            double at = TimeFor(Timing);
            if (entry == destination) { Play(entry, at); return; }
            double arrive = jumpTime > 0.0 ? Math.Max(jumpTime, stems.EarliestTime) : stems.NextBarTime();
            if (arrive > at + 1e-3) Play(entry, at);
            Play(destination, arrive);
        }

        double TimeFor(ChordTiming timing)
        {
            switch (timing)
            {
                case ChordTiming.NextBeat: return stems.NextBeatTime();
                case ChordTiming.NextBar: return stems.NextBarTime();
                default: return stems.EarliestTime;
            }
        }

        void Play(Vector2Int cell, double time)
        {
            int chord = ChordAt(cell);
            var clip = chord >= 0 ? set.ClipOf(chord, pattern) : null;
            if (clip == null) return; // 코드가 없는 칸: 울리던 코드는 그대로 둔다
            time = Math.Max(time, stems.EarliestTime);

            // 같은 시각이나 더 늦게 울릴 예정이던 코드는 취소하고, 나머지는 이 시각부터 줄인다.
            double now = AudioSettings.dspTime;
            foreach (var v in voices)
            {
                if (v.silentAt <= now) continue;
                if (v.start > now && v.start >= time - PendingMargin)
                {
                    v.source.Stop();
                    v.silentAt = double.NegativeInfinity;
                    continue;
                }
                FadeOut(v, time, fadeSeconds);
            }

            var voice = FreeVoice(now);
            voice.source.Stop();
            voice.source.clip = clip;
            voice.source.timeSamples = 0;
            voice.envelope = new GainEnvelope(volume);
            voice.gain.Envelope = voice.envelope;
            voice.start = time;
            voice.silentAt = time + clip.length;
            voice.chord = chord;
            voice.source.PlayScheduled(time);
            PlayCount++;
            LastChord = chord;
        }

        static void FadeOut(Voice v, double time, double seconds)
        {
            if (time + seconds >= v.silentAt) return; // 이미 그 전에 끝난다
            v.envelope = v.envelope.WithoutRampsAfter(time).WithRamp(time, seconds, 0f);
            v.gain.Envelope = v.envelope;
            v.silentAt = time + seconds;
        }

        Voice FreeVoice(double now)
        {
            Voice best = voices[0];
            foreach (var v in voices)
            {
                if (v.silentAt <= now) return v;
                if (v.silentAt < best.silentAt) best = v;
            }
            return best; // 모두 울리는 중이면 가장 먼저 끝날 것을 쓴다
        }

        /// <summary>되돌리기·처음부터: 아직 울리기 전인 코드는 취소하고, 울리는 코드는 짧게 줄입니다. 돌아간 칸의 코드는 다시 울리지 않습니다.</summary>
        public void Silence()
        {
            double now = AudioSettings.dspTime;
            double soon = stems.EarliestTime;
            foreach (var v in voices)
            {
                if (v.silentAt <= now) continue;
                if (v.start > soon) { v.source.Stop(); v.silentAt = double.NegativeInfinity; continue; }
                FadeOut(v, soon, Math.Max(fadeSeconds, MinSilenceFade));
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

        // ---------------- 설정 전환 ----------------

        public void CycleBacking()
        {
            Backing = Backing == ChordBacking.DrumsAndBass ? ChordBacking.DrumsOnly : ChordBacking.DrumsAndBass;
            ApplyBacking();
            Announce();
        }

        public void CycleTiming()
        {
            Timing = (ChordTiming)(((int)Timing + 1) % 3);
            Announce();
        }

        public void CycleLayout()
        {
            LayoutMode = LayoutMode == ChordLayoutMode.Random ? ChordLayoutMode.Designed : ChordLayoutMode.Random;
            RebuildLayout();
            Announce();
        }

        public void ToggleLabels()
        {
            ShowLabels = !ShowLabels;
            Announce();
        }

        void Announce()
        {
            Debug.Log("[코드 테스트] " + StatusText());
            if (Changed != null) Changed();
        }

        public string StatusText()
        {
            string backing = Backing == ChordBacking.DrumsOnly ? "드럼만" : "드럼+베이스";
            string timing = Timing == ChordTiming.Immediate ? "이동 즉시" : Timing == ChordTiming.NextBeat ? "다음 박" : "다음 마디";
            string layout = LayoutMode == ChordLayoutMode.Random ? "무작위" : UsingDesignedLayout ? "직접 설계" : "직접 설계 없음 → 무작위";
            return "코드 테스트  ·  백킹: " + backing + " (F5)  ·  타이밍: " + timing + " (F6)  ·  배치: " + layout + " (F7)  ·  코드 이름 " + (ShowLabels ? "켬" : "끔") + " (F8)";
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || stems == null) return;
            if (kb.f5Key.wasPressedThisFrame) CycleBacking();
            if (kb.f6Key.wasPressedThisFrame) CycleTiming();
            if (kb.f7Key.wasPressedThisFrame) CycleLayout();
            if (kb.f8Key.wasPressedThisFrame) ToggleLabels();
        }

        void OnDisable() { StopAll(); }
    }
}
