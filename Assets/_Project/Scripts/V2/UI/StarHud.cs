using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 상단 HUD (기존 HudView와 별개).
    /// [스테이지 이름 + 제목] ...... [완주하기] [체크포인트로(R)] [처음부터(Shift+R)]  [별 n / 전체]  [남은 이동]
    /// 그 아래 줄: 왼쪽 테스트 정보, 가운데 상황 안내 (실패, 막힘, 나들이, 조준 안내)
    /// </summary>
    public sealed class StarHud
    {
        /// <summary>체크포인트로 돌아가기 (R)</summary>
        public event Action CheckpointClicked;
        /// <summary>처음부터 다시 하기 (Shift+R)</summary>
        public event Action RestartClicked;
        public event Action FinishClicked;

        const float BarHeight = 112f, SideMargin = 64f, TopMargin = 40f;

        StageTheme theme;
        StarStage stage;
        Text stars, moves, message, testInfo, finishLabel;
        Text routeSoundHint;
        GameObject finishButton;
        Image finishFill;
        bool finishHighlight;
        ModernHud modern;   // 모던 UI 테마: 상단 바 대신 숨김 HUD (Tab, 별이 만드는 글씨, 박 테두리)
        FailedNotice failedNotice;      // "Failed / Press R" (예시: 1스테이지만. 나머지는 한글 안내 줄)
        bool UsesFailedNotice { get { return stage.name == "BrainStage01"; } }
        /// <summary>모던 UI 의 숨김 HUD (없으면 null)</summary>
        public ModernHud Modern { get { return modern; } }

        public static StarHud Build(RectTransform root, StarStage stage, StageTheme theme, RectTransform boardGrid = null)
        {
            var hud = new StarHud { theme = theme, stage = stage };
            if (theme.modernUi) hud.CreateModern(root, boardGrid);
            else hud.Create(root, stage);
            if (!StageProgress.RouteSoundHintSeen && !stage.isItemLesson &&
                stage.musicMode == StageMusicMode.Fragments && stage.HasAnswerRoute &&
                stage.fragmentSong != null && stage.fragmentSong.IsPlayable && stage.fragmentSong.offRoute?.enabled == true)
            {
                hud.routeSoundHint = UiFactory.Label("RouteSoundHint", hud.message.transform,
                    "멜로디가 먹먹해지거나 ‘띵’ 소리가 나면 잘못 가고 있는 거예요.",
                    28, theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
                var line = hud.routeSoundHint.rectTransform;
                line.anchorMin = new Vector2(0f, 0f);
                line.anchorMax = new Vector2(1f, 0f);
                line.pivot = new Vector2(0.5f, 1f);
                line.sizeDelta = new Vector2(0f, 38f);
                line.anchoredPosition = Vector2.zero;
                StageProgress.RouteSoundHintSeen = true;
            }
            return hud;
        }

        internal static GameObject CreateLessonIntro(RectTransform root, StarStage stage, Action begin, out Action advance)
        {
            var theme = stage.theme;
            var dim = UiFactory.Img("LessonIntro", root, null, theme.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            var card = UiFactory.Img("LessonCard", dim.transform, SpriteFactory.RoundedRect(36), theme.resultCard, Image.Type.Sliced);
            card.rectTransform.anchorMin = new Vector2(0.08f, 0.5f);
            card.rectTransform.anchorMax = new Vector2(0.92f, 0.5f);
            card.rectTransform.sizeDelta = new Vector2(0f, 520f);
            Text Line(string name, int size, float y, float height, Color color, FontStyle style)
            {
                var label = UiFactory.Label(name, card.transform, "", size, color, TextAnchor.MiddleCenter, style);
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                label.rectTransform.anchorMin = new Vector2(0f, 0.5f);
                label.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                label.rectTransform.sizeDelta = new Vector2(-72f, height);
                label.rectTransform.anchoredPosition = new Vector2(0f, y);
                return label;
            }

            Image LessonButton(string name, float width, float x, Color fill, Color ink, out Text caption)
            {
                var button = UiFactory.Img(name, card.transform, SpriteFactory.RoundedRect(24), fill, Image.Type.Sliced);
                button.rectTransform.sizeDelta = new Vector2(width, 72f);
                button.rectTransform.anchoredPosition = new Vector2(x, -185f);
                button.raycastTarget = true;
                caption = UiFactory.Label("Label", button.transform, "", 30, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
                UiFactory.Stretch(caption.rectTransform);
                return button;
            }

            var title = Line("Title", 52, 173f, 74f, theme.textPrimary, FontStyle.Bold);
            var detail = Line("Detail", 32, 66f, 120f, theme.textPrimary, FontStyle.Normal);
            var instruction = Line("Instruction", 28, -65f, 118f, theme.textMuted, FontStyle.Normal);
            var nextButton = LessonButton("LessonNext", 340f, 0f, theme.playFill, theme.playIcon, out var next);
            var backButton = LessonButton("LessonBack", 172f, -280f, theme.buttonFill, theme.textPrimary, out var back);
            back.text = "이전";
            bool hasMeaning = !string.IsNullOrWhiteSpace(stage.lessonMeaning);
            bool practice = false;
            int advancedFrame = -1;

            void ShowPage(bool showPractice)
            {
                practice = showPractice;
                title.text = practice ? stage.title + " 연습" : stage.title;
                detail.text = practice ? stage.lessonEffect : stage.lessonTerm;
                instruction.text = practice
                    ? (string.IsNullOrEmpty(stage.lessonGoal) ? stage.playHint : stage.lessonGoal)
                    : stage.lessonMeaning;
                next.text = practice ? "연습 시작 (Enter)" : "다음 (Enter)";
                backButton.gameObject.SetActive(practice && hasMeaning);
            }

            void Advance()
            {
                if (advancedFrame == Time.frameCount) return;
                advancedFrame = Time.frameCount;
                if (practice) begin();
                else ShowPage(true);
            }

            AddButton(nextButton.gameObject, nextButton, Advance);
            AddButton(backButton.gameObject, backButton, () => ShowPage(false));
            ShowPage(!hasMeaning);
            advance = Advance;
            return dim.gameObject;
        }

        // 모던 UI: 제목·별·남은 이동·버튼 줄을 만들지 않는다. 남은 박은 맵 테두리와 우측 상단 숫자, 별 개수는 별이 만드는 글씨,
        // 처음부터·체크포인트로·완주는 Tab을 누르면 모이는 아이콘(Shift+R / R / Space)이 맡는다. 안내 줄만 남긴다.
        void CreateModern(RectTransform root, RectTransform boardGrid)
        {
            modern = ModernHud.Create(root, theme, () => RestartClicked?.Invoke(), () => CheckpointClicked?.Invoke(), () => FinishClicked?.Invoke(), boardGrid);

            moves = UiFactory.Label("RemainingBeats", boardGrid != null ? boardGrid : root, "", 36,
                theme.textPrimary, TextAnchor.MiddleRight, FontStyle.Bold);
            if (boardGrid != null)
                Place(moves.rectTransform, Vector2.one, Vector2.right, new Vector2(360f, 54f),
                    new Vector2(ModernLayout.RingGap, ModernLayout.RingGap + 8f));
            else
                Place(moves.rectTransform, Vector2.one, Vector2.one, new Vector2(360f, 54f),
                    new Vector2(-SideMargin, -TopMargin));

            testInfo = UiFactory.Label("TestInfo", root, "", 20, theme.textMuted, TextAnchor.MiddleLeft);
            Place(testInfo.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1300f, 28f), new Vector2(SideMargin, -TopMargin), new Vector2(0f, 1f));
            testInfo.gameObject.SetActive(false);   // 시험용 안내(팩·악기·시드)는 플레이 화면에서 숨긴다. F5~F12 기능은 그대로 동작

            message = UiFactory.Label("Message", root, "", 28, theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            message.rectTransform.anchorMin = new Vector2(0f, 1f); message.rectTransform.anchorMax = new Vector2(1f, 1f);
            message.rectTransform.pivot = new Vector2(0.5f, 1f);
            message.rectTransform.sizeDelta = new Vector2(-SideMargin * 2f, 36f);
            message.rectTransform.anchoredPosition = new Vector2(0f, -TopMargin - 60f);
        }

        void Create(RectTransform root, StarStage stage)
        {
            var bar = UiFactory.Rect("TopBar", root);
            bar.anchorMin = new Vector2(0f, 1f); bar.anchorMax = new Vector2(1f, 1f); bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(-SideMargin * 2f, BarHeight);
            bar.anchoredPosition = new Vector2(0f, -TopMargin);

            var label = UiFactory.Label("StageLabel", bar, stage.stageLabel, 26, theme.textMuted, TextAnchor.UpperLeft);
            Place(label.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(700f, 36f), Vector2.zero);
            var title = UiFactory.Label("Title", bar, stage.title, 56, theme.textPrimary, TextAnchor.LowerLeft, FontStyle.Bold);
            Place(title.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(700f, 76f), Vector2.zero);

            moves = UiFactory.Label("Moves", bar, "", 36, theme.textMuted, TextAnchor.MiddleRight);
            Place(moves.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(300f, BarHeight), Vector2.zero);
            stars = UiFactory.Label("Stars", bar, "", 40, StarVisuals.StarColor, TextAnchor.MiddleRight, FontStyle.Bold);
            Place(stars.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(220f, BarHeight), new Vector2(-320f, 0f));

            float x = -(320f + 220f + 24f);
            IconButton(bar, "RestartButton", x, IconKind.Restart, () => RestartClicked?.Invoke());
            x -= BarHeight + 20f;
            IconButton(bar, "CheckpointButton", x, IconKind.Undo, () => CheckpointClicked?.Invoke());
            x -= BarHeight + 24f;
            finishButton = TextButton(bar, "FinishButton", x, 300f, "완주하기 (Enter)", out finishFill, out finishLabel, () => FinishClicked?.Invoke());

            testInfo = UiFactory.Label("TestInfo", root, "", 20, theme.textMuted, TextAnchor.MiddleLeft);
            Place(testInfo.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(1300f, 28f), new Vector2(SideMargin, -TopMargin - BarHeight - 6f), new Vector2(0f, 1f));

            message = UiFactory.Label("Message", root, "", 28, theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            message.rectTransform.anchorMin = new Vector2(0f, 1f); message.rectTransform.anchorMax = new Vector2(1f, 1f);
            message.rectTransform.pivot = new Vector2(0.5f, 1f);
            message.rectTransform.sizeDelta = new Vector2(-SideMargin * 2f, 36f);
            message.rectTransform.anchoredPosition = new Vector2(0f, -TopMargin - BarHeight - 36f);
        }

        static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 size, Vector2 pos, Vector2? pivotOverride = null)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivotOverride ?? pivot;
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
        }

        void IconButton(RectTransform parent, string name, float x, IconKind icon, Action onClick)
        {
            var rt = UiFactory.Rect(name, parent);
            Place(rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(BarHeight, BarHeight), new Vector2(x, 0f));
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.RoundedRect(28); bg.type = Image.Type.Sliced; bg.color = theme.buttonFill;
            var border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(28, 3), theme.buttonBorder, Image.Type.Sliced);
            UiFactory.Stretch(border.rectTransform);
            var img = UiFactory.Img("Icon", rt, SpriteFactory.Icon(icon), theme.buttonIcon);
            img.rectTransform.sizeDelta = new Vector2(60f, 60f);
            AddButton(rt.gameObject, bg, onClick);
        }

        GameObject TextButton(RectTransform parent, string name, float x, float width, string text, out Image bg, out Text label, Action onClick)
        {
            var rt = UiFactory.Rect(name, parent);
            Place(rt, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(width, BarHeight * 0.8f), new Vector2(x, 0f));
            bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.RoundedRect(28); bg.type = Image.Type.Sliced; bg.color = theme.playFill;
            label = UiFactory.Label("Label", rt, text, 30, theme.playIcon, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(label.rectTransform);
            AddButton(rt.gameObject, bg, onClick);
            return rt.gameObject;
        }

        static void AddButton(GameObject go, Image target, Action onClick)
        {
            var button = go.AddComponent<Button>();
            button.targetGraphic = target;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // 방향키가 버튼 선택을 옮기지 않게
            var colors = button.colors;
            colors.normalColor = colors.highlightedColor = colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
        }

        // ---------------- 갱신 ----------------

        public void Render(StarPuzzle p, AimState aim)
        {
            if (routeSoundHint != null && p.Records.Count > 0)
            {
                routeSoundHint.gameObject.SetActive(false);
                routeSoundHint = null;
            }
            if (modern != null) { RenderModern(p, aim); return; }
            stars.text = "★ " + p.Stars + " / " + p.StarsTotal;
            string big = ColorUtility.ToHtmlStringRGB(theme.PathColor(p.BudgetUsed / (float)Mathf.Max(1, p.Map.Budget)));
            string small = ColorUtility.ToHtmlStringRGB(theme.textMuted);
            moves.text = "<size=26><color=#" + small + ">남은 이동 </color></size><size=72><color=#" + big + ">" + p.BudgetLeft +
                "</color></size><size=30><color=#" + small + "> / " + p.Map.Budget + "</color></size>";

            var status = p.Status;
            finishButton.SetActive(p.CanFinish);
            finishHighlight = status == PlayStatus.Blocked;
            finishLabel.text = finishHighlight ? "완주하기! (Enter)" : "완주하기 (Enter)";

            string text; Color color = theme.textPrimary;
            if (aim != null && aim.Active) { text = aim.Hint(); color = StarVisuals.AimTarget; }
            else if (status == PlayStatus.Failed) { text = "더 갈 수 없습니다. 별이 " + p.Map.Settings.minStarsToFinish + "개 필요해요  ·  R 체크포인트로 · Shift+R 처음부터"; color = theme.failColor; }
            else if (status == PlayStatus.Blocked) { text = "더 갈 수 없습니다. 완주하기를 눌러 주세요 (Enter)"; color = StarVisuals.StarColor; }
            else if (p.InExcursion) { text = RepeatHint(p); color = StarVisuals.ReturnPoint; }
            else text = Guidance(p);
            message.text = text; message.color = color;
        }

        bool handoff;

        /// <summary>튜토리얼에서 본 스테이지로 넘어갈 때: 남은 박 표시(테두리와 숫자)와 안내 글씨를 없앤다. 이후 화면 갱신은 멈춘다.</summary>
        public void HideForHandoff()
        {
            handoff = true;
            if (modern != null) modern.HideForHandoff();
            if (moves != null) moves.gameObject.SetActive(false);
            if (message != null) message.text = "";
        }

        void RenderModern(StarPuzzle p, AimState aim)
        {
            if (handoff) return;
            modern.SetItems(p.Stars, p.StarsTotal);
            moves.text = $"{p.BudgetLeft} / {p.Map.Budget}";
            modern.SetBeats(p.BudgetUsed, p.Map.Budget);

            var status = p.Status;
            bool notice = UsesFailedNotice && status == PlayStatus.Failed;
            if (notice && failedNotice == null) failedNotice = FailedNotice.Create((RectTransform)message.transform.parent);
            if (failedNotice != null) failedNotice.gameObject.SetActive(notice);
            string text; Color color = theme.textPrimary;
            if (aim != null && aim.Active) { text = aim.Hint(); color = StarVisuals.AimTarget; }
            else if (notice) text = "";
            else if (status == PlayStatus.Failed) { text = "더 갈 수 없습니다. 별이 " + p.Map.Settings.minStarsToFinish + "개 필요해요  ·  R 체크포인트로 · Shift+R 처음부터"; color = theme.failColor; }
            else if (status == PlayStatus.Blocked) { text = "더 갈 수 없습니다. 완주하기를 눌러 주세요 (Enter)"; color = StarVisuals.StarColor; }
            else if (p.InExcursion) { text = RepeatHint(p); color = StarVisuals.ReturnPoint; }
            else if (p.CanFinish) { text = "완주하기 (Enter)"; color = theme.textMuted; }
            else text = theme.cleanSpace && !stage.isItemLesson ? "" : Guidance(p);   // 깔끔한 우주: 본 스테이지의 상단 안내 문구는 뺀다
            message.text = text; message.color = color;
        }

        static string RepeatHint(StarPuzzle puzzle)
        {
            int key = InventoryBar.KeyFor(ItemKind.Repeat);
            return puzzle.CanCancelRepeat
                ? $"도돌이표 복귀점을 정했어요. 이동 전에는 {key} 또는 슬롯 클릭으로 취소할 수 있어요."
                : $"도돌이표 나들이: 남은 행동 {puzzle.ExcursionLeft}  ·  {key} 또는 슬롯 클릭으로 복귀";
        }

        string Guidance(StarPuzzle puzzle)
        {
            if (!stage.isItemLesson) return puzzle.BudgetUsed == 0 ? stage.startHint ?? "" : "";
            if (puzzle.Count(stage.lessonItem) > 0) return stage.heldHint;
            var action = StarRules.ActionOf(stage.lessonItem);
            foreach (var record in puzzle.Records)
                if (record.Kind == action) return stage.usedHint;
            return stage.playHint;
        }

        public void SetTestInfo(string text) { testInfo.text = text ?? ""; }

        /// <summary>완주하기 버튼 깜빡임 (막혔을 때 강조)</summary>
        public void Tick()
        {
            if (finishFill == null) return;
            float k = finishHighlight ? 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f) : 0f;
            finishFill.color = Color.Lerp(theme.playFill, Color.white, k * 0.45f);
        }
    }
}
