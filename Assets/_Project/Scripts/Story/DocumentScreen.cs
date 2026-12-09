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

        const float CharsPerSecond = 26f;
        const float GapChars = 3.9f;  // 줄 사이 0.15초
        const float MinChars = 9.1f;  // 짧은 줄도 최소 0.35초는 쓴다

        // ------------------------------------------------------------------ 상태
        Canvas canvas;
        RectTransform root, paperLayer;
        Image night;
        bool seamless;   // 시작 화면의 책상 사진에서 곧바로 이어 받은 경우: 검은 막과 책상 켜기 연출을 건너뛴다
        StoryDesk deskLayer;
        Text hint, meas;
        RectTransform counterRoot;
        float hintAlpha, hintTarget;
        readonly List<Paper> pile = new List<Paper>();
        int pileCount;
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
            s.seamless = DeskPhoto.FromTitle; DeskPhoto.FromTitle = false;
            s.Build();
            if (s.seamless) { s.SetDesk(1f); s.night.color = Night; }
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

        /// <summary>캡처용: 종이가 들어오는 중(k = 0~1)의 한 장면</summary>
        public static DocumentScreen CreateLandingPreview(StoryDocument doc, float k)
        {
            var s = Create();
            s.preview = true;
            s.Build();
            s.SetDesk(1f);
            s.night.color = Night;
            s.current = s.BuildPaper(doc);
            s.current.ShowAll();
            s.current.ShowName(true);
            s.current.ShowSeals();
            ApplyLanding(s.current, k, 0f, -120f);
            return s;
        }

        /// <summary>캡처용: 앞서 읽은 문서들이 왼쪽 더미로 쌓이고(최대 4장) 마지막 문서가 책상 위에 있는 장면</summary>
        public static DocumentScreen CreatePilePreview(IList<StoryDocument> list)
        {
            var s = Create();
            s.preview = true;
            s.Build();
            s.SetDesk(1f);
            s.night.color = Night;
            int firstPiled = Mathf.Max(0, list.Count - 1 - 4);
            for (int i = firstPiled; i < list.Count; i++)
            {
                var p = s.BuildPaper(list[i]);
                p.SnapIn();
                p.ShowAll();
                p.ShowName(true);
                p.SetGlow(1f);
                if (i < list.Count - 1) { s.PlaceInPile(p, s.pileCount++); s.pile.Add(p); }
                else s.current = p;
            }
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
            TickHint(Time.unscaledDeltaTime);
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
            if (seamless) { night.color = Night; SetDesk(1f); }
            else
            {
                if (cover) yield return Fade(night, 0f, 1f, 0.5f); else night.color = Night;
                yield return DeskOn(0.6f);
            }

            for (int i = 0; i < docs.Count && !skipAll; i++)
            {
                var d = docs[i];
                bool last = i == docs.Count - 1;
                SetCounter(i, docs.Count);
                current = BuildPaper(d);
                scrolled = false;
                clicked = false;
                yield return PaperIn(current, 0.75f);
                if (current.seals.Count > 0)
                {
                    if (!skipAll) { yield return new WaitForSecondsRealtime(0.25f); yield return StampSeals(current); }
                    current.ShowSeals();
                }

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

                SetHint(d.kind == DocKind.Newspaper && current.scrollMax > 0f
                    ? (last ? "스크롤로 읽기 · 클릭하면 닫기" : "스크롤로 읽기 · 클릭하면 넘어감")
                    : (last ? "클릭하면 닫기" : "클릭하면 다음 장"));
                clicked = false;
                while (!clicked && !skipAll) yield return null;
                SetHint("");
                clicked = false;
                yield return PaperOut(current, 0.6f);
                AddToPile(current);
                current = null;
            }

            if (uncover)
            {
                foreach (var q in pile) if (q != null && q.root != null) q.group.alpha = 0f;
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
            StoryEvents.Cue("book_close");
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
            StoryEvents.Cue("ending_fade");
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

        // ------------------------------------------------------------------ 안내 글씨 (0.3초 페이드)
        void SetHint(string text)
        {
            if (string.IsNullOrEmpty(text)) { hintTarget = 0f; return; }
            hint.text = text;
            hintTarget = 1f;
        }

        void TickHint(float dt)
        {
            hintAlpha = Mathf.MoveTowards(hintAlpha, hintTarget, dt / 0.3f);
            var c = Hint; c.a *= hintAlpha;
            hint.color = c;
            if (hintAlpha <= 0f && hintTarget <= 0f && hint.text.Length > 0) hint.text = "";
        }

        /// <summary>
        /// 종이 등장: 아래에서 미끄러져 들어와 살짝 기울어졌다가 제자리에 놓인다.
        /// 놓이는 순간 그림자는 크고 흐린 것에서 좁고 진한 것으로 바뀌어 "내려앉는" 느낌을 준다.
        /// </summary>
        IEnumerator PaperIn(Paper p, float seconds, float fromX = 0f, float fromY = -120f)
        {
            StoryEvents.Cue("paper_in");
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                ApplyLanding(p, Mathf.Clamp01(t / seconds), fromX, fromY);
                yield return null;
            }
            p.SnapIn();
            StoryEvents.Cue("paper_land");
        }

        /// <summary>종이 등장 중 k(0~1) 시점의 모습</summary>
        static void ApplyLanding(Paper p, float k, float fromX, float fromY)
        {
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            p.root.anchoredPosition = p.home + new Vector2(fromX, fromY) * (1f - e);
            // 5도 기울어져 들어와 0.6도쯤 넘어갔다가 돌아오는 감쇠 흔들림
            p.root.localRotation = Quaternion.Euler(0f, 0f, p.baseRot + 5f * Mathf.Exp(-5f * k) * Mathf.Cos(k * 7f));
            p.root.localScale = Vector3.one * Mathf.Lerp(1.04f, 1f, e);
            p.SetLanding(1f - e);
            p.group.alpha = Mathf.Clamp01(k * 3f);
        }

        // 직인이 쾅: 1.25배에서 1배로 0.12초, 찍힌 뒤 1.5픽셀 떨림
        IEnumerator StampSeals(Paper p)
        {
            foreach (var seal in p.seals)
            {
                if (skipAll) yield break;
                var cg = seal.GetComponent<CanvasGroup>();
                if (cg == null) continue;
                Vector2 basePos = seal.anchoredPosition;
                StoryEvents.Cue("stamp");
                float t = 0f;
                while (t < 0.12f)
                {
                    t += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(t / 0.12f);
                    seal.localScale = Vector3.one * Mathf.Lerp(1.25f, 1f, k);
                    cg.alpha = k;
                    yield return null;
                }
                seal.localScale = Vector3.one;
                cg.alpha = 1f;
                t = 0f;
                while (t < 0.1f)
                {
                    t += Time.unscaledDeltaTime;
                    seal.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * 140f), Mathf.Cos(t * 110f)) * (1.5f * (1f - t / 0.1f));
                    yield return null;
                }
                seal.anchoredPosition = basePos;
                yield return new WaitForSecondsRealtime(0.15f);
            }
        }

        // 다 읽은 종이는 왼쪽 아래 더미로 작아지며 어두워진다 (0.6초)
        Vector2 PileSpot(int index, out float rot)
        {
            rot = (Jitter(index, 3) - 0.5f) * 20f;
            return StoryDesk.PileAnchor + new Vector2((Jitter(index, 1) - 0.5f) * 44f, (Jitter(index, 2) - 0.5f) * 32f);
        }

        void PlaceInPile(Paper p, int index)
        {
            float rot;
            var spot = PileSpot(index, out rot);
            p.EnsureDim();
            p.root.anchoredPosition = spot;
            p.root.localRotation = Quaternion.Euler(0f, 0f, rot);
            p.root.localScale = Vector3.one * 0.46f;
            p.group.alpha = 1f;
            p.SetDim(0.45f);
        }

        IEnumerator PaperOut(Paper p, float seconds)
        {
            StoryEvents.Cue("paper_pile");
            float rot;
            var spot = PileSpot(pileCount, out rot);
            p.EnsureDim();
            Vector2 from = p.root.anchoredPosition;
            float t = 0f;
            while (t < seconds)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / seconds);
                float e = k * k * (3f - 2f * k);
                p.root.anchoredPosition = Vector2.Lerp(from, spot, e);
                p.root.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(p.baseRot, rot, e));
                p.root.localScale = Vector3.one * Mathf.Lerp(1f, 0.46f, e);
                p.SetDim(0.45f * e);
                yield return null;
            }
            PlaceInPile(p, pileCount);
        }

        void AddToPile(Paper p)
        {
            pileCount++;
            pile.Add(p);
            while (pile.Count > 4) { pile[0].Destroy(); pile.RemoveAt(0); } // 가장 아래 종이부터 치운다
        }

        // 추천서 완성: 찢긴 아래쪽 조각이 올라와 이어 붙고, 이은 선을 따라 빛이 한 번 훑고 지나간다
        IEnumerator RecJoin(Paper p)
        {
            if (p.bottomPiece == null) yield break;
            StoryEvents.Cue("rec_join");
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
            if (skipAll) yield break;

            var sweep = UiFactory.Img("Sweep", p.root, SpriteFactory.SoftCircle(), new Color(1f, 0.95f, 0.8f, 0f));
            sweep.rectTransform.sizeDelta = new Vector2(260f, 80f);
            t = 0f;
            while (t < 0.5f && !skipAll)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.5f);
                sweep.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(-450f, 450f, k), 756f * 0.10f);
                sweep.color = new Color(1f, 0.95f, 0.8f, 0.5f * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            Destroy(sweep.gameObject);
        }

        // 추천서 마지막: 별가루가 서명 자리에 모이고, 그 자리에 이름이 하늘색에서 남색으로 번지며 써진다
        IEnumerator RecSignature(Paper p)
        {
            if (p.nameText == null) yield break;
            if (!skipAll)
            {
                StoryEvents.Cue("sparkle");
                var target = (Vector2)root.InverseTransformPoint(p.nameText.transform.position);
                var dots = new List<RectTransform>();
                var starts = new List<Vector2>();
                var delays = new List<float>();
                for (int i = 0; i < 24; i++)
                {
                    var dot = UiFactory.Img("Dust", root, StoryArt.Sparkle(), new Color(Sky.r, Sky.g, Sky.b, 0f));
                    float sz = UnityEngine.Random.Range(30f, 52f);
                    dot.rectTransform.sizeDelta = new Vector2(sz, sz);
                    dot.rectTransform.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(0f, 45f));
                    int side = i % 4;
                    float u = UnityEngine.Random.value;
                    Vector2 st = side == 0 ? new Vector2(-1000f, Mathf.Lerp(-560f, 560f, u))
                              : side == 1 ? new Vector2(1000f, Mathf.Lerp(-560f, 560f, u))
                              : side == 2 ? new Vector2(Mathf.Lerp(-980f, 980f, u), 580f)
                              : new Vector2(Mathf.Lerp(-980f, 980f, u), -580f);
                    dot.rectTransform.anchoredPosition = st;
                    dots.Add(dot.rectTransform); starts.Add(st); delays.Add(UnityEngine.Random.value * 0.35f);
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

            var name = p.nameText;
            var ink = name.GetComponent<InkReveal>();
            if (ink == null) ink = name.gameObject.AddComponent<InkReveal>();
            if (!skipAll)
            {
                ink.Progress = 0f;
                name.color = Sky;
                name.enabled = true;
                var burst = new List<RectTransform>();
                var burstAt = new List<float>();
                var center = (Vector2)root.InverseTransformPoint(name.transform.position);
                for (int i = 0; i < 6; i++)
                {
                    var sp = UiFactory.Img("Spark", root, StoryArt.Sparkle(), new Color(Sky.r, Sky.g, Sky.b, 0f));
                    sp.rectTransform.sizeDelta = new Vector2(46f, 46f);
                    sp.rectTransform.anchoredPosition = center + new Vector2(Mathf.Lerp(-200f, 200f, i / 5f), UnityEngine.Random.Range(-34f, 34f));
                    burst.Add(sp.rectTransform); burstAt.Add(i / 5f * 0.6f);
                }
                float g = 0f;
                while (g < 1f && !skipAll)
                {
                    g += Time.unscaledDeltaTime;
                    float k = Mathf.Clamp01(g);
                    ink.Progress = k;
                    name.color = Color.Lerp(Sky, PenNavy, k);
                    for (int i = 0; i < burst.Count; i++)
                    {
                        float u = Mathf.Clamp01((g - burstAt[i]) / 0.4f);
                        float a = Mathf.Sin(u * Mathf.PI);
                        burst[i].localScale = Vector3.one * (0.4f + 0.9f * u);
                        burst[i].GetComponent<Image>().color = new Color(Sky.r, Sky.g, Sky.b, a);
                    }
                    yield return null;
                }
                foreach (var b in burst) Destroy(b.gameObject);
            }
            ink.Progress = 1f;
            name.color = PenNavy;
            p.ShowName(true);
        }

        // ------------------------------------------------------------------ 종이 만들기
        sealed class Item
        {
            public Text t; public string full; public float start, eff; public InkReveal ink; public bool writing;
            public float bottom; // 신문: 내용 위쪽 기준 아래 끝 위치(스크롤 따라가기용)
        }

        sealed class Paper
        {
            public RectTransform root, sheet;
            public CanvasGroup group;
            public Image softShadow;
            public readonly List<RectTransform> seals = new List<RectTransform>();
            public Vector2 home;
            public float baseRot;
            readonly List<Image> dims = new List<Image>();
            List<Graphic> tinted;
            List<Color> tintOrig;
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
                var it = new Item { t = t, full = t.text, start = total };
                it.eff = Mathf.Max(it.full.Length, MinChars);
                it.ink = t.GetComponent<InkReveal>();
                if (it.ink == null) it.ink = t.gameObject.AddComponent<InkReveal>();
                total += it.eff + GapChars;
                items.Add(it);
                it.ink.Progress = 0f;
            }

            public void Tick(float dt, bool userScrolled)
            {
                if (Done) return;
                shown = Mathf.Min(total, shown + CharsPerSecond * dt);
                ApplyAll(true);
                if (scrollMax > 0f && !userScrolled) Follow();
            }

            void Follow()
            {
                // 지금 쓰는 줄의 아래 끝이 보이게 천천히 내린다
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    if (shown >= it.start && shown < it.start + it.eff + GapChars)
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

            public void ShowAll() { shown = total; ApplyAll(false); }
            public void SetReveal(float k) { shown = Mathf.Clamp01(k) * total; ApplyAll(false); if (scrollMax > 0f) { scrollPos = 0f; ApplyScroll(); } }

            public void SnapIn()
            {
                root.anchoredPosition = home;
                root.localRotation = Quaternion.Euler(0f, 0f, baseRot);
                root.localScale = Vector3.one;
                SetLanding(0f);
                group.alpha = 1f;
            }

            public void Destroy() { if (root != null) UnityEngine.Object.Destroy(root.gameObject); }

            /// <summary>글자마다 잉크 번짐 정도를 정한다. cue 이면 줄을 쓰기 시작/끝낼 때 소리 자리를 부른다.</summary>
            public void ApplyAll(bool cue)
            {
                for (int i = 0; i < items.Count; i++)
                {
                    var it = items[i];
                    float local = Mathf.Clamp01((shown - it.start) / it.eff);
                    it.ink.Progress = local;
                    if (!cue) continue;
                    bool now = shown >= it.start && shown < it.start + it.eff;
                    if (now && !it.writing) StoryEvents.Cue("pen_start");
                    if (!now && it.writing) StoryEvents.Cue("pen_end");
                    it.writing = now;
                }
            }

            /// <summary>1 = 막 내려앉기 전(그림자가 크고 흐림), 0 = 다 놓인 뒤(그림자가 좁고 진함)</summary>
            public void SetLanding(float f)
            {
                if (softShadow == null) return;
                // 스탠드가 오른쪽 위에 있으니 그림자는 왼쪽 아래로 깔린다
                softShadow.color = new Color(0f, 0f, 0f, Mathf.Lerp(0.62f, 0.30f, f));
                softShadow.rectTransform.offsetMin = Vector2.Lerp(new Vector2(-48f, -52f), new Vector2(-110f, -126f), f);
                softShadow.rectTransform.offsetMax = Vector2.Lerp(new Vector2(22f, 16f), new Vector2(50f, 58f), f);
            }

            public void ShowSeals()
            {
                foreach (var seal in seals)
                {
                    var cg = seal != null ? seal.GetComponent<CanvasGroup>() : null;
                    if (cg != null) cg.alpha = 1f;
                }
            }

            /// <summary>
            /// 더미로 갈 때 종이를 어둡게 하는 준비. 한 장짜리 종이는 모양 그대로의 얇은 막을 덮고,
            /// 편지 묶음처럼 여러 장이 겹친 물건은 안의 그림과 글씨 색을 직접 어둡게 한다.
            /// </summary>
            public void EnsureDim()
            {
                if (dims.Count > 0 || tinted != null) return;
                var sheetImg = sheet != null ? sheet.GetComponent<Image>() : null;
                if (sheetImg == null)
                {
                    tinted = new List<Graphic>(root.GetComponentsInChildren<Graphic>(true));
                    tintOrig = new List<Color>();
                    foreach (var g in tinted) tintOrig.Add(g.color);
                    return;
                }
                var d = UiFactory.Img("Dim", root, sheetImg.sprite, new Color(0.04f, 0.03f, 0.02f, 0f));
                UiFactory.Stretch(d.rectTransform);
                d.raycastTarget = false;
                dims.Add(d);
                if (bottomPiece != null)
                {
                    var piece = bottomPiece.Find("Piece");
                    var pi = piece != null ? piece.GetComponent<Image>() : null;
                    if (pi != null)
                    {
                        var d2 = UiFactory.Img("DimBottom", bottomPiece, pi.sprite, new Color(0.04f, 0.03f, 0.02f, 0f));
                        UiFactory.Stretch(d2.rectTransform);
                        d2.raycastTarget = false;
                        dims.Add(d2);
                    }
                }
            }

            public void SetDim(float a)
            {
                foreach (var d in dims) { var c = d.color; c.a = a; d.color = c; }
                if (tinted == null) return;
                float k = 1f - a;
                for (int i = 0; i < tinted.Count; i++)
                {
                    if (tinted[i] == null) continue;
                    var o = tintOrig[i];
                    tinted[i].color = new Color(o.r * k, o.g * k, o.b * k, o.a);
                }
            }

            public void ShowName(bool on)
            {
                if (nameText == null) return;
                nameText.enabled = on;
                var ink = nameText.GetComponent<InkReveal>();
                if (ink != null && on) ink.Progress = 1f;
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
            p.baseRot = rot;
            p.group = p.root.gameObject.AddComponent<CanvasGroup>();
            p.group.alpha = preview ? 1f : 0f;
            if (rect)
            {
                // 번진 그림자: 종이보다 사방으로 조금 크게 깔고 오른쪽 아래로 살짝 비킨다
                var soft = UiFactory.Img("Shadow", p.root, StoryArt.SoftShadow(), new Color(0f, 0f, 0f, 0.62f), Image.Type.Sliced);
                soft.rectTransform.anchorMin = Vector2.zero;
                soft.rectTransform.anchorMax = Vector2.one;
                soft.rectTransform.offsetMin = new Vector2(-48f, -52f);
                soft.rectTransform.offsetMax = new Vector2(22f, 16f);
                p.softShadow = soft;
            }
            else
            {
                // 찢긴 종이는 모양 그대로 따라가는 얇은 그림자
                var torn = UiFactory.Img("Shadow", p.root, sprite, new Color(0f, 0f, 0f, 0.3f));
                UiFactory.Stretch(torn.rectTransform);
                torn.rectTransform.anchoredPosition = new Vector2(-6f, -10f);
            }
            // 접촉 그림자: 종이 바로 밑의 얇고 진한 그림자
            var contact = UiFactory.Img("ContactShadow", p.root, sprite, new Color(0f, 0f, 0f, 0.35f));
            UiFactory.Stretch(contact.rectTransform);
            contact.rectTransform.anchoredPosition = new Vector2(-3f, -4f);
            var sheet = UiFactory.Img("Sheet", p.root, sprite, tint);
            UiFactory.Stretch(sheet.rectTransform);
            p.sheet = sheet.rectTransform;
            if (DeskPhoto.Available) AddLampLight(p.root, sprite);
            return p;
        }

        /// <summary>사진 책상 위에서는 종이가 하얗게 떠 보이지 않도록, 스탠드 쪽은 따뜻하게 밝고 먼 쪽 모서리는 어둡게 빛을 입힌다</summary>
        static void AddLampLight(RectTransform root, Sprite sprite)
        {
            var shade = UiFactory.Img("LampShade", root, sprite, Color.white);
            UiFactory.Stretch(shade.rectTransform);
            shade.raycastTarget = false;
            var s = shade.gameObject.AddComponent<PaperLight>();
            s.near = new Color(0.16f, 0.10f, 0.05f, 0.06f);
            s.far = new Color(0.10f, 0.06f, 0.03f, 0.34f);
            var glow = UiFactory.Img("LampGlow", root, sprite, Color.white);
            UiFactory.Stretch(glow.rectTransform);
            glow.raycastTarget = false;
            var g = glow.gameObject.AddComponent<PaperLight>();
            g.near = new Color(1f, 0.74f, 0.38f, 0.20f);
            g.far = new Color(1f, 0.74f, 0.38f, 0f);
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
