using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 종이 위에 스탠드 불빛이 한쪽에서 비치는 느낌을 내는 꼭짓점 색 그라데이션.
    /// 사각형의 한 꼭짓점 쪽(램프 쪽)이 near 색, 반대쪽이 far 색이다. 종이 모양의 투명도는 그대로 두고 색만 입힌다.
    /// </summary>
    public sealed class PaperLight : BaseMeshEffect
    {
        public Color near = Color.clear, far = Color.clear;
        /// <summary>램프가 있는 방향 (종이 사각형 기준, 오른쪽 위가 (1,1))</summary>
        public Vector2 toLamp = new Vector2(1f, 1f);

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || vh.currentVertCount == 0) return;
            var rect = graphic.rectTransform.rect;
            var dir = toLamp.normalized;
            var v = new UIVertex();
            for (int i = 0; i < vh.currentVertCount; i++)
            {
                vh.PopulateUIVertex(ref v, i);
                float nx = Mathf.InverseLerp(rect.xMin, rect.xMax, v.position.x) - 0.5f;
                float ny = Mathf.InverseLerp(rect.yMin, rect.yMax, v.position.y) - 0.5f;
                float k = Mathf.Clamp01(0.5f + (nx * dir.x + ny * dir.y) * 0.9f);
                Color c = Color.Lerp(far, near, k);
                Color o = v.color;
                v.color = new Color(c.r, c.g, c.b, c.a * o.a);
                vh.SetUIVertex(v, i);
            }
        }
    }
}
