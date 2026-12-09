using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 워프 별줄: 선택 화면에서 게임 화면으로 넘어가는 동안 씬이 바뀌어도 사라지지 않는(DontDestroyOnLoad) 별줄 층.
    ///  1) 가속: 가운데에서 바깥으로 별이 점점 빨라지며 길게 늘어난다. 그동안 게임 씬을 뒤에서 미리 불러 둔다.
    ///  2) 바꿔치기: 별줄이 가장 빠를 때 미리 불러 둔 게임 씬으로 바꾼다 (어두운 막으로 가리지 않음).
    ///  3) 감속: 같은 별줄이 점점 느려지고 짧아지며 사라지고, 그 사이 가운데에서 맵이 펼쳐진다 (WarpArrival).
    /// </summary>
    public sealed class WarpStreaks : MonoBehaviour
    {
        public static WarpStreaks Active { get; private set; }

        const float Accel = 1.3f;       // 가속 시간 (이 뒤 씬이 준비되면 바로 바꾼다)
        const float Decel = 1.4f;       // 바뀐 뒤 별줄이 잦아드는 시간
        const float VeilMax = 0.9f;     // 바꿔치기 순간 화면을 덮는 빛의 세기
        float switchedReal;
        sealed class Streak { public Image img; public float angle, r, speed, width; }
        readonly List<Streak> streaks = new List<Streak>();
        RectTransform layer;
        Image veil;
        Color color, veilColor;
        Vector2 center;                 // 가속 동안의 중심 (고른 조각 자리). 바뀐 뒤엔 ArrivalCenter 로 옮겨 간다
        /// <summary>바뀐 뒤 별줄이 향할 중심 (게임 화면이면 맵이 있는 가운데, 선택 화면으로 돌아가면 그 조각 자리)</summary>
        public Vector2 ArrivalCenter;
        bool inward;                    // true: 별줄이 가운데로 빨려 들어간다 (게임 → 선택 화면, 들어올 때의 거꾸로)
        AsyncOperation load;
        float t, switchedAt = -1f, peakSpeed;
        System.Random rnd = new System.Random(5);

        /// <summary>센터(1920x1080 캔버스 기준, 가운데가 0)에서 워프를 시작하고 sceneName 을 뒤에서 불러 둔다</summary>
        /// <param name="inward">true면 별줄이 바깥에서 가운데로 빨려 든다 (선택 화면으로 돌아갈 때: 들어올 때의 거꾸로)</param>
        public static WarpStreaks Begin(Vector2 centerCanvas, string sceneName, StageTheme theme, bool inward = false)
        {
            MenuAudio.SceneChanging(sceneName);   // 종이 넘김 소리, 스테이지로 가면 메인 음악을 지금부터 줄임
            var go = new GameObject("WarpStreaks", typeof(Canvas), typeof(CanvasScaler));
            DontDestroyOnLoad(go);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 31000;               // 모든 화면 위 (SceneFader 아래)
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var w = go.AddComponent<WarpStreaks>();
            w.layer = (RectTransform)go.transform;
            w.center = centerCanvas;
            w.inward = inward;
            w.color = Color.Lerp(theme.dustColor, Color.white, 0.35f);
            w.veilColor = Color.Lerp(theme.dustColor, Color.white, 0.65f);   // 어둠이 아니라 따뜻한 빛으로 덮는다
            // 바꿔치기 순간: 별줄이 가장 빠를 때 화면이 빛으로 가득 차고, 그 사이 게임 화면을 만드는 짧은 멈춤이 빛에 묻힌다
            w.veil = UiFactory.Img("Veil", go.transform, null, new Color(w.veilColor.r, w.veilColor.g, w.veilColor.b, 0f));
            UiFactory.Stretch(w.veil.rectTransform);
            for (int i = 0; i < 300; i++) w.streaks.Add(w.NewStreak(true));
            w.load = SceneManager.LoadSceneAsync(sceneName);
            if (w.load != null) w.load.allowSceneActivation = false;
            else Debug.LogError("WarpStreaks: 씬을 찾지 못했습니다 (빌드 설정의 씬 목록 확인): " + sceneName);
            Active = w;
            return w;
        }

        Streak NewStreak(bool anywhere)
        {
            var img = ModernGlow.Line(layer, "Streak", new Color(color.r, color.g, color.b, 0f));
            img.rectTransform.pivot = new Vector2(0f, 0.5f);
            var s = new Streak { img = img };
            Respawn(s, anywhere);
            return s;
        }

        void Respawn(Streak s, bool anywhere)
        {
            s.angle = (float)rnd.NextDouble() * Mathf.PI * 2f;
            if (inward) s.r = anywhere ? 120f + (float)rnd.NextDouble() * 1300f : 900f + (float)rnd.NextDouble() * 600f;
            else s.r = anywhere ? 10f + (float)rnd.NextDouble() * 520f : 10f + (float)rnd.NextDouble() * 120f;
            s.speed = 0.6f + (float)rnd.NextDouble() * 0.8f;
            s.width = 3f + (float)rnd.NextDouble() * 5f;
        }

        /// <summary>바뀐 뒤 경과 시간 (아직 안 바뀌었으면 -1). 도착 연출이 맵을 펼칠 때 쓴다</summary>
        public float SinceSwitch { get { return switchedAt < 0f ? -1f : t - switchedAt; } }

        void Update()
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);   // 씬이 바뀌는 프레임이 길어도 별줄이 순간이동하지 않게
            t += dt;
            float speed, alpha;
            if (switchedAt < 0f)
            {
                float k = Mathf.Clamp01(t / Accel);
                speed = Mathf.Lerp(140f, 4600f, Mathf.Pow(k, 1.8f));
                peakSpeed = speed;
                alpha = Mathf.Clamp01(t / 0.25f);
                veil.color = new Color(veilColor.r, veilColor.g, veilColor.b, VeilMax * Mathf.Pow(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Accel - 0.45f, Accel, t)), 1.5f));
                if (t >= Accel && load != null && load.progress >= 0.9f)
                {
                    load.allowSceneActivation = true;
                    switchedAt = t; switchedReal = Time.realtimeSinceStartup;
                }
                else if (t >= Accel && load == null) { Destroy(gameObject); return; }
            }
            else
            {
                float s = t - switchedAt;
                float k = Mathf.Clamp01(s / Decel);
                speed = Mathf.Lerp(peakSpeed, 40f, 1f - Mathf.Pow(1f - k, 3f));
                alpha = 1f - Mathf.SmoothStep(0.35f, 1f, k);
                center = Vector2.Lerp(center, ArrivalCenter, 1f - Mathf.Exp(-dt * 6f));
                float held = Time.realtimeSinceStartup - switchedReal;   // 실제 시간: 멈춘 프레임이 지나고 나서 걷힌다
                veil.color = new Color(veilColor.r, veilColor.g, veilColor.b, VeilMax * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.8f, held))));
                if (k >= 1f) { if (Active == this) Active = null; Destroy(gameObject); return; }
            }

            foreach (var st in streaks)
            {
                float step = speed * st.speed * dt * (0.35f + st.r / 700f);
                if (inward)
                {
                    st.r = Mathf.Max(0f, st.r - step);
                    if (st.r < 10f && switchedAt < 0f) Respawn(st, false);   // 가속 중엔 가운데에 닿은 별줄을 바깥에서 다시
                }
                else
                {
                    st.r += step;
                    if (st.r > 1500f && switchedAt < 0f) Respawn(st, false);   // 가속 중엔 화면 밖으로 나간 별줄을 가운데에서 다시
                }
                float len = Mathf.Clamp(speed * st.speed * 0.05f * (0.4f + st.r / 900f), 3f, 520f);
                var dir = new Vector2(Mathf.Cos(st.angle), Mathf.Sin(st.angle));
                var rt = st.img.rectTransform;
                rt.anchoredPosition = center + dir * st.r;
                rt.sizeDelta = new Vector2(len, st.width);
                rt.localRotation = Quaternion.Euler(0f, 0f, st.angle * Mathf.Rad2Deg);
                float a = alpha * Mathf.Clamp01(1.4f - st.r / 1400f) * (inward ? Mathf.Clamp01(st.r / 90f) : 1f);
                st.img.color = new Color(color.r, color.g, color.b, a);
            }
        }

        void OnDestroy() { if (Active == this) Active = null; }
    }
}
