using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2
{
    /// <summary>
    /// 사운드 팩 (docs/prototype-v2.md 6-1). 폴더 하나 = 팩 하나.
    ///   Assets/_Project/Audio/Packs/&lt;팩이름&gt;/
    ///     backing_full.wav              드럼+베이스 백킹
    ///     backing_drums.wav             드럼만 (없어도 됨)
    ///     &lt;악기&gt;_&lt;코드&gt;_&lt;패턴&gt;.wav       예: piano_Ebmaj7_a.wav  (높은 버전: piano_Ebmaj7_a_hi.wav)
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
        [Tooltip("루프가 돌아가는 마디의 시작 (완주 재생도 여기서 시작)")]
        [Min(1)] public int loopStartBar = 9;
        [Tooltip("이 마디의 시작에 도달하면 loopStartBar로 이어짐")]
        [Min(2)] public int loopEndBar = 71;
        [Tooltip("도수와 코드 이름의 대응. 첫 줄이 1도. 예: Ebmaj7, Fm7, Gm7, Abmaj7, Bb7, Cm7")]
        public List<string> degreeChords = new List<string>();
        [Tooltip("코드 파일 길이(박). 팩 안에서 모두 같아야 합니다.")]
        [Min(0.25f)] public float chordLengthBeats = 5f;
        [Tooltip("악기가 여러 개일 때 쓸 악기 (플레이 중 F10으로 전환)")]
        public string defaultInstrument = "piano";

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
        public List<ChordClip> chordClips = new List<ChordClip>();

        public string DisplayName { get { return string.IsNullOrEmpty(packName) ? name : packName; } }
        public int DegreeCount { get { return degreeChords.Count; } }

        /// <summary>코드 이름의 도수 (1부터). 없으면 0</summary>
        public int DegreeOf(string chord)
        {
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

        /// <summary>그 악기·도수의 음원 (패턴 이름 순)</summary>
        public List<ChordClip> ClipsFor(string instrument, int degree, bool high)
        {
            string chord = ChordOf(degree);
            var list = new List<ChordClip>();
            foreach (var c in chordClips)
                if (c != null && c.clip != null && c.instrument == instrument && c.chord == chord && c.high == high) list.Add(c);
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

    /// <summary>
    /// 팩 폴더 해석과 문제 찾기 (docs/prototype-v2.md 6-1 "자동 등록"). 에디터 없이도 검사할 수 있게 따로 둡니다.
    /// 문제: 이름 규칙에 맞지 않는 파일, 대응표에 없는 코드, 길이나 샘플레이트가 다른 파일, 빠진 코드, 백킹 없음.
    /// </summary>
    public static class SoundPackScan
    {
        public const string BackingFull = "backing_full";
        public const string BackingDrums = "backing_drums";
        const float LengthTolerance = 0.02f; // 초

        static readonly Regex ChordName = new Regex(@"^(?<inst>[a-z]+)_(?<chord>[A-G][A-Za-z0-9]*)_(?<pattern>[a-z])(?<hi>_hi)?$");

        /// <summary>코드 파일 이름 해석. 규칙: 악기(소문자)_코드(플랫 b, 샵 s)_패턴(소문자 한 글자)[_hi]</summary>
        public static bool ParseChordFile(string fileName, out string instrument, out string chord, out string pattern, out bool high)
        {
            var m = ChordName.Match(fileName ?? "");
            instrument = m.Success ? m.Groups["inst"].Value : null;
            chord = m.Success ? m.Groups["chord"].Value : null;
            pattern = m.Success ? m.Groups["pattern"].Value : null;
            high = m.Success && m.Groups["hi"].Success;
            return m.Success;
        }

        public sealed class Result
        {
            public readonly List<string> Problems = new List<string>();
            public readonly List<string> Notes = new List<string>();
            /// <summary>등록할 코드 파일 (fileName, 악기, 코드, 패턴, 높은 버전)</summary>
            public readonly List<KeyValuePair<string, SoundPack.ChordClip>> Chords = new List<KeyValuePair<string, SoundPack.ChordClip>>();
            public string BackingFullFile, BackingDrumsFile;
        }

        public static Result Analyze(IList<PackFileInfo> files, IList<string> degreeChords, float bpm, float chordLengthBeats)
        {
            var r = new Result();
            PackFileInfo? full = null, drums = null, firstChord = null;
            var seen = new HashSet<string>();
            var instruments = new SortedSet<string>(StringComparer.Ordinal);
            var have = new HashSet<string>(); // 악기|코드 (낮은 버전)
            double expected = chordLengthBeats * 60.0 / Math.Max(1f, bpm);

            foreach (var f in files)
            {
                if (f.fileName == BackingFull) { full = f; r.BackingFullFile = f.fileName; continue; }
                if (f.fileName == BackingDrums) { drums = f; r.BackingDrumsFile = f.fileName; continue; }
                string inst, chord, pattern; bool high;
                if (!ParseChordFile(f.fileName, out inst, out chord, out pattern, out high))
                {
                    r.Problems.Add("이름 규칙에 맞지 않는 파일: " + f.fileName + " (예: piano_Ebmaj7_a)");
                    continue;
                }
                if (degreeChords == null || !degreeChords.Contains(chord))
                {
                    r.Problems.Add("대응표(degreeChords)에 없는 코드: " + f.fileName);
                    continue;
                }
                string key = inst + "|" + chord + "|" + pattern + "|" + high;
                if (!seen.Add(key)) { r.Problems.Add("같은 악기·코드·패턴 파일이 둘 이상: " + f.fileName); continue; }
                if (!firstChord.HasValue) firstChord = f;
                var first = firstChord.Value;
                if (f.frequency != first.frequency) r.Problems.Add("샘플레이트가 다른 파일: " + f.fileName + " (" + f.frequency + "Hz, 기준 " + first.fileName + " " + first.frequency + "Hz)");
                if (Math.Abs(f.lengthSeconds - first.lengthSeconds) > LengthTolerance)
                    r.Problems.Add("길이가 다른 파일: " + f.fileName + " (" + f.lengthSeconds.ToString("F3") + "초, 기준 " + first.lengthSeconds.ToString("F3") + "초)");
                instruments.Add(inst);
                if (!high) have.Add(inst + "|" + chord);
                r.Chords.Add(new KeyValuePair<string, SoundPack.ChordClip>(f.fileName,
                    new SoundPack.ChordClip { instrument = inst, chord = chord, pattern = pattern, high = high }));
            }

            if (firstChord.HasValue && Math.Abs(firstChord.Value.lengthSeconds - expected) > LengthTolerance)
                r.Problems.Add("코드 파일 길이(" + firstChord.Value.lengthSeconds.ToString("F3") + "초)가 chordLengthBeats " + chordLengthBeats +
                    "박(" + expected.ToString("F3") + "초)과 다릅니다.");
            if (!full.HasValue) r.Problems.Add("backing_full.wav가 없습니다.");
            if (drums.HasValue && full.HasValue &&
                (drums.Value.samples != full.Value.samples || drums.Value.frequency != full.Value.frequency || drums.Value.channels != full.Value.channels))
                r.Problems.Add("backing_drums의 길이·샘플레이트·채널 수가 backing_full과 다릅니다 (드럼만 전환을 쓸 수 없음).");
            if (!drums.HasValue) r.Notes.Add("backing_drums.wav 없음 (드럼만 전환 없이 재생)");
            if (degreeChords == null || degreeChords.Count == 0) r.Problems.Add("도수와 코드 이름의 대응(degreeChords)이 비어 있습니다.");
            if (instruments.Count == 0) r.Problems.Add("코드 파일이 하나도 없습니다.");
            foreach (var inst in instruments)
                if (degreeChords != null)
                    foreach (var chord in degreeChords)
                        if (!have.Contains(inst + "|" + chord)) r.Problems.Add("빠진 코드: " + inst + "_" + chord + "_<패턴>.wav");
            return r;
        }
    }
}
