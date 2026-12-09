using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>글자를 위는 흰색, 아래로 갈수록 회색으로 옅어지게 칠한다 (레퍼런스의 큰 이름 글씨 느낌).</summary>
    public sealed class PianoTitleGradient : BaseMeshEffect
    {
        public Color bottom = new Color(0.52f, 0.54f, 0.60f, 0.45f);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var verts = new List<UIVertex>();
            vh.GetUIVertexStream(verts);
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var v in verts) { minY = Mathf.Min(minY, v.position.y); maxY = Mathf.Max(maxY, v.position.y); }
            float span = Mathf.Max(0.01f, maxY - minY);
            for (int i = 0; i < verts.Count; i++)
            {
                var v = verts[i];
                float t = (v.position.y - minY) / span;                 // 0 아래 → 1 위
                Color g = Color.Lerp(bottom, Color.white, Mathf.SmoothStep(0f, 1f, t));
                Color c = v.color;
                v.color = new Color(c.r * g.r, c.g * g.g, c.b * g.b, c.a * g.a);
                verts[i] = v;
            }
            vh.Clear();
            vh.AddUIVertexTriangleStream(verts);
        }
    }
}
