using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 코드 음원 목록 (도수 1부터). PackChordPlayer는 이 인터페이스만 보므로,
    /// 4단계에서 사운드 팩이 생기면 구현만 바꾸면 됩니다.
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

    /// <summary>
    /// 기존 ChordSet 에셋을 읽기만 해서 쓰는 임시 음원 목록 (4단계 전까지).
    /// 도수 d = ChordSet에서 기호가 d인 코드 (없으면 d번째 항목).
    /// 높은 버전은 로딩할 때 PitchAudio로 한 번 만들어 둡니다 (실행 중 변환 없음).
    /// </summary>
    public sealed class ChordSetSource : IChordSource, IDisposable
    {
        readonly List<string> names = new List<string>();
        readonly List<string[]> patternNames = new List<string[]>();
        readonly List<AudioClip[]> low = new List<AudioClip[]>();
        readonly List<AudioClip[]> high = new List<AudioClip[]>();
        readonly List<AudioClip> created = new List<AudioClip>();

        public ChordSetSource(ChordSet set, int pitchUpSemitones)
        {
            if (set == null) return;
            for (int degree = 1; degree <= set.Count; degree++)
            {
                int index = degree <= 9 ? set.IndexOf((char)('0' + degree)) : -1;
                if (index < 0) index = degree - 1;
                var entry = set.entries[index];
                var clips = new List<AudioClip>(); var pnames = new List<string>();
                foreach (var p in entry.patterns)
                {
                    if (p == null || p.clip == null) continue;
                    p.clip.LoadAudioData();
                    clips.Add(p.clip); pnames.Add(p.pattern);
                }
                var highs = new AudioClip[clips.Count];
                for (int i = 0; i < clips.Count; i++)
                {
                    highs[i] = pitchUpSemitones == 0 ? clips[i] : PitchAudio.CreateVariant(clips[i], pitchUpSemitones);
                    if (highs[i] != clips[i]) created.Add(highs[i]);
                }
                names.Add(entry.chordName);
                patternNames.Add(pnames.ToArray());
                low.Add(clips.ToArray());
                high.Add(highs);
            }
        }

        public int DegreeCount { get { return names.Count; } }
        bool Valid(int degree) { return degree >= 1 && degree <= names.Count; }
        public string NameOf(int degree) { return Valid(degree) ? names[degree - 1] : ""; }
        public int PatternCount(int degree) { return Valid(degree) ? low[degree - 1].Length : 0; }
        public string PatternName(int degree, int pattern)
        {
            return Valid(degree) && pattern >= 0 && pattern < patternNames[degree - 1].Length ? patternNames[degree - 1][pattern] : "";
        }
        public AudioClip Clip(int degree, int pattern, bool isHigh)
        {
            if (!Valid(degree)) return null;
            var list = isHigh ? high[degree - 1] : low[degree - 1];
            return pattern >= 0 && pattern < list.Length ? list[pattern] : null;
        }

        public void Dispose()
        {
            foreach (var clip in created) if (clip != null) UnityEngine.Object.Destroy(clip);
            created.Clear();
        }
    }

    /// <summary>
    /// 임시 코드 배치 (5단계의 규칙 기반 배치 전까지): 출발 칸은 1도, 벽은 코드 없음(0), 나머지는 시드로 고정한 무작위.
    /// 결과는 [x, y] = 도수.
    /// </summary>
    public static class TemporaryChordLayout
    {
        public static int[,] Build(StarMap map, int degreeCount, int seed)
        {
            var cells = new int[Math.Max(1, map.Width), Math.Max(1, map.Height)];
            if (degreeCount <= 0) return cells;
            var random = new System.Random(seed);
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var kind = map.KindAt(x, y);
                    cells[x, y] = kind == CellKind.Wall ? 0 : kind == CellKind.Start ? 1 : random.Next(degreeCount) + 1;
                }
            return cells;
        }
    }
}
