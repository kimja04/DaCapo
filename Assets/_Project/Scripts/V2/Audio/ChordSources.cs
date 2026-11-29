using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 코드 음원 목록 (도수 1부터). PackChordPlayer는 이 인터페이스만 봅니다.
    /// 패턴은 코드를 시작하는 음원(기존 이름 파일 또는 main)입니다.
    /// </summary>
    public interface IChordSource
    {
        /// <summary>도수 개수 (도수는 1 ~ DegreeCount)</summary>
        int DegreeCount { get; }
        string NameOf(int degree);
        int PatternCount(int degree);
        string PatternName(int degree, int pattern);
        /// <summary>그 도수·패턴의 음원. high면 높은 버전(^ 이후)</summary>
        AudioClip Clip(int degree, int pattern, bool high);
    }

    /// <summary>fill(2박째) 음원도 있는 코드 목록. 없는 도수는 FillCount = 0</summary>
    public interface IChordFillSource
    {
        int FillCount(int degree);
        string FillName(int degree, int fill);
        AudioClip FillClip(int degree, int fill, bool high);
    }

    /// <summary>
    /// 사운드 팩의 악기 하나 (docs/prototype-v2.md 6-1).
    /// 높은 버전: 팩에 &lt;악기&gt;_&lt;코드&gt;_[main_|fill_]&lt;패턴&gt;_hi.wav가 있으면 그것, 없으면 로딩할 때 PitchAudio로 한 번 만들어 둡니다 (실행 중 변환 없음).
    /// </summary>
    public sealed class SoundPackSource : IChordSource, IChordFillSource, IDisposable
    {
        sealed class Set
        {
            public string[] names;
            public AudioClip[] low, high;
        }

        readonly List<string> names = new List<string>();
        readonly List<Set> mains = new List<Set>();
        readonly List<Set> fills = new List<Set>();
        readonly List<AudioClip> created = new List<AudioClip>();
        readonly int pitchUp;

        public string Instrument { get; private set; }
        public int GeneratedHighCount { get { return created.Count; } }
        public int ProvidedHighCount { get; private set; }
        public int TotalFillCount { get; private set; }

        public SoundPackSource(SoundPack pack, string instrument, int pitchUpSemitones)
        {
            Instrument = instrument;
            pitchUp = pitchUpSemitones;
            if (pack == null) return;
            for (int degree = 1; degree <= pack.DegreeCount; degree++)
            {
                names.Add(pack.ChordOf(degree));
                mains.Add(Build(pack.ClipsFor(instrument, degree, false), pack.ClipsFor(instrument, degree, true)));
                var f = Build(pack.ClipsFor(instrument, degree, false, ChordPart.Fill), pack.ClipsFor(instrument, degree, true, ChordPart.Fill));
                fills.Add(f);
                TotalFillCount += f.low.Length;
            }
        }

        Set Build(List<SoundPack.ChordClip> lows, List<SoundPack.ChordClip> highs)
        {
            var set = new Set { names = new string[lows.Count], low = new AudioClip[lows.Count], high = new AudioClip[lows.Count] };
            for (int i = 0; i < lows.Count; i++)
            {
                set.low[i] = lows[i].clip;
                set.low[i].LoadAudioData();
                set.names[i] = lows[i].pattern;
                var provided = highs.Find(h => h.pattern == lows[i].pattern);
                if (provided != null) { set.high[i] = provided.clip; set.high[i].LoadAudioData(); ProvidedHighCount++; }
                else if (pitchUp == 0) set.high[i] = set.low[i];
                else
                {
                    var cached = PitchCache.Get(set.low[i], pitchUp);
                    set.high[i] = cached != null ? cached : PitchAudio.CreateVariant(set.low[i], pitchUp);
                    if (cached == null && set.high[i] != set.low[i]) created.Add(set.high[i]);
                }
            }
            return set;
        }

        public int DegreeCount { get { return names.Count; } }
        bool Valid(int degree) { return degree >= 1 && degree <= names.Count; }
        public string NameOf(int degree) { return Valid(degree) ? names[degree - 1] : ""; }

        public int PatternCount(int degree) { return Valid(degree) ? mains[degree - 1].low.Length : 0; }
        public string PatternName(int degree, int pattern) { return Valid(degree) ? NameIn(mains[degree - 1], pattern) : ""; }
        public AudioClip Clip(int degree, int pattern, bool isHigh) { return Valid(degree) ? ClipIn(mains[degree - 1], pattern, isHigh) : null; }

        public int FillCount(int degree) { return Valid(degree) ? fills[degree - 1].low.Length : 0; }
        public string FillName(int degree, int fill) { return Valid(degree) ? NameIn(fills[degree - 1], fill) : ""; }
        public AudioClip FillClip(int degree, int fill, bool isHigh) { return Valid(degree) ? ClipIn(fills[degree - 1], fill, isHigh) : null; }

        static string NameIn(Set s, int i) { return i >= 0 && i < s.names.Length ? s.names[i] : ""; }
        static AudioClip ClipIn(Set s, int i, bool isHigh)
        {
            var list = isHigh ? s.high : s.low;
            return i >= 0 && i < list.Length ? list[i] : null;
        }

        public void Dispose()
        {
            foreach (var clip in created) if (clip != null) UnityEngine.Object.Destroy(clip);
            created.Clear();
        }
    }
}
