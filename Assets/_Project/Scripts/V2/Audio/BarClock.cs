using System;

namespace Dacapo.V2
{
    /// <summary>
    /// 박과 마디 계산 (샘플 단위). 1마디 길이가 정수 샘플이 아니므로 경계는 항상 번호로 다시 계산해 반올림합니다.
    /// 재생 위치는 "segDsp 시각에 segSample 위치에서 재생을 시작한 구간"으로 나타냅니다.
    /// </summary>
    public sealed class BarClock
    {
        public readonly double Bpm;
        public readonly int BeatsPerBar;
        public readonly double FirstBeatSeconds;
        public readonly int Frequency;

        public BarClock(double bpm, int beatsPerBar, double firstBeatSeconds, int frequency)
        {
            Bpm = Math.Max(1.0, bpm); BeatsPerBar = Math.Max(1, beatsPerBar);
            FirstBeatSeconds = Math.Max(0.0, firstBeatSeconds); Frequency = Math.Max(1, frequency);
        }

        public double BeatSeconds { get { return 60.0 / Bpm; } }
        public double BarSeconds { get { return BeatSeconds * BeatsPerBar; } }

        /// <summary>bar번째 마디(1부터)가 시작하는 샘플</summary>
        public int BarStartSample(int bar) { return (int)Math.Round(FirstBeatSeconds * Frequency + (bar - 1) * BarSeconds * Frequency); }
        /// <summary>beat번째 박(1부터)이 시작하는 샘플</summary>
        public int BeatStartSample(int beat) { return (int)Math.Round(FirstBeatSeconds * Frequency + (beat - 1) * BeatSeconds * Frequency); }
        /// <summary>sample이 속한 마디 번호. 반올림한 경계 샘플과 항상 맞도록 BarStartSample로 보정합니다.</summary>
        public int BarAt(double sample)
        {
            int bar = (int)Math.Floor((sample - FirstBeatSeconds * Frequency) / (BarSeconds * Frequency)) + 1;
            if (BarStartSample(bar + 1) <= sample) bar++;
            else if (BarStartSample(bar) > sample) bar--;
            return bar;
        }

        /// <summary>sample이 속한 박 번호 (BeatStartSample과 항상 맞음)</summary>
        public int BeatAt(double sample)
        {
            int beat = (int)Math.Floor((sample - FirstBeatSeconds * Frequency) / (BeatSeconds * Frequency)) + 1;
            if (BeatStartSample(beat + 1) <= sample) beat++;
            else if (BeatStartSample(beat) > sample) beat--;
            return beat;
        }

        /// <summary>구간(segDsp, segSample)에서 after 시각의 샘플 위치</summary>
        public double SampleAt(double segDsp, int segSample, double after)
        {
            return segSample + (Math.Max(after, segDsp) - segDsp) * Frequency;
        }

        /// <summary>after 이후(같은 시각 포함) 처음 오는 박 경계의 dspTime</summary>
        public double NextBeatDsp(double segDsp, int segSample, double after)
        {
            double sample = SampleAt(segDsp, segSample, after);
            int beat = BeatAt(sample);
            double t = segDsp + (BeatStartSample(beat) - segSample) / (double)Frequency;
            if (t < after - 1e-9) t = segDsp + (BeatStartSample(beat + 1) - segSample) / (double)Frequency;
            return t;
        }

        /// <summary>after 이후(같은 시각 포함) 처음 오는 마디 경계의 dspTime</summary>
        public double NextBarDsp(double segDsp, int segSample, double after)
        {
            double sample = SampleAt(segDsp, segSample, after);
            int bar = BarAt(sample);
            double t = segDsp + (BarStartSample(bar) - segSample) / (double)Frequency;
            if (t < after - 1e-9) t = segDsp + (BarStartSample(bar + 1) - segSample) / (double)Frequency;
            return t;
        }
    }

    /// <summary>패턴 고르기: 무작위로 고르되 직전에 쓴 패턴은 피합니다 (패턴이 하나면 그것).</summary>
    public static class PatternPicker
    {
        public static int Pick(Random random, int count, int last)
        {
            if (count <= 1) return 0;
            if (last < 0 || last >= count) return random.Next(count);
            int pick = random.Next(count - 1);
            return pick >= last ? pick + 1 : pick;
        }
    }
}
