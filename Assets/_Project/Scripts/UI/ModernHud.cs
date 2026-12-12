using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 모던 UI의 숨김 HUD.
    ///
    /// 평소에는 맵과 "남은 박 테두리"만 보입니다.
    ///  - 남은 박: 맵을 감싸는 테두리 선이 한 박마다 줄어듭니다.
    ///  - 별 개수: 별을 먹는 순간, 왼쪽 빈 공간에 별들이 모여 "★ 7/12" 글자를 만들었다가 흩어집니다.
    ///  - 버튼(처음부터·체크포인트로·재생): Tab으로 켜고 끄는 동안(한 번 누르면 켜짐, 다시 누르면 꺼짐) 오른쪽 빈 공간에 별들이 모여 아이콘이 됩니다.
    ///    그 상태에서 아이콘 자리를 클릭해도 되고, 평소처럼 Shift+R / R / Space 키로도 같은 기능을 씁니다.
    ///  - 남은 이동(박): 별 개수 아래에 같은 방식으로 숫자가 나타납니다 (Tab으로 켜고 끄는 동안, 시작할 때, 남은 이동이 5 이하일 때).
    ///  - 처음 한 번만 오른쪽에 TAB 안내가 잠깐 나타납니다.
    /// </summary>
    public sealed class ModernHud : MonoBehaviour
    {
        /// <summary>StarBootstrap이 연결하는 박동 신호</summary>
        public static Func<float> ExternalPulse;

        static bool introShown;

        // 별이 만드는 글씨: 높이와 점 간격 (간격이 작을수록 점이 많아져 해상도가 높아진다. 별이 모자라면 균등하게 솎아서 쓴다)
        const float TextSpacing = 6f;

        sealed class FadeLabel
        {
            public readonly Text text;
            public float Target;
            float current;
            readonly float baseAlpha;
            public FadeLabel(Text t) { text = t; baseAlpha = t.color.a; Apply(); }
            public void Tick(float dt) { current = Mathf.MoveTowards(current, Target, dt * 3.5f); Apply(); }
            void Apply() { var c = text.color; c.a = baseAlpha * current; text.color = c; }
        }

        static readonly IconKind[] IconKinds = { IconKind.Restart, IconKind.Undo, IconKind.Play };   // 처음부터, 체크포인트로(되돌아가는 화살표), 완주
        static readonly string[] KeyNames = { "Shift+R", "R", "Space" };

        System.Action onUndo, onReset, onPlay;   // 0번 = 처음부터, 1번 = 체크포인트로. 아이콘 클릭 / Space 키가 부르는 동작 (StarHud가 연결)
        RectTransform holderRect;
        RectTransform frame;        // v2: 맵(직사각형)을 따라가는 박 테두리와 좌우 자리. 비우면 기존 정방형 배치
        Image ringTrack;
        StageTheme theme;
        BackgroundView stars;       // 글씨와 아이콘은 배경에 떠 있는 별을 끌어와서 만든다

        readonly Image[] bars = new Image[4];
        readonly Image[] barGlows = new Image[4];
        // 줄어드는 선의 끝: 빛나는 머리와, 막 타서 사라진 자리에 남는 불씨
        Image headGlow, headCore;
        const int EmberCount = 9;
        readonly Image[] embers = new Image[EmberCount];
        float ringTarget = 1f, ringShown = 1f;

        bool revealed;
        bool tabToggled;   // Tab을 한 번 누르면 켜지고 다시 누르면 꺼진다 (누르고 있을 필요 없음)
        BackgroundView.StarGroup countGroup, movesGroup, introGroup;
        readonly BackgroundView.StarGroup[] iconGroups = new BackgroundView.StarGroup[3];
        FadeLabel[] keyLabels;
        RectTransform[] hitRects;
        FadeLabel introLabel;
        CanvasGroup hitGroup;
        float introAt, introEnd;

        int itemsUsed, itemsTotal;
        bool itemsReady;
        int beatsLeft = -1;
        bool beatsReady;
        const int LowBeats = 5;   // 남은 이동이 이만큼 이하가 되면 Tab 없이도 숫자가 나타난다

        /// <summary>
        /// 어느 화면에서나 쓰는 생성. frame을 주면 테두리와 좌우 글씨·아이콘 자리가 그 사각형(맵)을 따라간다.
        /// </summary>
        public static ModernHud Create(RectTransform canvasRoot, StageTheme theme, Action undo, Action reset, Action play, RectTransform frame)
        {
            var holder = UiFactory.Rect("ModernHud", canvasRoot);
            UiFactory.Stretch(holder);
            var view = holder.gameObject.AddComponent<ModernHud>();
            view.Build(holder, theme, undo, reset, play, frame);
            return view;
        }

        void Build(RectTransform holder, StageTheme t, Action undo, Action reset, Action play, RectTransform frameRect)
        {
            onUndo = undo; onReset = reset; onPlay = play;
            holderRect = holder;
            frame = frameRect;
            theme = t;
            stars = FindAnyObjectByType<BackgroundView>();   // GameBootstrap이 배경을 먼저 만들어 둔다
            BuildGrain(holder);
            BuildRing(holder);
            BuildHints(holder);
            introAt = Time.time + 0.9f;
        }

        // ---- 배치: frame이 없으면 ModernLayout(정방형 맵), 있으면 그 사각형을 기준으로 계산 ----
        float TextHeight { get { return frame == null ? 90f : 70f; } }

        // 맵 옆 남은 자리의 가로 길이 (화면 끝 ~ 박 테두리). 글씨가 이보다 넓으면 줄여서 쓴다.
        float SideWidth
        {
            get
            {
                if (frame == null) return 380f;
                return Mathf.Max(120f, holderRect.rect.width * 0.5f - (RingCenter().x + RingSize().x * 0.5f));
            }
        }

        // 남은 자리 안에 들어가도록 높이를 줄여 가며 별 글씨를 만든다 (가운데 정렬은 Gather가 한다)
        List<Vector2> WriteFit(string text)
        {
            float height = TextHeight;
            var points = ModernGlyphs.Write(text, height, TextSpacing);
            if (frame == null) return points;   // 1차 정방형 화면은 원래 크기 그대로
            float limit = SideWidth * 0.8f;
            if (points.Count == 0) return points;
            float min = float.MaxValue, max = float.MinValue;
            foreach (var p in points) { min = Mathf.Min(min, p.x); max = Mathf.Max(max, p.x); }
            float width = max - min;
            if (width <= limit || width <= 0f) return points;
            return ModernGlyphs.Write(text, height * limit / width, TextSpacing);
        }

        Vector2 RingSize()
        {
            if (frame == null) return new Vector2(ModernLayout.RingSide, ModernLayout.RingSide);
            return frame.rect.size + Vector2.one * (ModernLayout.RingGap * 2f);
        }

        Vector2 RingCenter()
        {
            if (frame == null) return Vector2.zero;
            var p = holderRect.InverseTransformPoint(frame.position);
            return new Vector2(p.x, p.y);
        }

        Vector2 CountCenter()
        {
            if (frame == null) return ModernLayout.CountCenter;
            var size = RingSize(); var c = RingCenter();
            float half = holderRect.rect.width * 0.5f;
            return new Vector2((-half + (c.x - size.x * 0.5f)) * 0.5f, c.y);
        }

        Vector2 ButtonsCenter()
        {
            if (frame == null) return ModernLayout.ButtonsCenter;
            var size = RingSize(); var c = RingCenter();
            float half = holderRect.rect.width * 0.5f;
            return new Vector2(((c.x + size.x * 0.5f) + half) * 0.5f, c.y);
        }

        Vector2 ButtonSlot(int i)
        {
            if (frame == null) return ModernLayout.ButtonSlots[i];
            return ButtonsCenter() + new Vector2(0f, ModernLayout.ButtonSlots[i].y);
        }

        // 아이콘 클릭 영역과 키 글자를 현재 자리로 옮긴다 (보여 줄 때마다)
        void PlaceHints()
        {
            for (int i = 0; i < IconKinds.Length; i++)
            {
                var slot = ButtonSlot(i);
                Center(keyLabels[i].text.rectTransform, slot + new Vector2(0f, -66f), new Vector2(220f, 40f));
                Center(hitRects[i], slot, new Vector2(150f, 150f));
            }
            Center(introLabel.text.rectTransform, ButtonsCenter() + new Vector2(0f, -64f),
                frame == null ? new Vector2(470f, 64f) : new Vector2(Mathf.Max(200f, holderRect.rect.width * 0.5f - (RingCenter().x + RingSize().x * 0.5f) - 20f), 64f));
        }

        static void Center(RectTransform rt, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
        }

        // 필름 질감: 화면 전체에 아주 옅은 흑백 입자를 깔고, 초당 14번쯤 위치를 흔들어 필름처럼 자글거리게 한다.
        // (맵 위에도 덮이지만 글자·버튼이 읽히는 데 지장이 없을 만큼만)
        RawImage grain;
        float grainNext;

        void BuildGrain(RectTransform holder)
        {
            const int n = 256;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Point
            };
            var rng = new System.Random(7);
            var px = new Color32[n * n];
            for (int i = 0; i < px.Length; i++)
            {
                float v = (float)rng.NextDouble();
                byte c = (byte)(v > 0.5f ? 215 : 0);              // 흰 입자도 아주 밝지 않게 (어두운 배경이 뿌옇게 뜨지 않도록)
                byte a = (byte)(Mathf.Abs(v - 0.5f) * 2f * 255f);
                px[i] = new Color32(c, c, c, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);

            var rt = UiFactory.Rect("FilmGrain", holder);
            UiFactory.Stretch(rt);
            rt.SetAsFirstSibling();                        // 링과 별 파티클보다는 아래에
            grain = rt.gameObject.AddComponent<RawImage>();
            grain.texture = tex;
            grain.raycastTarget = false;
            grain.uvRect = new Rect(0f, 0f, 1920f / n, 1080f / n);
            grain.color = new Color(1f, 1f, 1f, 0.028f * Mathf.Clamp(theme.filmGrain, 0f, 2f));
        }

        void BuildRing(RectTransform holder)
        {
            float side = ModernLayout.RingSide;
            ringTrack = UiFactory.Img("RingTrack", holder, SpriteFactory.RoundedOutline(22, 2),
                new Color(theme.dustColor.r, theme.dustColor.g, theme.dustColor.b, 0.12f), Image.Type.Sliced);
            Center(ringTrack.rectTransform, Vector2.zero, new Vector2(side, side));
            // 번지는 빛을 먼저, 그 위에 밝은 중심선을 그린다 (네온처럼 보이게)
            for (int i = 0; i < bars.Length; i++)
            {
                barGlows[i] = ModernGlow.Line(holder, "RingGlow" + i, theme.ringColor);
                barGlows[i].rectTransform.anchorMin = barGlows[i].rectTransform.anchorMax = barGlows[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            for (int i = 0; i < bars.Length; i++)
            {
                bars[i] = UiFactory.Img("RingBar" + i, holder, null, theme.ringColor);
                bars[i].rectTransform.anchorMin = bars[i].rectTransform.anchorMax = bars[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            for (int i = 0; i < EmberCount; i++)
            {
                embers[i] = UiFactory.Img("Ember" + i, holder, SpriteFactory.SoftCircle(), theme.ringColor);
                embers[i].rectTransform.anchorMin = embers[i].rectTransform.anchorMax = embers[i].rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            headGlow = UiFactory.Img("RingHeadGlow", holder, SpriteFactory.SoftCircle(), theme.ringColor);
            headCore = UiFactory.Img("RingHead", holder, SpriteFactory.Circle(), Color.white);
            foreach (var img in new[] { headGlow, headCore })
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        void BuildHints(RectTransform holder)
        {
            keyLabels = new FadeLabel[IconKinds.Length];
            hitRects = new RectTransform[IconKinds.Length];
            var hitRoot = UiFactory.Rect("ButtonHits", holder);
            UiFactory.Stretch(hitRoot);
            hitGroup = hitRoot.gameObject.AddComponent<CanvasGroup>();
            hitGroup.blocksRaycasts = false;

            for (int i = 0; i < IconKinds.Length; i++)
            {
                var slot = ButtonSlot(i);
                var label = UiFactory.Label("Key" + KeyNames[i], holder, KeyNames[i], 26, theme.textMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
                Center(label.rectTransform, slot + new Vector2(0f, -66f), new Vector2(220f, 40f));
                keyLabels[i] = new FadeLabel(label);

                // 눈에 보이지 않는 클릭 영역 (아이콘이 모여 있을 때만 받는다)
                var hit = UiFactory.Rect("Hit" + KeyNames[i], hitRoot);
                hitRects[i] = hit;
                Center(hit, slot, new Vector2(150f, 150f));
                var img = hit.gameObject.AddComponent<Image>();
                img.color = new Color(1f, 1f, 1f, 0f);
                img.raycastTarget = true;
                img.canvasRenderer.cullTransparentMesh = false;   // 투명해도 클릭은 받는다
                var button = hit.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;   // 눌러도 색이 변하지 않게(눈에 보이지 않는 영역)
                button.targetGraphic = img;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                int index = i;
                button.onClick.AddListener(() => OnIconClicked(index));
            }

            var intro = UiFactory.Label("TabIntro", holder, "Tab을 누르면\n버튼이 보여요", 24, theme.textMuted, TextAnchor.MiddleCenter);
            Center(intro.rectTransform, ButtonsCenter() + new Vector2(0f, -64f), new Vector2(470f, 40f));
            introLabel = new FadeLabel(intro);
        }

        void OnIconClicked(int index)
        {
            if (index == 0) { if (onUndo != null) onUndo(); }
            else if (index == 1) { if (onReset != null) onReset(); }
            else if (onPlay != null) onPlay();
        }

        // ---------------- HudView가 불러 주는 값 ----------------

        bool handoff;

        /// <summary>
        /// 튜토리얼에서 본 스테이지로 넘어가는 동안: 남은 박 테두리가 줄어 사라지고(몇 칸 남았는지 표시가 없어진다),
        /// 별 글씨와 아이콘, TAB 안내도 모두 놓아 준다. 이후 Tab·클릭에는 반응하지 않는다.
        /// </summary>
        public void HideForHandoff()
        {
            handoff = true;
            ringTarget = 0f;
            tabToggled = false;
            revealed = false;
            Release(introGroup); Release(countGroup); Release(movesGroup);
            for (int i = 0; i < iconGroups.Length; i++) Release(iconGroups[i]);
            if (introLabel != null) introLabel.Target = 0f;
            if (keyLabels != null) foreach (var label in keyLabels) label.Target = 0f;
            if (hitGroup != null) hitGroup.blocksRaycasts = false;
            introAt = float.MaxValue;
            introEnd = 0f;
        }

        public void SetBeats(int used, int total)
        {
            if (handoff) return;
            ringTarget = total > 0 ? Mathf.Clamp01((total - used) / (float)total) : 0f;
            int left = Mathf.Max(0, total - used);
            bool changed = beatsReady && left != beatsLeft;
            beatsLeft = left;
            if (!beatsReady) { beatsReady = true; return; }
            if (!changed) return;
            if (revealed) ShowMoves(true);
            else if (left <= LowBeats) ShowMoves(false);   // 얼마 안 남았다는 알림: 줄어들 때마다 잠깐 나타난다
        }

        public void SetItems(int used, int total)
        {
            bool changed = itemsReady && used != itemsUsed;
            itemsUsed = used;
            itemsTotal = total;
            if (!itemsReady) { itemsReady = true; return; }
            if (changed) ShowCount(revealed);
        }

        /// <summary>Tab을 누른 것과 같은 상태로 만든다 (캡처/검사용)</summary>

        // ---------------- 별 파티클 ----------------

        // 왼쪽 자리에는 두 줄이 들어간다: 위는 별 개수, 아래는 남은 이동. 가운데(맵 중심 높이)를 기준으로 위아래 같은 거리.
        float LineOffset { get { return TextHeight * 0.9f; } }

        void ShowCount(bool manual, float autoHold = 1.9f)
        {
            if (!itemsReady || itemsTotal <= 0) return;
            var points = WriteFit("* " + itemsUsed + "/" + itemsTotal);
            float hold = manual ? -1f : autoHold;
            if (countGroup != null && countGroup.IsAlive) { if (stars != null) stars.RegatherStars(countGroup, points, hold); }
            else countGroup = Gather(points, CountCenter() + new Vector2(0f, LineOffset), hold);
        }

        void ShowMoves(bool manual, float autoHold = 1.9f)
        {
            if (!beatsReady) return;
            var points = WriteFit("o " + beatsLeft);
            float hold = manual ? -1f : autoHold;
            if (movesGroup != null && movesGroup.IsAlive) { if (stars != null) stars.RegatherStars(movesGroup, points, hold); }
            else movesGroup = Gather(points, CountCenter() - new Vector2(0f, LineOffset), hold);
        }

        BackgroundView.StarGroup Gather(List<Vector2> points, Vector2 center, float hold)
        {
            return stars != null ? stars.GatherStars(points, center, hold) : null;
        }

        void Release(BackgroundView.StarGroup group)
        {
            if (stars != null) stars.ReleaseStars(group);
        }

        void Reveal()
        {
            revealed = true;
            introShown = true;
            PlaceHints();
            if (introGroup != null) { Release(introGroup); introGroup = null; }
            introLabel.Target = 0f;
            ShowCount(true);
            ShowMoves(true);
            for (int i = 0; i < IconKinds.Length; i++)
            {
                var points = ModernGlyphs.Icon(IconKinds[i], 66f);
                iconGroups[i] = Gather(points, ButtonSlot(i), -1f);
                keyLabels[i].Target = 1f;
            }
            hitGroup.blocksRaycasts = true;
        }

        void Conceal()
        {
            revealed = false;
            Release(countGroup);
            Release(movesGroup);
            for (int i = 0; i < IconKinds.Length; i++)
            {
                Release(iconGroups[i]);
                keyLabels[i].Target = 0f;
            }
            hitGroup.blocksRaycasts = false;
        }

        void ShowIntro()
        {
            introShown = true;
            PlaceHints();
            introGroup = Gather(WriteFit("TAB"), ButtonsCenter() + new Vector2(0f, 24f), 4.2f);
            introLabel.Target = 1f;
            introEnd = Time.time + 4.2f;
            ShowCount(false, 4.2f);   // 시작할 때는 왼쪽에도 별 개수와 남은 이동을 잠깐 보여 준다
            ShowMoves(false, 4.2f);
        }

        // ---------------- 매 프레임 ----------------

        void Update()
        {
            float dt = Time.deltaTime;
            float pulse = ExternalPulse?.Invoke() ?? 0f;
            UpdateRing(dt, pulse);
            if (grain != null && Time.time >= grainNext)
            {
                grainNext = Time.time + 0.07f;
                grain.uvRect = new Rect(UnityEngine.Random.value, UnityEngine.Random.value, 1920f / 256f, 1080f / 256f);
            }
            if (handoff)
            {
                introLabel.Tick(dt);
                foreach (var label in keyLabels) label.Tick(dt);
                return;
            }

            var kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame) tabToggled = !tabToggled;
            bool want = tabToggled;
            if (kb != null && kb.spaceKey.wasPressedThisFrame && onPlay != null) onPlay();
            if (want && !revealed) Reveal();
            else if (!want && revealed) Conceal();

            if (!introShown && !revealed && Time.time >= introAt) ShowIntro();
            if (introEnd > 0f && Time.time >= introEnd) { introLabel.Target = 0f; introEnd = 0f; }

            introLabel.Tick(dt);
            foreach (var label in keyLabels) label.Tick(dt);
        }

        // 남은 박 테두리: 맨 위 왼쪽에서 시계 방향으로, 남은 비율만큼 선이 남는다. (가로 w, 세로 h인 사각형. 정방형이면 w == h)
        void UpdateRing(float dt, float pulse)
        {
            ringShown = Mathf.Lerp(ringShown, ringTarget, 1f - Mathf.Exp(-dt * 9f));
            var size = RingSize(); var c = RingCenter();
            float w = size.x, h = size.y, hw = w * 0.5f, hh = h * 0.5f;
            Center(ringTrack.rectTransform, c, size);
            float remain = Mathf.Clamp01(ringShown) * (w + h) * 2f;
            float th = ModernLayout.RingThickness * (1f + 0.5f * pulse);
            // 중심선은 밝게(흰빛이 섞인 색), 둘레로 번지는 빛은 테두리 색으로
            var col = Color.Lerp(theme.ringColor, Color.white, 0.4f);
            col.a = 0.9f + 0.1f * pulse;
            var glowCol = theme.ringColor;
            glowCol.a = Mathf.Clamp01((0.42f + 0.25f * pulse) * theme.glowStrength);
            float s0 = Mathf.Clamp(remain, 0f, w);
            float s1 = Mathf.Clamp(remain - w, 0f, h);
            float s2 = Mathf.Clamp(remain - w - h, 0f, w);
            float s3 = Mathf.Clamp(remain - w * 2f - h, 0f, h);
            // 각 변은 시작 쪽을 선 두께의 절반만큼 더 내서, 모서리가 비지 않고 매끈하게 이어지게 한다.
            float e = th * 0.5f;
            SetBar(0, s0, true, c + new Vector2(-hw - e, hh), th, e, col, glowCol);
            SetBar(1, s1, false, c + new Vector2(hw, hh + e), th, e, col, glowCol);
            SetBar(2, s2, true, c + new Vector2(hw + e, -hh), th, e, col, glowCol, true);
            SetBar(3, s3, false, c + new Vector2(-hw, -hh - e), th, e, col, glowCol, true);
            UpdateHead(remain, w, h, c, pulse);
        }

        // 테두리를 따라 시계 방향으로 r 만큼 간 지점 (맨 위 왼쪽이 0)
        static Vector2 PerimeterPoint(float r, float w, float h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            r = Mathf.Clamp(r, 0f, (w + h) * 2f);
            if (r <= w) return new Vector2(-hw + r, hh);
            r -= w;
            if (r <= h) return new Vector2(hw, hh - r);
            r -= h;
            if (r <= w) return new Vector2(hw - r, -hh);
            r -= w;
            return new Vector2(-hw, -hh + Mathf.Min(r, h));
        }

        // 선의 끝에 빛나는 머리, 그 앞(이미 지나간 쪽)에는 서서히 꺼지는 불씨
        void UpdateHead(float remain, float w, float h, Vector2 c, float pulse)
        {
            float full = (w + h) * 2f;
            bool show = remain > 2f && remain < full - 2f;
            headGlow.enabled = headCore.enabled = show;
            for (int i = 0; i < EmberCount; i++) embers[i].enabled = show;
            if (!show) return;

            float g = theme.glowStrength;
            var head = c + PerimeterPoint(remain, w, h);
            headGlow.rectTransform.anchoredPosition = head;
            headGlow.rectTransform.sizeDelta = Vector2.one * (46f + 14f * pulse);
            headGlow.color = WithAlpha(theme.ringColor, (0.65f + 0.2f * pulse) * Mathf.Clamp01(g));
            headCore.rectTransform.anchoredPosition = head;
            headCore.rectTransform.sizeDelta = Vector2.one * (9f + 2f * pulse);
            headCore.color = Color.white;

            for (int i = 0; i < EmberCount; i++)
            {
                float k = (i + 1) / (float)(EmberCount + 1);
                float fade = Mathf.Pow(1f - k, 1.6f);
                embers[i].rectTransform.anchoredPosition = c + PerimeterPoint(remain + (i + 1) * 15f, w, h);
                embers[i].rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(26f, 8f, k);
                embers[i].color = WithAlpha(theme.ringColor, 0.55f * fade * Mathf.Clamp01(g));
            }
        }

        static Color WithAlpha(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        // 한 변의 막대. start = 시작점(두께 보정 포함), 가로 변이면 +x(또는 reverse면 -x), 세로 변이면 -y(reverse면 +y)로 뻗는다.
        void SetBar(int index, float length, bool horizontal, Vector2 start, float thickness, float extra, Color color, Color glowColor, bool reverse = false)
        {
            var img = bars[index];
            var glow = barGlows[index];
            bool on = length > 0.5f;
            img.enabled = on;
            glow.enabled = on;
            if (!on) return;
            img.color = color;
            glow.color = glowColor;
            float full = length + extra;
            float dir = horizontal ? (reverse ? -1f : 1f) : (reverse ? 1f : -1f);
            var center = horizontal ? start + new Vector2(dir * full * 0.5f, 0f) : start + new Vector2(0f, dir * full * 0.5f);
            var size = horizontal ? new Vector2(full, thickness) : new Vector2(thickness, full);
            img.rectTransform.anchoredPosition = center;
            img.rectTransform.sizeDelta = size;
            // 번지는 빛은 선보다 사방으로 넓게
            glow.rectTransform.anchoredPosition = center;
            glow.rectTransform.sizeDelta = size + Vector2.one * 34f;
        }
    }
}
