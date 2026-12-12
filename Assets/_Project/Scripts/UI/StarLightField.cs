using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 별 하나하나를 광원으로 보고, 그 빛이 번지고 겹치는 모습을 작은 텍스처 한 장에 그린다.
    /// 별은 그대로 있고 빛만 세진다. 세질수록 빛무리가 넓어지고, 겹친 곳부터 하얗게 차올라 끝에는 화면이 빛으로 가득 찬다.
    /// </summary>
    sealed class StarLightField
    {
        const int W = 384, H = 216;                          // 화면의 1/5 크기 (빛은 부드러워서 충분하다)
        static readonly int[] Radius = { 3, 7, 14, 28, 56 };  // 빛무리의 넓이 (텍스처 칸)
        const float StartGain = 0.05f;

        readonly float[][] level = new float[Radius.Length][];
        readonly float[] weight = new float[Radius.Length];
        readonly Color32[] pixels = new Color32[W * H];
        readonly Texture2D tex;
        readonly float fullGain;                              // 가장 어두운 구석까지 하얘지는 세기

        public StarLightField(RectTransform parent, IReadOnlyList<Vector2> stars, IReadOnlyList<float> power, Vector2 canvas)
        {
            var points = new float[W * H];
            var at = new int[stars.Count];
            for (int i = 0; i < stars.Count; i++)
            {
                int x = Mathf.Clamp((int)((stars[i].x / canvas.x + 0.5f) * W), 0, W - 1);
                int y = Mathf.Clamp((int)((stars[i].y / canvas.y + 0.5f) * H), 0, H - 1);
                at[i] = y * W + x;
                points[at[i]] += power[i];
            }

            for (int k = 0; k < Radius.Length; k++)
            {
                var light = (float[])points.Clone();
                var temp = new float[W * H];
                for (int pass = 0; pass < 3; pass++)          // 상자 흐림 세 번 = 부드러운 원형 빛
                {
                    Blur(light, temp, W, H, 1, W, Radius[k]);
                    Blur(temp, light, H, W, W, 1, Radius[k]);
                }
                float sum = 0f;                               // 별이 있는 자리의 평균 밝기를 1 로 맞춘다
                foreach (int p in at) sum += light[p];
                float scale = at.Length / Mathf.Max(sum, 1e-6f);
                for (int p = 0; p < light.Length; p++) light[p] *= scale;
                level[k] = light;
            }

            float darkest = float.MaxValue;
            for (int p = 0; p < W * H; p++)
            {
                float all = 0f;
                for (int k = 0; k < Radius.Length; k++) all += level[k][p];
                darkest = Mathf.Min(darkest, all);
            }
            fullGain = Mathf.Min(6f / Mathf.Max(darkest, 1e-4f), 4000f);

            tex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var rt = new GameObject("EndLight", typeof(RectTransform), typeof(RawImage)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = rt.GetComponent<RawImage>();
            image.texture = tex;
            image.raycastTarget = false;
            Draw(0f);
        }

        // 한 방향 상자 흐림. 화면 밖은 빛이 없는 것으로 친다
        static void Blur(float[] from, float[] to, int length, int lines, int step, int lineStep, int r)
        {
            float inv = 1f / (2 * r + 1);
            for (int line = 0; line < lines; line++)
            {
                int start = line * lineStep;
                float sum = 0f;
                for (int i = 0; i <= r && i < length; i++) sum += from[start + i * step];
                for (int i = 0; i < length; i++)
                {
                    to[start + i * step] = sum * inv;
                    if (i + r + 1 < length) sum += from[start + (i + r + 1) * step];
                    if (i - r >= 0) sum -= from[start + (i - r) * step];
                }
            }
        }

        /// <param name="u">0 = 꺼짐, 1 = 화면이 빛으로 가득</param>
        public void Draw(float u)
        {
            // 처음엔 별 가까이만 빛나고, 세질수록 넓은 빛무리가 더해진다
            weight[0] = 1f;
            weight[1] = Mathf.SmoothStep(0f, 1f, (u - 0.05f) / 0.3f);
            weight[2] = Mathf.SmoothStep(0f, 1f, (u - 0.2f) / 0.35f);
            weight[3] = Mathf.SmoothStep(0f, 1f, (u - 0.35f) / 0.4f);
            weight[4] = Mathf.SmoothStep(0f, 1f, (u - 0.5f) / 0.4f);
            float gain = StartGain * Mathf.Pow(fullGain / StartGain, u * u) * Mathf.SmoothStep(0f, 1f, u / 0.15f);
            float finish = Mathf.SmoothStep(0f, 1f, (u - 0.9f) / 0.1f);   // 마지막 남은 옅은 틈까지 채운다

            for (int p = 0; p < pixels.Length; p++)
            {
                float light = 0f;
                for (int k = 0; k < weight.Length; k++) light += weight[k] * level[k][p];
                float a = 1f - Mathf.Exp(-light * gain);
                a *= Mathf.Sqrt(a);                            // 옅은 빛은 더 옅게 (선형 색 공간에서 뿌옇게 뜨지 않게)
                a += (1f - a) * finish;
                // 옅은 빛은 살짝 푸른 별빛, 세질수록 흰색
                pixels[p] = new Color32((byte)(200f + 55f * a), (byte)(216f + 39f * a), 255, (byte)(255f * a + 0.5f));
            }
            tex.SetPixels32(pixels);
            tex.Apply(false);
        }

        public void Dispose() { if (tex != null) Object.Destroy(tex); }
    }
}
