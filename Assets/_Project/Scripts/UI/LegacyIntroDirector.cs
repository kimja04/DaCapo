using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 3D 인트로와 타이틀 (씬 Title.unity, 메뉴 Dacapo > UI > Setup Title Scene이 장면을 조립).
    ///  1) 거리: 빽빽한 5층 건물 사이, 2층 높이에서 밤하늘을 올려다본다. 별 하나가 반짝이다 별똥별이 되어
    ///     바로 옆 건물 5층 방 창으로 떨어지고, 그 방 창이 환해진다.
    ///  2) 카메라가 같은 층 복도 창으로 올라가고(밖에서), 창 안쪽 엘마의 눈으로 바뀌어 밖을 내다본다.
    ///  3) 엘마가 건물 안쪽으로 몸을 돌리고, 바로 왼쪽 방(DaCapo 명패) 문을 바라본다 → 타이틀. 문고리 클릭/Enter.
    ///  4) 문이 열리고 방으로 들어가 책상으로 → 창으로 든 바람에 낡은 책이 펼쳐진다 → 들여다보며 빛 속으로
    ///  5) 스토리 컷신(cutsceneScene) 또는 nextScene.
    /// Esc: 인트로를 건너뛰어 문 앞으로, 방 안에서는 책 장면 끝으로.
    /// </summary>
    public sealed class LegacyIntroDirector : MonoBehaviour
    {
        [Header("다음 화면")]
        [Tooltip("책을 들여다본 뒤 넘어갈 스토리 컷신 씬 이름. 비어 있으면 컷신 자리 안내를 보여 주고 nextScene으로 간다.")]
        public string cutsceneScene = "";
        [Tooltip("컷신 뒤 넘어갈 씬 (스테이지 선택 화면이 생기면 그 씬으로)")]
        public string nextScene = "ItemShowcase";

        [Header("장면 부품 (Setup Title Scene이 채움)")]
        public Camera cam;
        public Transform star;
        public Light starLight;
        public TrailRenderer starTrail;
        public Material skyStarMaterial;
        public Color skyColor = new Color(0.02f, 0.025f, 0.06f);
        public Material windowGlowMaterial;
        public Light[] interiorLights;
        public float[] interiorIntensity;
        public Light doorLamp;
        public Transform door;
        public Collider knob;
        public Renderer knobRenderer;
        public Text sign;
        public Transform bookCover;
        public Transform[] bookPages;
        public Light bookLight;
        public Transform[] curtains;
        public Transform[] papers;
        public Material sparkMaterial;
        [Header("별똥별 · 하늘")]
        public TrailRenderer starCoreTrail;
        public ParticleSystem starDust;
        public Transform starGlow, starSparkle, starBend, corridorShellWindow;
        public Material skyMaterial, corridorGlowMaterial;
        public Transform[] clouds;
        [Header("카메라 자리")]
        public Transform streetView, skyLook, roofHit, corridorOutside, corridorInside, outsideLook, doorStand, doorLook, doorway, insideA, insideLook, insideB, bookLook, leanView;

        enum Phase { Sky, Rise, Window, Turn, Door, Enter, Room, Done }
        Phase phase;
        float t;
        Image black, warm;
        Text hint, placeholder;
        Font script, ui;

        Vector3 starFrom, starCtrl;
        Vector3 camPos, camLookAt;
        bool landed;
        float landTime;
        Vector3 riseFrom, riseLookFrom;
        float turnYaw0, turnPitch0;
        sealed class Spark { public Transform tr; public Vector3 vel; public float life, t, size, gravity; }
        readonly List<Spark> sparks = new List<Spark>();
        Quaternion[] paperBase;
        static readonly Color FogNight = new Color(0.09f, 0.065f, 0.15f);
        const int CorridorLights = 3;   // interiorLights 앞쪽 셋은 복도 등 (항상 켜짐), 나머지는 방 불빛
        float roomLevel;

        void Start()
        {
            ui = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 48);
            script = Font.CreateDynamicFontFromOSFont(new[] { "Snell Roundhand", "Bradley Hand", "Segoe Script", "Brush Script MT", "Georgia" }, 96);
            if (sign != null) sign.font = script;
            BuildOverlay();

            if (doorStand == null) doorStand = corridorInside;   // 예전에 조립한 씬에는 이 자리가 없다 (Setup Title Scene을 다시 실행하면 생김)
            starFrom = star.position;
            starCtrl = starBend != null ? starBend.position : Vector3.Lerp(starFrom, roofHit.position, 0.45f) + new Vector3(4f, 6f, 10f);
            BuildFallTable();
            camPos = streetView.position;
            camLookAt = skyLook.position;
            ApplyCamera();
            SetSkyStars(0f);
            SetRoom(0f);
            SetCorridor(1f);
            SetWindowGlow(0f);
            starLight.intensity = 0f;
            starTrail.emitting = false;
            paperBase = new Quaternion[papers.Length];
            for (int i = 0; i < papers.Length; i++) paperBase[i] = papers[i].localRotation;
            Enter(Phase.Sky);
        }

        void BuildOverlay()
        {
            var go = new GameObject("Overlay", typeof(Canvas), typeof(CanvasScaler));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            warm = FullImage(go.transform, "Warm", new Color(1f, 0.86f, 0.62f, 0f));
            placeholder = Label(go.transform, "Placeholder", 36, new Color(0.3f, 0.19f, 0.09f, 0f), Vector2.zero, new Vector2(1600f, 300f));
            black = FullImage(go.transform, "Black", new Color(0f, 0f, 0f, 1f));
            hint = Label(go.transform, "Hint", 26, new Color(1f, 0.92f, 0.78f, 0f), new Vector2(0f, -470f), new Vector2(1000f, 50f));
        }

        Image FullImage(Transform parent, string name, Color c)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            var img = rt.gameObject.AddComponent<Image>();
            img.color = c; img.raycastTarget = false;
            return img;
        }

        Text Label(Transform parent, string name, int size, Color c, Vector2 pos, Vector2 box)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos; rt.sizeDelta = box;
            var tx = rt.gameObject.AddComponent<Text>();
            tx.font = ui; tx.fontSize = size; tx.color = c; tx.alignment = TextAnchor.MiddleCenter;
            tx.horizontalOverflow = HorizontalWrapMode.Overflow; tx.verticalOverflow = VerticalWrapMode.Overflow;
            tx.supportRichText = true; tx.raycastTarget = false;
            return tx;
        }

        void Enter(Phase p) { phase = p; t = 0f; }

        void Update()
        {
            if (cam == null || black == null) return;
            float dt = Time.deltaTime;
            t += dt;
            var kb = Keyboard.current;
            bool skip = kb != null && kb.escapeKey.wasPressedThisFrame;
            switch (phase)
            {
                case Phase.Sky: UpdateSky(dt); break;
                case Phase.Rise: UpdateRise(dt); break;
                case Phase.Window: UpdateWindow(dt); break;
                case Phase.Turn: UpdateTurn(dt); break;
                case Phase.Door: UpdateDoor(dt, kb); break;
                case Phase.Enter: UpdateEnter(dt); break;
                case Phase.Room: UpdateRoom(dt); if (skip && t < 8.5f) t = 8.5f; break;
                case Phase.Done: UpdateDone(dt, kb); break;
            }
            if (skip && phase <= Phase.Turn) SkipToDoor();
            if (landed) Flicker();
            UpdateSparks(dt);
            if (clouds != null) foreach (var c in clouds) if (c != null) c.position += Vector3.right * dt * 0.9f;   // 구름이 아주 천천히 흐른다
        }

        // ---------------- 1) 거리에서 하늘 → 별똥별 → 옆 건물 5층 창 ----------------
        const float FallStart = 2.8f, FallTime = 6.4f;
        readonly float[] fallTable = new float[129];

        // 별이 떨어지는 빠르기: 천천히 출발 → 빨라지다가 → 머리 위를 지날 때 시간이 느려진 듯 → 다시 미끄러져 → 창 앞에서 사뿐히
        static float FallSpeed(float u)
        {
            float start = Mathf.SmoothStep(0.15f, 1f, Mathf.Clamp01(u / 0.18f));
            float slow = 1f - 0.72f * Mathf.Exp(-Mathf.Pow((u - 0.46f) / 0.11f, 2f));
            float land = Mathf.Lerp(1f, 0.35f, Mathf.SmoothStep(0.8f, 1f, u));
            return start * slow * land;
        }

        void BuildFallTable()
        {
            float sum = 0f;
            fallTable[0] = 0f;
            for (int i = 1; i < fallTable.Length; i++) { sum += FallSpeed((i - 0.5f) / (fallTable.Length - 1)); fallTable[i] = sum; }
            for (int i = 1; i < fallTable.Length; i++) fallTable[i] /= sum;
        }

        float FallProgress(float u)
        {
            float x = Mathf.Clamp01(u) * (fallTable.Length - 1);
            int i = Mathf.Min((int)x, fallTable.Length - 2);
            return Mathf.Lerp(fallTable[i], fallTable[i + 1], x - i);
        }

        Vector3 StarAt(float k)
        {
            float a = 1f - k;
            return a * a * starFrom + 2f * a * k * starCtrl + k * k * roofHit.position;
        }

        void FaceCamera(Transform t, float spin)
        {
            if (t == null) return;
            t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, cam.transform.up) * Quaternion.Euler(0f, 0f, spin);
        }

        void UpdateSky(float dt)
        {
            float appear = Mathf.Clamp01((t - 0.5f) / 1.4f);
            float twinkle = 0.75f + 0.25f * Mathf.Sin(Time.time * 6f) * Mathf.Sin(Time.time * 2.3f + 1f);
            float u = Mathf.Clamp01((t - FallStart) / FallTime);
            bool falling = u > 0f && u < 1f;
            float k = FallProgress(u);
            star.position = u > 0f ? StarAt(k) : starFrom;

            // 머리: 처음엔 반짝이는 별 하나, 떨어질 때는 빛무리가 커지고 십자 반짝임이 천천히 돈다
            float headScale = landed ? 0f : appear;
            star.localScale = Vector3.one * headScale;
            if (starGlow != null) starGlow.localScale = Vector3.one * (falling ? 9f : 5.5f * twinkle);
            if (starSparkle != null) starSparkle.localScale = Vector3.one * (falling ? 6.5f : 7f * twinkle);
            FaceCamera(starGlow, 0f); FaceCamera(starSparkle, Time.time * (falling ? 40f : 12f));
            starLight.intensity = landed ? Mathf.MoveTowards(starLight.intensity, 0f, dt * 6f) : appear * (falling ? 9f : 1.5f * twinkle);
            starTrail.emitting = falling;
            if (starCoreTrail != null) starCoreTrail.emitting = falling;
            if (starDust != null) { var em = starDust.emission; em.enabled = falling; if (falling && !starDust.isPlaying) starDust.Play(); }

            // 처음엔 검은 화면에 별 하나 → 별이 움직이기 시작하면 그림 같은 밤하늘과 거리가 서서히 드러난다
            float reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.6f) / 3.2f));
            SetSkyStars(reveal);
            if (skyMaterial != null) skyMaterial.SetFloat("_Exposure", reveal);
            RenderSettings.ambientIntensity = Mathf.Lerp(0.1f, 1f, reveal);
            RenderSettings.fogColor = Color.Lerp(Color.black, FogNight, reveal);
            black.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - Mathf.Clamp01((t - 0.2f) / 1.2f)) * 0.85f);

            // 2층 높이에 선 채 고개만 별을 따라간다. 별이 머리 위를 지날 때는 조금 늦게 따라가 스쳐 가는 느낌을 준다
            camPos = streetView.position + new Vector3(0f, Mathf.Sin(Time.time * 0.7f) * 0.02f, 0f);
            Vector3 lookTarget = u > 0f ? star.position : Vector3.Lerp(skyLook.position, starFrom, 0.35f);
            float follow = u > 0f ? Mathf.Lerp(3.5f, 1.8f, Mathf.Exp(-Mathf.Pow((u - 0.46f) / 0.12f, 2f))) : 1.5f;
            camLookAt = Vector3.Lerp(camLookAt, lookTarget, 1f - Mathf.Exp(-dt * follow));
            ApplyCamera();

            if (u >= 1f && !landed)
            {
                // 폭발이 아니라, 빛이 창 안으로 스며든다: 금가루가 살짝 흩어지고 별은 사라지고 창이 따뜻해진다
                landed = true; landTime = Time.time;
                starTrail.emitting = false;
                if (starCoreTrail != null) starCoreTrail.emitting = false;
                if (starDust != null) { var em = starDust.emission; em.enabled = false; starDust.Emit(60); }
            }
            if (landed)
            {
                float since = Time.time - landTime;
                float lit = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((since - 0.1f) / 1.6f));
                SetRoom(lit); SetWindowGlow(lit);
                camLookAt = Vector3.Lerp(camLookAt, roofHit.position, 1f - Mathf.Exp(-dt * 2.2f));
                ApplyCamera();
                if (since > 3.0f) { riseFrom = camPos; riseLookFrom = camLookAt; Enter(Phase.Rise); }
            }
        }

        // ---------------- 2) 밖에서 같은 층 복도 창으로 다가가고 → 창 안쪽 엘마의 눈으로 ----------------
        void UpdateRise(float dt)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 3.0f));
            Vector3 mid = Vector3.Lerp(riseFrom, corridorOutside.position, 0.5f) + new Vector3(0f, 2.5f, 2f);
            float a = 1f - k;
            camPos = a * a * riseFrom + 2f * a * k * mid + k * k * corridorOutside.position;
            Vector3 windowCenter = corridorShellWindow != null ? corridorShellWindow.position : corridorInside.position + new Vector3(0.35f, 0.15f, 0.9f);
            camLookAt = Vector3.Lerp(riseLookFrom, windowCenter, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.6f)));
            ApplyCamera();
            black.color = new Color(0f, 0f, 0f, Mathf.Clamp01((t - 2.5f) / 0.5f));
            if (t > 3.1f)
            {
                camPos = corridorInside.position; camLookAt = outsideLook.position; ApplyCamera();
                Enter(Phase.Window);
            }
        }

        void UpdateWindow(float dt)
        {
            black.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01(t / 0.8f));
            camPos = corridorInside.position + new Vector3(0f, Mathf.Sin(Time.time * 0.9f) * 0.012f, 0f);
            camLookAt = outsideLook.position + new Vector3(Mathf.Sin(t * 0.35f) * 0.8f, Mathf.Sin(t * 0.5f) * 0.3f, 0f);
            ApplyCamera();
            if (t > 3.2f)
            {
                var e = cam.transform.rotation.eulerAngles;
                turnYaw0 = e.y; turnPitch0 = e.x > 180f ? e.x - 360f : e.x;
                Enter(Phase.Turn);
            }
        }

        // ---------------- 3) 건물 안쪽으로 몸을 돌리고, 바로 왼쪽 방 문을 본다 ----------------
        void UpdateTurn(float dt)
        {
            // 창(바깥) → 왼쪽으로 돌아 복도 안쪽 → 계속 왼쪽, 방 문
            Vector3 toDoor = doorLook.position - doorStand.position;
            float doorYaw = Mathf.Atan2(toDoor.x, toDoor.z) * Mathf.Rad2Deg;
            float endYaw = turnYaw0 - Mathf.Repeat(turnYaw0 - doorYaw, 360f);
            float corridorYaw = turnYaw0 - 180f;
            float doorPitch = -Mathf.Atan2(toDoor.y, new Vector2(toDoor.x, toDoor.z).magnitude) * Mathf.Rad2Deg;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 2.0f));
            float b = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 2.4f) / 1.4f));
            float yaw = Mathf.Lerp(Mathf.Lerp(turnYaw0, corridorYaw, a), endYaw, b);
            float pitch = Mathf.Lerp(Mathf.Lerp(turnPitch0, 4f, a), doorPitch, b);
            camPos = Vector3.Lerp(corridorInside.position, doorStand.position, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.6f) / 2.2f))) + new Vector3(0f, -0.02f * Mathf.Sin(a * Mathf.PI), 0f);
            cam.transform.position = camPos;
            cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
            camLookAt = camPos + cam.transform.forward * 3f;
            if (t > 4.0f) Enter(Phase.Door);
        }

        void SkipToDoor()
        {
            landed = true;
            star.gameObject.SetActive(false);
            starTrail.emitting = false; starLight.intensity = 0f;
            if (starCoreTrail != null) starCoreTrail.emitting = false;
            SetSkyStars(1f); SetRoom(1f); SetWindowGlow(1f);
            if (skyMaterial != null) skyMaterial.SetFloat("_Exposure", 1f);
            RenderSettings.fogColor = FogNight; RenderSettings.ambientIntensity = 1f;
            star.localScale = Vector3.zero;
            black.color = new Color(0f, 0f, 0f, 1f);
            camPos = doorStand.position; camLookAt = doorLook.position;
            ApplyCamera();
            Enter(Phase.Door);
        }

        // ---------------- 4) 방 문 앞 (타이틀) ----------------
        void UpdateDoor(float dt, Keyboard kb)
        {
            black.color = new Color(0f, 0f, 0f, Mathf.Max(0f, black.color.a - dt * 2f));
            camLookAt = Vector3.Lerp(camLookAt, doorLook.position, 1f - Mathf.Exp(-dt * 3f));
            camPos = doorStand.position + new Vector3(Mathf.Sin(Time.time * 0.5f) * 0.01f, Mathf.Sin(Time.time * 0.8f) * 0.01f, 0f);
            ApplyCamera();
            if (doorLamp != null) doorLamp.intensity = Mathf.MoveTowards(doorLamp.intensity, 1.2f, dt * 1.5f);

            bool hover = false;
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                hover = knob.Raycast(ray, out _, 20f);
                if (hover && mouse.leftButton.wasPressedThisFrame && t > 0.4f) OpenDoor();
            }
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.6f);
            knobRenderer.material.SetColor("_EmissionColor", new Color(1f, 0.75f, 0.35f) * (hover ? 1.6f : 0.25f + 0.55f * pulse));
            hint.text = "문고리를 눌러 들어가기";
            hint.color = new Color(1f, 0.92f, 0.78f, 0.8f * Mathf.Clamp01((t - 0.8f) / 0.8f));
            if (t > 0.4f && kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) OpenDoor();
        }

        void OpenDoor()
        {
            if (phase != Phase.Door) return;
            knobRenderer.material.SetColor("_EmissionColor", Color.black);
            Enter(Phase.Enter);
        }

        // ---------------- 5) 문이 열리고 방 안으로 ----------------
        void UpdateEnter(float dt)
        {
            hint.color = new Color(1f, 0.92f, 0.78f, Mathf.Max(0f, hint.color.a - dt * 3f));
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 1.2f));
            door.localRotation = Quaternion.Euler(0f, -100f * open, 0f);
            if (bookCover == null)
            {
                // 방 안은 아직 비어 있다 (실내 에셋을 넣으면 아래 원래 연출로): 문이 열리고 따뜻한 빛이 쏟아지며 한 걸음 다가가 하얗게
                float step = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.9f) / 1.6f));
                camPos = Vector3.Lerp(doorStand.position, doorway.position, step * 0.7f) + Vector3.up * Mathf.Sin(t * 7f) * 0.015f * step * (1f - step);
                camLookAt = Vector3.Lerp(doorLook.position, doorway.position + new Vector3(1.5f, -0.1f, 0f), step);
                ApplyCamera();
                SetRoom(Mathf.Max(roomLevel, open));
                warm.color = new Color(1f, 0.86f, 0.62f, Mathf.Clamp01((t - 1.6f) / 1.2f));
                if (t > 3.0f) Enter(Phase.Done);
                return;
            }
            float w1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.8f) / 1.4f));
            float w2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 2.0f) / 1.4f));
            Vector3 p = Vector3.Lerp(Vector3.Lerp(doorStand.position, doorway.position, w1), insideA.position, w2);
            camPos = p + Vector3.up * Mathf.Sin(t * 7f) * 0.02f * (w1 * (1f - w2) + w2 * (1f - w2));
            camLookAt = Vector3.Lerp(doorLook.position + new Vector3(1.5f, 0f, 0f), insideLook.position, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.2f) / 2.0f)));
            ApplyCamera();
            if (t > 3.4f) Enter(Phase.Room);
        }

        // ---------------- 6) 방 안: 책상으로, 바람에 책이 펼쳐진다 ----------------
        void UpdateRoom(float dt)
        {
            float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 4.2f));
            float lean = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 6.2f) / 2.2f));
            Vector3 p = Vector3.Lerp(insideA.position, insideB.position, walk);
            p = Vector3.Lerp(p, leanView.position, lean);
            float bob = Mathf.Sin(t * 6.5f) * 0.025f * (walk > 0f && walk < 1f ? 1f : 0f);
            camPos = p + Vector3.up * bob;
            camLookAt = Vector3.Lerp(insideLook.position, bookLook.position, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.6f) / 2.6f)));
            ApplyCamera();

            // 창으로 바람: 커튼이 방 안쪽으로 부풀고, 바닥 악보가 들썩인다
            float gust = Mathf.Clamp01((t - 3.0f) / 1.0f) * (1f - 0.5f * Mathf.Clamp01((t - 7.5f) / 2f));
            for (int i = 0; i < curtains.Length; i++)
                curtains[i].localRotation = Quaternion.Euler((4f + 24f * gust) * (0.6f + 0.4f * Mathf.Sin(Time.time * (1.7f + i * 0.4f) + i)) * Mathf.Max(0.2f, gust), 0f, Mathf.Sin(Time.time * 1.3f + i) * 3f * gust);
            for (int i = 0; i < papers.Length; i++)
                papers[i].localRotation = paperBase[i] * Quaternion.Euler(Mathf.Sin(Time.time * 7f + i * 1.3f) * 10f * gust, 0f, Mathf.Sin(Time.time * 5f + i) * 8f * gust);

            float cover = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 3.8f) / 0.9f));
            bookCover.localRotation = Quaternion.Euler(178f * cover, 0f, 0f);
            for (int i = 0; i < bookPages.Length; i++)
            {
                float start = 4.4f + i * 0.35f;
                float f = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - start) / 0.5f));
                float back = i == bookPages.Length - 1 ? 0f : f;
                bookPages[i].localRotation = Quaternion.Euler(176f * back - 3f * i * back, 0f, 0f);
            }
            float glow = Mathf.Clamp01((t - 4.6f) / 1.6f);
            bookLight.intensity = 1.1f * glow * (0.9f + 0.1f * Mathf.Sin(Time.time * 3f));
            if (t > 5.2f && t - dt <= 5.2f)
                for (int i = 0; i < 30; i++)
                    AddSpark(bookLight.transform.position + Random.insideUnitSphere * 0.1f, new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(0.25f, 0.6f), Random.Range(-0.12f, 0.12f)), Random.Range(1.6f, 3f), Random.Range(0.008f, 0.018f), -0.05f);

            warm.color = new Color(1f, 0.86f, 0.62f, Mathf.Clamp01((t - 8.6f) / 1.1f));
            if (t > 9.9f) Enter(Phase.Done);
        }

        // ---------------- 7) 컷신 자리 → 다음 화면 ----------------
        void UpdateDone(float dt, Keyboard kb)
        {
            warm.color = new Color(1f, 0.86f, 0.62f, 1f);
            if (!string.IsNullOrEmpty(cutsceneScene)) { if (!SceneFader.Busy) SceneFader.Go(cutsceneScene); return; }
            placeholder.text = "여기서 스토리 컷신이 시작됩니다\n<size=24>(컷신 담당 팀원 작업 자리 · 다음은 스테이지 선택 화면)</size>";
            placeholder.color = new Color(0.3f, 0.19f, 0.09f, Mathf.Clamp01(t / 0.6f));
            var mouse = Mouse.current;
            bool next = t > 3.2f || (t > 0.8f && ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (mouse != null && mouse.leftButton.wasPressedThisFrame)));
            if (next && !SceneFader.Busy) SceneFader.Go(nextScene);
        }

        // ---------------- 도구 ----------------
        void ApplyCamera()
        {
            cam.transform.position = camPos;
            var d = camLookAt - camPos;
            if (d.sqrMagnitude > 1e-6f) cam.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
        }

        void SetSkyStars(float k)
        {
            if (skyStarMaterial != null) skyStarMaterial.SetColor("_BaseColor", Color.Lerp(Color.black, new Color(1f, 0.93f, 0.82f) * 2.2f, k));
        }

        void SetCorridor(float k)
        {
            for (int i = 0; i < Mathf.Min(CorridorLights, interiorLights.Length); i++) interiorLights[i].intensity = interiorIntensity[i] * k;
        }

        void SetRoom(float k)
        {
            roomLevel = k;
            for (int i = CorridorLights; i < interiorLights.Length; i++) interiorLights[i].intensity = interiorIntensity[i] * k;
        }

        void SetWindowGlow(float k)
        {
            if (windowGlowMaterial != null) windowGlowMaterial.SetColor("_BaseColor", new Color(1f, 0.72f, 0.42f, 0.7f * k));
        }

        // 불이 켜진 뒤의 방 등은 아주 살짝 흔들리고, 복도 첫 등은 가끔 깜빡인다
        void Flicker()
        {
            float f = 0.94f + 0.06f * Mathf.Sin(Time.time * 9f) * Mathf.Sin(Time.time * 2.3f);
            for (int i = CorridorLights; i < interiorLights.Length; i++) interiorLights[i].intensity = interiorIntensity[i] * roomLevel * f;
            float blink = Mathf.Sin(Time.time * 0.7f) > 0.96f ? (Mathf.Sin(Time.time * 40f) > 0f ? 0.3f : 1f) : 1f;
            if (interiorLights.Length > 0) interiorLights[0].intensity = interiorIntensity[0] * blink;
        }

        void AddSpark(Vector3 pos, Vector3 vel, float life, float size, float gravity)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = sparkMaterial;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one * size;
            sparks.Add(new Spark { tr = go.transform, vel = vel, life = life, size = size, gravity = gravity });
        }

        void UpdateSparks(float dt)
        {
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var s = sparks[i];
                s.t += dt;
                s.vel += Vector3.down * s.gravity * dt;
                s.tr.position += s.vel * dt;
                float k = Mathf.Clamp01(s.t / s.life);
                s.tr.localScale = Vector3.one * s.size * (1f - k) * (0.8f + 0.4f * Mathf.Sin(s.t * 25f));
                if (k >= 1f) { Destroy(s.tr.gameObject); sparks.RemoveAt(i); }
            }
        }
    }
}
