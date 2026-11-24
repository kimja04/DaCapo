using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 완주 결과 화면 (docs/prototype-v2.md 7장): 얻은 별 개수, 별점(★ 1~3), 재생 진행 표시(6단계), 되돌리기·다시 하기.
    /// </summary>
    public sealed class StarResultPanel
    {
        public event Action UndoClicked;
        public event Action RetryClicked;

        StageTheme theme;
        GameObject root;
        Text title, starsText, rating, progress;

        public bool IsVisible { get { return root != null && root.activeSelf; } }

        public static StarResultPanel Build(RectTransform canvasRoot, StageTheme theme, Action returnToMap = null, Action startStage = null)
        {
            var panel = new StarResultPanel { theme = theme };
            panel.Create(canvasRoot, returnToMap, startStage);
            return panel;
        }

        void Create(RectTransform canvasRoot, Action returnToMap, Action startStage)
        {
            var dim = UiFactory.Img("ResultDim", canvasRoot, null, theme.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true; // 뒤의 보드 클릭을 막는다
            root = dim.gameObject;

            var card = UiFactory.Img("Card", dim.rectTransform, SpriteFactory.RoundedRect(36), theme.resultCard, Image.Type.Sliced);
            card.rectTransform.sizeDelta = new Vector2(760f, startStage == null ? 520f : 710f);
            var border = UiFactory.Img("Border", card.rectTransform, SpriteFactory.RoundedOutline(36, 4), theme.resultBorder, Image.Type.Sliced);
            UiFactory.Stretch(border.rectTransform);

            title = Line(card.rectTransform, "Title", "완주!", 64, theme.textPrimary, 170f, FontStyle.Bold);
            starsText = Line(card.rectTransform, "Stars", "", 36, theme.textMuted, 90f, FontStyle.Normal);
            rating = Line(card.rectTransform, "Rating", "", 84, theme.starOn, 0f, FontStyle.Bold);
            progress = Line(card.rectTransform, "Progress", "", 24, theme.textMuted, -80f, FontStyle.Normal);

            float width = returnToMap == null ? 300f : 220f;
            float undoX = returnToMap == null ? -170f : -236f;
            float retryX = returnToMap == null ? 170f : 0f;
            Button(card.rectTransform, "UndoButton", "되돌리기 (Z)", new Vector2(undoX, -180f), width, theme.buttonFill, theme.textPrimary, () => UndoClicked?.Invoke());
            Button(card.rectTransform, "RetryButton", "다시 하기 (R)", new Vector2(retryX, -180f), width, theme.playFill, theme.playIcon, () => RetryClicked?.Invoke());
            if (returnToMap != null)
                Button(card.rectTransform, "MapSelectButton", "맵 선택", new Vector2(236f, -180f), width, theme.buttonFill, theme.textPrimary, returnToMap);
            if (startStage != null)
                Button(card.rectTransform, "StartStage", "본 스테이지 시작", new Vector2(0f, -280f), 380f, theme.playFill, theme.playIcon, startStage);
            root.SetActive(false);
        }

        static Text Line(RectTransform parent, string name, string text, int size, Color color, float y, FontStyle style)
        {
            var t = UiFactory.Label(name, parent, text, size, color, TextAnchor.MiddleCenter, style);
            t.rectTransform.sizeDelta = new Vector2(700f, size + 20f);
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
            return t;
        }

        void Button(RectTransform parent, string name, string text, Vector2 pos, float width, Color fill, Color textColor, Action onClick)
        {
            var bg = UiFactory.Img(name, parent, SpriteFactory.RoundedRect(26), fill, Image.Type.Sliced);
            bg.raycastTarget = true;
            bg.rectTransform.sizeDelta = new Vector2(width, 84f);
            bg.rectTransform.anchoredPosition = pos;
            var label = UiFactory.Label("Label", bg.rectTransform, text, 30, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(label.rectTransform);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
        }

        public void Show(int stars, int total, int ratingStars, int maxRating)
        {
            title.text = "완주!";
            starsText.text = "별 " + stars + " / " + total;
            string on = ColorUtility.ToHtmlStringRGB(theme.starOn), off = ColorUtility.ToHtmlStringRGB(theme.starOff);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < maxRating; i++) sb.Append("<color=#").Append(i < ratingStars ? on : off).Append(">★</color>");
            rating.text = sb.ToString();
            progress.text = "";
            root.SetActive(true);
        }

        /// <summary>재생 진행 표시 (6단계)</summary>
        public void SetProgress(string text) { if (progress != null) progress.text = text ?? ""; }

        public void Hide() { if (root != null) root.SetActive(false); }
    }
}
