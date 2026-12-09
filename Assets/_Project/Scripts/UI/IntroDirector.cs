using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 타이틀 인트로 연출 (지침서 docs/intro-dev-guide.md 2장). 카메라는 처음부터 끝까지 끊기지 않는다.
    ///  1 Sky    거리에서 올려다본 밤하늘. 별똥별이 화면 왼쪽 밖에서 들어와 옥탑 방 창 안으로 사라지고 창이 환해진다
    ///  2 Rise   길에서 떠올라 옥탑 복도 창을 지나 안으로
    ///  3 Plant  복도 수납장 위 화분을 비춘다
    ///  4 Hand   손이 들어와 잎을 쓰다듬고, 카메라가 손 뒤 엘마의 눈높이로 → 엘마의 시점
    ///  5 Turn/Door  고개를 오른쪽으로 돌려 방문(DaCapo 명패)을 본다 — 인트로 끝, 문 클릭(또는 Enter/Space) 대기
    ///  6 Enter/Room 문이 열리고 방 안으로, 책상의 빛나는 책 쪽으로
    ///  7 Book   책이 펼쳐지며 빛이 퍼지고 하얗게 → 컷신 씬(또는 안내 후 nextScene)
    /// 모든 카메라 지점은 씬의 CameraPoints 아래 빈 오브젝트라서 씬에서 옮겨 다듬을 수 있다.
    /// Esc: 문 앞(샷 5)으로 건너뛰기.
    /// </summary>
    public sealed class IntroDirector : MonoBehaviour
    {
        [Header("장면")]
        public Camera cam;
        public Transform star, starGlow, starSparkle;
        public Light starLight;
        public TrailRenderer starTrail, starCoreTrail;
        public ParticleSystem starDust;
        public Material skyMaterial, skyStarMaterial, roomGlowMaterial;
        public Transform[] clouds;
        public Light[] roomLights;
        public float[] roomLightIntensity;
        public Color fogNight = new Color(0.10f, 0.08f, 0.18f);
        public Volume volume;

        [Header("샷 1 지점")]
        public Transform camStreet, lookSky, starFrom, starBend, starWindow, starInside;
        [Header("샷 2~5 지점·물체")]
        public Transform camRiseA, camRiseB, camInside, corridorWindow, plant, plantFocus, camPlant, hand, camElma, camDoor, lookDoor, door;
        public Collider doorCollider;
        public Light doorLight;
        public Material doorGapMaterial;
        [Header("샷 6~7 지점·물체")]
        public Transform camThreshold, camRoom, lookRoom, camDesk, lookBook, camLean, bookOpen;
        public Light bookLight;
        public ParticleSystem bookDust;
        public Transform[] curtains;

        [Header("샷 1 타이밍 (초)")]
        [Tooltip("별이 화면 왼쪽 밖에서 출발하는 시각")] public float fallStart = 2.6f;
        [Tooltip("하늘에서 창 앞까지 떨어지는 시간")] public float fallTime = 5.6f;
        [Tooltip("창 앞에서 창 안으로 작아지며 사라지는 시간")] public float enterTime = 0.55f;
        [Tooltip("착지 후 방 창이 환해지는 시간")] public float glowTime = 1.6f;
        [Header("샷 2~7 길이 (초)")]
        public float riseTime = 6.5f, plantTime = 3.0f, handTime = 3.8f, turnTime = 2.6f, enterDoorTime = 4.6f, roomTime = 5.0f, bookTime = 3.8f;

        [Header("다음 씬")]
        public string cutsceneScene = "";
        public string nextScene = "StageSelect";

        enum Phase { Sky, Rise, Plant, Hand, Turn, Door, Enter, Room, Book, Done }
        Phase phase;
        float t;
        Image black, warm;
        Text hint, placeholder;
        RectTransform skipButton;
        CanvasGroup skipGroup;
        Image skipBg, skipEdge;
        Text skipLabel;
        float skipHover;
        bool skipped;
        Vector3 camPos, camLookAt;
        float landTime = -1f, enterBegin = -1f;
        readonly float[] fallTable = new float[129];
        Path risePath, enterPath;
        Quaternion plantBase, doorBase;
        float baseFov;
        [Tooltip("문을 정면으로 볼 때 화각 (문 전체와 명패가 들어오게)")] public float doorFov = 60f;
        Quaternion[] curtainBase;
        Vector3 bookPage;   // 펼친 책장 한가운데 윗면
        bool bookDustBurst;
        float roomLevel;

        // ---------------- 시작 ----------------
        void Start()
        {
            BuildOverlay();
            camPos = camStreet.position;
            camLookAt = lookSky.position;
            ApplyCamera();
            star.position = starFrom.position;
            BuildFallTable();
            SetRoom(0f);
            SetSkyStars(0f);
            starLight.intensity = 0f;
            starTrail.emitting = false; starCoreTrail.emitting = false;
            risePath = new Path(camStreet.position, camRiseA.position, camRiseB.position, camInside.position, camPlant.position);
            enterPath = new Path(camDoor.position, camThreshold.position, camRoom.position);
            plantBase = plant.localRotation;
            baseFov = cam.fieldOfView;
            doorBase = door.localRotation;
            curtainBase = new Quaternion[curtains.Length];
            for (int i = 0; i < curtains.Length; i++) curtainBase[i] = curtains[i].localRotation;
            // 펼친 책장 한가운데 윗면: 렌더러 바운즈에서 구한다
            var rs = bookOpen.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { var bb = rs[0].bounds; foreach (var r in rs) bb.Encapsulate(r.bounds); bookPage = new Vector3(bb.center.x, bb.max.y - 0.004f, bb.center.z); }
            else bookPage = lookBook.position;
            hand.gameObject.SetActive(false);
            if (doorLight != null) doorLight.intensity = 0f;
            Enter(Phase.Sky);
        }

        void BuildOverlay()
        {
            var go = new GameObject("IntroOverlay", typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080);
            black = FullImage(go.transform, "Black", Color.black);
            warm = FullImage(go.transform, "Warm", new Color(1f, 0.9f, 0.72f, 0f));
            var ui = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 32);
            hint = MakeText(go.transform, "Hint", ui, 30, new Vector2(0.5f, 0f), new Vector2(0, 80), new Vector2(900, 60));
            hint.color = new Color(1f, 0.92f, 0.8f, 0f);
            placeholder = MakeText(go.transform, "Placeholder", ui, 40, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1400, 200));
            placeholder.color = new Color(0.35f, 0.22f, 0.1f, 0f);
            placeholder.supportRichText = true;

            // 오른쪽 아래 "건너뛰기" 버튼: 누르면 인트로를 통째로 건너뛰고 다음 화면(컷신 또는 스테이지 선택)으로
            skipButton = new GameObject("Skip", typeof(RectTransform), typeof(CanvasGroup)).GetComponent<RectTransform>();
            skipButton.SetParent(go.transform, false);
            skipButton.anchorMin = skipButton.anchorMax = skipButton.pivot = new Vector2(1f, 0f);
            skipButton.anchoredPosition = new Vector2(-48f, 44f);
            skipButton.sizeDelta = new Vector2(176f, 54f);
            skipGroup = skipButton.GetComponent<CanvasGroup>(); skipGroup.alpha = 0f; skipGroup.blocksRaycasts = false;
            skipBg = new GameObject("Bg", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            skipBg.transform.SetParent(skipButton, false);
            skipBg.sprite = SpriteFactory.RoundedRect(27); skipBg.type = Image.Type.Sliced; skipBg.raycastTarget = false;
            var br = skipBg.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = br.offsetMax = Vector2.zero;
            skipEdge = new GameObject("Edge", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            skipEdge.transform.SetParent(skipButton, false);
            skipEdge.sprite = SpriteFactory.RoundedOutline(27, 2); skipEdge.type = Image.Type.Sliced; skipEdge.raycastTarget = false;
            var er = skipEdge.rectTransform; er.anchorMin = Vector2.zero; er.anchorMax = Vector2.one; er.offsetMin = er.offsetMax = Vector2.zero;
            skipLabel = MakeText(skipButton, "Label", ui, 24, new Vector2(0.5f, 0.5f), new Vector2(-6f, 1f), new Vector2(170f, 50f));
            skipLabel.text = "건너뛰기  ›";
            skipLabel.raycastTarget = false;
        }

        // 건너뛰기 버튼: 1초 뒤 은은하게 나타나고, 마우스를 올리면 밝아진다. 누르면 다음 화면으로
        void UpdateSkip(float dt)
        {
            if (skipButton == null) return;
            bool show = phase != Phase.Done && t + (phase == Phase.Sky ? 0f : 99f) > 1f && !SceneFader.Busy && !skipped;
            var mouse = Mouse.current;
            bool hover = false;
            if (mouse != null && show)
                hover = RectTransformUtility.RectangleContainsScreenPoint(skipButton, mouse.position.ReadValue(), null);
            skipGroup.alpha = Mathf.MoveTowards(skipGroup.alpha, show ? (hover ? 1f : 0.62f) : 0f, dt * 2.5f);
            skipHover = Mathf.MoveTowards(skipHover, hover ? 1f : 0f, dt * 6f);
            skipBg.color = new Color(0.06f, 0.05f, 0.08f, Mathf.Lerp(0.45f, 0.7f, skipHover));
            skipEdge.color = new Color(1f, 0.88f, 0.68f, Mathf.Lerp(0.35f, 0.9f, skipHover));
            skipLabel.color = new Color(1f, 0.93f, 0.82f, Mathf.Lerp(0.85f, 1f, skipHover));
            skipButton.localScale = Vector3.one * Mathf.Lerp(1f, 1.04f, skipHover);
            if (show && hover && skipGroup.alpha > 0.3f && mouse.leftButton.wasPressedThisFrame) { MenuAudio.Click(); SkipAll(); }
        }

        /// <summary>인트로를 통째로 건너뛰고 다음 화면으로 (컷신 씬이 있으면 컷신, 없으면 스테이지 선택)</summary>
        public void SkipAll()
        {
            if (skipped || SceneFader.Busy) return;
            skipped = true;
            string target = !string.IsNullOrEmpty(cutsceneScene) ? cutsceneScene : nextScene;
            if (!string.IsNullOrEmpty(target)) SceneFader.Go(target);
        }

        static Image FullImage(Transform parent, string name, Color c)
        {
            var img = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            img.transform.SetParent(parent, false);
            var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            img.color = c; img.raycastTarget = false;
            return img;
        }

        static Text MakeText(Transform parent, string name, Font f, int size, Vector2 anchor, Vector2 pos, Vector2 box)
        {
            var tx = new GameObject(name, typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            tx.transform.SetParent(parent, false);
            var r = tx.rectTransform; r.anchorMin = r.anchorMax = anchor; r.sizeDelta = box; r.anchoredPosition = pos;
            tx.font = f; tx.fontSize = size; tx.alignment = TextAnchor.MiddleCenter;
            return tx;
        }

        void Enter(Phase p) { phase = p; t = 0f; }

        void Update()
        {
            float dt = Time.deltaTime;
            t += dt;
            foreach (var c in clouds) if (c != null) c.position += Vector3.right * dt * 0.9f;
            var kb = Keyboard.current;
            switch (phase)
            {
                case Phase.Sky: UpdateSky(dt); break;
                case Phase.Rise: UpdateRise(dt); break;
                case Phase.Plant: UpdatePlant(dt); break;
                case Phase.Hand: UpdateHand(dt); break;
                case Phase.Turn: UpdateTurn(dt); break;
                case Phase.Door: UpdateDoor(dt, kb); break;
                case Phase.Enter: UpdateEnter(dt); break;
                case Phase.Room: UpdateRoom(dt); break;
                case Phase.Book: UpdateBook(dt); break;
                case Phase.Done: UpdateDone(dt, kb); break;
            }
            // 바깥(거리) 장면은 멀리 보므로 가까운 자르기 면을 늘려 깊이 정밀도를 확보, 안쪽은 손 클로즈업 때문에 짧게
            if (cam != null) cam.nearClipPlane = phase <= Phase.Rise ? 0.3f : 0.05f;
            if (landTime >= 0f) Flicker();
            if (kb != null && kb.escapeKey.wasPressedThisFrame && phase < Phase.Door) SkipToDoor();
            UpdateSkip(dt);
        }

        // ---------------- 샷 1: 밤하늘 → 별똥별 → 옥탑 방 창 안으로 ----------------
        static float FallSpeed(float u)
        {
            float start = Mathf.SmoothStep(0.35f, 1f, Mathf.Clamp01(u / 0.15f));
            float slow = 1f - 0.55f * Mathf.Exp(-Mathf.Pow((u - 0.55f) / 0.13f, 2f));
            float land = Mathf.Lerp(1f, 0.5f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - 0.84f) / 0.16f)));
            return start * slow * land;
        }

        void BuildFallTable()
        {
            float sum = 0f; fallTable[0] = 0f;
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
            return a * a * starFrom.position + 2f * a * k * starBend.position + k * k * starWindow.position;
        }

        void FaceCamera(Transform tr, float spin)
        {
            if (tr == null) return;
            tr.rotation = Quaternion.LookRotation(tr.position - cam.transform.position, cam.transform.up) * Quaternion.Euler(0f, 0f, spin);
        }

        void UpdateSky(float dt)
        {
            float u = Mathf.Clamp01((t - fallStart) / fallTime);
            bool falling = u > 0f && u < 1f;
            bool entering = enterBegin >= 0f && landTime < 0f;

            float headScale = 1f;
            if (!entering && landTime < 0f) star.position = StarAt(FallProgress(u));
            if (entering)
            {
                float e = Mathf.Clamp01((Time.time - enterBegin) / enterTime);
                star.position = Vector3.Lerp(starWindow.position, starInside.position, Mathf.SmoothStep(0f, 1f, e));
                headScale = 1f - Mathf.SmoothStep(0f, 1f, e);
                if (e >= 1f) Land();
            }
            if (landTime >= 0f || u <= 0f) headScale = 0f;
            star.localScale = Vector3.one * headScale;
            float dist = Vector3.Distance(cam.transform.position, star.position);
            float near = Mathf.Clamp01(dist / 60f);
            if (starGlow != null) starGlow.localScale = Vector3.one * Mathf.Lerp(2.2f, 8f, near) * headScale;
            if (starSparkle != null) starSparkle.localScale = Vector3.one * Mathf.Lerp(1.8f, 6f, near) * headScale;
            FaceCamera(starGlow, 0f); FaceCamera(starSparkle, Time.time * 40f);
            starLight.intensity = landTime >= 0f ? Mathf.MoveTowards(starLight.intensity, 0f, dt * 8f) : 9f * headScale;
            starTrail.emitting = falling || entering;
            starCoreTrail.emitting = falling;
            if (starDust != null) { var em = starDust.emission; em.enabled = falling; if (falling && !starDust.isPlaying) starDust.Play(); }
            if (u >= 1f && enterBegin < 0f) { enterBegin = Time.time; if (starDust != null) starDust.Emit(25); }

            // 검은 화면에서 밤하늘과 거리가 서서히 드러난다
            float reveal = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.2f) / 2.6f));
            SetSkyStars(reveal);
            if (skyMaterial != null) skyMaterial.SetFloat("_Exposure", reveal);
            RenderSettings.ambientIntensity = Mathf.Lerp(0.1f, 1f, reveal);
            RenderSettings.fogColor = Color.Lerp(Color.black, fogNight, reveal);
            black.color = new Color(0f, 0f, 0f, 1f - Mathf.Clamp01((t - 0.1f) / 1.6f));

            // 카메라는 거의 그대로, 별 쪽으로 아주 조금만 끌린다. 착지 후에는 창을 본다
            camPos = camStreet.position + new Vector3(0f, Mathf.Sin(Time.time * 0.7f) * 0.02f, 0f);
            Vector3 target = lookSky.position;
            if (falling || entering) target = Vector3.Lerp(lookSky.position, star.position, 0.18f);
            if (landTime >= 0f) target = Vector3.Lerp(lookSky.position, starWindow.position, 0.5f);
            camLookAt = Vector3.Lerp(camLookAt, target, 1f - Mathf.Exp(-dt * 1.6f));
            ApplyCamera();

            if (landTime >= 0f)
            {
                float since = Time.time - landTime;
                SetRoom(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((since - 0.1f) / glowTime)));
                if (since > glowTime + 1.4f) Enter(Phase.Rise);
            }
        }

        void Land()
        {
            landTime = Time.time;
            starTrail.emitting = false; starCoreTrail.emitting = false;
            if (starDust != null) { var em = starDust.emission; em.enabled = false; }
        }

        // ---------------- 샷 2: 길에서 떠올라 복도 창을 지나 안으로 ----------------
        void UpdateRise(float dt)
        {
            float u = Ease(Mathf.Clamp01(t / riseTime));
            camPos = risePath.Eval(u);
            float toPlant = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 0.78f, u));
            Vector3 lookWin = Vector3.Lerp(camLookAt, corridorWindow.position, 1f - Mathf.Exp(-dt * 2.5f));
            camLookAt = Vector3.Lerp(lookWin, plantFocus.position, toPlant);
            ApplyCamera();
            if (t >= riseTime) Enter(Phase.Plant);
        }

        // ---------------- 샷 3: 화분 ----------------
        void UpdatePlant(float dt)
        {
            // 화분을 보며 잎 가까이로 천천히 다가가 엘마의 눈높이에 멈춘다
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / plantTime));
            camPos = Vector3.Lerp(camPlant.position, camElma.position, k) + Vector3.up * Mathf.Sin(Time.time * 0.8f) * 0.006f;
            camLookAt = Vector3.Lerp(camLookAt, plantFocus.position, 1f - Mathf.Exp(-dt * 3f));
            ApplyCamera();
            if (t >= plantTime) { hand.gameObject.SetActive(true); Enter(Phase.Hand); }
        }

        // ---------------- 샷 4: 잎 클로즈업, 손만 화면 아래에서 들어와 잎에 살짝 닿는다 ----------------
        // 팔·몸은 없으므로 손목은 늘 화면 아래 가장자리 밖에 둔다 (카메라 기준으로 계산)
        void HandPose(float reach, float press, out Vector3 pos, out Quaternion rot)
        {
            var ct = cam.transform;
            float tanHalf = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
            // 손끝이 닿을 곳: 잎 한가운데 조금 위. 닿은 동안 아주 조금만 눌러 준다
            Vector3 touch = plantFocus.position + Vector3.up * 0.04f + ct.right * 0.02f + ct.forward * press * 0.012f;
            // 손목: 카메라 앞 0.3m, 화면 아래 가장자리보다 조금 더 아래 (안 보이는 곳)
            float fwd = 0.3f;
            float below = tanHalf * fwd + 0.035f;
            Vector3 wristIn = ct.position + ct.forward * fwd + ct.right * 0.07f - ct.up * below;
            Vector3 wristOut = wristIn - ct.up * 0.22f - ct.forward * 0.05f;    // 들어오기 전·나간 뒤: 화면 밖 더 아래
            pos = Vector3.Lerp(wristOut, wristIn, reach);
            Vector3 dir = Vector3.Slerp((touch - wristOut).normalized, (touch - wristIn).normalized, reach);
            rot = Quaternion.LookRotation(dir, ct.up);
        }

        void UpdateHand(float dt)
        {
            // 0.3~1.5초 손이 올라와 잎에 닿고, 1초쯤 머문 뒤 천천히 내려간다
            float reachIn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 1.2f));
            float reachOut = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (handTime - 1.2f)) / 1.1f));
            float reach = reachIn * (1f - reachOut);
            float press = Mathf.Sin(Mathf.Clamp01((t - 1.4f) / 1.3f) * Mathf.PI);   // 닿은 동안 한 번 살짝 눌렀다 뗀다
            // 카메라는 잎 가까이 (엘마의 눈) — 아주 살짝 숨 쉬듯
            camPos = camElma.position + Vector3.up * Mathf.Sin(Time.time * 0.9f) * 0.004f;
            camLookAt = Vector3.Lerp(camLookAt, plantFocus.position, 1f - Mathf.Exp(-dt * 3f));
            ApplyCamera();
            HandPose(reach, press, out var hp, out var hr);
            hand.SetPositionAndRotation(hp, hr);
            // 손끝에 눌린 만큼만 잎이 아주 조금 고개를 숙였다 돌아온다 (좌우 흔들림 없음)
            plant.localRotation = plantBase * Quaternion.Euler(press * 1.2f, 0f, 0f);
            if (t >= handTime) { hand.gameObject.SetActive(false); plant.localRotation = plantBase; Enter(Phase.Turn); }
        }

        // ---------------- 샷 5: 고개를 돌려 방문을 정면으로 ----------------
        static void YawPitch(Vector3 d, out float yaw, out float pitch)
        {
            yaw = Mathf.Repeat(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 360f);
            pitch = Mathf.Asin(Mathf.Clamp(d.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        }

        void UpdateTurn(float dt)
        {
            // 화분(창 쪽)을 보던 고개를 문 쪽으로 돌린다. 방향을 좌우(yaw)·위아래(pitch)로 따로 보간해서
            // 반 바퀴 가까이 돌 때 바닥을 훑지 않게 하고, 고개는 들면서 돌린다. 조금 늦게 한 걸음 물러나 문 한가운데 정면에 선다
            float look = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (turnTime * 0.85f)));
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / (turnTime * 0.45f)));
            float move = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - turnTime * 0.2f) / (turnTime * 0.8f)));
            camPos = Vector3.Lerp(camElma.position, camDoor.position, move);
            YawPitch(plantFocus.position - camElma.position, out float y0, out float p0);
            YawPitch(lookDoor.position - camDoor.position, out float y1, out float p1);
            float yaw = Mathf.Lerp(y0, y1, look);    // 0~360 범위 그대로 보간 → 복도 안쪽(문 쪽)으로 돈다
            float pitch = Mathf.Lerp(p0, p1, lift);
            camLookAt = camPos + Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward * 2f;
            cam.fieldOfView = Mathf.Lerp(baseFov, doorFov, move);
            ApplyCamera();
            BreatheDoor(Mathf.Clamp01(t / 1.5f));
            if (t >= turnTime) Enter(Phase.Door);
        }

        void BreatheDoor(float on)
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 1.6f);
            if (doorLight != null) doorLight.intensity = 1.1f * pulse * on;
            if (doorGapMaterial != null) doorGapMaterial.SetColor("_BaseColor", new Color(1f, 0.75f, 0.45f) * (0.6f + 2.2f * pulse * on));
        }

        void UpdateDoor(float dt, Keyboard kb)
        {
            black.color = new Color(0f, 0f, 0f, Mathf.Max(0f, black.color.a - dt * 2f));
            // 문이 화면 정중앙에 반듯하게 오도록 좌우로는 흔들지 않고 숨 쉬듯 위아래만 아주 조금
            camPos = camDoor.position + Vector3.up * Mathf.Sin(Time.time * 0.8f) * 0.005f;
            camLookAt = lookDoor.position + Vector3.up * Mathf.Sin(Time.time * 0.8f) * 0.005f;
            ApplyCamera();
            BreatheDoor(1f);
            hint.text = "문을 눌러 열기";
            hint.color = new Color(1f, 0.92f, 0.8f, 0.85f * Mathf.Clamp01((t - 0.6f) / 0.8f));
            bool open = false;
            var mouse = Mouse.current;
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && t > 0.3f)
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                open = doorCollider == null || doorCollider.Raycast(ray, out _, 20f);
            }
            if (t > 0.3f && kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)) open = true;
            if (open) { MenuAudio.Click(); Enter(Phase.Enter); }
        }

        /// <summary>문 앞에서 기다리는 중이면 바로 문을 연다 (테스트·자동 캡처용)</summary>
        public void OpenDoorNow() { if (phase == Phase.Door) Enter(Phase.Enter); }

        void SkipToDoor()
        {
            if (skyMaterial != null) skyMaterial.SetFloat("_Exposure", 1f);
            SetSkyStars(1f);
            RenderSettings.ambientIntensity = 1f; RenderSettings.fogColor = fogNight;
            star.localScale = Vector3.zero; starLight.intensity = 0f;
            starTrail.emitting = false; starCoreTrail.emitting = false;
            if (starDust != null) starDust.Clear();
            landTime = Time.time - 10f; enterBegin = landTime;
            SetRoom(1f);
            hand.gameObject.SetActive(false); plant.localRotation = plantBase;
            cam.fieldOfView = doorFov;
            black.color = Color.black;
            camPos = camDoor.position; camLookAt = lookDoor.position; ApplyCamera();
            Enter(Phase.Door);
        }

        // ---------------- 샷 6: 문이 열리고 방 안으로 ----------------
        void UpdateEnter(float dt)
        {
            hint.color = new Color(1f, 0.92f, 0.8f, Mathf.Max(0f, hint.color.a - dt * 3f));
            float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.1f) / 1.4f));
            door.localRotation = doorBase * Quaternion.Euler(0f, -98f * open, 0f);
            BreatheDoor(1f - open);
            float walk = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.8f) / (enterDoorTime - 0.8f)));
            camPos = enterPath.Eval(walk) + Vector3.up * Mathf.Sin(t * 6.5f) * 0.018f * Mathf.Sin(walk * Mathf.PI);
            cam.fieldOfView = Mathf.Lerp(doorFov, baseFov, walk);   // 방에 들어서며 원래 화각으로
            Vector3 target = Vector3.Lerp(lookDoor.position + (camThreshold.position - camDoor.position).normalized * 2f, lookRoom.position, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.4f) / 2.4f)));
            camLookAt = Vector3.Lerp(camLookAt, target, 1f - Mathf.Exp(-dt * 3f));
            ApplyCamera();
            if (t >= enterDoorTime) Enter(Phase.Room);
        }

        // ---------------- 샷 6~7: 방을 둘러보다 빛나는 책 쪽으로 ----------------
        void UpdateRoom(float dt)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.8f) / (roomTime - 0.8f)));
            camPos = Vector3.Lerp(camRoom.position, camDesk.position, k) + Vector3.up * Mathf.Sin(t * 6.5f) * 0.015f * Mathf.Sin(k * Mathf.PI);
            float toBook = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 1.2f) / 2.6f));
            Vector3 look = Vector3.Lerp(lookRoom.position, lookBook.position, toBook);
            camLookAt = Vector3.Lerp(camLookAt, look, 1f - Mathf.Exp(-dt * 2.6f));
            ApplyCamera();
            if (bookLight != null) bookLight.intensity = 0.18f + 0.05f * Mathf.Sin(Time.time * 2.2f);
            if (t >= roomTime) Enter(Phase.Book);
        }

        // ---------------- 샷 7: 펼쳐진 책 속으로 카메라가 들어간다 → 컷신 ----------------
        void UpdateBook(float dt)
        {
            // 0~0.6초 책을 바라보고, 그다음 책장 위로 내려가며 점점 빨라져 책장 안으로 빨려 들어간다
            Vector3 page = bookPage;
            Vector3 fromDesk = camDesk.position - page; fromDesk.y = 0f; fromDesk = fromDesk.normalized;
            Vector3 above = page + fromDesk * 0.16f + Vector3.up * 0.32f;     // 책장을 내려다보는 자리
            Vector3 into = page + fromDesk * 0.012f + Vector3.up * 0.035f;    // 책장에 거의 닿은 자리
            float k1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.3f) / 1.6f));
            float k2 = Mathf.Clamp01((t - 1.9f) / (bookTime - 1.9f)); k2 = k2 * k2;   // 마지막엔 빨려 들어가듯 가속
            camPos = Vector3.Lerp(Vector3.Lerp(camDesk.position, above, k1), into, k2);
            camLookAt = Vector3.Lerp(camLookAt, page, 1f - Mathf.Exp(-dt * 5f));
            ApplyCamera();
            // 들어갈수록 책장 빛이 아주 조금 살아나고(눈부시지 않게), 마지막에 화면이 따뜻한 빛으로 덮인다
            if (bookLight != null) bookLight.intensity = Mathf.Lerp(0.18f, 0.35f, k2);
            if (bookDust != null && t > 1.9f && !bookDustBurst) { bookDust.Emit(18); bookDustBurst = true; }
            warm.color = new Color(1f, 0.92f, 0.78f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (bookTime - 0.9f)) / 0.9f)));
            if (t >= bookTime) Enter(Phase.Done);
        }

        // ---------------- 컷신 자리 → 다음 화면 ----------------
        void UpdateDone(float dt, Keyboard kb)
        {
            warm.color = new Color(1f, 0.92f, 0.78f, 1f);
            if (!string.IsNullOrEmpty(cutsceneScene)) { if (!SceneFader.Busy) SceneFader.Go(cutsceneScene); return; }
            placeholder.text = "여기서 스토리 컷신이 시작됩니다\n<size=24>(컷신 담당 팀원 작업 자리 · 다음은 스테이지 선택 화면)</size>";
            placeholder.color = new Color(0.35f, 0.22f, 0.1f, Mathf.Clamp01(t / 0.6f));
            var mouse = Mouse.current;
            bool next = t > 3.5f || (t > 0.8f && ((kb != null && (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame)) || (mouse != null && mouse.leftButton.wasPressedThisFrame)));
            if (next && !SceneFader.Busy && !string.IsNullOrEmpty(nextScene)) SceneFader.Go(nextScene);
        }

        // ---------------- 도구 ----------------
        static float Ease(float x) { return x * x * (3f - 2f * x); }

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

        void SetRoom(float k)
        {
            roomLevel = k;
            for (int i = 0; i < roomLights.Length; i++) roomLights[i].intensity = roomLightIntensity[i] * k;
            if (roomGlowMaterial != null) roomGlowMaterial.SetColor("_BaseColor", new Color(1f, 0.72f, 0.42f, 0.55f * k));
        }

        // 켜진 방 불빛은 아주 살짝 흔들린다 (촛불 같은 따뜻함)
        void Flicker()
        {
            float f = 0.95f + 0.05f * Mathf.Sin(Time.time * 9f) * Mathf.Sin(Time.time * 2.3f);
            for (int i = 0; i < roomLights.Length; i++) roomLights[i].intensity = roomLightIntensity[i] * roomLevel * f;
        }

        /// <summary>점들을 매끄럽게 잇는 Catmull-Rom 곡선. 길이 기준으로 고르게 움직이도록 표를 만들어 둔다</summary>
        sealed class Path
        {
            readonly Vector3[] p;
            readonly float[] lut = new float[257];
            public Path(params Vector3[] pts)
            {
                p = pts;
                float sum = 0f; var prev = Raw(0f); lut[0] = 0f;
                for (int i = 1; i < lut.Length; i++) { var q = Raw(i / (lut.Length - 1f)); sum += Vector3.Distance(prev, q); lut[i] = sum; prev = q; }
                for (int i = 1; i < lut.Length; i++) lut[i] = sum > 0f ? lut[i] / sum : i / (lut.Length - 1f);
            }
            Vector3 Raw(float u)
            {
                int n = p.Length - 1;
                float x = Mathf.Clamp01(u) * n;
                int i = Mathf.Min((int)x, n - 1);
                float f = x - i;
                Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, n)];
                float f2 = f * f, f3 = f2 * f;
                return 0.5f * (2f * p1 + (-p0 + p2) * f + (2f * p0 - 5f * p1 + 4f * p2 - p3) * f2 + (-p0 + 3f * p1 - 3f * p2 + p3) * f3);
            }
            public Vector3 Eval(float s)
            {
                s = Mathf.Clamp01(s);
                int lo = 0, hi = lut.Length - 1;
                while (hi - lo > 1) { int mid = (lo + hi) / 2; if (lut[mid] < s) lo = mid; else hi = mid; }
                float seg = lut[hi] - lut[lo];
                float f = seg > 1e-6f ? (s - lut[lo]) / seg : 0f;
                return Raw((lo + f) / (lut.Length - 1f));
            }
        }
    }
}
