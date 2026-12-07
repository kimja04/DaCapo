using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 손글씨가 잉크로 번지듯 나타나게 하는 글씨 효과. 글자 모양(줄바꿈)은 그대로 두고 글자마다 투명도만 바꾼다.
    /// Progress 0 = 아무것도 안 보임, 1 = 다 보임. 막 써진 글자는 잠깐 더 진하다가 제 색으로 돌아온다.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class InkReveal : BaseMeshEffect
    {
        const float Soft = 2.2f;   // 번지는 폭(글자 수)
        const float Settle = 7f;   // 진한 잉크가 제 색으로 돌아오는 데 걸리는 글자 수

        float progress = 1f;
        public float Progress
        {
            get { return progress; }
            set
            {
                value = Mathf.Clamp01(value);
                if (Mathf.Approximately(value, progress)) return;
                progress = value;
                if (graphic != null) graphic.SetVerticesDirty();
            }
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || progress >= 1f) return;
            int n = vh.currentVertCount / 4;
            if (n == 0) return;
            float head = progress * (n + Soft);
            var v = new UIVertex();
            for (int c = 0; c < n; c++)
            {
                float a = Mathf.Clamp01((head - c) / Soft);
                float age = head - c - Soft;
                float dark = age <= 0f ? 0f : Mathf.Clamp01(1f - age / Settle);
                float k = 1f - 0.35f * dark;
                for (int j = 0; j < 4; j++)
                {
                    int i = c * 4 + j;
                    vh.PopulateUIVertex(ref v, i);
                    var col = v.color;
                    col.r = (byte)(col.r * k); col.g = (byte)(col.g * k); col.b = (byte)(col.b * k);
                    col.a = (byte)(col.a * a);
                    v.color = col;
                    vh.SetUIVertex(v, i);
                }
            }
        }
    }
}
