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
    public sealed class DocumentScreen : MonoBehaviour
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
        Image night, lamp, desk;
        CanvasGroup props;
        Text hint, counter, meas;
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

            lamp = UiFactory.Img("Lamp", root, SpriteFactory.SoftCircle(), new Color(Lamp.r, Lamp.g, Lamp.b, 0f));
            lamp.rectTransform.sizeDelta = new Vector2(1500f, 1100f);
            lamp.rectTransform.anchoredPosition = new Vector2(-200f, 180f);

            // 책상 띠: 위쪽 경계는 곧은 선 대신 부드러운 그라데이션
            desk = UiFactory.Img("Desk", root, StoryArt.VGradient(StoryArt.Hex("2A1F16", 0.55f), StoryArt.Hex("1A130D", 0.55f)), Color.white);
            desk.rectTransform.anchorMin = new Vector2(0f, 0f);
            desk.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            desk.rectTransform.offsetMin = desk.rectTransform.offsetMax = Vector2.zero;
            var deskEdge = UiFactory.Img("DeskEdge", desk.transform, StoryArt.VGradient(new Color(0.16f, 0.12f, 0.09f, 0f), new Color(0.16f, 0.12f, 0.09f, 0.55f)), Color.white);
            deskEdge.rectTransform.anchorMin = new Vector2(0f, 1f);
            deskEdge.rectTransform.anchorMax = new Vector2(1f, 1f);
            deskEdge.rectTransform.pivot = new Vector2(0.5f, 0f);
            deskEdge.rectTransform.sizeDelta = new Vector2(0f, 90f);
            deskEdge.rectTransform.anchoredPosition = Vector2.zero;

            BuildProps();

            paperLayer = UiFactory.Rect("Papers", root);
            UiFactory.Stretch(paperLayer);

            hint = StoryText(root, "Hint", StoryFonts.Ui, 29, Hint, TextAnchor.MiddleRight, Vector2.zero, new Vector2(900f, 50f));
            hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(1f, 0f);
            hint.rectTransform.pivot = new Vector2(1f, 0f);
            hint.rectTransform.anchoredPosition = new Vector2(-60f, 40f);
            hint.text = "";
            counter = StoryText(root, "Counter", StoryFonts.Ui, 29, Hint, TextAnchor.MiddleRight, Vector2.zero, new Vector2(400f, 50f));
            counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = new Vector2(1f, 1f);
            counter.rectTransform.pivot = new Vector2(1f, 1f);
            counter.rectTransform.anchoredPosition = new Vector2(-60f, -40f);
            counter.text = "";

            // 글자 폭을 재는 보이지 않는 글씨
            meas = StoryText(root, "Measure", StoryFonts.Pen, 58, new Color(0, 0, 0, 0), TextAnchor.MiddleLeft, Vector2.zero, new Vector2(3000f, 100f));
        }

        void BuildProps()
        {
            var g = UiFactory.Rect("Props", root);
            UiFactory.Stretch(g);
            props = g.gameObject.AddComponent<CanvasGroup>();
            props.alpha = 0f;

            // 오른쪽 위에 걸친 스탠드 갓의 그림자
            var shade = UiFactory.Img("ShadeShadow", g, SpriteFactory.SoftCircle(), new Color(0f, 0f, 0f, 0.5f));
            shade.rectTransform.sizeDelta = new Vector2(1000f, 520f);
            shade.rectTransform.anchoredPosition = new Vector2(820f, 560f);

            // 왼쪽 아래 접힌 악보 묶음
            var sheet = StoryArt.Paper(Color.white, StoryArt.Hex("D9CFB8"));
            float[] rot = { -7f, 5f, -1.5f };
            for (int i = 0; i < 3; i++)
            {
                var im = UiFactory.Img("Score" + i, g, sheet, new Color(0.62f, 0.58f, 0.50f) * 0.58f);
                im.color = new Color(im.color.r, im.color.g, im.color.b, 1f);
                im.rectTransform.sizeDelta = new Vector2(430f, 300f);
                im.rectTransform.anchoredPosition = new Vector2(-690f + i * 14f, -385f + i * 8f);
                im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot[i]);
                // 오선 몇 줄
                for (int l = 0; l < 4; l++)
                {
                    var line = UiFactory.Img("Staff", im.transform, null, new Color(0f, 0f, 0f, 0.18f));
                    line.rectTransform.sizeDelta = new Vector2(360f, 1.5f);
                    line.rectTransform.anchoredPosition = new Vector2(0f, 40f - l * 14f);
                }
            }

            // 연필 한 자루
            var pencil = UiFactory.Rect("Pencil", g);
            pencil.sizeDelta = new Vector2(320f, 16f);
            pencil.anchoredPosition = new Vector2(610f, -330f);
            pencil.localRotation = Quaternion.Euler(0f, 0f, 12f);
            var body = UiFactory.Img("Body", pencil, null, new Color(0.45f, 0.33f, 0.18f, 0.85f));
            body.rectTransform.anchorMin = Vector2.zero; body.rectTransform.anchorMax = Vector2.one;
            body.rectTransform.offsetMin = new Vector2(30f, 0f); body.rectTransform.offsetMax = Vector2.zero;
            var wood = UiFactory.Img("Wood", pencil, null, new Color(0.62f, 0.50f, 0.34f, 0.8f));
            wood.rectTransform.anchorMin = new Vector2(0f, 0.15f); wood.rectTransform.anchorMax = new Vector2(0f, 0.85f);
            wood.rectTransform.pivot = new Vector2(0f, 0.5f);
            wood.rectTransform.sizeDelta = new Vector2(32f, 0f);
            wood.rectTransform.anchoredPosition = Vector2.zero;
            var lead = UiFactory.Img("Lead", pencil, null, new Color(0.12f, 0.1f, 0.09f, 0.9f));
            lead.rectTransform.anchorMin = new Vector2(0f, 0.35f); lead.rectTransform.anchorMax = new Vector2(0f, 0.65f);
            lead.rectTransform.pivot = new Vector2(0f, 0.5f);
            lead.rectTransform.sizeDelta = new Vector2(8f, 0f);
            lead.rectTransform.anchoredPosition = Vector2.zero;
        }

        void SetDesk(float k)
        {
            lamp.color = new Color(Lamp.r, Lamp.g, Lamp.b, 0.22f * k);
            props.alpha = k;
            desk.color = new Color(1f, 1f, 1f, k);
        }

        // ------------------------------------------------------------------ 입력
        /// <summary>(개발용) 켜면 포커스 없이도 1.5초마다 클릭한 것으로 친다. 자동 재생 점검에서만 쓴다.</summary>
        public static bool AutoAdvance;
        float autoT;

        void Update()
        {
            if (preview) return;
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
                counter.text = docs.Count > 1 ? "문서 " + (i + 1) + " / " + docs.Count : "";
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
            // 검은 양장 악보집 (덮인 모양)
            book = UiFactory.Rect("Book", paperLayer);
            book.sizeDelta = new Vector2(845f, 800f);
            book.anchoredPosition = new Vector2(-420f, -20f);
            var shadow = UiFactory.Img("Shadow", book, SpriteFactory.RoundedRect(10), new Color(0f, 0f, 0f, 0.55f), Image.Type.Sliced);
            UiFactory.Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(14f, -24f);
            var cover = UiFactory.Img("Cover", book, StoryArt.VGradient(StoryArt.Hex("26211C"), StoryArt.Hex("0F0C0A")), Color.white);
            UiFactory.Stretch(cover.rectTransform);
            var spine = UiFactory.Img("Spine", book, null, new Color(0f, 0f, 0f, 0.45f));
            spine.rectTransform.anchorMin = new Vector2(0f, 0f); spine.rectTransform.anchorMax = new Vector2(0f, 1f);
            spine.rectTransform.pivot = new Vector2(0f, 0.5f);
            spine.rectTransform.sizeDelta = new Vector2(26f, 0f);
            spine.rectTransform.anchoredPosition = Vector2.zero;
            var pages = UiFactory.Img("Pages", book, null, StoryArt.Hex("D8CDB4", 0.9f));
            pages.rectTransform.anchorMin = new Vector2(1f, 0f); pages.rectTransform.anchorMax = new Vector2(1f, 1f);
            pages.rectTransform.pivot = new Vector2(1f, 0.5f);
            pages.rectTransform.sizeDelta = new Vector2(12f, -40f);
            pages.rectTransform.anchoredPosition = new Vector2(-2f, 0f);
            var label = StoryText(book, "BookTitle", StoryFonts.MyeongjoBold, 48, new Color(0.78f, 0.68f, 0.45f, 0.75f), TextAnchor.MiddleCenter, new Vector2(10f, 320f), new Vector2(700f, 90f));
            label.text = "D a C a p o";
            var label2 = StoryText(book, "BookSub", StoryFonts.Myeongjo, 24, new Color(0.78f, 0.68f, 0.45f, 0.5f), TextAnchor.MiddleCenter, new Vector2(10f, 265f), new Vector2(700f, 50f));
            label2.text = "다시 처음부터, 한 번 더";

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

        Paper MakePaper(Vector2 size, Vector2 pos, float rot, Sprite sprite, Color tint)
        {
            var p = new Paper();
            p.root = UiFactory.Rect("Paper", paperLayer);
            p.root.sizeDelta = size;
            p.root.anchoredPosition = pos;
            p.root.localRotation = Quaternion.Euler(0f, 0f, rot);
            p.home = pos;
            p.group = p.root.gameObject.AddComponent<CanvasGroup>();
            p.group.alpha = preview ? 1f : 0f;
            var shadow = UiFactory.Img("Shadow", p.root, sprite, new Color(0f, 0f, 0f, 0.55f));
            UiFactory.Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(14f, -24f);
            var sheet = UiFactory.Img("Sheet", p.root, sprite, tint);
            UiFactory.Stretch(sheet.rectTransform);
            p.sheet = sheet.rectTransform;
            return p;
        }

        Paper BuildPaper(StoryDocument d)
        {
            switch (d.kind)
            {
                case DocKind.Newspaper: return BuildNewspaper(d);
                case DocKind.Letter: return BuildLetter(d, false);
                case DocKind.ReplyLetter: return BuildLetter(d, true);
                case DocKind.Official: return BuildOfficial(d);
                case DocKind.Report: return BuildReport(d);
                case DocKind.Recommendation: return BuildRecommendation(d);
                case DocKind.Ticket: return BuildTicket(d);
            }
            return BuildOfficial(d);
        }

        // ------------------------------------------------------------------ 글씨 도우미
        static Text StoryText(Transform parent, string name, Font font, int size, Color color, TextAnchor anchor, Vector2 pos, Vector2 box,
            bool wrap = false, float lineSpacing = 1f, FontStyle style = FontStyle.Normal)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.sizeDelta = box;
            rt.anchoredPosition = pos;
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.fontStyle = style;
            t.supportRichText = true;
            t.lineSpacing = lineSpacing;
            t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Image Rule(Transform parent, float x, float y, float w, float h, Color c)
        {
            var im = UiFactory.Img("Rule", parent, null, c);
            im.rectTransform.sizeDelta = new Vector2(w, h);
            im.rectTransform.anchoredPosition = new Vector2(x, y);
            return im;
        }

        /// <summary>한 줄을 폭에 맞게 줄바꿈한다 (공백에서 우선 끊고, 없으면 글자 단위).</summary>
        List<string> Wrap(string text, Font font, int size, float maxW)
        {
            var rows = new List<string>();
            meas.font = font; meas.fontSize = size; meas.fontStyle = FontStyle.Normal;
            meas.horizontalOverflow = HorizontalWrapMode.Overflow;
            string cur = "";
            int lastSpace = -1;
            for (int i = 0; i < text.Length; i++)
            {
                cur += text[i];
                if (text[i] == ' ') lastSpace = cur.Length - 1;
                meas.text = cur;
                if (meas.preferredWidth > maxW && cur.Length > 1)
                {
                    if (lastSpace > 0)
                    {
                        rows.Add(cur.Substring(0, lastSpace));
                        cur = cur.Substring(lastSpace + 1);
                    }
                    else
                    {
                        rows.Add(cur.Substring(0, cur.Length - 1));
                        cur = cur.Substring(cur.Length - 1);
                    }
                    lastSpace = -1;
                    // 남은 조각 안의 공백 위치 갱신
                    lastSpace = cur.LastIndexOf(' ');
                }
            }
            if (cur.Length > 0) rows.Add(cur);
            return rows;
        }

        // ------------------------------------------------------------------ 신문
        Paper BuildNewspaper(StoryDocument d)
        {
            const float W = 1075f, H = 990f, M = 60f;
            float inner = W - 2f * M;
            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -20f), -1.6f, StoryArt.Paper(NewsTop, NewsBottom), Color.white);
            var s = p.sheet;
            float top = H / 2f - M;

            // 제호 줄
            var mast = StoryText(s, "Masthead", StoryFonts.MyeongjoBold, 80, Ink, TextAnchor.MiddleCenter, new Vector2(0f, top - 46f), new Vector2(760f, 100f));
            mast.text = d.masthead;
            if (!string.IsNullOrEmpty(d.leftMeta))
            {
                var l = StoryText(s, "LeftMeta", StoryFonts.Myeongjo, 25, Ink, TextAnchor.MiddleLeft, new Vector2(-W / 2f + M + 130f, top - 46f), new Vector2(260f, 40f));
                l.text = d.leftMeta;
            }
            if (!string.IsNullOrEmpty(d.rightMeta))
            {
                var r = StoryText(s, "RightMeta", StoryFonts.Myeongjo, 25, Ink, TextAnchor.MiddleRight, new Vector2(W / 2f - M - 130f, top - 46f), new Vector2(260f, 40f));
                r.text = d.rightMeta;
            }
            Rule(s, 0f, top - 104f, inner, 3f, Ink);
            Rule(s, 0f, top - 112f, inner, 1f, new Color(Ink.r, Ink.g, Ink.b, 0.8f));

            float cursor = top - 132f;

            // 제목
            var title = StoryText(s, "Title", StoryFonts.MyeongjoBold, 63, Ink, TextAnchor.UpperLeft, Vector2.zero, new Vector2(inner, 100f), true, 1.18f);
            title.text = StoryDocs.Fill(d.title);
            float th = title.preferredHeight;
            title.rectTransform.sizeDelta = new Vector2(inner, th);
            title.rectTransform.anchoredPosition = new Vector2(0f, cursor - th / 2f);
            cursor -= th + 22f;

            // 사진
            if (!string.IsNullOrEmpty(d.caption))
            {
                var photo = UiFactory.Img("Photo", s, StoryArt.Photo(), Color.white);
                photo.rectTransform.sizeDelta = new Vector2(inner, 190f);
                photo.rectTransform.anchoredPosition = new Vector2(0f, cursor - 95f);
                var cap = StoryText(s, "Caption", StoryFonts.Myeongjo, 21, new Color(Ink.r, Ink.g, Ink.b, 0.85f), TextAnchor.MiddleLeft, new Vector2(0f, cursor - 190f - 20f), new Vector2(inner, 30f));
                cap.text = StoryDocs.Fill(d.caption);
                cursor -= 190f + 48f;
            }

            // 본문 (스크롤 영역)
            float bottom = -H / 2f + M;
            float viewH = cursor - bottom;
            var view = UiFactory.Rect("BodyView", s);
            view.sizeDelta = new Vector2(inner, viewH);
            view.anchoredPosition = new Vector2(0f, cursor - viewH / 2f);
            // 종이가 기울어 있으므로 RectMask2D 대신 스텐실 마스크를 쓴다
            var maskImg = view.gameObject.AddComponent<Image>();
            maskImg.color = Color.white;
            view.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var content = UiFactory.Rect("Content", view);
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;

            float cy = 0f;
            float bodyW = inner - 16f;
            for (int i = 0; i < d.lines.Length; i++)
            {
                var t = StoryText(content, "Para" + i, StoryFonts.Myeongjo, 27, Ink, TextAnchor.UpperLeft, Vector2.zero, new Vector2(bodyW, 40f), true, 1.3f);
                t.text = StoryDocs.Fill(d.lines[i]);
                float h = t.preferredHeight;
                t.rectTransform.anchorMin = t.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                t.rectTransform.pivot = new Vector2(0.5f, 1f);
                t.rectTransform.sizeDelta = new Vector2(bodyW, h);
                t.rectTransform.anchoredPosition = new Vector2(0f, -cy);
                p.Add(t);
                p.items[p.items.Count - 1].bottom = cy + h;
                cy += h + 30f;
            }
            content.sizeDelta = new Vector2(inner, cy);
            p.scrollContent = content;
            p.viewH = viewH;
            p.scrollMax = Mathf.Max(0f, cy - viewH);
            if (p.scrollMax > 0f)
            {
                // 막대는 내용과 같이 움직이지 않도록 종이(sheet)의 자식으로, 종이 오른쪽 가장자리 밖에 둔다
                var bar = UiFactory.Img("ScrollBar", s, null, new Color(0.85f, 0.78f, 0.62f, 0.55f));
                bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                bar.rectTransform.pivot = new Vector2(0f, 1f);
                bar.rectTransform.anchoredPosition = new Vector2(16f, cursor);
                p.scrollBar = bar;
                p.barTop = cursor;
                p.ScrollBy(0f);
            }
            return p;
        }

        // ------------------------------------------------------------------ 편지 / 답장
        Paper BuildLetter(StoryDocument d, bool reply)
        {
            bool last = d.special == DocSpecial.Last, happy = d.special == DocSpecial.Happy;
            Vector2 size = reply ? new Vector2(650f, 865f) : new Vector2(770f, 885f);
            Vector2 pos = reply ? new Vector2(490f, -10f) : new Vector2(0f, -10f);
            float rot = reply ? 3f : -2.5f;
            float step = reply ? 62f : (last ? 78f : 68f);
            int fontSize = reply ? 54 : 58;
            Color ink = reply ? PenBrown : PenBlue;
            if (last) ink = new Color(ink.r, ink.g, ink.b, 0.72f);
            Color ruleColor = reply ? StoryArt.Hex("8C6E46", 0.25f) : StoryArt.Hex("5A78AA", 0.22f);
            Sprite sprite = happy ? StoryArt.Paper(HappyTop, HappyBottom) : StoryArt.Paper(PaperTop, PaperBottom);
            if (reply) sprite = StoryArt.Paper(StoryArt.Hex("F0E4C6"), StoryArt.Hex("E2D2AC"));

            var p = MakePaper(size, pos, rot, sprite, Color.white);
            if (!reply)
            {
                // 뒤의 봉투
                var env = UiFactory.Img("Envelope", p.root, StoryArt.Paper(StoryArt.Hex("D3C29E"), StoryArt.Hex("C6B38C")), Color.white);
                env.rectTransform.sizeDelta = new Vector2(690f, 670f);
                env.rectTransform.anchoredPosition = new Vector2(70f, -30f);
                env.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 4f);
                env.transform.SetSiblingIndex(0);
            }
            var s = p.sheet;
            float W = size.x, H = size.y;
            float innerW = W - (reply ? 100f : 120f);
            float firstRule = H / 2f - 170f;
            int ruleCount = Mathf.FloorToInt((H - 230f) / step);
            for (int i = 0; i < ruleCount; i++) Rule(s, 0f, firstRule - i * step, innerW + 20f, 2f, ruleColor);

            var rows = new List<string>();
            foreach (var line in d.lines) rows.AddRange(Wrap(StoryDocs.Fill(line), StoryFonts.Pen, fontSize, innerW));
            int r = 0;
            for (; r < rows.Count; r++) MakeRow(p, s, rows[r], r, firstRule, step, innerW, fontSize, ink, TextAnchor.MiddleLeft, last);
            if (!string.IsNullOrEmpty(d.signature)) MakeRow(p, s, StoryDocs.Fill(d.signature), r, firstRule, step, innerW, fontSize + 4, ink, TextAnchor.MiddleRight, last);
            return p;
        }

        void MakeRow(Paper p, RectTransform sheet, string text, int row, float firstRule, float step, float innerW, int size, Color ink, TextAnchor anchor, bool shaky)
        {
            var t = StoryText(sheet, "Row" + row, StoryFonts.Pen, size, ink, anchor,
                new Vector2(0f, firstRule - row * step + step / 2f + 2f), new Vector2(innerW, step), false);
            t.text = text;
            if (shaky)
            {
                // 가장 무너진 때: 글씨가 조금씩 흔들린다
                float j = Mathf.Sin(row * 12.9898f) * 43758.5453f; j -= Mathf.Floor(j);
                t.rectTransform.anchoredPosition += new Vector2((j - 0.5f) * 14f, 0f);
                t.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (j - 0.5f) * 1.6f);
            }
            p.Add(t);
        }

        // ------------------------------------------------------------------ 공문서 / 진단서
        Paper BuildOfficial(StoryDocument d)
        {
            const float W = 900f;
            // 글이 짧으면 종이도 작게: 빈 종이가 휑해 보이지 않게 내용 줄 수로 높이를 정한다
            float need = 330f;
            foreach (var line in d.lines) need += Wrap(StoryDocs.Fill(line), StoryFonts.Myeongjo, 27, W - 180f).Count * 46f + 26f;
            if (!string.IsNullOrEmpty(d.signature)) need += 190f;
            float H = Mathf.Clamp(need, 600f, 900f);
            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -10f), -1f, StoryArt.Paper(OfficialTop, OfficialBottom), Color.white);
            var s = p.sheet;
            float top = H / 2f;
            var title = StoryText(s, "Title", StoryFonts.MyeongjoBold, 44, Ink, TextAnchor.MiddleCenter, new Vector2(0f, top - 110f), new Vector2(W - 120f, 80f));
            title.text = StoryDocs.Fill(d.title);
            Rule(s, 0f, top - 165f, W - 140f, 2f, new Color(Ink.r, Ink.g, Ink.b, 0.75f));

            float cy = top - 215f;
            float bodyW = W - 180f;
            foreach (var line in d.lines)
            {
                var t = StoryText(s, "Line", StoryFonts.Myeongjo, 27, Ink, TextAnchor.UpperLeft, Vector2.zero, new Vector2(bodyW, 40f), true, 1.5f);
                t.text = StoryDocs.Fill(line);
                float h = t.preferredHeight;
                t.rectTransform.sizeDelta = new Vector2(bodyW, h);
                t.rectTransform.anchoredPosition = new Vector2(0f, cy - h / 2f);
                p.Add(t);
                cy -= h + 26f;
            }

            if (!string.IsNullOrEmpty(d.signature))
            {
                float sy = -H / 2f + 120f;
                var sig = StoryText(s, "Signature", StoryFonts.Myeongjo, 27, Ink, TextAnchor.MiddleRight, new Vector2(W / 2f - 170f - 190f, sy), new Vector2(380f, 50f));
                sig.text = StoryDocs.Fill(d.signature);
                p.Add(sig);
                var seal = UiFactory.Img("Seal", s, SpriteFactory.Ring(0.22f), StoryArt.Hex("B83A2E", 0.7f));
                seal.rectTransform.sizeDelta = new Vector2(90f, 90f);
                seal.rectTransform.anchoredPosition = new Vector2(W / 2f - 100f, sy);
                var dot = UiFactory.Img("SealDot", seal.transform, SpriteFactory.Circle(), StoryArt.Hex("B83A2E", 0.45f));
                dot.rectTransform.sizeDelta = new Vector2(46f, 46f);
            }
            return p;
        }

        // ------------------------------------------------------------------ 평가서 (표)
        Paper BuildReport(StoryDocument d)
        {
            const float W = 900f, H = 780f;
            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -10f), -1f, StoryArt.Paper(OfficialTop, OfficialBottom), Color.white);
            var s = p.sheet;
            float top = H / 2f;
            var title = StoryText(s, "Title", StoryFonts.MyeongjoBold, 40, Ink, TextAnchor.MiddleCenter, new Vector2(0f, top - 110f), new Vector2(W - 100f, 80f));
            title.text = StoryDocs.Fill(d.title);
            Rule(s, 0f, top - 165f, W - 140f, 2f, new Color(Ink.r, Ink.g, Ink.b, 0.75f));

            float colA = 240f, colB = 500f, rowH = 100f;
            float tableW = colA + colB;
            float ty = top - 230f;
            var grid = new Color(Ink.r, Ink.g, Ink.b, 0.7f);
            for (int i = 0; i <= d.lines.Length; i++) Rule(s, 0f, ty - i * rowH, tableW, 2f, grid);
            float tableBottom = ty - d.lines.Length * rowH;
            foreach (float x in new[] { -tableW / 2f, -tableW / 2f + colA, tableW / 2f })
            {
                var v = Rule(s, x, (ty + tableBottom) / 2f, 2f, ty - tableBottom, grid);
            }
            for (int i = 0; i < d.lines.Length; i++)
            {
                var parts = StoryDocs.Fill(d.lines[i]).Split('|');
                var a = StoryText(s, "CellA" + i, StoryFonts.MyeongjoBold, 30, Ink, TextAnchor.MiddleCenter, new Vector2(-tableW / 2f + colA / 2f, ty - i * rowH - rowH / 2f), new Vector2(colA - 20f, rowH));
                a.text = parts[0];
                var b = StoryText(s, "CellB" + i, StoryFonts.Myeongjo, 30, Ink, TextAnchor.MiddleLeft, new Vector2(-tableW / 2f + colA + 24f + (colB - 48f) / 2f, ty - i * rowH - rowH / 2f), new Vector2(colB - 48f, rowH));
                b.text = parts.Length > 1 ? parts[1] : "";
                p.Add(a); p.Add(b);
            }
            if (!string.IsNullOrEmpty(d.memo))
            {
                var memo = StoryText(s, "Memo", StoryFonts.Pen, 52, PenBlue, TextAnchor.MiddleLeft, new Vector2(-tableW / 2f + 260f, tableBottom - 125f), new Vector2(520f, 80f));
                memo.text = StoryDocs.Fill(d.memo);
                memo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -3f);
                var lab = StoryText(s, "MemoLabel", StoryFonts.Myeongjo, 21, new Color(Ink.r, Ink.g, Ink.b, 0.7f), TextAnchor.MiddleLeft, new Vector2(-tableW / 2f + 80f, tableBottom - 60f), new Vector2(160f, 40f));
                lab.text = "평가자 메모";
                p.Add(memo);
            }
            return p;
        }

        // ------------------------------------------------------------------ 추천서
        Paper BuildRecommendation(StoryDocument d)
        {
            const float W = 1150f, H = 970f;
            bool half = d.special == DocSpecial.RecHalf, full = d.special == DocSpecial.RecFull;
            const float Cut = 0.60f;
            Sprite sprite = half || full ? StoryArt.PaperTorn(true, Cut) : StoryArt.Paper(PaperTop, PaperBottom);
            var p = MakePaper(new Vector2(W, H), new Vector2(0f, -15f), 0f, sprite, half || full ? TornTint : Color.white);
            var s = p.sheet;
            float top = H / 2f;
            var title = StoryText(s, "Title", StoryFonts.MyeongjoBold, 64, Ink, TextAnchor.MiddleCenter, new Vector2(0f, top - 100f), new Vector2(W - 200f, 100f));
            title.text = d.title;
            Rule(s, 0f, top - 160f, W - 260f, 2f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));

            float step = 72f, y0 = top - 235f, innerW = W - 260f;
            int row = 0;
            for (int i = 0; i < d.lines.Length; i++)
            {
                bool prewritten = full && i < 2;
                var rows = Wrap(StoryDocs.Fill(d.lines[i]), StoryFonts.Pen, 49, innerW);
                foreach (var rowText in rows)
                {
                    var t = StoryText(s, "Row" + row, StoryFonts.Pen, 49, PenNavy, TextAnchor.MiddleLeft, new Vector2(0f, y0 - row * step - (full && row >= 2 ? 70f : 0f)), new Vector2(innerW, step));
                    t.text = rowText;
                    if (!prewritten) p.Add(t);
                    // 반쪽 추천서는 처음부터 쓰인 상태가 자연스럽다 (찢긴 종이 위의 글)
                    if (half) { }
                    row++;
                }
            }

            if (half && !string.IsNullOrEmpty(d.memo))
            {
                // 찢긴 아래쪽 바로 밑 책상 위에 놓인 쪽지 글씨
                float cutY = -H / 2f + Cut * H;
                var memo = StoryText(s, "Memo", StoryFonts.Pen, 54, StoryArt.Hex("E4D6B8", 0.9f), TextAnchor.MiddleCenter, new Vector2(40f, cutY - 120f), new Vector2(700f, 90f));
                memo.text = d.memo;
                memo.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -4f);
                p.Add(memo);
            }

            if (full)
            {
                // 찢긴 아래쪽 조각: 위쪽 조각과 같은 선으로 맞물린다. 새 줄과 서명이 이 위에 쓰인다.
                var piece = UiFactory.Rect("BottomPiece", p.root);
                UiFactory.Stretch(piece);
                piece.SetSiblingIndex(p.sheet.GetSiblingIndex()); // 위쪽 조각 바로 아래 층
                p.bottomPiece = piece;
                p.bottomGroup = piece.gameObject.AddComponent<CanvasGroup>();
                p.bottomGroup.alpha = preview ? 1f : 0f;
                if (!preview) piece.anchoredPosition = new Vector2(0f, -260f);
                var pshadow = UiFactory.Img("Shadow", piece, StoryArt.PaperTorn(false, Cut), new Color(0f, 0f, 0f, 0.55f));
                UiFactory.Stretch(pshadow.rectTransform);
                pshadow.rectTransform.anchoredPosition = new Vector2(14f, -24f);
                var pimg = UiFactory.Img("Piece", piece, StoryArt.PaperTorn(false, Cut), TornTint);
                // 아래 조각 색은 같은 종이 그라데이션을 곱해 위쪽과 이어지게 한다
                pimg.sprite = StoryArt.PaperTorn(false, Cut);
                UiFactory.Stretch(pimg.rectTransform);

                // 서명줄
                float sy = -H / 2f + 150f;
                var lab = StoryText(piece, "SigLabel", StoryFonts.Myeongjo, 30, Ink, TextAnchor.MiddleLeft, new Vector2(-310f, sy), new Vector2(160f, 60f));
                lab.text = "추천인";
                Rule(piece, 10f, sy - 24f, 460f, 2f, new Color(Ink.r, Ink.g, Ink.b, 0.6f));
                var glow = UiFactory.Img("NameGlow", piece, SpriteFactory.SoftCircle(), new Color(Sky.r, Sky.g, Sky.b, 0f));
                glow.rectTransform.sizeDelta = new Vector2(520f, 220f);
                glow.rectTransform.anchoredPosition = new Vector2(10f, sy + 6f);
                var name = StoryText(piece, "SigName", StoryFonts.Pen, 65, PenNavy, TextAnchor.MiddleCenter, new Vector2(10f, sy + 6f), new Vector2(460f, 100f));
                name.text = StoryDocs.Fill(d.signature);
                p.nameText = name; p.nameGlow = glow;
                if (!preview) name.enabled = false;

                // 새로 써지는 줄은 아래 조각 위로 올라가야 하므로 새 줄 글씨를 조각 아래층 위로 올린다
                for (int i = 0; i < p.items.Count; i++) p.items[i].t.transform.SetParent(piece, false);
                // 줄 위치는 시트 좌표와 같은 중심 기준이라 그대로 맞는다
            }
            return p;
        }

        // ------------------------------------------------------------------ 티켓
        Paper BuildTicket(StoryDocument d)
        {
            const float W = 770f, H = 240f;
            var p = MakePaper(new Vector2(W, H), new Vector2(-285f, 50f), -7f, StoryArt.Paper(TicketTop, TicketBottom), Color.white);
            var s = p.sheet;
            float split = -W / 2f + W * 0.72f;
            for (float y = -H / 2f + 12f; y < H / 2f - 6f; y += 18f) Rule(s, split, y, 3f, 9f, new Color(Ink.r, Ink.g, Ink.b, 0.45f));
            var head = StoryText(s, "Head", StoryFonts.Myeongjo, 25, new Color(Ink.r, Ink.g, Ink.b, 0.85f), TextAnchor.MiddleLeft, new Vector2(-W / 2f + 40f + 215f, H / 2f - 40f), new Vector2(430f, 36f));
            head.text = d.title;
            var big = StoryText(s, "Big", StoryFonts.MyeongjoBold, 54, Ink, TextAnchor.MiddleLeft, new Vector2(-W / 2f + 40f + 240f, 6f), new Vector2(480f, 90f));
            big.text = StoryDocs.Fill(d.lines[0]);
            var seat = StoryText(s, "Seat", StoryFonts.Myeongjo, 25, new Color(Ink.r, Ink.g, Ink.b, 0.9f), TextAnchor.MiddleLeft, new Vector2(-W / 2f + 40f + 215f, -H / 2f + 42f), new Vector2(430f, 36f));
            seat.text = d.lines.Length > 1 ? StoryDocs.Fill(d.lines[1]) : "";
            var stub = StoryText(s, "Stub", StoryFonts.Myeongjo, 25, Ink, TextAnchor.MiddleCenter, new Vector2(split + (W / 2f - split) / 2f, 20f), new Vector2(W / 2f - split - 20f, 40f));
            stub.text = StoryDocs.Fill(d.signature);
            // 바코드 느낌의 줄
            float bx = split + 24f;
            for (int i = 0; i < 12; i++)
            {
                float w = (i % 3 == 0) ? 4f : 2f;
                Rule(s, bx, -H / 2f + 46f, w, 38f, new Color(Ink.r, Ink.g, Ink.b, 0.7f));
                bx += w + 8f;
            }
            return p;
        }
    }
}
