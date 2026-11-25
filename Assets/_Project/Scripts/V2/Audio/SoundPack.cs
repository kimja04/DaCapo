using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>코드 파일의 역할. Whole = main/fill 구분 없는 기존 파일, Main = 1박째, Fill = 2박째(한 박 뒤에 얹음)</summary>
    public enum ChordPart { Whole, Main, Fill }

    /// <summary>
    /// 사운드 팩 (docs/prototype-v2.md 6-1). 폴더 하나 = 팩 하나.
    ///   Assets/_Project/Audio/Packs/&lt;팩이름&gt;/
    ///     backing_full.wav                     드럼+베이스 백킹 (드럼 루프가 있으면 없어도 됨)
    ///     backing_drums.wav                    드럼만 (없어도 됨)
    ///     backing_drums_main_&lt;패턴&gt;.wav       드럼 루프 (drumLoopBars마디, 여러 개)
    ///     backing_drums_fill_&lt;패턴&gt;.wav       드럼 필인 (drumFillBars마디, 지금은 등록만)
    ///     &lt;악기&gt;_&lt;코드&gt;_&lt;패턴&gt;.wav              예: piano_Ebmaj7_a.wav  (높은 버전: piano_Ebmaj7_a_hi.wav)
    ///     &lt;악기&gt;_&lt;코드&gt;_main_&lt;패턴&gt;.wav         예: piano_Bb7_main_a.wav (높은 버전: piano_Bb7_main_a_hi.wav)
    ///     &lt;악기&gt;_&lt;코드&gt;_fill_&lt;패턴&gt;.wav         예: piano_Bb7_fill_a.wav
    /// "직접 적는 값"은 Inspector에서 적고, "자동으로 채우는 값"은 Dacapo > Audio > Rebuild Sound Packs가 채웁니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Sound Pack", fileName = "SoundPack")]
    public class SoundPack : ScriptableObject
    {
        [Serializable]
        public class ChordClip
        {
            public string instrument;
            public string chord;
            public string pattern;
            public bool high;
            public ChordPart part;
            public AudioClip clip;
        }

        [Serializable]
        public class DrumClip
        {
            public string pattern;
            public AudioClip clip;
        }

        [Header("직접 적는 값")]
        public string packName = "";
        [Min(1f)] public float bpm = 110f;
        [Min(1)] public int beatsPerBar = 4;
        [Tooltip("1마디 첫 박 위치(초)")]
        [Min(0f)] public float firstBeatSeconds = 0f;
        [Tooltip("백킹을 시작할 마디")]
        [Min(1)] public int startBar = 1;
        [Tooltip("루프가 돌아가는 마디의 시작 (완주 재생도 여기서 시작). 드럼 루프 팩은 완주 재생을 시작하는 마디 번호로만 씁니다.")]
        [Min(1)] public int loopStartBar = 9;
        [Tooltip("이 마디의 시작에 도달하면 loopStartBar로 이어짐 (backing_full만. 드럼 루프 팩은 쓰지 않음)")]
        [Min(2)] public int loopEndBar = 71;
        [Tooltip("도수와 코드 이름의 대응. 첫 줄이 1도. 예: Ebmaj7, Fm7, Gm7, Abmaj7, Bb7, Cm7")]
        public List<string> degreeChords = new List<string>();
        [Tooltip("집 코드 (출발 칸과 별 칸에 고정). degreeChords 중 하나. 비우면 1도")]
        public string homeChord = "";
        [Tooltip("코드 파일 길이(박), 울림 포함. 기존 이름 파일과 main 파일은 모두 이 길이여야 합니다. HomeJazz: 1마디 + 울림 1박 = 5")]
        [Min(0.25f)] public float chordLengthBeats = 5f;
        [Tooltip("fill 파일 길이(박), 울림 포함. 0이면 fill끼리 같은지만 검사합니다.")]
        [Min(0f)] public float fillLengthBeats = 0f;
        [Tooltip("코드 하나가 차지하는 길이(박) = 이동 간격, 완주 재생의 기록 1개 길이, \"다음 2박\" 타이밍의 기준. HomeJazz: 4 (1마디)")]
        [Min(0.25f)] public float chordStepBeats = 4f;
        [Tooltip("main 시작에서 fill까지(박). fill 파일의 0초가 이 시각에 맞춰집니다.")]
        [Min(0f)] public float fillOffsetBeats = 1f;
        [Tooltip("fill을 넣지 않을 확률 (0~1). fill 파일이 없는 팩에서는 쓰지 않습니다.")]
        [Range(0f, 1f)] public float fillSkipChance = 0.3f;
        [Tooltip("이 팩의 기본 코드 타이밍. 팩을 불러오거나 F9로 바꿀 때 이 값으로 시작하고, 플레이 중 F6으로 바꿀 수 있습니다. 다음 코드 박 = chordStepBeats 경계")]
        public StarChordTiming chordTiming = StarChordTiming.Immediate;
        [Tooltip("악기가 여러 개일 때 쓸 악기 (플레이 중 F10으로 전환)")]
        public string defaultInstrument = "piano";
        [Tooltip("이 팩의 코드 배치 친화도 표. 비우면 스테이지의 Chord Rules (그것도 비면 문서 기본값)")]
        public ChordPlacementRules chordRules;
        [Tooltip("드럼 루프(backing_drums_main_*) 한 개의 길이(마디)")]
        [Min(1)] public int drumLoopBars = 4;
        [Tooltip("드럼 필인(backing_drums_fill_*) 한 개의 길이(마디)")]
        [Min(1)] public int drumFillBars = 1;

        [Header("믹서 그룹 (비우면 믹서 없이 재생)")]
        public AudioMixerGroup backingGroup;
        public AudioMixerGroup chordsGroup;
        public AudioMixerGroup sfxGroup;

        [Header("효과음 (비어 있으면 소리 없이 넘어감)")]
        public AudioClip sfxStar;
        public AudioClip sfxItem;
        public AudioClip sfxItemUse;
        [Tooltip("이동이나 아이템 사용 거부")]
        public AudioClip sfxSoft;
        [Tooltip("실패")]
        public AudioClip sfxHard;

        [Header("자동으로 채우는 값 (Dacapo > Audio > Rebuild Sound Packs)")]
        public AudioClip backingFull;
        public AudioClip backingDrums;
        public List<DrumClip> drumLoops = new List<DrumClip>();
        public List<DrumClip> drumFills = new List<DrumClip>();
        public List<ChordClip> chordClips = new List<ChordClip>();

        public string DisplayName { get { return string.IsNullOrEmpty(packName) ? name : packName; } }
        public int DegreeCount { get { return degreeChords.Count; } }

        /// <summary>코드 하나가 차지하는 길이(박) = chordStepBeats. 완주 재생의 기록 1개 길이, "다음 2박" 타이밍의 기준</summary>
        public float ChordBeats { get { return Mathf.Max(0.25f, chordStepBeats); } }

        /// <summary>집 코드의 도수. homeChord가 비었거나 대응표에 없으면 1</summary>
        public int HomeDegree { get { int d = DegreeOf(homeChord); return d > 0 ? d : 1; } }

        /// <summary>드럼 루프(backing_drums_main_*)로 백킹하는 팩인지 (있으면 backing_full보다 우선)</summary>
        public bool UsesDrumLoops { get { foreach (var d in drumLoops) if (d != null && d.clip != null) return true; return false; } }

        /// <summary>main/fill로 나뉜 코드 파일을 쓰는 팩인지</summary>
        public bool UsesChordParts { get { foreach (var c in chordClips) if (c != null && c.part != ChordPart.Whole) return true; return false; } }

        /// <summary>코드 이름의 도수 (1부터). 없으면 0</summary>
        public int DegreeOf(string chord)
        {
            if (string.IsNullOrEmpty(chord)) return 0;
            for (int i = 0; i < degreeChords.Count; i++) if (degreeChords[i] == chord) return i + 1;
            return 0;
        }

        public string ChordOf(int degree) { return degree >= 1 && degree <= degreeChords.Count ? degreeChords[degree - 1] : ""; }

        /// <summary>팩에 있는 악기 (defaultInstrument가 있으면 맨 앞)</summary>
        public List<string> Instruments()
        {
            var list = new List<string>();
            foreach (var c in chordClips) if (c != null && c.clip != null && !list.Contains(c.instrument)) list.Add(c.instrument);
            list.Sort(string.CompareOrdinal);
            if (list.Remove(defaultInstrument)) list.Insert(0, defaultInstrument);
            return list;
        }

        /// <summary>그 악기·도수에서 코드를 시작할 수 있는 음원 (Whole 또는 Main, 패턴 이름 순). fill은 들어 있지 않습니다.</summary>
        public List<ChordClip> ClipsFor(string instrument, int degree, bool high)
        {
            var list = ClipsFor(instrument, degree, high, ChordPart.Whole);
            list.AddRange(ClipsFor(instrument, degree, high, ChordPart.Main));
            list.Sort((a, b) => string.CompareOrdinal(a.pattern, b.pattern));
            return list;
        }

        /// <summary>그 악기·도수·역할의 음원 (패턴 이름 순)</summary>
        public List<ChordClip> ClipsFor(string instrument, int degree, bool high, ChordPart part)
        {
            string chord = ChordOf(degree);
            var list = new List<ChordClip>();
            foreach (var c in chordClips)
                if (c != null && c.clip != null && c.instrument == instrument && c.chord == chord && c.high == high && c.part == part) list.Add(c);
            list.Sort((a, b) => string.CompareOrdinal(a.pattern, b.pattern));
            return list;
        }
    }

    /// <summary>팩 폴더의 파일 하나 (자동 등록이 읽은 정보)</summary>
    public struct PackFileInfo
    {
        public string fileName;   // 확장자 없이
        public int frequency;
        public int channels;
        public int samples;
        public float lengthSeconds;
    }

    /// <summary>자동 등록이 검사에 쓰는 팩 값 (SoundPack의 직접 적는 값 일부)</summary>
    public struct PackScanSettings
    {
        public IList<string> degreeChords;
        public float bpm;
        public int beatsPerBar;
        public float chordLengthBeats;
        public float fillLengthBeats;   // 0이면 fill끼리 같은지만 검사
        public string homeChord;
        public int drumLoopBars;
        public int drumFillBars;

        public static PackScanSettings Of(SoundPack p)
        {
            return new PackScanSettings
            {
                degreeChords = p.degreeChords, bpm = p.bpm, beatsPerBar = p.beatsPerBar, chordLengthBeats = p.chordLengthBeats,
                fillLengthBeats = p.fillLengthBeats, homeChord = p.homeChord, drumLoopBars = p.drumLoopBars, drumFillBars = p.drumFillBars,
            };
        }
    }

    /// <summary>
    /// 팩 폴더 해석과 문제 찾기 (docs/prototype-v2.md 6-1 "자동 등록"). 에디터 없이도 검사할 수 있게 따로 둡니다.
    /// 문제: 이름 규칙에 맞지 않는 파일, 대응표에 없는 코드, 길이나 샘플레이트가 다른 파일, 빠진 코드, 백킹 없음,
    /// 한 코드에 기존 이름과 main/fill이 섞임, main 없는 fill, 집 코드가 대응표에 없음, 드럼 루프·필인 길이.
    /// </summary>
    public static class SoundPackScan
    {
        public const string BackingFull = "backing_full";
        public const string BackingDrums = "backing_drums";
        const float LengthTolerance = 0.02f; // 초

        static readonly Regex ChordName = new Regex(@"^(?<inst>[a-z]+)_(?<chord>[A-G][A-Za-z0-9]*)_(?:(?<part>main|fill)_)?(?<pattern>[a-z])(?<hi>_hi)?$");
        static readonly Regex DrumName = new Regex(@"^backing_drums_(?<part>main|fill)_(?<pattern>[a-z])$");

        /// <summary>코드 파일 이름 해석. 규칙: 악기(소문자)_코드(플랫 b, 샵 s)_[main_|fill_]패턴(소문자 한 글자)[_hi]</summary>
        public static bool ParseChordFile(string fileName, out string instrument, out string chord, out string pattern, out bool high)
        {
            ChordPart part;
            return ParseChordFile(fileName, out instrument, out chord, out part, out pattern, out high);
        }

        public static bool ParseChordFile(string fileName, out string instrument, out string chord, out ChordPart part, out string pattern, out bool high)
        {
            var m = ChordName.Match(fileName ?? "");
            instrument = m.Success ? m.Groups["inst"].Value : null;
            chord = m.Success ? m.Groups["chord"].Value : null;
            pattern = m.Success ? m.Groups["pattern"].Value : null;
            high = m.Success && m.Groups["hi"].Success;
            part = !m.Success || !m.Groups["part"].Success ? ChordPart.Whole : m.Groups["part"].Value == "main" ? ChordPart.Main : ChordPart.Fill;
            return m.Success;
        }

        /// <summary>드럼 파일 이름 해석. 규칙: backing_drums_main_패턴 (루프) / backing_drums_fill_패턴 (필인)</summary>
        public static bool ParseDrumFile(string fileName, out bool fill, out string pattern)
        {
            var m = DrumName.Match(fileName ?? "");
            fill = m.Success && m.Groups["part"].Value == "fill";
            pattern = m.Success ? m.Groups["pattern"].Value : null;
            return m.Success;
        }

        public sealed class Result
        {
            public readonly List<string> Problems = new List<string>();
            public readonly List<string> Notes = new List<string>();
            /// <summary>등록할 코드 파일 (fileName, 악기, 코드, 역할, 패턴, 높은 버전)</summary>
            public readonly List<KeyValuePair<string, SoundPack.ChordClip>> Chords = new List<KeyValuePair<string, SoundPack.ChordClip>>();
            /// <summary>등록할 드럼 루프·필인 (fileName, 패턴)</summary>
            public readonly List<KeyValuePair<string, SoundPack.DrumClip>> DrumLoops = new List<KeyValuePair<string, SoundPack.DrumClip>>();
            public readonly List<KeyValuePair<string, SoundPack.DrumClip>> DrumFills = new List<KeyValuePair<string, SoundPack.DrumClip>>();
            public string BackingFullFile, BackingDrumsFile;
        }

        /// <summary>기존 형식 (4/4, 드럼 루프 4마디, 필인 1마디, 집 코드 없음)</summary>
        public static Result Analyze(IList<PackFileInfo> files, IList<string> degreeChords, float bpm, float chordLengthBeats)
        {
            return Analyze(files, new PackScanSettings { degreeChords = degreeChords, bpm = bpm, beatsPerBar = 4, chordLengthBeats = chordLengthBeats, drumLoopBars = 4, drumFillBars = 1 });
        }

        public static Result Analyze(IList<PackFileInfo> files, PackScanSettings s)
        {
            var r = new Result();
            var degreeChords = s.degreeChords;
            PackFileInfo? full = null, drums = null, firstChord = null, firstFill = null, firstDrum = null;
            var seen = new HashSet<string>();
            var instruments = new SortedSet<string>(StringComparer.Ordinal);
            var have = new HashSet<string>();     // 악기|코드: 코드를 시작할 수 있는 낮은 버전(Whole 또는 Main)이 있음
            var parts = new Dictionary<string, HashSet<ChordPart>>(); // 악기|코드 → 낮은 버전 역할들
            var fillInstruments = new HashSet<string>();
            double beat = 60.0 / Math.Max(1f, s.bpm);
            double expected = s.chordLengthBeats * beat;
            int bar = Math.Max(1, s.beatsPerBar);
            double loopExpected = Math.Max(1, s.drumLoopBars) * bar * beat;
            double fillExpected = Math.Max(1, s.drumFillBars) * bar * beat;

            foreach (var f in files)
            {
                if (f.fileName == BackingFull) { full = f; r.BackingFullFile = f.fileName; continue; }
                if (f.fileName == BackingDrums) { drums = f; r.BackingDrumsFile = f.fileName; continue; }
                bool drumFill; string drumPattern;
                if (ParseDrumFile(f.fileName, out drumFill, out drumPattern))
                {
                    if (!firstDrum.HasValue) firstDrum = f;
                    if (f.frequency != firstDrum.Value.frequency)
                        r.Problems.Add("샘플레이트가 다른 드럼 파일: " + f.fileName + " (" + f.frequency + "Hz, 기준 " + firstDrum.Value.fileName + " " + firstDrum.Value.frequency + "Hz)");
                    double want = drumFill ? fillExpected : loopExpected;
                    if (Math.Abs(f.lengthSeconds - want) > LengthTolerance)
                        r.Problems.Add("드럼 " + (drumFill ? "필인" : "루프") + " 길이가 다른 파일: " + f.fileName + " (" + f.lengthSeconds.ToString("F3") + "초, " +
                            (drumFill ? s.drumFillBars : s.drumLoopBars) + "마디 = " + want.ToString("F3") + "초)");
                    var pair = new KeyValuePair<string, SoundPack.DrumClip>(f.fileName, new SoundPack.DrumClip { pattern = drumPattern });
                    (drumFill ? r.DrumFills : r.DrumLoops).Add(pair);
                    continue;
                }
                string inst, chord, pattern; bool high; ChordPart part;
                if (!ParseChordFile(f.fileName, out inst, out chord, out part, out pattern, out high))
                {
                    r.Problems.Add("이름 규칙에 맞지 않는 파일: " + f.fileName + " (예: piano_Ebmaj7_a, piano_Bb7_main_a, backing_drums_main_a)");
                    continue;
                }
                if (degreeChords == null || !degreeChords.Contains(chord))
                {
                    r.Problems.Add("대응표(degreeChords)에 없는 코드: " + f.fileName);
                    continue;
                }
                string key = inst + "|" + chord + "|" + part + "|" + pattern + "|" + high;
                if (!seen.Add(key)) { r.Problems.Add("같은 악기·코드·역할·패턴 파일이 둘 이상: " + f.fileName); continue; }

                // 길이: Whole·Main은 chordLengthBeats와 같아야 하고 서로 같아야 함. Fill은 fill끼리 같고, fillLengthBeats가 있으면 그 길이
                if (part == ChordPart.Fill)
                {
                    if (!firstFill.HasValue) firstFill = f;
                    CompareTo(r, f, firstFill.Value);
                }
                else
                {
                    if (!firstChord.HasValue) firstChord = f;
                    CompareTo(r, f, firstChord.Value);
                }
                instruments.Add(inst);
                if (!high)
                {
                    string ic = inst + "|" + chord;
                    if (part != ChordPart.Fill) have.Add(ic);
                    HashSet<ChordPart> set;
                    if (!parts.TryGetValue(ic, out set)) parts[ic] = set = new HashSet<ChordPart>();
                    set.Add(part);
                    if (part == ChordPart.Fill) fillInstruments.Add(inst);
                }
                r.Chords.Add(new KeyValuePair<string, SoundPack.ChordClip>(f.fileName,
                    new SoundPack.ChordClip { instrument = inst, chord = chord, part = part, pattern = pattern, high = high }));
            }

            if (firstChord.HasValue && Math.Abs(firstChord.Value.lengthSeconds - expected) > LengthTolerance)
                r.Problems.Add("코드 파일 길이(" + firstChord.Value.lengthSeconds.ToString("F3") + "초)가 chordLengthBeats " + s.chordLengthBeats +
                    "박(" + expected.ToString("F3") + "초)과 다릅니다.");
            if (firstFill.HasValue && firstChord.HasValue && firstFill.Value.frequency != firstChord.Value.frequency)
                r.Problems.Add("샘플레이트가 다른 fill 파일: " + firstFill.Value.fileName + " (" + firstFill.Value.frequency + "Hz, 기준 " + firstChord.Value.fileName + " " + firstChord.Value.frequency + "Hz)");
            if (firstFill.HasValue && s.fillLengthBeats > 0f && Math.Abs(firstFill.Value.lengthSeconds - s.fillLengthBeats * beat) > LengthTolerance)
                r.Problems.Add("fill 파일 길이(" + firstFill.Value.lengthSeconds.ToString("F3") + "초)가 fillLengthBeats " + s.fillLengthBeats +
                    "박(" + (s.fillLengthBeats * beat).ToString("F3") + "초)과 다릅니다.");
            else if (firstFill.HasValue)
                r.Notes.Add("fill 파일 길이 " + firstFill.Value.lengthSeconds.ToString("F3") + "초 (" + (firstFill.Value.lengthSeconds / beat).ToString("F2") + "박)");
            if (firstChord.HasValue && firstDrum.HasValue && firstDrum.Value.frequency != firstChord.Value.frequency)
                r.Notes.Add("드럼(" + firstDrum.Value.frequency + "Hz)과 코드(" + firstChord.Value.frequency + "Hz)의 샘플레이트가 다릅니다 (재생은 되지만 맞추는 것을 권장).");

            if (!full.HasValue)
            {
                if (r.DrumLoops.Count > 0) r.Notes.Add("backing_full.wav 없음: 드럼 루프로만 백킹");
                else r.Problems.Add("backing_full.wav가 없습니다 (드럼 루프 backing_drums_main_*도 없음).");
            }
            if (drums.HasValue && full.HasValue &&
                (drums.Value.samples != full.Value.samples || drums.Value.frequency != full.Value.frequency || drums.Value.channels != full.Value.channels))
                r.Problems.Add("backing_drums의 길이·샘플레이트·채널 수가 backing_full과 다릅니다 (드럼만 전환을 쓸 수 없음).");
            if (!drums.HasValue && full.HasValue) r.Notes.Add("backing_drums.wav 없음 (드럼만 전환 없이 재생)");
            if (r.DrumLoops.Count > 0) r.Notes.Add("드럼 루프 " + r.DrumLoops.Count + "개" + (r.DrumLoops.Count < 2 ? " (같은 루프가 2번 넘게 이어지지 않으려면 2개 이상 필요)" : ""));
            if (r.DrumFills.Count > 0) r.Notes.Add("드럼 필인 " + r.DrumFills.Count + "개 (등록만, 아직 재생하지 않음)");

            if (degreeChords == null || degreeChords.Count == 0) r.Problems.Add("도수와 코드 이름의 대응(degreeChords)이 비어 있습니다.");
            if (!string.IsNullOrEmpty(s.homeChord) && (degreeChords == null || !degreeChords.Contains(s.homeChord)))
                r.Problems.Add("집 코드(homeChord) '" + s.homeChord + "'가 대응표(degreeChords)에 없습니다.");
            if (instruments.Count == 0) r.Problems.Add("코드 파일이 하나도 없습니다.");
            foreach (var inst in instruments)
                if (degreeChords != null)
                    foreach (var chord in degreeChords)
                    {
                        string ic = inst + "|" + chord;
                        HashSet<ChordPart> set;
                        parts.TryGetValue(ic, out set);
                        if (set != null && set.Contains(ChordPart.Whole) && (set.Contains(ChordPart.Main) || set.Contains(ChordPart.Fill)))
                            r.Problems.Add("기존 이름과 main/fill이 섞인 코드: " + inst + "_" + chord + " (한 가지 방식만 쓰세요)");
                        if (set != null && set.Contains(ChordPart.Fill) && !set.Contains(ChordPart.Main))
                            r.Problems.Add("main 없이 fill만 있는 코드: " + inst + "_" + chord + "_fill_<패턴>.wav");
                        if (!have.Contains(ic)) r.Problems.Add("빠진 코드: " + inst + "_" + chord + "_<패턴>.wav 또는 " + inst + "_" + chord + "_main_<패턴>.wav");
                        else if (fillInstruments.Contains(inst) && (set == null || !set.Contains(ChordPart.Fill)))
                            r.Notes.Add("fill 없는 코드: " + inst + "_" + chord + " (main만 울림)");
                    }
            return r;
        }

        static void CompareTo(Result r, PackFileInfo f, PackFileInfo first)
        {
            if (f.frequency != first.frequency) r.Problems.Add("샘플레이트가 다른 파일: " + f.fileName + " (" + f.frequency + "Hz, 기준 " + first.fileName + " " + first.frequency + "Hz)");
            if (Math.Abs(f.lengthSeconds - first.lengthSeconds) > LengthTolerance)
                r.Problems.Add("길이가 다른 파일: " + f.fileName + " (" + f.lengthSeconds.ToString("F3") + "초, 기준 " + first.fileName + " " + first.lengthSeconds.ToString("F3") + "초)");
        }
    }
}
