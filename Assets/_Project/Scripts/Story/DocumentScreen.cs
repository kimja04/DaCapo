using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dacapo.Story
{
    /// <summary>
    /// 문서 창: 화면 전체가 책상 위로 바뀌고(어두운 바탕 + 스탠드 불빛 + 아래 책상 띠), 종이가 올라와 글이 써진다.
    /// 모든 컷신(프롤로그, 튜토리얼, 스테이지 완료, 엔딩)이 이 화면 하나를 쓴다. 화면은 전부 코드로 만든다.
    ///
    /// 입력: 클릭·Space·Enter = 쓰는 중이면 그 문서를 다 보여 주고, 다 쓰였으면 다음 장 / Esc = 남은 문서를 건너뜀 /
    ///       마우스 휠 = 긴 문서(신문) 스크롤. 다른 앱을 쓰는 중(포커스 없음)에 들어온 입력은 무시한다.
    /// </summary>
    public sealed partial class DocumentScreen : MonoBehaviour
    {
        // ------------------------------------------------------------------ 색
        static readonly Color Night = StoryArt.Hex("0B0907");
        static readonly Color Lamp = new Color(1f, 0.81f, 0.53f, 1f);
        static readonly Color PaperTop = StoryArt.Hex("F2E9D5"), PaperBottom = StoryArt.Hex("E6DCC4");
        static readonly Color HappyTop = StoryArt.Hex("FBEFD0"), HappyBottom = StoryArt.Hex("F2E0B4");
        static readonly Color NewsTop = StoryArt.Hex("ECE2C9"), NewsBottom = StoryArt.Hex("E2D6B8");
        static readonly Color OfficialTop = StoryArt.Hex("F3EDE0"), OfficialBottom = StoryArt.Hex("E9E1CF");
        static readonly Color TicketTop = StoryArt.Hex("F4EEDF"), TicketBottom = StoryArt.Hex("E8DFC8");
        static readonly Color Ink = StoryArt.Hex("2A2118");
        static readonly Color TornTint = StoryArt.Hex("EBE1CA");
        static readonly Color PenBlue = StoryArt.Hex("2B2F55");
        static readonly Color PenNavy = StoryArt.Hex("1E2346");
        static readonly Color PenBrown = StoryArt.Hex("3A2A1A");
        static readonly Color Sky = StoryArt.Hex("8FD3FF");
        static readonly Color Hint = StoryArt.Hex("CBBDA5", 0.75f);

        const float CharsPerSecond = 28f;
        const float GapChars = 4.2f; // 줄 사이 0.15초

        // ------------------------------------------------------------------ 상태
        Canvas canvas;
        RectTransform root, paperLayer;
        Image night;
        StoryDesk deskLayer;
        Text hint, meas;
        RectTransform counterRoot;
        IList<StoryDocument> docs;
        bool cover, uncover, preview;
        Action onDone;
        Paper current;
        float openedAt;
        bool clicked, skipAll, scrolled;

        public Canvas Canvas { get { return canvas; } }

        // ------------------------------------------------------------------ 열기
        /// <summary>
        /// 문서들을 차례로 보여 준다. coverGame 이면 게임 화면 위에서 열리는 경우라 화면을 Night 색으로 덮고 시작한다.
        /// 다 읽으면 (uncover 이면 걷힌 뒤) onDone 을 부르고 스스로 지운다.
        /// </summary>
        public static DocumentScreen Open(IList<StoryDocument> docs, bool coverGame, Action onDone, bool uncover = true)
        {
            var s = Create();
            s.docs = docs; s.cover = coverGame; s.uncover = uncover && coverGame; s.onDone = onDone;
            s.Build();
            s.StartCoroutine(s.Run());
            return s;
        }

        /// <summary>엔딩: 악보집이 덮이고, 티켓과 엘마의 답장이 책상에 놓인다. 끝나면 onDone.</summary>
        public static DocumentScreen OpenEnding(Action onDone)
        {
            var s = Create();
            s.onDone = onDone;
            s.Build();
            s.StartCoroutine(s.RunEnding());
            return s;
        }

        /// <summary>캡처용: 애니메이션 없이 한 장을 reveal(0~1)만큼 써진 상태로 바로 만든다.</summary>
        public static DocumentScreen CreatePreview(StoryDocument doc, float reveal)
        {
            var s = Create();
            s.preview = true;
            s.Build();
            s.SetDesk(1f);
            s.night.color = Night;
            s.current = s.BuildPaper(doc);
            s.current.SnapIn();
            s.current.SetReveal(reveal);
            s.current.ShowName(reveal >= 0.99f);
            s.current.SetGlow(reveal >= 0.99f ? 1f : 0f);
            return s;
        }

        /// <summary>캡처용: 엔딩 장면 전체</summary>
        public static DocumentScreen CreateEndingPreview(float reveal)
        {
            var s = Create();
            s.preview = true;
            s.Build();
            s.SetDesk(1f);
            s.night.color = Night;
            s.BuildEndingPieces(true);
            s.endReply.SetReveal(reveal);
            return s;
        }

        static DocumentScreen Create()
        {
            var go = new GameObject("StoryDocumentScreen");
            var s = go.AddComponent<DocumentScreen>();
            s.openedAt = Time.unscaledTime;
            return s;
        }

        // ------------------------------------------------------------------ 화면 뼈대
        void Build()
        {
            canvas = UiFactory.CreateCanvas();
            canvas.transform.SetParent(transform, false);
            canvas.sortingOrder = 500;
            root = (RectTransform)canvas.transform;

            night = UiFactory.Img("Night", root, null, new Color(Night.r, Night.g, Night.b, 0f));
            UiFactory.Stretch(night.rectTransform);
            night.raycastTarget = true; // 아래 게임 화면의 버튼이 눌리지 않게

            deskLayer = StoryDesk.Build(root, !preview);
            paperLayer = UiFactory.Rect("Papers", deskLayer.World);
            UiFactory.Stretch(paperLayer);
            deskLayer.BuildFront(root);

            BuildHud();
        }

        void SetDesk(float k) { deskLayer.Set(k); }

        // ------------------------------------------------------------------ 입력
        /// <summary>(개발용) 켜면 포커스 없이도 1.5초마다 클릭한 것으로 친다. 자동 재생 점검에서만 쓴다.</summary>
        public static bool AutoAdvance;
        float autoT;

        void Update()
        {
            if (preview) return;
            deskLayer.Tick(Time.unscaledDeltaTime);
            if (AutoAdvance) { autoT += Time.unscaledDeltaTime; if (autoT > 1.5f) { autoT = 0f; clicked = true; } return; }
            if (!Application.isFocused) return;
            if (Time.unscaledTime - openedAt < 0.4f) return;
            var m = Mouse.current; var kb = Keyboard.current;
            if (m != null && m.leftButton.wasPressedThisFrame) clicked = true;
            if (kb != null)
            {
                if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) clicked = true;
                if (kb.escapeKey.wasPressedThisFrame) skipAll = true;
            }
            if (m != null && current != null && current.scrollMax > 0f)
            {
                float wheel = m.scroll.ReadValue().y;
                if (Mathf.Abs(wheel) > 0.01f)
                {
                    scrolled = true;
                    current.ScrollBy(-Mathf.Sign(wheel) * 70f);
                }
            }
        }

        // ------------------------------------------------------------------ 진행
        IEnumerator Run()
        {
            yield return null;
            if (cover) yield return Fade(night, 0f, 1f, 0.5f); else night.color = Night;
            yield return DeskOn(0.6f);

            for (int i = 0; i < docs.Count && !skipAll; i++)
            {
                var d = docs[i];
                bool last = i == docs.Count - 1;
                SetCounter(i, docs.Count);
                current = BuildPaper(d);
                scrolled = false;
                clicked = false;
                yield return PaperIn(current, 0.6f);

                if (d.special == DocSpecial.RecFull) yield return RecJoin(current);

                // 쓰는 중: 클릭은 그 문서를 즉시 다 보여 준다
                while (!current.Done && !skipAll)
                {
                    if (clicked) { clicked = false; current.ShowAll(); break; }
                    current.Tick(Time.unscaledDeltaTime, scrolled);
                    yield return null;
                }
                if (skipAll) current.ShowAll();

                if (d.special == DocSpecial.RecFull) yield return RecSignature(current);

                hint.text = d.kind == DocKind.Newspaper && current.scrollMax > 0f
                    ? (last ? "스크롤로 읽기 · 클릭하면 닫기" : "스크롤로 읽기 · 클릭하면 넘어감")
                    : (last ? "클릭하면 닫기" : "클릭하면 다음 장");
                clicked = false;
                while (!clicked && !skipAll) yield return null;
                hint.text = "";
                clicked = false;
                yield return PaperOut(current, 0.4f);
                current.Destroy();
                current = null;
            }

            if (uncover)
            {
                yield return DeskOff(0.3f);
                yield return Fade(night, 1f, 0f, 0.5f);
            }
            if (onDone != null) onDone();
            Destroy(gameObject);
        }

        // 엔딩 장면에 놓이는 것들
        Paper endTicket, endReply;
        RectTransform book;

        void BuildEndingPieces(bool allShown)
        {
            book = BuildBook();

            endTicket = BuildPaper(StoryDocs.Ticket());
            endReply = BuildPaper(StoryDocs.Reply());
            if (allShown) { endTicket.SnapIn(); endTicket.ShowAll(); }
        }

        IEnumerator RunEnding()
        {
            yield return null;
            night.color = Night;
            yield return DeskOn(0.8f);
            BuildEndingPieces(false);
            book.localScale = new Vector3(0.08f, 1f, 1f);

            // 악보집이 오른쪽에서 덮이는 느낌: 가로로 좁아졌다가 덮인 모양으로 (1초)
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                float sx = Mathf.Lerp(0.08f, 1f, k);
                book.localScale = new Vector3(sx, 1f, 1f);
                yield return null;
            }
            book.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(0.4f);

            // 티켓이 위에서 떨어지듯 놓임 (0.5초)
            yield return PaperIn(endTicket, 0.5f, 0f, 300f);
            endTicket.ShowAll();
            yield return new WaitForSecondsRealtime(0.5f);

            // 엘마의 답장이 오른쪽에 놓이고 써진다
            yield return PaperIn(endReply, 0.6f);
            clicked = false;
            while (!endReply.Done && !skipAll)
            {
                if (clicked) { clicked = false; endReply.ShowAll(); break; }
                endReply.Tick(Time.unscaledDeltaTime, false);
                yield return null;
            }
            endReply.ShowAll();

            // 마지막 줄 뒤 2초, 그다음 3초 동안 어두워짐
            float wait = 0f;
            while (wait < 2f && !skipAll) { wait += Time.unscaledDeltaTime; yield return null; }
            var black = UiFactory.Img("EndBlack", root, null, new Color(0f, 0f, 0f, 0f));
            UiFactory.Stretch(black.rectTransform);
            black.raycastTarget = true;
            yield return Fade(black, 0f, 1f, skipAll ? 0.4f : 3f);
            if (onDone != null) onDone();
        }

        // ------------------------------------------------------------------ 움직임
        IEnumerator Fade(Image im, float from, float to, float seconds)
        {
            float t = 0f;
            var c = im.color;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / Mathf.Max(0.01f, seconds));
                c.a = Mathf.Lerp(from, to, k);
                im.color = c;
                yield return null;
            }
            c.a = to; im.color = c;
        }

        IEnumerator DeskOn(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                SetDesk(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds)));
                yield return null;
            }
            SetDesk(1f);
        }

        IEnumerator DeskOff(float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                SetDesk(1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / seconds)));
                yield return null;
            }
            SetDesk(0f);
        }

        /// <summary>종이 등장: 아래(fromY 만큼 내려간 곳)에서 투명하게 시작해 제자리로 (ease-out)</summary>
        IEnumerator PaperIn(Paper p, float seconds, float fromX = 0f, float fromY = -120f)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                p.root.anchoredPosition = p.home + new Vector2(fromX, fromY) * (1f - e);
                p.group.alpha = Mathf.Clamp01(k * 2f);
                yield return null;
            }
            p.SnapIn();
        }

        IEnumerator PaperOut(Paper p, float seconds)
        {
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                p.root.anchoredPosition = p.home + new Vector2(0f, 90f) * k * k;
                p.group.alpha = 1f - k;
                yield return null;
            }
            p.group.alpha = 0f;
        }

        // 추천서 완성: 찢긴 아래쪽 조각이 올라와 이어 붙는다 (0.8초)
        IEnumerator RecJoin(Paper p)
        {
            if (p.bottomPiece == null) yield break;
            float t = 0f;
            while (t < 0.8f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.8f);
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                p.bottomPiece.anchoredPosition = new Vector2(0f, -260f * (1f - e));
                p.bottomGroup.alpha = Mathf.Clamp01(k * 2.5f);
                yield return null;
            }
            p.bottomPiece.anchoredPosition = Vector2.zero;
            p.bottomGroup.alpha = 1f;
        }

        // 추천서 마지막: 가장자리에서 별가루 24개가 서명 자리에 모이고, 그 자리에 이름이 써지며 빛난다
        IEnumerator RecSignature(Paper p)
        {
            if (p.nameText == null) yield break;
            if (!skipAll)
            {
                var target = (Vector2)root.InverseTransformPoint(p.nameText.transform.position);
                var dots = new List<RectTransform>();
                var starts = new List<Vector2>();
                var delays = new List<float>();
                for (int i = 0; i < 24; i++)
                {
                    var dot = UiFactory.Img("Dust", root, SpriteFactory.SoftCircle(), new Color(Sky.r, Sky.g, Sky.b, 0f));
                    dot.rectTransform.sizeDelta = new Vector2(34f, 34f);
                    int side = i % 4;
                    float u = UnityEngine.Random.value;
                    Vector2 s = side == 0 ? new Vector2(-1000f, Mathf.Lerp(-560f, 560f, u))
                              : side == 1 ? new Vector2(1000f, Mathf.Lerp(-560f, 560f, u))
                              : side == 2 ? new Vector2(Mathf.Lerp(-980f, 980f, u), 580f)
                              : new Vector2(Mathf.Lerp(-980f, 980f, u), -580f);
                    dot.rectTransform.anchoredPosition = s;
                    dots.Add(dot.rectTransform); starts.Add(s); delays.Add(UnityEngine.Random.value * 0.35f);
                }
                float t = 0f;
                while (t < 1.2f && !skipAll)
                {
                    t += Time.unscaledDeltaTime;
                    for (int i = 0; i < dots.Count; i++)
                    {
                        float k = Mathf.Clamp01((t - delays[i]) / (1.2f - 0.35f));
                        float e = k * k * (3f - 2f * k);
                        dots[i].anchoredPosition = Vector2.Lerp(starts[i], target, e);
                        var im = dots[i].GetComponent<Image>();
                        im.color = new Color(Sky.r, Sky.g, Sky.b, Mathf.Clamp01(k * 4f) * (1f - Mathf.Clamp01((k - 0.9f) * 10f)));
                    }
                    yield return null;
                }
                foreach (var d in dots) Destroy(d.gameObject);
            }
            p.ShowName(true);
            float g = 0f;
            while (g < 0.5f && !skipAll) { g += Time.unscaledDeltaTime; p.SetGlow(g / 0.5f); yield return null; }
            p.SetGlow(1f);
        }

        // ------------------------------------------------------------------ 종이 만들기
        sealed class Item
        {
            public Text t; public string full; public int start; public int shown = -1;
            public float bottom; // 신문: 내용 위쪽 기준 아래 끝 위치(스크롤 따라가기용)
        }

        sealed class Paper
        {
            public RectTransform root, sheet;
            public CanvasGroup group;
            public Image softShadow;
            public readonly List<RectTransform> seals = new List<RectTransform>();
            public Vector2 home;
            public readonly List<Item> items = new List<Item>();
            public float total, shown;
            public bool Done { get { return shown >= total; } }

            // 신문 스크롤
            public RectTransform scrollContent;
            public float scrollMax, scrollPos, viewH;
            public Image scrollBar;
            public float barTop;

            // 추천서 완성
            public RectTransform bottomPiece;
            public CanvasGroup bottomGroup;
            public Text nameText;
            public Image nameGlow;
            public Item nameItem;

            public void Add(Text t)
            {
                var it = new Item { t = t, full = t.text, start = Mathf.RoundToInt(total) };
                total += it.full.Length + GapChars;
                items.Add(it);
                Apply(it, 0);
            }

            public void Tick(float dt, bool userScrolled)
            {
                if (Done) return;
                shown = Mathf.Min(total, shown + CharsPerSecond * dt);
                ApplyAll();
                if (scrollMax > 0f && !userScrolled) Follow();
            }

            void Follow()
            {
                // 지금 쓰는 줄의 아래 끝이 보이게 천천히 내린다
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    if (shown >= it.start && shown < it.start + it.full.Length + GapChars)
                    {
                        float want = Mathf.Clamp(it.bottom - viewH + 16f, 0f, scrollMax);
                        if (want > scrollPos) { scrollPos = Mathf.MoveTowards(scrollPos, want, 260f * Time.unscaledDeltaTime); ApplyScroll(); }
                        break;
                    }
                }
            }

            public void ScrollBy(float dy) { scrollPos = Mathf.Clamp(scrollPos + dy, 0f, scrollMax); ApplyScroll(); }

            void ApplyScroll()
            {
                if (scrollContent == null) return;
                scrollContent.anchoredPosition = new Vector2(0f, scrollPos);
                if (scrollBar != null)
                {
                    float frac = viewH / (viewH + scrollMax);
                    float barH = Mathf.Max(60f, viewH * frac);
                    float travel = viewH - barH;
                    var rt = scrollBar.rectTransform;
                    rt.sizeDelta = new Vector2(6f, barH);
                    rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, barTop - travel * (scrollMax > 0f ? scrollPos / scrollMax : 0f));
                }
            }

            public void ShowAll() { shown = total; ApplyAll(); }
            public void SetReveal(float k) { shown = Mathf.Clamp01(k) * total; ApplyAll(); if (scrollMax > 0f) { scrollPos = 0f; ApplyScroll(); } }
            public void SnapIn() { root.anchoredPosition = home; group.alpha = 1f; }
            public void Destroy() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); }

            public void ApplyAll() { for (int i = 0; i < items.Count; i++) Apply(items[i], Mathf.Clamp(Mathf.FloorToInt(shown - items[i].start), 0, items[i].full.Length)); }

            static void Apply(Item it, int vis)
            {
                if (it.shown == vis) return;
                it.shown = vis;
                it.t.text = vis >= it.full.Length ? it.full : it.full.Substring(0, vis) + "<color=#00000000>" + it.full.Substring(vis) + "</color>";
            }

            public void ShowName(bool on)
            {
                if (nameText != null) nameText.enabled = on;
            }

            public void SetGlow(float k)
            {
                if (nameGlow != null) nameGlow.color = new Color(Sky.r, Sky.g, Sky.b, 0.6f * Mathf.Clamp01(k));
            }
        }

        static Sprite PaperSprite(Color top, Color bottom, StoryDocument d)
        {
            return StoryArt.Paper2(top, bottom, d.age, StoryArt.SeedOf(d.id));
        }

        Paper MakePaper(Vector2 size, Vector2 pos, float rot, Sprite sprite, Color tint, bool rect = true)
        {
            var p = new Paper();
            p.root = UiFactory.Rect("Paper", paperLayer);
            p.root.sizeDelta = size;
            p.root.anchoredPosition = pos;
            p.root.localRotation = Quaternion.Euler(0f, 0f, rot);
            p.home = pos;
            p.group = p.root.gameObject.AddComponent<CanvasGroup>();
            p.group.alpha = preview ? 1f : 0f;
            if (rect)
            {
                // 번진 그림자: 종이보다 사방으로 조금 크게 깔고 오른쪽 아래로 살짝 비킨다
                var soft = UiFactory.Img("Shadow", p.root, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.62f), Image.Type.Sliced);
                soft.rectTransform.anchorMin = Vector2.zero;
                soft.rectTransform.anchorMax = Vector2.one;
                soft.rectTransform.offsetMin = new Vector2(-26f, -54f);
                soft.rectTransform.offsetMax = new Vector2(46f, 18f);
                p.softShadow = soft;
            }
            else
            {
                // 찢긴 종이는 모양 그대로 따라가는 얇은 그림자
                var torn = UiFactory.Img("Shadow", p.root, sprite, new Color(0f, 0f, 0f, 0.3f));
                UiFactory.Stretch(torn.rectTransform);
                torn.rectTransform.anchoredPosition = new Vector2(6f, -10f);
            }
            // 접촉 그림자: 종이 바로 밑의 얇고 진한 그림자
            var contact = UiFactory.Img("ContactShadow", p.root, sprite, new Color(0f, 0f, 0f, 0.35f));
            UiFactory.Stretch(contact.rectTransform);
            contact.rectTransform.anchoredPosition = new Vector2(2f, -3f);
            var sheet = UiFactory.Img("Sheet", p.root, sprite, tint);
            UiFactory.Stretch(sheet.rectTransform);
            p.sheet = sheet.rectTransform;
            return p;
        }

        static Image Rule(Transform parent, float x, float y, float w, float h, Color c)
        {
            var im = UiFactory.Img("Rule", parent, null, c);
            im.rectTransform.sizeDelta = new Vector2(w, h);
            im.rectTransform.anchoredPosition = new Vector2(x, y);
            return im;
        }
    }
}
