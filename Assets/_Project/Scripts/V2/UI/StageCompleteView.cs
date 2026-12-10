using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 스테이지 완료 화면 (모던 UI). 따로 창을 띄우지 않고 게임 화면 위에서 이어진다.
    ///  1) 내가 만든 곡: 맵 위 별자리(지나온 길)를 빛 하나가 처음부터 따라가며, 칸마다 그 코드를 박에 맞춰 다시 울린다. Space 나 클릭으로 건너뛴다.
    ///  2) 결과: 맵이 어두워지고, 배경 별이 모여 별점(★)과 모은 별 수를 만든다.
    ///  3) 이야기: 이 스테이지의 편지 조각이 별가루로 나타나 밝아진다. 팀원의 단서 문서 화면이 있으면(ShowDocuments) 그 뒤에 띄운다.
    ///  4) 버튼: 다시 듣기(Space, 악기 층 모드는 없음) · 체크포인트로(R) · 처음부터(Shift+R) · 목차로(Esc). 아이콘도 별 점으로 그린다.
    ///  목차로를 누르면 들어올 때의 워프를 거꾸로: 맵이 작아지며 별줄이 가운데로 빨려 들고, 선택 화면에서 그 조각 밖으로 빠져나온다.
    /// </summary>
    public sealed class StageCompleteView : MonoBehaviour
    {
        /// <summary>
        /// 팀원의 단서 문서 화면을 여는 자리. (스테이지 번호 0~4, 다 읽으면 부를 것). 비어 있으면 건너뛴다.
        /// 예: StageCompleteView.ShowDocuments = (stage, done) => DocumentScreen.Open(stage, done);
        /// </summary>
        public static Action<int, Action> ShowDocuments;

        /// <summary>체크포인트로 (R)</summary>
        public event Action CheckpointClicked;
        /// <summary>처음부터 다시 하기 (Shift+R)</summary>
        public event Action RestartClicked;

        // 다시 듣기를 쓸 수 있는지 (악기 층 모드는 음악이 계속 흐르므로 없음. 지나온 길 그리기는 소리 없이 함)
        bool CanReplay { get { return audioOut == null || audioOut.SupportsReplay; } }

        enum Phase { Off, Replay, Result, Documents, Leaving }
        Phase phase = Phase.Off;
        float t;

        StarPuzzle puzzle;
        StarBoardView board;
        StarAudio audioOut;
        StageTheme theme;
        RectTransform root, boardArea, layer, pathLayer;
        BackgroundView sky;
        CanvasGroup boardGroup;
        readonly List<CanvasGroup> hudGroups = new List<CanvasGroup>();
        Text caption, countLabel;
        Image dim;

        // 내가 만든 곡
        readonly List<Vector2Int> cells = new List<Vector2Int>();
        readonly List<double> times = new List<double>();
        double silentReplayEnd;
        Image comet, cometHalo;
        readonly List<Image> flares = new List<Image>();
        readonly List<float> flareAge = new List<float>();
        int litCount;

        // 결과
        int stars, total, rating, maxRating;
        BackgroundView.StarGroup ratingGroup, countGroup;
        RectTransform ratingGhost, pieceRoot, buttonsRoot;
        CanvasGroup pieceEdges, pieceWriting, buttonsGroup;
        readonly List<Image> pieceDots = new List<Image>();
        readonly List<float> pieceDelay = new List<float>();
        bool docsDone, docsAsked;

        sealed class Btn { public RectTransform rt; public CanvasGroup icon; public Text label; public Action act; public float hover; }
        readonly List<Btn> buttons = new List<Btn>();

        public bool IsVisible { get { return phase != Phase.Off; } }

        public static StageCompleteView Create(RectTransform canvasRoot, RectTransform boardArea, StarBoardView board, StarPuzzle puzzle, StarAudio audioOut, StageTheme theme)
        {
            var v = canvasRoot.gameObject.AddComponent<StageCompleteView>();
            v.root = canvasRoot; v.boardArea = boardArea; v.board = board; v.puzzle = puzzle; v.audioOut = audioOut; v.theme = theme;
            v.sky = FindAnyObjectByType<BackgroundView>();
            return v;
        }

        static Color A(Color c, float a) { c.a = Mathf.Clamp01(a); return c; }

        // ------------------------------------------------------------------ 열고 닫기

        public void Show(int stars, int total, int rating, int maxRating)
        {
            this.stars = stars; this.total = total; this.rating = rating; this.maxRating = Mathf.Max(1, maxRating);
            Clear();
            layer = UiFactory.Rect("StageComplete", root);
            UiFactory.Stretch(layer);
            layer.SetAsLastSibling();
            dim = UiFactory.Img("Dim", layer, null, A(theme.background, 0f));
            UiFactory.Stretch(dim.rectTransform);
            caption = UiFactory.Label("Caption", layer, "", 26, A(theme.textPrimary, 0f), TextAnchor.MiddleCenter, FontStyle.Normal);
            caption.rectTransform.sizeDelta = new Vector2(1000f, 44f);
            caption.rectTransform.anchoredPosition = new Vector2(0f, 495f);

            boardGroup = boardArea.GetComponent<CanvasGroup>();
            if (boardGroup == null) boardGroup = boardArea.gameObject.AddComponent<CanvasGroup>();
            hudGroups.Clear();
            foreach (Transform ch in root)
            {
                if (ch == boardArea || ch == layer || ch.name == "Background" || ch.GetComponent<WarpArrival>() != null) continue;
                var g = ch.GetComponent<CanvasGroup>();
                if (g == null) g = ch.gameObject.AddComponent<CanvasGroup>();
                hudGroups.Add(g);
            }
            BuildReplay();
            BuildResult();
            StartReplay();
        }

        public void Hide()
        {
            if (phase == Phase.Leaving) return;
            Clear();
            if (boardGroup != null) boardGroup.alpha = 1f;
            if (boardArea != null) boardArea.localScale = Vector3.one;
            foreach (var g in hudGroups) if (g != null) g.alpha = 1f;
            phase = Phase.Off;
        }

        void Clear()
        {
            if (sky != null) { sky.ReleaseStars(ratingGroup); sky.ReleaseStars(countGroup); }
            ratingGroup = countGroup = null;
            if (layer != null) Destroy(layer.gameObject);
            if (pathLayer != null) Destroy(pathLayer.gameObject);
            layer = pathLayer = null;
            flares.Clear(); flareAge.Clear(); buttons.Clear(); pieceDots.Clear(); pieceDelay.Clear();
            docsDone = docsAsked = false;
        }

        // ------------------------------------------------------------------ 1) 내가 만든 곡

        void BuildReplay()
        {
            // 맵 격자 위에 겹치는 층: 왼쪽 위가 (0,0), 아래로 -y (StarBoardView 칸 좌표와 같다)
            var grid = board.GridRect;
            pathLayer = UiFactory.Rect("SongReplay", grid);
            pathLayer.anchorMin = pathLayer.anchorMax = new Vector2(0f, 1f);
            pathLayer.pivot = new Vector2(0f, 1f);
            pathLayer.anchoredPosition = Vector2.zero;
            var glowCol = Color.Lerp(theme.ringColor, Color.white, 0.3f);
            cometHalo = UiFactory.Img("CometHalo", pathLayer, SpriteFactory.SoftCircle(), A(glowCol, 0f));
            comet = UiFactory.Img("Comet", pathLayer, SpriteFactory.Circle(), A(Color.white, 0f));
            foreach (var img in new[] { cometHalo, comet }) { img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f); }
        }

        float CellSize { get { var r = board.GridRect.rect; return puzzle.Map.Width > 0 ? r.width / puzzle.Map.Width : 60f; } }
        Vector2 CellPos(Vector2Int c) { float cs = CellSize; return new Vector2((c.x + 0.5f) * cs, -(c.y + 0.5f) * cs); }

        void StartReplay()
        {
            phase = Phase.Replay; t = 0f;
            cells.Clear(); times.Clear(); litCount = 0;
            silentReplayEnd = double.PositiveInfinity;
            foreach (var f in flares) if (f != null) Destroy(f.gameObject);
            flares.Clear(); flareAge.Clear();
            if (audioOut != null && audioOut.Ready && audioOut.SupportsReplay)
                audioOut.BeginReplay(puzzle, null, FinishReplay, SetReplayTimeline);
            else
                StartSilentReplay();
            caption.text = "내가 만든 곡  ·  Space 건너뛰기";
            if (ratingGroup != null && sky != null) { sky.ReleaseStars(ratingGroup); sky.ReleaseStars(countGroup); ratingGroup = countGroup = null; }
            SetResultVisible(false);
        }

        void SetReplayTimeline(double start, IReadOnlyList<StarAudio.ReplayNote> notes)
        {
            foreach (var note in notes)
            {
                cells.Add(note.Cell);
                times.Add(start + note.Offset);
            }
        }

        void StartSilentReplay()
        {
            double when = AudioSettings.dspTime + StarAudio.ReplayDelaySeconds;
            double beat = (audioOut != null ? audioOut.BeatSeconds : 60.0 / 110.0) / StarAudio.ReplaySpeed;
            foreach (var record in puzzle.Records)
            {
                for (int i = 0; i < record.Cells.Length; i++)
                {
                    cells.Add(puzzle.Map.CellOf(record.Cells[i]));
                    times.Add(when);
                    when += i == record.Cells.Length - 1 ? beat : beat / 4.0;
                }
            }
            silentReplayEnd = when;
        }

        void FinishReplay()
        {
            if (phase != Phase.Replay) return;
            comet.color = A(comet.color, 0f);
            cometHalo.color = A(cometHalo.color, 0f);
            phase = Phase.Result;
            t = 0f;
            caption.text = "완주";
        }

        void UpdateReplay(float dt)
        {
            // HUD 는 비키고, 배경은 살짝 어둡게. 맵은 그대로 밝게 (내 길을 본다)
            foreach (var g in hudGroups) if (g != null) g.alpha = Mathf.MoveTowards(g.alpha, 0f, dt * 3f);
            dim.color = A(theme.background, Mathf.MoveTowards(dim.color.a, 0.25f, dt));
            boardGroup.alpha = Mathf.MoveTowards(boardGroup.alpha, 1f, dt * 2f);
            boardArea.localScale = Vector3.Lerp(boardArea.localScale, Vector3.one, 1f - Mathf.Exp(-dt * 6f));
            caption.color = A(theme.textPrimary, Mathf.MoveTowards(caption.color.a, 0.6f, dt * 2f));

            double now = AudioSettings.dspTime;
            if (SkipPressed())
            {
                audioOut?.SkipReplay();
                FinishReplay();
                return;
            }
            if (now >= silentReplayEnd) { FinishReplay(); return; }
            if (times.Count == 0 || now < times[0]) return;
            // 빛: 지금 박과 다음 박 사이를 미끄러진다. 칸에 닿을 때마다 그 별이 번쩍
            int i = 0;
            while (i + 1 < times.Count && times[i + 1] <= now) i++;
            while (litCount < times.Count && times[litCount] <= now) { Flare(cells[litCount]); litCount++; }
            float cs = CellSize;
            Vector2 pos;
            if (i + 1 < times.Count)
            {
                float f = (float)((now - times[i]) / Math.Max(1e-3, times[i + 1] - times[i]));
                f = f * f * (3f - 2f * f);
                bool jump = (cells[i + 1] - cells[i]).sqrMagnitude > 2;     // 다카포처럼 멀리 뛰면 미끄러지지 않고 넘어간다
                pos = jump ? (f < 0.5f ? CellPos(cells[i]) : CellPos(cells[i + 1])) : Vector2.Lerp(CellPos(cells[i]), CellPos(cells[i + 1]), f);
            }
            else pos = CellPos(cells[cells.Count - 1]);
            comet.rectTransform.anchoredPosition = pos; cometHalo.rectTransform.anchoredPosition = pos;
            comet.rectTransform.sizeDelta = Vector2.one * cs * 0.22f;
            cometHalo.rectTransform.sizeDelta = Vector2.one * cs * 1.5f;
            float on = Mathf.Clamp01(t / 0.3f);
            comet.color = A(Color.white, 0.95f * on);
            cometHalo.color = A(cometHalo.color, 0.55f * on * theme.glowStrength);
            UpdateFlares(dt);
        }

        void Flare(Vector2Int c)
        {
            var img = UiFactory.Img("Flare", pathLayer, ModernGlow.Sparkle(), A(Color.Lerp(theme.ringColor, Color.white, 0.5f), 0.9f));
            img.rectTransform.anchorMin = img.rectTransform.anchorMax = new Vector2(0f, 1f);
            img.rectTransform.anchoredPosition = CellPos(c);
            flares.Add(img); flareAge.Add(0f);
        }

        void UpdateFlares(float dt)
        {
            float cs = CellSize;
            for (int i = flares.Count - 1; i >= 0; i--)
            {
                flareAge[i] += dt;
                float k = flareAge[i] / 0.7f;
                if (k >= 1f) { Destroy(flares[i].gameObject); flares.RemoveAt(i); flareAge.RemoveAt(i); continue; }
                flares[i].rectTransform.sizeDelta = Vector2.one * cs * Mathf.Lerp(0.6f, 1.5f, k);
                flares[i].color = A(flares[i].color, 0.9f * (1f - k));
            }
        }

        bool SkipPressed()
        {
            if (t < 0.4f) return false;
            var kb = Keyboard.current; var mouse = Mouse.current;
            return (kb != null && (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) || (mouse != null && mouse.leftButton.wasPressedThisFrame);
        }

        // ------------------------------------------------------------------ 2)·3)·4) 결과, 편지 조각, 버튼

        void BuildResult()
        {
            var dust = theme.dustColor;
            // 별점 자리: 못 얻은 별은 희미한 윤곽만 (얻은 별은 배경 별이 모여 채운다)
            ratingGhost = UiFactory.Rect("RatingGhost", layer);
            for (int k = rating; k < maxRating; k++)
                foreach (var p in ModernGlyphs.Write("*", 78f, 5f)) Dot(ratingGhost, p + new Vector2(RatingX(k), 300f), 3.2f, A(dust, 0.22f), false);

            countLabel = UiFactory.Label("CountLabel", layer, "모은 별", 22, A(theme.textPrimary, 0f), TextAnchor.MiddleCenter, FontStyle.Normal);
            countLabel.rectTransform.sizeDelta = new Vector2(300f, 34f);
            countLabel.rectTransform.anchoredPosition = new Vector2(0f, -262f);

            // 이 스테이지의 편지 조각 (선택 화면의 그 조각 모양 그대로, 작게)
            int index = Mathf.Max(0, StageSelection.CurrentIndex);
            var edges = new List<Vector2>(); var writing = new List<Vector2>();
            StageSelectView.PieceShape(index, edges, writing);
            pieceRoot = UiFactory.Rect("LetterPiece", layer);
            pieceRoot.anchoredPosition = new Vector2(0f, 40f);
            pieceRoot.localScale = Vector3.one * 0.72f;
            pieceRoot.localRotation = Quaternion.Euler(0f, 0f, -2.5f);
            var glow = UiFactory.Img("Glow", pieceRoot, SpriteFactory.SoftCircle(), A(theme.ringColor, 0.05f));
            glow.rectTransform.sizeDelta = Vector2.one * 520f;
            pieceEdges = Group(pieceRoot, "Edges"); pieceWriting = Group(pieceRoot, "Writing");
            var rnd = new System.Random(index + 3);
            foreach (var p in edges) { pieceDots.Add(Dot(pieceEdges.transform, p, 3.6f, A(dust, 0.95f), false)); pieceDelay.Add((float)rnd.NextDouble() * 0.9f); }
            foreach (var p in writing) { pieceDots.Add(Dot(pieceWriting.transform, p, 2.9f, A(dust, 0.9f), false)); pieceDelay.Add(0.4f + (float)rnd.NextDouble() * 1.0f); }

            // 버튼: 다시 듣기(악기 층 모드는 없음) · 체크포인트로 · 처음부터 · 목차로
            buttonsRoot = UiFactory.Rect("Buttons", layer);
            buttonsRoot.anchoredPosition = new Vector2(0f, -395f);
            buttonsGroup = buttonsRoot.gameObject.AddComponent<CanvasGroup>();
            bool replay = CanReplay;
            float gap = 230f, x = -gap * (replay ? 1.5f : 1f);
            if (replay) { AddButton(x, ModernGlyphs.Icon(IconKind.Play, 46f), "다시 듣기  Space", () => StartReplay()); x += gap; }
            AddButton(x, ModernGlyphs.Icon(IconKind.Undo, 46f), "체크포인트로  R", () => CheckpointClicked?.Invoke()); x += gap;
            AddButton(x, ModernGlyphs.Icon(IconKind.Restart, 46f), "처음부터  Shift+R", () => RestartClicked?.Invoke()); x += gap;
            AddButton(x, Envelope(50f), "목차로  Esc", Leave);
            SetResultVisible(false);
        }

        static float RatingX(int k) { return (k - 1) * 96f; }

        void SetResultVisible(bool on)
        {
            if (pieceRoot == null) return;
            pieceRoot.gameObject.SetActive(on);
            buttonsRoot.gameObject.SetActive(on);
            ratingGhost.gameObject.SetActive(on);
            countLabel.gameObject.SetActive(on);
            if (!on)
            {
                for (int i = 0; i < pieceDots.Count; i++) pieceDots[i].canvasRenderer.SetAlpha(0f);
                buttonsGroup.alpha = 0f;
            }
        }

        void UpdateResult(float dt)
        {
            if (t - dt <= 0f) SetResultVisible(true);
            foreach (var g in hudGroups) if (g != null) g.alpha = Mathf.MoveTowards(g.alpha, 0f, dt * 3f);
            // 맵은 뒤로 물러나 어두워진다
            boardGroup.alpha = Mathf.MoveTowards(boardGroup.alpha, 0f, dt * 1.6f);   // 결과가 또렷하게 보이도록 맵은 사라진다 (내 길은 다시 듣기로 본다)
            boardArea.localScale = Vector3.Lerp(boardArea.localScale, Vector3.one * 0.96f, 1f - Mathf.Exp(-dt * 3f));
            dim.color = A(theme.background, Mathf.MoveTowards(dim.color.a, 0.35f, dt));
            caption.color = A(theme.textPrimary, 0.45f);

            // 배경 별이 모여 별점, 이어서 모은 별 수
            if (ratingGroup == null && t > 0.25f && sky != null && rating > 0)
            {
                var pts = new List<Vector2>();
                for (int k = 0; k < rating; k++) foreach (var p in ModernGlyphs.Write("*", 78f, 3.4f)) pts.Add(p + new Vector2(RatingX(k), 0f));
                ratingGroup = sky.GatherStars(pts, new Vector2(0f, 300f), -1f);
            }
            if (countGroup == null && t > 0.6f && sky != null)
                countGroup = sky.GatherStars(ModernGlyphs.Write(stars + "/" + total, 54f, 3.2f), new Vector2(0f, -205f), -1f);
            countLabel.color = A(theme.textPrimary, 0.5f * Mathf.Clamp01((t - 1.0f) / 0.6f));

            // 편지 조각: 별가루가 하나씩 켜지며 나타나고 밝아진다
            if (t - dt < 0.9f && t >= 0.9f) MenuAudio.PageSound(0.6f);   // 편지 조각이 나타나는 순간: 종이 넘김 60%
            float pt = t - 0.9f;
            for (int i = 0; i < pieceDots.Count; i++)
                pieceDots[i].canvasRenderer.SetAlpha(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((pt - pieceDelay[i]) / 0.5f)));
            float breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 1.6f);
            pieceEdges.alpha = 0.8f + 0.2f * breathe;
            pieceWriting.alpha = 0.6f + 0.15f * breathe;

            // 팀원의 단서 문서 화면 (있을 때만), 다 읽으면 버튼
            if (!docsAsked && t > 2.6f)
            {
                docsAsked = true;
                if (ShowDocuments != null) { phase = Phase.Documents; ShowDocuments(Mathf.Max(0, StageSelection.CurrentIndex), () => { docsDone = true; phase = Phase.Result; }); return; }
                docsDone = true;
            }
            if (docsDone) buttonsGroup.alpha = Mathf.MoveTowards(buttonsGroup.alpha, 1f, dt * 2f);
            UpdateButtons(dt, docsDone);
        }

        // ------------------------------------------------------------------ 버튼

        void AddButton(float x, List<Vector2> icon, string label, Action act)
        {
            var b = new Btn { act = act };
            b.rt = UiFactory.Rect("Button", buttonsRoot);
            b.rt.anchoredPosition = new Vector2(x, 0f);
            b.rt.sizeDelta = new Vector2(190f, 140f);
            b.icon = Group(b.rt, "Icon");
            foreach (var p in icon) Dot(b.icon.transform, p + new Vector2(0f, 18f), 3.2f, A(theme.dustColor, 1f), true);
            b.label = UiFactory.Label("Label", b.rt, label, 20, A(theme.textPrimary, 0.55f), TextAnchor.MiddleCenter, FontStyle.Normal);
            b.label.rectTransform.sizeDelta = new Vector2(220f, 30f);
            b.label.rectTransform.anchoredPosition = new Vector2(0f, -42f);
            buttons.Add(b);
        }

        void UpdateButtons(float dt, bool active)
        {
            var mouse = Mouse.current; var kb = Keyboard.current;
            for (int i = 0; i < buttons.Count; i++)
            {
                var b = buttons[i];
                bool over = active && mouse != null && RectTransformUtility.RectangleContainsScreenPoint(b.rt, mouse.position.ReadValue(), null);
                b.hover = Mathf.MoveTowards(b.hover, over ? 1f : 0f, dt * 6f);
                b.icon.alpha = 0.55f + 0.45f * b.hover;
                b.rt.localScale = Vector3.one * (1f + 0.06f * b.hover);
                b.label.color = A(theme.textPrimary, 0.5f + 0.4f * b.hover);
                if (over && mouse.leftButton.wasPressedThisFrame) { MenuAudio.Click(); b.act(); return; }
            }
            if (!active || kb == null) return;
            if (kb.spaceKey.wasPressedThisFrame && CanReplay) StartReplay();
            else if (kb.escapeKey.wasPressedThisFrame) Leave();
            // R(체크포인트로)과 Shift+R(처음부터)은 StarController 가 이미 받는다
        }

        static List<Vector2> Envelope(float size)
        {
            var pts = new List<Vector2>();
            float w = size * 0.5f, h = size * 0.34f;
            Vector2[] rect = { new Vector2(-w, -h), new Vector2(w, -h), new Vector2(w, h), new Vector2(-w, h), new Vector2(-w, -h) };
            Vector2[] flap = { new Vector2(-w, h), new Vector2(0f, -h * 0.15f), new Vector2(w, h) };
            foreach (var poly in new[] { rect, flap })
                for (int i = 0; i + 1 < poly.Length; i++)
                {
                    float len = Vector2.Distance(poly[i], poly[i + 1]);
                    int n = Mathf.Max(1, Mathf.RoundToInt(len / 4f));
                    for (int k = 0; k < n; k++) pts.Add(Vector2.Lerp(poly[i], poly[i + 1], k / (float)n));
                }
            return pts;
        }

        // ------------------------------------------------------------------ 목차로: 들어올 때의 워프를 거꾸로

        float leaveT;

        /// <summary>목차(스테이지 선택 화면)로 돌아간다</summary>
        public void Leave()
        {
            if (phase == Phase.Leaving) return;
            phase = Phase.Leaving; leaveT = 0f;
            if (sky != null) { sky.ReleaseStars(ratingGroup); sky.ReleaseStars(countGroup); ratingGroup = countGroup = null; }
            StageSelection.ReturningFrom = Mathf.Max(0, StageSelection.CurrentIndex);
            StageSelection.CurrentIndex = -1;
            WarpStreaks.Begin(Vector2.zero, StageSelection.SelectScene, theme, true);
        }

        void UpdateLeave(float dt)
        {
            leaveT += dt;
            float k = Mathf.Clamp01(leaveT / 1.3f);
            float ease = k * k;
            // 맵과 조각이 가운데로 작아지며 별줄 속으로
            boardArea.localScale = Vector3.one * Mathf.Lerp(0.96f, 0.4f, ease);
            boardGroup.alpha = Mathf.MoveTowards(boardGroup.alpha, 0f, dt * 2f);
            if (pieceRoot != null) { pieceRoot.localScale = Vector3.one * Mathf.Lerp(0.72f, 0.2f, ease); pieceRoot.gameObject.SetActive(true); }
            if (pieceEdges != null) { pieceEdges.alpha *= 1f - k; pieceWriting.alpha *= 1f - k; }
            if (buttonsGroup != null) buttonsGroup.alpha = Mathf.MoveTowards(buttonsGroup.alpha, 0f, dt * 4f);
            if (caption != null) caption.color = A(caption.color, Mathf.MoveTowards(caption.color.a, 0f, dt * 3f));
            if (countLabel != null) countLabel.color = A(countLabel.color, Mathf.MoveTowards(countLabel.color.a, 0f, dt * 3f));
            if (ratingGhost != null) ratingGhost.gameObject.SetActive(k < 0.3f);
        }

        // ------------------------------------------------------------------ 매 프레임

        void Update()
        {
            if (phase == Phase.Off) return;
            float dt = Time.deltaTime;
            t += dt;
            switch (phase)
            {
                case Phase.Replay: UpdateReplay(dt); break;
                case Phase.Result: UpdateResult(dt); break;
                case Phase.Documents: break;
                case Phase.Leaving: UpdateLeave(dt); break;
            }
        }

        // ------------------------------------------------------------------ 도구

        CanvasGroup Group(Transform parent, string name)
        {
            var rt = UiFactory.Rect(name, parent);
            var g = rt.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false; g.blocksRaycasts = false;
            return g;
        }

        Image Dot(Transform parent, Vector2 pos, float size, Color c, bool halo)
        {
            if (halo)
            {
                var h = UiFactory.Img("H", parent, SpriteFactory.SoftCircle(), A(c, c.a * 0.3f));
                h.rectTransform.sizeDelta = Vector2.one * size * 3.4f;
                h.rectTransform.anchoredPosition = pos;
            }
            var d = UiFactory.Img("D", parent, SpriteFactory.Circle(), c);
            d.rectTransform.sizeDelta = Vector2.one * size;
            d.rectTransform.anchoredPosition = pos;
            return d;
        }
    }
}
