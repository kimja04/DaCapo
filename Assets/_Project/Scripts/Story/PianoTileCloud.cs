using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 직사각형 수천 개를 한 장의 메시로 그린다. 조각마다 깊이(z)가 있고, 카메라가 앞으로 나아가면 가까운 조각은 빨리·크게 지나가 공간이 열린다.
    /// 카메라가 맨 처음 자리(0,0,0)에 있을 때는 모든 조각이 제 자리 크기로 보여서 피아노 모양이 된다.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PianoTileCloud : MaskableGraphic
    {
        public List<PianoMosaic.Tile> tiles;
        public float time, alphaMul = 1f;
        public float reveal = 1f;       // 0~1: 뒤에 가려져 있던 조각(late)이 드러난 정도
        public Vector3 cam;                 // 카메라 위치 (x, y 는 월드, z 는 앞으로 나아간 거리)
        public bool assemble = true;        // 처음에 깊은 곳에서 날아와 모이는 움직임
        public bool flat;                   // 별: 투영하지 않고 화면에 고정
        public float depthMin = -1f, depthMax = 1e9f;   // 카메라 앞 거리가 이 범위인 조각만 그린다 (카드 앞/뒤로 나눠 그리기)
        const float Fly = 1.6f, Near = 36f;

        public override Texture mainTexture { get { return Texture2D.whiteTexture; } }

        static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (tiles == null || alphaMul <= 0.002f) return;
            const float D = PianoMosaic.D;
            for (int i = 0; i < tiles.Count; i++)
            {
                var t = tiles[i];
                float e = 1f;
                Vector2 p; float k = 1f, extra = 1f;
                if (flat)
                {
                    p = t.pos;
                }
                else
                {
                    float z = t.z;
                    Vector2 off = Vector2.zero;
                    if (assemble)
                    {
                        float a = Mathf.Clamp01((time - t.delay) / Fly);
                        if (a <= 0f) continue;
                        e = 1f - Mathf.Pow(1f - a, 3f);
                        z += (1f - e) * t.zOff;
                        off = t.scatter * (1f - e);
                    }
                    float d = z - cam.z;
                    if (d < Near || d < depthMin || d >= depthMax) continue;
                    k = D / d;
                    // 월드 좌표: 처음 카메라(0,0,0)에서 pos 에 보이도록 pos * 제자리깊이 / D
                    float wx = t.pos.x * t.z / D, wy = t.pos.y * t.z / D;
                    p = new Vector2((wx - cam.x) * k, (wy - cam.y) * k) + off;
                    float sc = k * t.z / D;               // 화면에서 보이는 크기 배율 (제자리일 때 1)
                    // 너무 가까워져 커지면 옅어지고, 카메라 바로 앞에서는 사라진다
                    extra = (1f - Smooth(2.2f, 5.5f, sc)) * Smooth(Near, Near + 90f, d);
                    k = sc;
                    if (extra <= 0.003f) continue;
                }
                float hx = t.size.x * 0.5f * k, hy = t.size.y * 0.5f * k;
                if (p.x + hx < -1000f || p.x - hx > 1000f || p.y + hy < -580f || p.y - hy > 580f) continue;

                float tw = 0.82f + 0.18f * Mathf.Sin(time * 1.7f + t.phase);
                var c = t.color;
                float lateK = t.late ? reveal : 1f;
                if (lateK <= 0.003f) continue;
                c.a = Mathf.Clamp01(c.a * e * tw * alphaMul * extra * lateK);
                int v = vh.currentVertCount;
                vh.AddVert(new Vector3(p.x - hx, p.y - hy), c, Vector2.zero);
                vh.AddVert(new Vector3(p.x - hx, p.y + hy), c, Vector2.zero);
                vh.AddVert(new Vector3(p.x + hx, p.y + hy), c, Vector2.zero);
                vh.AddVert(new Vector3(p.x + hx, p.y - hy), c, Vector2.zero);
                vh.AddTriangle(v, v + 1, v + 2);
                vh.AddTriangle(v + 2, v + 3, v);
                if (t.accent.a > 0.01f)
                {
                    // 사진 썸네일처럼 가운데에 색 조각을 한 겹 더
                    var ac = t.accent; ac.a = Mathf.Clamp01(ac.a * e * alphaMul * extra);
                    float gx = hx * 0.62f, gy = hy * 0.62f;
                    v = vh.currentVertCount;
                    vh.AddVert(new Vector3(p.x - gx, p.y - gy), ac, Vector2.zero);
                    vh.AddVert(new Vector3(p.x - gx, p.y + gy), ac, Vector2.zero);
                    vh.AddVert(new Vector3(p.x + gx, p.y + gy), ac, Vector2.zero);
                    vh.AddVert(new Vector3(p.x + gx, p.y - gy), ac, Vector2.zero);
                    vh.AddTriangle(v, v + 1, v + 2);
                    vh.AddTriangle(v + 2, v + 3, v);
                }
            }
        }
    }
}
