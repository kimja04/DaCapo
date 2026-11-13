using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 코드 음원 하나의 페이드아웃 (docs/sound-design.md "칸별 코드 테스트").
    /// 코드는 파일 그대로 시작하고(어택 없음), 다음 코드가 들어올 때만 줄입니다.
    ///
    /// StemGain과 달리 "지금 바로" 줄일 수 있습니다: 요청을 처음 본 오디오 블록의 첫 샘플부터 줄이기 시작하므로
    /// 시각을 미리 정해 둘 여유(예약 시간)가 필요 없고, 볼륨이 한 번에 뛰지도 않습니다.
    /// 시각을 정한 페이드도 그 시각이 이미 지났으면 같은 방식으로 시작합니다.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class ChordGain : MonoBehaviour
    {
        sealed class FadeRequest
        {
            public double start;   // 줄이기 시작할 dspTime. 음의 무한대면 가능한 한 빨리
            public double seconds;
        }

        // 메인 스레드가 통째로 교체하고, 오디오 스레드는 읽기만 한다.
        volatile FadeRequest request;
        // 오디오 스레드만 쓰는 값
        FadeRequest seen;
        double begin;
        int outputRate;

        void Awake() { outputRate = AudioSettings.outputSampleRate; }

        /// <summary>새 코드를 재생하기 전에 부릅니다. 볼륨을 원래대로 돌립니다.</summary>
        public void Clear() { request = null; }

        /// <summary>startDsp부터 seconds 동안 0으로 줄입니다. 가능한 한 빨리 줄이려면 double.NegativeInfinity</summary>
        public void Fade(double startDsp, double seconds)
        {
            request = new FadeRequest { start = startDsp, seconds = System.Math.Max(1e-4, seconds) };
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            var fade = request;
            if (fade == null) { seen = null; return; }

            double t0 = AudioSettings.dspTime;
            if (fade != seen)
            {
                // 처음 보는 요청: 이미 시작 시각이 지났으면 이 블록의 첫 샘플부터 줄인다.
                seen = fade;
                begin = System.Math.Max(fade.start, t0);
            }

            int frames = data.Length / channels;
            double frameSeconds = 1.0 / (outputRate > 0 ? outputRate : 48000);
            double end = begin + fade.seconds;
            if (t0 + frames * frameSeconds <= begin) return;             // 아직 시작 전
            if (t0 >= end) { System.Array.Clear(data, 0, data.Length); return; } // 이미 끝남

            for (int frame = 0, i = 0; frame < frames; frame++)
            {
                double t = t0 + frame * frameSeconds;
                float g = t <= begin ? 1f : t >= end ? 0f : (float)(1.0 - (t - begin) / fade.seconds);
                for (int c = 0; c < channels; c++, i++) data[i] *= g;
            }
        }
    }
}
