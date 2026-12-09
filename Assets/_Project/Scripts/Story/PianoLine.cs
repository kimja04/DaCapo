using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>손으로 그은 듯한 가는 선. progress(0~1)만큼만 그려서, 선이 그어지는 모습을 만든다.</summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PianoLine : MaskableGraphic
    {
        public List<Vector2> points = new List<Vector2>();
        public float progress = 1f, width = 1.8f;

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (points == null || points.Count < 2 || progress <= 0f) return;
            float total = 0f;
            for (int i = 1; i < points.Count; i++) total += (points[i] - points[i - 1]).magnitude;
            float limit = total * Mathf.Clamp01(progress), run = 0f;
            for (int i = 1; i < points.Count && run < limit; i++)
            {
                Vector2 a = points[i - 1], b = points[i];
                float seg = (b - a).magnitude;
                if (seg < 0.001f) continue;
                if (run + seg > limit) b = a + (b - a) * ((limit - run) / seg);
                Vector2 n = new Vector2(-(b.y - a.y), b.x - a.x).normalized * (width * 0.5f);
                float fade = 0.35f + 0.65f * Mathf.Clamp01((run + seg) / Mathf.Max(1f, limit));   // 그어지는 끝쪽이 더 또렷하게
                var c = color; c.a *= fade;
                int v = vh.currentVertCount;
                vh.AddVert(a - n, c, Vector2.zero); vh.AddVert(a + n, c, Vector2.zero);
                vh.AddVert(b + n, c, Vector2.zero); vh.AddVert(b - n, c, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2); vh.AddTriangle(v + 2, v + 3, v);
                run += seg;
            }
        }
    }
}
