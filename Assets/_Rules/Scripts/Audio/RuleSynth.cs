using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.Rules
{
    public enum Timbre { Pluck, Glitter, Sub, Stab }

    /// <summary>
    /// 하이퍼팝풍 신스 사운드 엔진. 음원 파일 없이 코드로 소리를 만듭니다 (나중에 녹음 음원으로 바꾸기 쉽게 한 곳에 모아 둠).
    ///
    /// 배경음은 곡 하나입니다: 150 BPM, E♭ 키, 8마디 루프 (E♭maj7 | Cm7 | Fm7 | B♭7 가 두 마디씩, 스테이지 화음 순서와 같음).
    /// 다섯 겹으로 나뉘며, 스테이지를 클리어할 때마다 신스가 한 겹씩 영구히 쌓입니다.
    ///   0 비트   킥, 박수, 하이햇, 두 마디마다 롤        (처음부터 계속)
    ///   1 신스 ① 패드   7겹 슈퍼소우 코드               (스테이지 1을 깨면 합류)
    ///   2 신스 ② 아르페지오   반짝이는 16분, 핑퐁 딜레이   (스테이지 2를 깨면)
    ///   3 신스 ③ 베이스   킥에 맞춰 눌리는 서브 + 톱니     (스테이지 3을 깨면)
    ///   4 신스 ④ 리드   곡을 대표하는 선율               (스테이지 4를 깨면, 곡 완성)
    /// 효과음: 걷는 소리 4음색(플럭, 글리터, 서브, 스탭) - 음높이는 그 순간 흐르는 코드의 구성음, 문장 완성(레이저 + 스탭),
    ///        문장 끊김(테이프 스톱), 변신(라이저 → 임팩트 + 대형 코드), 도착(구성음이 차례로 채워진 뒤 대형 코드)
    /// </summary>
    public static class RuleSynth
    {
        public const int Rate = 44100;
        public const float Bpm = 150f;
        public const int Bars = 8;                      // 루프 길이 (마디)
        public const int BeatSamples = 17640;           // 0.4초 (150BPM)
        public const int SixteenthSamples = 4410;
        public const int BarSamples = BeatSamples * 4;  // 1.6초
        public const int LoopSamples = BarSamples * Bars;
        const float Tau = 6.2831853f;

        // ---------------- 음 높이 ----------------

        public static float Hz(float midi) { return 440f * Mathf.Pow(2f, (midi - 69f) / 12f); }

        /// <summary>
        /// 칸의 가로 위치(0~12)를 지금 코드의 구성음으로. 오른쪽으로 걸을수록 근음, 3음, 5음, 7음 순으로 올라가
        /// 걷는 것만으로 코드를 아르페지오로 짚게 됩니다.
        /// </summary>
        public static int MidiForColumn(int x, int degree)
        {
            var ct = ChordTones(degree);
            x = Mathf.Clamp(x, 0, 12);
            return ct[x % 4] + 12 * (x / 4) - 12;
        }

        // 루프 진행: 두 마디씩
        static readonly int[] Roots = { 39, 36, 41, 34 };
        public static readonly int[] ProgressionDegrees = { 1, 6, 2, 5 };

        /// <summary>루프의 몇 번째 마디(0부터)에서 울리는 코드 도수</summary>
        public static int DegreeAtBar(int bar) { return ProgressionDegrees[(((bar % Bars) + Bars) % Bars) / 2]; }

        /// <summary>코드 도수(1 E♭maj7, 2 Fm7, 5 B♭7, 6 Cm7)가 루프에서 시작하는 마디 번호 (0부터)</summary>
        public static int BarOfDegree(int degree)
        {
            switch (degree) { case 6: return 2; case 2: return 4; case 5: return 6; default: return 0; }
        }

        static readonly int[][] Voicings =
        {
            new[] { 51, 58, 62, 67, 70 },   // E♭maj7
            new[] { 48, 58, 63, 67, 70 },   // Cm7
            new[] { 53, 60, 63, 68, 72 },   // Fm7
            new[] { 46, 56, 62, 65, 68 },   // B♭7
        };

        public static int[] ChordTones(int degree)
        {
            switch (degree)
            {
                case 2: return new[] { 65, 68, 72, 75 };  // Fm7
                case 5: return new[] { 58, 62, 65, 68 };  // B♭7
                case 6: return new[] { 60, 63, 67, 70 };  // Cm7
                default: return new[] { 63, 67, 70, 74 }; // E♭maj7
            }
        }

        static int[] VoicingOfDegree(int degree)
        {
            switch (degree) { case 2: return Voicings[2]; case 5: return Voicings[3]; case 6: return Voicings[1]; default: return Voicings[0]; }
        }

        // ---------------- 기본 도구 ----------------

        struct Rng
        {
            uint s;
            public Rng(uint seed) { s = seed == 0 ? 2463534242u : seed; }
            public float Next()
            {
                s ^= s << 13; s ^= s >> 17; s ^= s << 5;
                return (s & 0xFFFFFF) / 8388608f - 1f;
            }
        }

        static float Blep(float t, float dt)
        {
            if (t < dt) { t /= dt; return t + t - t * t - 1f; }
            if (t > 1f - dt) { t = (t - 1f) / dt; return t * t + t + t + 1f; }
            return 0f;
        }

        static float Saw(float phase, float dt) { return 2f * phase - 1f - Blep(phase, dt); }
        static float Tanh(float x) { if (x > 3f) return 1f; if (x < -3f) return -1f; float e = (float)Math.Exp(2.0 * x); return (e - 1f) / (e + 1f); }
        static float Sin(float x) { return (float)Math.Sin(x); }
        static float Exp(float x) { return (float)Math.Exp(x); }
        static float Pump(int absSample)
        {
            float tb = (absSample % BeatSamples) / (float)Rate;
            float g = 1f - 0.86f * Exp(-tb / 0.115f);
            float tail = BeatSamples / (float)Rate - tb;   // 박 끝 3ms 동안 눌린 값으로 내려가 딱 소리를 막는다
            if (tail < 0.003f) { float a = 1f - tail / 0.003f; g = g * (1f - a) + 0.14f * a; }
            return g;
        }

        static void Normalize(float[] d, float peak)
        {
            float max = 1e-5f;
            for (int i = 0; i < d.Length; i++) { float a = Mathf.Abs(d[i]); if (a > max) max = a; }
            float g = peak / max;
            for (int i = 0; i < d.Length; i++) d[i] *= g;
        }

        // ---------------- 드럼 부품 (스테레오 인터리브 버퍼에 더한다) ----------------

        static void Add(float[] buf, int frame, float l, float r)
        {
            int i = frame * 2;
            if (i < 0 || i + 1 >= buf.Length) return;
            buf[i] += l; buf[i + 1] += r;
        }

        static void Kick(float[] buf, int start, float vel)
        {
            int n = (int)(0.32f * Rate);
            float ph = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float f = 46f + 190f * Exp(-t * 34f);
                ph += f / Rate;
                float s = Sin(Tau * ph) * Exp(-t * 7.5f) + 0.55f * Exp(-t * 380f) * Sin(Tau * 1700f * t);
                s = Tanh(s * 2.4f) * vel;
                Add(buf, (start + i) % (buf.Length / 2), s, s);
            }
        }

        static void Clap(float[] buf, int start, float vel, ref Rng rng)
        {
            int n = (int)(0.42f * Rate);
            float lpL = 0f, lpR = 0f;
            float[] offs = { 0f, 0.010f, 0.021f, 0.034f };
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = 0f;
                for (int k = 0; k < offs.Length; k++) if (t >= offs[k]) env += Exp(-(t - offs[k]) * 95f) * (k == offs.Length - 1 ? 1f : 0.7f);
                env += 0.5f * Exp(-t * 11f);
                float nl = rng.Next(), nr = rng.Next();
                lpL += 0.22f * (nl - lpL); lpR += 0.22f * (nr - lpR);
                float hl = (nl - lpL * 0.9f), hr = (nr - lpR * 0.9f);
                float body = Sin(Tau * 196f * t) * Exp(-t * 28f) * 0.35f;
                Add(buf, (start + i) % (buf.Length / 2), (hl * env * 0.55f + body) * vel, (hr * env * 0.55f + body) * vel);
            }
        }

        static void Hat(float[] buf, int start, bool open, float vel, float pan, ref Rng rng)
        {
            int n = (int)((open ? 0.22f : 0.06f) * Rate);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float x = rng.Next();
                lp += 0.55f * (x - lp);
                float hp = x - lp; // 고역만
                float s = hp * Exp(-t * (open ? 17f : 70f)) * vel;
                Add(buf, (start + i) % (buf.Length / 2), s * (1f - pan * 0.5f), s * (1f + pan * 0.5f));
            }
        }

        // ---------------- 배경음: 곡 하나, 다섯 겹 ----------------

        public const int LayerBeat = 0, LayerPad = 1, LayerArp = 2, LayerBass = 3, LayerLead = 4;
        public const int LayerCount = 5;

        /// <summary>스테이지 번호(0부터)를 깼을 때 합류하는 신스 겹. 1번 패드, 2번 아르페지오, 3번 베이스, 4번 리드</summary>
        public static int LayerOfStage(int stageIndex) { return LayerPad + Mathf.Clamp(stageIndex, 0, 3); }

        public sealed class LayerSet
        {
            public float[][] Data;   // 겹마다 스테레오 인터리브, 길이 LoopSamples*2
            public float[] Gain;     // 겹마다 기본 음량
        }

        /// <summary>곡의 다섯 겹을 만든다. 계산이 무거우므로 스레드에서 불러도 됩니다 (Unity API 미사용).</summary>
        public static LayerSet BuildLayerSet()
        {
            var data = new[] { BuildDrums(), BuildPad(), BuildArp(), BuildBass(), BuildLead() };
            return new LayerSet { Data = data, Gain = LayerGains(data) };
        }

        /// <summary>겹별 기본 음량. 다섯 겹이 다 켜졌을 때 합계 최대치가 0.78이 되도록 맞춥니다 (효과음이 얹혀도 찌그러지지 않게).</summary>
        public static float[] LayerGains(float[][] layers)
        {
            // 겹마다 평균 세기가 달라서(패드는 밋밋하고 킥은 뾰족함), 평균 세기를 기준으로 맞춘 뒤 합계 최대치로 줄인다.
            // 새 신스가 합류하는 순간이 확실히 들리도록 신스 쪽을 비트와 비슷한 세기로 둔다.
            float[] want = { 1.0f, 0.95f, 0.55f, 0.85f, 0.8f };
            var g = new float[layers.Length];
            int n = layers[0].Length;
            for (int s = 0; s < layers.Length; s++)
            {
                double sum = 0;
                for (int i = 0; i < n; i++) sum += layers[s][i] * layers[s][i];
                g[s] = want[s] / Mathf.Max(0.01f, Mathf.Sqrt((float)(sum / n)));
            }
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float v = 0f;
                for (int s = 0; s < layers.Length; s++) v += layers[s][i] * g[s];
                float a = Mathf.Abs(v);
                if (a > peak) peak = a;
            }
            if (peak > 0.78f) { float k = 0.78f / peak; for (int s = 0; s < g.Length; s++) g[s] *= k; }
            return g;
        }

        static float[] BuildDrums()
        {
            var buf = new float[LoopSamples * 2];
            var rng = new Rng(12345);
            for (int bar = 0; bar < Bars; bar++)
            {
                for (int beat = 0; beat < 4; beat++)
                {
                    int b0 = bar * BarSamples + beat * BeatSamples;
                    Kick(buf, b0, 1f);
                    if (beat == 1 || beat == 3)
                    {
                        bool roll = (bar % 2 == 1) && beat == 3;
                        if (!roll) Clap(buf, b0, 0.9f, ref rng);
                    }
                    for (int s = 0; s < 4; s++)
                    {
                        int at = b0 + s * SixteenthSamples;
                        bool roll = (bar % 2 == 1) && beat == 3;
                        if (roll) { Clap(buf, at, 0.45f + 0.14f * s, ref rng); continue; }
                        if (s == 0) continue;
                        if (s == 2) Hat(buf, at, true, 0.55f, 0.35f, ref rng);
                        else Hat(buf, at, false, s == 3 ? 0.42f : 0.3f, s == 1 ? -0.4f : 0.4f, ref rng);
                    }
                }
            }
            SoftClip(buf, 1.2f);
            Normalize(buf, 0.9f);
            return buf;
        }

        static float[] BuildBass()
        {
            var buf = new float[LoopSamples * 2];
            int[] steps = { 0, 3, 6, 8, 10, 12, 14, 16 };
            for (int bar = 0; bar < Bars; bar++)
            {
                int root = Roots[bar / 2];
                for (int k = 0; k < steps.Length - 1; k++)
                {
                    int s0 = steps[k], s1 = steps[k + 1];
                    int start = bar * BarSamples + s0 * SixteenthSamples;
                    int len = (s1 - s0) * SixteenthSamples;
                    int note = (s0 == 6 || s0 == 14) ? root + 12 : root;
                    float f = Hz(note);
                    float ph = 0f, phSaw = 0f, lp = 0f;
                    for (int i = 0; i < len; i++)
                    {
                        float t = i / (float)Rate;
                        float ff = f * (1f + 0.45f * Exp(-t * 55f));
                        ph += ff / Rate; if (ph >= 1f) ph -= 1f;
                        float dt = ff / Rate;
                        phSaw += dt; if (phSaw >= 1f) phSaw -= 1f;
                        lp += 0.12f * (Saw(phSaw, dt) - lp);
                        float env = Mathf.Min(1f, i / 180f) * Mathf.Min(1f, (len - i) / 320f);
                        float s = (Sin(Tau * ph) * 0.9f + lp * 0.55f) * env;
                        s = Tanh(s * 1.9f) * Pump(start + i);
                        Add(buf, (start + i) % LoopSamples, s, s);
                    }
                }
            }
            Normalize(buf, 0.9f);
            return buf;
        }

        static float[] BuildPad()
        {
            var buf = new float[LoopSamples * 2];
            float[] det = { -15f, -9f, -3.5f, 3.5f, 9f, 15f };
            float[] pan = { -0.95f, 0.95f, -0.55f, 0.55f, -0.2f, 0.2f };
            var rng = new Rng(777);
            for (int seg = 0; seg < 4; seg++)
            {
                int n = BarSamples * 2;
                var L = new float[n]; var R = new float[n];
                var notes = Voicings[seg];
                for (int ni = 0; ni < notes.Length; ni++)
                {
                    float f = Hz(notes[ni]);
                    float vol = ni == 0 ? 1.15f : 0.82f;
                    for (int k = 0; k < det.Length; k++)
                    {
                        float inc = f * Mathf.Pow(2f, det[k] / 1200f) / Rate;
                        float ph = (rng.Next() + 1f) * 0.5f;
                        float gl = Mathf.Cos((pan[k] + 1f) * 0.25f * Mathf.PI) * vol, gr = Mathf.Sin((pan[k] + 1f) * 0.25f * Mathf.PI) * vol;
                        for (int i = 0; i < n; i++)
                        {
                            ph += inc; if (ph >= 1f) ph -= 1f;
                            float v = Saw(ph, inc);
                            L[i] += v * gl; R[i] += v * gr;
                        }
                    }
                }
                // 두 마디 동안 필터가 열리고 킥에 맞춰 눌린다
                float l1 = 0f, l2 = 0f, r1 = 0f, r2 = 0f;
                for (int i = 0; i < n; i++)
                {
                    float p = i / (float)n;
                    float fc = 750f + 6800f * p * p;
                    float a = Mathf.Min(0.7f, Tau * fc / Rate);
                    l1 += a * (L[i] - l1); l2 += a * (l1 - l2);
                    r1 += a * (R[i] - r1); r2 += a * (r1 - r2);
                    int abs = seg * n + i;
                    float env = Mathf.Min(1f, i / 400f) * Mathf.Min(1f, (n - i) / 400f);
                    float g = Pump(abs) * env * 0.034f;
                    Add(buf, abs, l2 * g, r2 * g);
                }
            }
            SoftClip(buf, 1.1f);
            Normalize(buf, 0.9f);
            return buf;
        }

        static float[] BuildArp()
        {
            var mono = new float[LoopSamples];
            int[] seq = { 0, 1, 2, 3, 4, 3, 2, 1 };
            for (int bar = 0; bar < Bars; bar++)
            {
                var v = Voicings[bar / 2];
                int[] notes = { v[1] + 12, v[2] + 12, v[3] + 12, v[4] + 12, v[2] + 24 };
                for (int s = 0; s < 16; s++)
                {
                    int start = bar * BarSamples + s * SixteenthSamples;
                    float f = Hz(notes[seq[s % 8]]);
                    float vel = (s % 4 == 0) ? 1f : (s % 2 == 0 ? 0.72f : 0.55f);
                    int len = (int)(0.28f * Rate);
                    float ph1 = 0f, ph2 = 0f, lp = 0f;
                    float inc1 = f * 0.9945f / Rate, inc2 = f * 1.0055f / Rate;
                    for (int i = 0; i < len; i++)
                    {
                        float t = i / (float)Rate;
                        ph1 += inc1; if (ph1 >= 1f) ph1 -= 1f;
                        ph2 += inc2; if (ph2 >= 1f) ph2 -= 1f;
                        float x = Saw(ph1, inc1) + Saw(ph2, inc2);
                        float fc = 900f + 8500f * Exp(-t * 17f);
                        lp += Mathf.Min(0.8f, Tau * fc / Rate) * (x - lp);
                        float env = Mathf.Min(1f, i / 90f) * Exp(-t * 12f);
                        mono[(start + i) % LoopSamples] += Tanh(lp * 1.7f) * env * vel;
                    }
                }
            }
            // 핑퐁 딜레이 (점 8분음표), 루프 이음새가 끊기지 않게 두 바퀴 돌린다
            int d = SixteenthSamples * 3;
            var tl = new float[LoopSamples]; var tr = new float[LoopSamples];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < LoopSamples; i++)
                {
                    int j = (i - d + LoopSamples) % LoopSamples;
                    tl[i] = mono[i] + 0.44f * tr[j];
                    tr[i] = 0.44f * tl[j];
                }
            var buf = new float[LoopSamples * 2];
            for (int i = 0; i < LoopSamples; i++)
            {
                buf[i * 2] = tl[i] + 0.3f * mono[i];
                buf[i * 2 + 1] = tr[i] + 0.3f * mono[i];
            }
            SoftClip(buf, 1.15f);
            Normalize(buf, 0.9f);
            return buf;
        }

        /// <summary>리드: 곡을 대표하는 선율. 코드마다 두 마디, 마지막 마디는 D(이끎음)로 끝나 처음 E♭maj7로 돌아온다.</summary>
        static float[] BuildLead()
        {
            // 두 마디(32스텝)씩 네 구절. (시작 스텝, 음, 길이 스텝)
            int[][][] phrases =
            {
                new[] { new[] { 0, 79, 3 }, new[] { 3, 82, 3 }, new[] { 6, 86, 2 }, new[] { 8, 82, 4 }, new[] { 12, 79, 4 }, new[] { 16, 86, 3 }, new[] { 19, 82, 3 }, new[] { 22, 79, 2 }, new[] { 24, 82, 8 } },
                new[] { new[] { 0, 84, 3 }, new[] { 3, 79, 3 }, new[] { 6, 75, 2 }, new[] { 8, 79, 4 }, new[] { 12, 82, 4 }, new[] { 16, 84, 4 }, new[] { 20, 82, 4 }, new[] { 24, 79, 8 } },
                new[] { new[] { 0, 77, 3 }, new[] { 3, 80, 3 }, new[] { 6, 84, 2 }, new[] { 8, 87, 4 }, new[] { 12, 84, 4 }, new[] { 16, 80, 4 }, new[] { 20, 84, 4 }, new[] { 24, 80, 8 } },
                new[] { new[] { 0, 82, 3 }, new[] { 3, 86, 3 }, new[] { 6, 89, 2 }, new[] { 8, 86, 4 }, new[] { 12, 82, 4 }, new[] { 16, 86, 4 }, new[] { 20, 80, 4 }, new[] { 24, 77, 4 }, new[] { 28, 74, 4 } },
            };
            var mono = new float[LoopSamples];
            float[] detRatio = { Mathf.Pow(2f, -9f / 1200f), 1f, Mathf.Pow(2f, 9f / 1200f) };
            for (int ph = 0; ph < phrases.Length; ph++)
                foreach (var n in phrases[ph])
                {
                    int start = ph * 2 * BarSamples + n[0] * SixteenthSamples;
                    float noteSec = n[2] * SixteenthSamples / (float)Rate;
                    int total = (int)((noteSec + 0.14f) * Rate);
                    float f = Hz(n[1]);
                    float[] phase = { 0f, 0.31f, 0.67f };
                    float lp = 0f;
                    for (int i = 0; i < total; i++)
                    {
                        float t = i / (float)Rate;
                        float vib = 1f + 0.007f * Sin(Tau * 5.5f * t) * Mathf.Min(1f, t / 0.15f);
                        float x = 0f;
                        for (int k = 0; k < 3; k++)
                        {
                            float inc = f * detRatio[k] * vib / Rate;
                            phase[k] += inc; if (phase[k] >= 1f) phase[k] -= 1f;
                            x += Saw(phase[k], inc);
                        }
                        x *= 0.33f;
                        float fc = 1800f + 3600f * Exp(-t * 6f);
                        lp += Mathf.Min(0.8f, Tau * fc / Rate) * (x - lp);
                        float env = Mathf.Min(1f, t / 0.006f) * (t < noteSec ? 1f : Exp(-(t - noteSec) / 0.04f));
                        mono[(start + i) % LoopSamples] += Tanh(lp * 1.5f) * env;
                    }
                }
            int d = SixteenthSamples * 3;
            var tl = new float[LoopSamples]; var tr = new float[LoopSamples];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < LoopSamples; i++)
                {
                    int j = (i - d + LoopSamples) % LoopSamples;
                    tl[i] = mono[i] + 0.36f * tr[j];
                    tr[i] = 0.36f * tl[j];
                }
            var buf = new float[LoopSamples * 2];
            for (int i = 0; i < LoopSamples; i++)
            {
                buf[i * 2] = tl[i] + 0.4f * mono[i];
                buf[i * 2 + 1] = tr[i] + 0.4f * mono[i];
            }
            SoftClip(buf, 1.1f);
            Normalize(buf, 0.9f);
            return buf;
        }

        static void SoftClip(float[] buf, float drive)
        {
            for (int i = 0; i < buf.Length; i++) buf[i] = Tanh(buf[i] * drive);
        }

        // ---------------- 효과음 (모노) ----------------

        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        static readonly Dictionary<string, float[]> dataCache = new Dictionary<string, float[]>();

        public static AudioClip ToClip(string key, float[] data, float peak = 0.85f)
        {
            AudioClip c;
            if (cache.TryGetValue(key, out c) && c != null) return c;
            Normalize(data, peak);
            c = AudioClip.Create("rule_" + key, data.Length, 1, Rate, false);
            c.SetData(data, 0);
            cache[key] = c;
            return c;
        }

        /// <summary>검사와 미리듣기 파일 내보내기용: 클립이 아니라 샘플 배열을 돌려준다 (Unity API 없이 계산)</summary>
        public static float[] Data(string key, Func<float[]> make)
        {
            float[] d;
            if (dataCache.TryGetValue(key, out d)) return d;
            d = make();
            dataCache[key] = d;
            return d;
        }

        static float[] Reverb(float[] dry, float wet, float tailSeconds)
        {
            int n = dry.Length + (int)(tailSeconds * Rate);
            var x = new float[n];
            Array.Copy(dry, x, dry.Length);
            int[] cd = { 1557, 1617, 1491, 1422, 1277, 1356 };
            var y = new float[n];
            foreach (int d0 in cd)
            {
                int d = (int)(d0 * 1.7f);
                var c = new float[n];
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float fb = i >= d ? c[i - d] : 0f;
                    lp += 0.38f * (fb - lp);
                    c[i] = x[i] + 0.86f * lp;
                    y[i] += c[i] * 0.17f;
                }
            }
            int[] ad = { 341, 113 };
            foreach (int d in ad)
            {
                var o = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float xd = i >= d ? y[i - d] : 0f, od = i >= d ? o[i - d] : 0f;
                    o[i] = -0.5f * y[i] + xd + 0.5f * od;
                }
                y = o;
            }
            var res = new float[n];
            for (int i = 0; i < n; i++) res[i] = x[i] * (1f - wet * 0.5f) + y[i] * wet * 1.8f;
            for (int i = 0; i < Mathf.Min(n, (int)(0.06f * Rate)); i++) res[n - 1 - i] *= i / (0.06f * Rate);
            return res;
        }

        static float[] SupersawNote(float f, float seconds, float attack, float decayRate, float fcStart, float fcEnd, float fcRate, int voices = 7)
        {
            int n = (int)(seconds * Rate);
            var o = new float[n];
            var rng = new Rng(99u + (uint)(f * 10));
            var ph = new float[voices]; var inc = new float[voices];
            for (int k = 0; k < voices; k++)
            {
                float cents = voices == 1 ? 0f : (k / (float)(voices - 1) - 0.5f) * 32f;
                inc[k] = f * Mathf.Pow(2f, cents / 1200f) / Rate;
                ph[k] = (rng.Next() + 1f) * 0.5f;
            }
            float l1 = 0f, l2 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate, x = 0f;
                for (int k = 0; k < voices; k++) { ph[k] += inc[k]; if (ph[k] >= 1f) ph[k] -= 1f; x += Saw(ph[k], inc[k]); }
                x *= 0.2f;
                float fc = fcEnd + (fcStart - fcEnd) * Exp(-t * fcRate);
                float a = Mathf.Min(0.75f, Tau * fc / Rate);
                l1 += a * (x - l1); l2 += a * (l1 - l2);
                o[i] = l2 * Mathf.Min(1f, t / attack) * Exp(-t * decayRate);
            }
            return o;
        }

        /// <summary>걷는 소리. timbre별 한 음. (Pluck 밝은 톱니 플럭 / Glitter FM 종 / Sub 808 / Stab 슈퍼소우 스탭)</summary>
        public static AudioClip Tone(Timbre timbre, int midi)
        {
            string key = "tone" + (int)timbre + "_" + midi;
            AudioClip c;
            if (cache.TryGetValue(key, out c) && c != null) return c;
            return ToClip(key, Data(key, () => ToneData(timbre, midi)), 0.8f);
        }

        public static float[] ToneData(Timbre timbre, int midi)
        {
            float f = Hz(midi);
            switch (timbre)
            {
                case Timbre.Glitter:
                {
                    int n = (int)(0.7f * Rate);
                    var d = new float[n];
                    float pc = 0f, pm = 0f, po = 0f;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)Rate;
                        float idx = 4.2f * Exp(-t * 9f);
                        pm += f * 3.51f / Rate; pc += f / Rate; po += f * 2f / Rate;
                        float s = Sin(Tau * pc + idx * Sin(Tau * pm)) * Exp(-t * 6.2f) + 0.32f * Sin(Tau * po) * Exp(-t * 13f);
                        d[i] = s * Mathf.Min(1f, t / 0.0015f);
                    }
                    return Reverb(d, 0.28f, 0.8f);
                }
                case Timbre.Sub:
                {
                    int n = (int)(0.55f * Rate);
                    var d = new float[n];
                    float ph = 0f; var rng = new Rng(21);
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)Rate;
                        ph += f * (1f + 1.1f * Exp(-t * 48f)) / Rate;
                        float s = Sin(Tau * ph) * Exp(-t * 5.8f) + 0.4f * rng.Next() * Exp(-t * 400f);
                        d[i] = Tanh(s * 2.6f);
                    }
                    return d;
                }
                case Timbre.Stab:
                {
                    var d = SupersawNote(f, 0.9f, 0.004f, 3.6f, 9500f, 1400f, 10f, 7);
                    return Reverb(d, 0.3f, 1.2f);
                }
                default:
                {
                    int n = (int)(0.75f * Rate);
                    var d = new float[n];
                    float p1 = 0f, p2 = 0f, p3 = 0f, ps = 0f, lp = 0f;
                    float i1 = f * 0.9948f / Rate, i2 = f / Rate, i3 = f * 1.0052f / Rate, isb = f * 0.5f / Rate;
                    for (int i = 0; i < n; i++)
                    {
                        float t = i / (float)Rate;
                        p1 += i1; if (p1 >= 1f) p1 -= 1f; p2 += i2; if (p2 >= 1f) p2 -= 1f; p3 += i3; if (p3 >= 1f) p3 -= 1f; ps += isb; if (ps >= 1f) ps -= 1f;
                        float x = (Saw(p1, i1) + Saw(p2, i2) + Saw(p3, i3)) * 0.33f + Sin(Tau * ps) * 0.35f;
                        float fc = 950f + 7800f * Exp(-t * 15f);
                        lp += Mathf.Min(0.8f, Tau * fc / Rate) * (x - lp);
                        d[i] = Tanh(lp * 1.7f) * Mathf.Min(1f, t / 0.002f) * Exp(-t * 5.2f);
                    }
                    return Reverb(d, 0.18f, 0.5f);
                }
            }
        }

        /// <summary>글자를 미는 짧은 레이저 틱</summary>
        public static AudioClip Click(int variant)
        {
            string key = "click" + variant;
            return ToClip(key, Data(key, () =>
            {
                int n = (int)(0.07f * Rate);
                var d = new float[n];
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    ph += (1500f + variant * 260f) * Exp(-t * 34f) / Rate + 380f / Rate;
                    float sq = Sin(Tau * ph) > 0f ? 1f : -1f;
                    d[i] = sq * 0.5f * Exp(-t * 55f);
                }
                return d;
            }), 0.45f);
        }

        public static AudioClip Thud()
        {
            return ToClip("thud", Data("thud", () =>
            {
                int n = (int)(0.2f * Rate);
                var d = new float[n];
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    ph += (60f + 90f * Exp(-t * 38f)) / Rate;
                    d[i] = Tanh(Sin(Tau * ph) * Exp(-t * 17f) * 2.4f);
                }
                return d;
            }), 0.6f);
        }

        /// <summary>문장이 끊길 때: 테이프가 멈추듯 음이 내려앉는다</summary>
        public static AudioClip TapeStop()
        {
            return ToClip("tapestop", Data("tapestop", () =>
            {
                int n = (int)(0.55f * Rate);
                var d = new float[n];
                float ph = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = 760f * Exp(-t * 7.5f) + 40f;
                    float inc = f / Rate;
                    ph += inc; if (ph >= 1f) ph -= 1f;
                    float x = Saw(ph, inc) * 0.7f + Sin(Tau * ph) * 0.4f;
                    float fc = 220f + 4800f * Exp(-t * 9f);
                    lp += Mathf.Min(0.8f, Tau * fc / Rate) * (x - lp);
                    d[i] = lp * Exp(-t * 4.6f);
                }
                return d;
            }), 0.7f);
        }

        /// <summary>문장이 맞물릴 때: 레이저가 올라가고 큰 스탭이 터진다. midi는 그 문장이 배경에 얹는 화음 음</summary>
        public static AudioClip Formed(int midi)
        {
            string key = "formed" + midi;
            return ToClip(key, Data(key, () =>
            {
                int n = (int)(0.16f * Rate);
                var zap = new float[n];
                float ph = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float f = 280f * Mathf.Pow(2f, 3.4f * t / 0.16f);
                    float inc = f / Rate;
                    ph += inc; if (ph >= 1f) ph -= 1f;
                    zap[i] = Saw(ph, inc) * 0.5f * (0.4f + 0.6f * t / 0.16f);
                }
                int root = midi;
                var stabLow = SupersawNote(Hz(root - 12), 1.0f, 0.004f, 3.2f, 8500f, 1300f, 9f, 7);
                var stabHigh = SupersawNote(Hz(root), 1.0f, 0.004f, 3.6f, 9500f, 1700f, 10f, 7);
                var mix = new float[(int)(1.1f * Rate)];
                for (int i = 0; i < zap.Length; i++) mix[i] += zap[i];
                int off = n;
                for (int i = 0; i < stabLow.Length && off + i < mix.Length; i++) mix[off + i] += stabLow[i] * 0.9f + stabHigh[i] * 0.8f;
                return Reverb(mix, 0.34f, 1.1f);
            }), 0.85f);
        }

        /// <summary>변신 직전의 라이저 (소리가 모여드는 한 박)</summary>
        public static AudioClip Riser()
        {
            return ToClip("riser", Data("riser", () =>
            {
                int n = (int)(0.8f * Rate);
                var d = new float[n];
                var rng = new Rng(5);
                float ph = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate, p = t / 0.8f;
                    float x = rng.Next();
                    lp += 0.4f * (x - lp);
                    float hp = x - lp;
                    float f = 180f * Mathf.Pow(2f, 4.6f * p);
                    float inc = f / Rate;
                    ph += inc; if (ph >= 1f) ph -= 1f;
                    d[i] = (hp * 0.6f + Saw(ph, inc) * 0.5f) * p * p;
                }
                return d;
            }), 0.7f);
        }

        /// <summary>임팩트: 서브 붐 + 크래시 + 큰 잔향</summary>
        public static AudioClip Impact()
        {
            return ToClip("impact", Data("impact", () =>
            {
                int n = (int)(1.4f * Rate);
                var d = new float[n];
                var rng = new Rng(31);
                float ph = 0f, lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    ph += (36f + 120f * Exp(-t * 26f)) / Rate;
                    float boom = Tanh(Sin(Tau * ph) * Exp(-t * 3.1f) * 2.2f);
                    float x = rng.Next();
                    lp += 0.5f * (x - lp);
                    float crash = (x - lp) * Exp(-t * 2.6f) * 0.55f;
                    d[i] = boom + crash;
                }
                return Reverb(d, 0.3f, 1.6f);
            }), 0.9f);
        }

        /// <summary>대형 코드: 슈퍼소우가 여러 옥타브로 겹쳐 열리는 웅장한 한 방 (변신, 클리어, 해결에 씀)</summary>
        public static AudioClip BigChord(int degree)
        {
            string key = "big" + degree;
            return ToClip(key, Data(key, () =>
            {
                var v = VoicingOfDegree(degree);
                int n = (int)(3.2f * Rate);
                var mix = new float[n];
                for (int k = 0; k < v.Length; k++)
                {
                    var a = SupersawNote(Hz(v[k]), 3.2f, 0.03f, 1.0f, 6500f, 1000f, 2.4f, 7);
                    for (int i = 0; i < n; i++) mix[i] += a[i] * (k == 0 ? 1.2f : 0.8f);
                }
                var up = SupersawNote(Hz(v[3] + 12), 3.2f, 0.05f, 1.1f, 9000f, 1800f, 2.2f, 7);
                for (int i = 0; i < n; i++) mix[i] += up[i] * 0.6f;
                for (int i = 0; i < n; i++) mix[i] = Tanh(mix[i] * 0.9f);
                return Reverb(mix, 0.42f, 2.2f);
            }), 0.9f);
        }

        /// <summary>침묵에 닿아 주인공이 사라질 때: 비트크러시 글리치 하강</summary>
        public static AudioClip Glitch()
        {
            return ToClip("glitch", Data("glitch", () =>
            {
                int n = (int)(0.32f * Rate);
                var d = new float[n];
                float ph = 0f, held = 0f;
                for (int i = 0; i < n; i++)
                {
                    float t = i / (float)Rate;
                    float inc = (1100f * Exp(-t * 9f) + 70f) / Rate;
                    ph += inc; if (ph >= 1f) ph -= 1f;
                    if (i % 7 == 0) held = Mathf.Round((ph * 2f - 1f) * 5f) / 5f;
                    d[i] = held * Exp(-t * 7f);
                }
                return d;
            }), 0.7f);
        }
    }
}
