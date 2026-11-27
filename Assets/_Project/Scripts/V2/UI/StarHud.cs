using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 프로토타입 v2 상단 HUD (기존 HudView와 별개).
    /// [스테이지 이름 + 제목] ...... [완주하기] [되돌리기] [처음부터]  [별 n / 전체]  [남은 이동]
    /// 그 아래 줄: 왼쪽 테스트 정보, 가운데 상황 안내 (실패, 막힘, 나들이, 조준 안내)
    /// </summary>
    public sealed class StarHud
    {
        public event Action UndoClicked;
        public event Action ResetClicked;
        public event Action FinishClicked;

        const float BarHeight = 112f, SideMargin = 64f, TopMargin = 40f;

        StageTheme theme;
        Text stars, moves, message, testInfo, finishLabel;
        GameObject finishButton;
        Image finishFill;
        bool finishHighlight;
        ModernHud modern;   // 모던 UI 테마: 상단 바 대신 숨김 HUD (Tab, 별이 만드는 글씨, 박 테두리)

        public static StarHud Build(RectTransform root, StarStage stage, StageTheme theme, RectTransform boardGrid = null)
        {
            var hud = new StarHud { theme = theme };
            if (theme.modernUi) hud.CreateModern(root, boardGrid);
            else hud.Create(root, stage);
            return hud;
        }

        // 모던 UI: 제목·별·남은 이동·버튼 줄을 만들지 않는다. 남은 이동은 맵 테두리, 별 개수는 별이 만드는 글씨,
        // 되돌리기·처음부터·완주는 Tab을 누르면 모이는 아이콘(Z / R / Space)이 맡는다. 안내 줄만 남긴다.
        void CreateModern(RectTransform root, RectTransform boardGrid)
        {
            modern = ModernHud.Create(root, theme, () => UndoClicked?.Invoke(), () => ResetClicked?.Invoke(), () => FinishClicked?.Invoke(), boardGrid);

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
            IconButton(bar, "ResetButton", x, IconKind.Restart, () => ResetClicked?.Invoke());
            x -= BarHeight + 20f;
            IconButton(bar, "UndoButton", x, IconKind.Undo, () => UndoClicked?.Invoke());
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
            else if (status == PlayStatus.Failed) { text = "더 갈 수 없습니다. 별이 " + p.Map.Settings.minStarsToFinish + "개 필요해요  ·  Z 되돌리기 · R 처음부터"; color = theme.failColor; }
            else if (status == PlayStatus.Blocked) { text = "더 갈 수 없습니다. 완주하기를 눌러 주세요 (Enter)"; color = StarVisuals.StarColor; }
            else if (p.InExcursion) { text = "도돌이표 나들이: 남은 행동 " + p.ExcursionLeft + "  ·  5 또는 슬롯 클릭으로 복귀"; color = StarVisuals.ReturnPoint; }
            else text = "";
            message.text = text; message.color = color;
        }

        void RenderModern(StarPuzzle p, AimState aim)
        {
            modern.SetItems(p.Stars, p.StarsTotal);
            modern.SetBeats(p.BudgetUsed, p.Map.Budget);

            var status = p.Status;
            string text; Color color = theme.textPrimary;
            if (aim != null && aim.Active) { text = aim.Hint(); color = StarVisuals.AimTarget; }
            else if (status == PlayStatus.Failed) { text = "더 갈 수 없습니다. 별이 " + p.Map.Settings.minStarsToFinish + "개 필요해요  ·  Z 되돌리기 · R 처음부터"; color = theme.failColor; }
            else if (status == PlayStatus.Blocked) { text = "더 갈 수 없습니다. 완주하기를 눌러 주세요 (Enter)"; color = StarVisuals.StarColor; }
            else if (p.InExcursion) { text = "도돌이표 나들이: 남은 행동 " + p.ExcursionLeft + "  ·  5 또는 슬롯 클릭으로 복귀"; color = StarVisuals.ReturnPoint; }
            else if (p.CanFinish) { text = "완주하기 (Enter)"; color = theme.textMuted; }
            else text = "";
            message.text = text; message.color = color;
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
