using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>
    /// 시작 화면 책상 사진에서 "고개를 숙여 책상을 수직으로 내려다보는" 카메라 이동 (셰이더 Dacapo/DeskTilt 와 한 쌍).
    /// 좌표계: X 오른쪽, Y 앞쪽, Z 위쪽. 책상 윗면이 Z=0, 뒤쪽 벽이 Y=Yw. 사진 카메라는 (0,0,1) 높이에서 Th0 도 내려다본다.
    /// 숫자는 사진에 맞춰 눈으로 맞춘 값이다: 끝에서 책상 이음선이 가로가 되도록 Psi0 를 정했다.
    /// </summary>
    public static class DeskTilt
    {
        public const float Th0 = 38f, Psi0 = -11f, Fov0 = 40f, Yw = 1.28f;
        public const float Aspect = 16f / 9f;
        /// <summary>끝 장면: 카메라가 책상 위 이 높이에서 수직으로 내려다본다. 낮을수록 가까이</summary>
        public const float EndHeight = 0.60f;
        /// <summary>끝 장면이 향하는 책상 위의 점을 사진 위치로 (가로 0~1, 위에서 아래로 0~1). 물건 없는 빈 나무 면</summary>
        static readonly Vector2 EndPixel = new Vector2(0.585f, 0.72f);

        public struct Cam
        {
            public Vector3 c, f, r, u;
            public float tf;
        }

        static Cam Basis(float thDeg, float psiDeg)
        {
            float th = thDeg * Mathf.Deg2Rad, psi = psiDeg * Mathf.Deg2Rad;
            var cam = new Cam();
            cam.f = new Vector3(-Mathf.Sin(psi) * Mathf.Cos(th), Mathf.Cos(psi) * Mathf.Cos(th), -Mathf.Sin(th));
            cam.r = new Vector3(Mathf.Cos(psi), Mathf.Sin(psi), 0f);
            cam.u = Vector3.Cross(cam.r, cam.f);
            return cam;
        }

        static Cam start;
        static Vector3 t0, t1;
        static float d0;
        static bool ready;

        static void Init()
        {
            if (ready) return;
            ready = true;
            start = Basis(Th0, Psi0);
            start.c = new Vector3(0f, 0f, 1f);
            start.tf = Mathf.Tan(Fov0 * 0.5f * Mathf.Deg2Rad);
            d0 = -start.c.z / start.f.z;
            t0 = start.c + d0 * start.f;
            t1 = PlaneAt(EndPixel.x, 1f - EndPixel.y);
        }

        /// <summary>사진의 한 점(가로 0~1, 아래에서 위로 0~1)이 닿는 책상 위의 점</summary>
        static Vector3 PlaneAt(float u, float vUp)
        {
            var d = start.f + (u - 0.5f) * 2f * start.tf * Aspect * start.r + (vUp - 0.5f) * 2f * start.tf * start.u;
            float t = -start.c.z / d.z;
            return start.c + t * d;
        }

        /// <summary>사진의 한 점이 뒤쪽 벽(Y=Yw)에 닿는 점 (스탠드 전구처럼 벽 쪽에 있는 것)</summary>
        static Vector3 WallAt(float u, float vUp)
        {
            var d = start.f + (u - 0.5f) * 2f * start.tf * Aspect * start.r + (vUp - 0.5f) * 2f * start.tf * start.u;
            float t = (Yw - start.c.y) / d.y;
            return start.c + t * d;
        }

        static float Smooth(float p) { return p * p * (3f - 2f * p); }

        public static Cam Pose(float p)
        {
            Init();
            float e = Smooth(Mathf.Clamp01(p));
            float th = Mathf.Lerp(Th0, 90f, e);
            float psi = Mathf.Lerp(Psi0, 0f, e);
            var cam = Basis(th, psi);
            cam.tf = start.tf;
            Vector3 target = Vector3.Lerp(t0, t1, e);
            float d = Mathf.Lerp(d0, EndHeight, e);
            cam.c = target - d * cam.f;
            return cam;
        }

        public static void Apply(Material m, float p)
        {
            Init();
            var cam = Pose(p);
            m.SetVector("_Cam", cam.c); m.SetVector("_Fw", cam.f); m.SetVector("_Rt", cam.r); m.SetVector("_Up", cam.u);
            m.SetVector("_Cam0", start.c); m.SetVector("_Fw0", start.f); m.SetVector("_Rt0", start.r); m.SetVector("_Up0", start.u);
            m.SetVector("_Params", new Vector4(cam.tf, start.tf, Yw, Aspect));
        }

        /// <summary>사진 속 벽 위의 점(스탠드 전구 등)이 지금 카메라에서 화면 어디에 보이는지 (사진 사각형 기준 0~1). 보이지 않으면 false</summary>
        public static bool ProjectWallPoint(float u, float vUp, float p, out Vector2 uv)
        {
            Init();
            var cam = Pose(p);
            var w = WallAt(u, vUp) - cam.c;
            float a = Vector3.Dot(w, cam.f);
            uv = Vector2.zero;
            if (a <= 0.01f) return false;
            uv.x = 0.5f + Vector3.Dot(w, cam.r) / a / (2f * cam.tf * Aspect);
            uv.y = 0.5f + Vector3.Dot(w, cam.u) / a / (2f * cam.tf);
            return true;
        }
    }
}
