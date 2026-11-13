using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 멜로디 볼륨 엔벨로프. 시작 시각 순서로 놓인 볼륨 구간(ramp)들이며,
    /// 어떤 시각의 볼륨은 "그 시각 이전에 시작한 마지막 구간"이 정합니다.
    /// 새 구간은 시작 시각의 볼륨에서 출발하므로 앞 구간이 진행 중이어도 끊기지 않습니다.
    /// 메인 스레드는 새 엔벨로프를 통째로 만들어 교체하고(불변 객체), 오디오 스레드는 읽기만 합니다.
    /// </summary>
    public sealed class GainEnvelope
    {
        readonly float baseGain;
        readonly double[] start, end;
        readonly float[] from, to;

        public GainEnvelope(float baseGain) : this(baseGain, new double[0], new double[0], new float[0], new float[0]) { }

        GainEnvelope(float baseGain, double[] start, double[] end, float[] from, float[] to)
        {
            this.baseGain = baseGain; this.start = start; this.end = end; this.from = from; this.to = to;
        }

        public int RampCount { get { return start.Length; } }

        public float Evaluate(double time)
        {
            for (int i = start.Length - 1; i >= 0; i--)
            {
                if (time < start[i]) continue;
                if (time >= end[i]) return to[i];
                return Mathf.Lerp(from[i], to[i], (float)((time - start[i]) / (end[i] - start[i])));
            }
            return baseGain;
        }

        /// <summary>time 이후로 볼륨이 더 바뀌지 않으면 true</summary>
        public bool IsSettledAt(double time)
        {
            int last = start.Length - 1;
            return last < 0 || time >= start[last] && time >= end[last];
        }

        /// <summary>startTime 이후에 시작하는 구간을 지우고, startTime부터 target까지 가는 구간을 붙입니다.</summary>
        public GainEnvelope WithRamp(double startTime, double seconds, float target)
        {
            float startGain = Evaluate(startTime);
            int keep = CountStartedBefore(startTime);
            var s = new double[keep + 1]; var e = new double[keep + 1];
            var f = new float[keep + 1]; var t = new float[keep + 1];
            System.Array.Copy(start, s, keep); System.Array.Copy(end, e, keep);
            System.Array.Copy(from, f, keep); System.Array.Copy(to, t, keep);
            s[keep] = startTime; e[keep] = startTime + System.Math.Max(1e-4, seconds); f[keep] = startGain; t[keep] = target;
            return new GainEnvelope(baseGain, s, e, f, t);
        }

        /// <summary>after보다 늦게 시작하는 구간(아직 오지 않은 예약)을 지운 엔벨로프</summary>
        public GainEnvelope WithoutRampsAfter(double after)
        {
            int keep = 0;
            while (keep < start.Length && start[keep] <= after) keep++;
            if (keep == start.Length) return this;
            return Slice(baseGain, 0, keep);
        }

        /// <summary>now 이후 볼륨에 영향이 없는 지난 구간을 접은 엔벨로프. 바뀐 게 없으면 자기 자신</summary>
        public GainEnvelope Pruned(double now)
        {
            int current = CountStartedBefore(now + 1e-9) - 1; // now에 적용 중인 구간
            if (current < 0) return this;
            if (now >= end[current]) return Slice(to[current], current + 1, start.Length - current - 1);
            return current == 0 ? this : Slice(baseGain, current, start.Length - current);
        }

        int CountStartedBefore(double time)
        {
            int n = 0;
            while (n < start.Length && start[n] < time) n++;
            return n;
        }

        GainEnvelope Slice(float newBase, int index, int count)
        {
            var s = new double[count]; var e = new double[count]; var f = new float[count]; var t = new float[count];
            System.Array.Copy(start, index, s, 0, count); System.Array.Copy(end, index, e, 0, count);
            System.Array.Copy(from, index, f, 0, count); System.Array.Copy(to, index, t, 0, count);
            return new GainEnvelope(newBase, s, e, f, t);
        }
    }

    /// <summary>
    /// 스템 AudioSource와 같은 오브젝트에 붙어, 엔벨로프 볼륨을 샘플마다 곱합니다.
    ///  - Envelope: 스템별 볼륨 (멜로디 열림/닫힘. 반주는 항상 1)
    ///  - Master  : 두 스템 공통 볼륨 (클리어 후 페이드아웃)
    /// AudioSource.volume을 프레임마다 바꾸면 짧은 어택이 계단처럼 끊겨 딸깍 소리가 날 수 있어서 이 방식을 씁니다.
    /// 소스마다 오브젝트를 따로 두어 필터가 해당 소스에만 걸리게 합니다.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class StemGain : MonoBehaviour
    {
        volatile GainEnvelope envelope = new GainEnvelope(1f);
        volatile GainEnvelope master = new GainEnvelope(1f);
        int outputRate;

        public GainEnvelope Envelope { get { return envelope; } set { envelope = value ?? new GainEnvelope(1f); } }
        public GainEnvelope Master { get { return master; } set { master = value ?? new GainEnvelope(1f); } }

        void Awake() { outputRate = AudioSettings.outputSampleRate; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            var env = envelope;
            var mst = master;
            double t0 = AudioSettings.dspTime;
            int frames = data.Length / channels;
            double frameSeconds = 1.0 / (outputRate > 0 ? outputRate : 48000);

            // 버퍼 시작부터 볼륨이 더 바뀌지 않으면 한 번에 곱한다.
            if (env.IsSettledAt(t0) && mst.IsSettledAt(t0))
            {
                float g = env.Evaluate(t0) * mst.Evaluate(t0);
                if (Mathf.Abs(g - 1f) < 0.00001f) return; // 볼륨 1이면 그대로 (1보다 큰 값은 코드 음량에서 쓴다)
                for (int i = 0; i < data.Length; i++) data[i] *= g;
                return;
            }
            for (int frame = 0, i = 0; frame < frames; frame++)
            {
                double t = t0 + frame * frameSeconds;
                float g = env.Evaluate(t) * mst.Evaluate(t);
                for (int c = 0; c < channels; c++, i++) data[i] *= g;
            }
        }
    }
}
