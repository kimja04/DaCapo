using System;
using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 짧은 프로토타입 곡을 위한 STFT 음높이 변환. 샘플 수/샘플레이트를 유지하므로
    /// AudioSource.pitch로 재생 속도를 올리지 않고도 같은 길이의 조각을 재생합니다.
    /// 변환한 클립은 AudioConductor가 음높이별로 한 번 생성해 보관합니다.
    /// </summary>
    public static class PitchAudio
    {
        const int Size = 2048, Hop = 512;
        const double Tau = Math.PI * 2.0;

        /// <summary>샘플 배열만 변환한다 (유니티 객체를 건드리지 않으므로 다른 스레드에서 불러도 된다)</summary>
        public static float[] ShiftSamples(float[] input, int channels, float semitones)
        {
            var output = new float[input.Length];
            double ratio = Math.Pow(2.0, semitones / 12.0);
            for (int c = 0; c < channels; c++) ShiftChannel(input, output, channels, c, ratio);
            return output;
        }

        public static AudioClip CreateVariant(AudioClip original, float semitones)
        {
            if (original == null || semitones == 0) return original;
            var cached = Dacapo.V2.PitchCache.Get(original, semitones);
            if (cached != null) return cached;
            var input = new float[original.samples * original.channels];
            if (!original.GetData(input, 0))
            {
                Debug.LogError("음높이 변환: 곡의 Import Settings를 Decompress On Load로 설정해 주세요.");
                return original;
            }
            var output = new float[input.Length];
            double ratio = Math.Pow(2.0, semitones / 12.0);
            for (int c = 0; c < original.channels; c++) ShiftChannel(input, output, original.channels, c, ratio);
            var variant = AudioClip.Create(original.name + "_Pitch" + semitones, original.samples, original.channels, original.frequency, false);
            variant.SetData(output, 0);
            return variant;
        }

        static void ShiftChannel(float[] input, float[] output, int channels, int channel, double ratio)
        {
            int frames = input.Length / channels;
            var re = new double[Size]; var im = new double[Size];
            var previousPhase = new double[Size / 2 + 1];
            var phase = new double[Size / 2 + 1];
            var magnitude = new double[Size / 2 + 1];
            var frequency = new double[Size / 2 + 1];
            var sum = new double[frames]; var weight = new double[frames];
            var window = new double[Size];
            for (int n = 0; n < Size; n++) window[n] = 0.5 - 0.5 * Math.Cos(Tau * n / Size);
            for (int start = -Size + Hop; start < frames; start += Hop)
            {
                for (int n = 0; n < Size; n++)
                {
                    int at = start + n;
                    re[n] = at >= 0 && at < frames ? input[at * channels + channel] * window[n] : 0.0;
                    im[n] = 0.0;
                }
                Fft(re, im, false);
                Array.Clear(magnitude, 0, magnitude.Length); Array.Clear(frequency, 0, frequency.Length);
                for (int k = 0; k <= Size / 2; k++)
                {
                    double angle = Math.Atan2(im[k], re[k]);
                    double delta = angle - previousPhase[k] - Tau * k * Hop / Size;
                    previousPhase[k] = angle;
                    delta -= Tau * Math.Round(delta / Tau);
                    double bin = k + delta * Size / (Tau * Hop);
                    int shifted = (int)Math.Round(k * ratio);
                    if (shifted > Size / 2) continue;
                    double amp = Math.Sqrt(re[k] * re[k] + im[k] * im[k]);
                    magnitude[shifted] += amp;
                    frequency[shifted] += amp * bin * ratio;
                }
                Array.Clear(re, 0, re.Length); Array.Clear(im, 0, im.Length);
                for (int k = 0; k <= Size / 2; k++)
                {
                    double bin = magnitude[k] > 1e-12 ? frequency[k] / magnitude[k] : k;
                    phase[k] = (phase[k] + Tau * bin * Hop / Size) % Tau;
                    re[k] = magnitude[k] * Math.Cos(phase[k]);
                    im[k] = magnitude[k] * Math.Sin(phase[k]);
                    if (k > 0 && k < Size / 2) { re[Size - k] = re[k]; im[Size - k] = -im[k]; }
                }
                Fft(re, im, true);
                for (int n = 0; n < Size; n++)
                {
                    int at = start + n;
                    if (at < 0 || at >= frames) continue;
                    sum[at] += re[n] * window[n]; weight[at] += window[n] * window[n];
                }
            }
            for (int n = 0; n < frames; n++)
                output[n * channels + channel] = (float)Math.Max(-1.0, Math.Min(1.0, sum[n] / Math.Max(1e-9, weight[n])));
        }

        static void Fft(double[] re, double[] im, bool inverse)
        {
            int length = re.Length;
            for (int i = 1, j = 0; i < length; i++)
            {
                int bit = length >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i >= j) continue;
                double r = re[i], m = im[i]; re[i] = re[j]; im[i] = im[j]; re[j] = r; im[j] = m;
            }
            for (int span = 2; span <= length; span <<= 1)
            {
                double angle = (inverse ? Tau : -Tau) / span;
                double stepR = Math.Cos(angle), stepI = Math.Sin(angle);
                for (int start = 0; start < length; start += span)
                {
                    double wr = 1.0, wi = 0.0;
                    for (int k = 0; k < span / 2; k++)
                    {
                        int a = start + k, b = a + span / 2;
                        double r = re[b] * wr - im[b] * wi, m = re[b] * wi + im[b] * wr;
                        re[b] = re[a] - r; im[b] = im[a] - m; re[a] += r; im[a] += m;
                        double next = wr * stepR - wi * stepI; wi = wr * stepI + wi * stepR; wr = next;
                    }
                }
            }
            if (inverse) for (int i = 0; i < length; i++) { re[i] /= length; im[i] /= length; }
        }
    }
}
