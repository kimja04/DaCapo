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
        /// <summary>"목차로" 버튼 (스테이지 선택 화면에서 들어왔을 때만 보인다)</summary>
        public event Action MenuClicked;
        /// <summary>결과가 뜰 때 (별점). 스테이지를 깼다고 기록할 때 쓴다</summary>
        public event Action<int> Shown;
        RectTransform cardRt;

        StageTheme theme;
        GameObject root;
        Text title, starsText, rating, progress;

        /// <summary>모던 UI 완료 화면. 있으면 결과를 이 화면이 대신 보여 준다</summary>
        public StageCompleteView Modern;

        public bool IsVisible { get { return Modern != null ? Modern.IsVisible : root != null && root.activeSelf; } }

        /// <summary>다른 화면(모던 완료 화면)의 버튼이 "다시 하기"를 부를 때</summary>
        public void RaiseRetry() { RetryClicked?.Invoke(); }

        public static StarResultPanel Build(RectTransform canvasRoot, StageTheme theme)
        {
            var panel = new StarResultPanel { theme = theme };
            panel.Create(canvasRoot);
            return panel;
        }

        void Create(RectTransform canvasRoot)
        {
            var dim = UiFactory.Img("ResultDim", canvasRoot, null, theme.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true; // 뒤의 보드 클릭을 막는다
            root = dim.gameObject;

            var card = UiFactory.Img("Card", dim.rectTransform, SpriteFactory.RoundedRect(36), theme.resultCard, Image.Type.Sliced);
            card.rectTransform.sizeDelta = new Vector2(760f, 520f);
            var border = UiFactory.Img("Border", card.rectTransform, SpriteFactory.RoundedOutline(36, 4), theme.resultBorder, Image.Type.Sliced);
            UiFactory.Stretch(border.rectTransform);

            title = Line(card.rectTransform, "Title", "완주!", 64, theme.textPrimary, 170f, FontStyle.Bold);
            starsText = Line(card.rectTransform, "Stars", "", 36, theme.textMuted, 90f, FontStyle.Normal);
            rating = Line(card.rectTransform, "Rating", "", 84, theme.starOn, 0f, FontStyle.Bold);
            progress = Line(card.rectTransform, "Progress", "", 24, theme.textMuted, -80f, FontStyle.Normal);

            cardRt = card.rectTransform;
            Button(card.rectTransform, "UndoButton", "되돌리기 (Z)", new Vector2(-170f, -180f), theme.buttonFill, theme.textPrimary, () => UndoClicked?.Invoke());
            Button(card.rectTransform, "RetryButton", "다시 하기 (R)", new Vector2(170f, -180f), theme.playFill, theme.playIcon, () => RetryClicked?.Invoke());
            root.SetActive(false);
        }

        static Text Line(RectTransform parent, string name, string text, int size, Color color, float y, FontStyle style)
        {
            var t = UiFactory.Label(name, parent, text, size, color, TextAnchor.MiddleCenter, style);
            t.rectTransform.sizeDelta = new Vector2(700f, size + 20f);
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
            return t;
        }

        void Button(RectTransform parent, string name, string text, Vector2 pos, Color fill, Color textColor, Action onClick)
        {
            var bg = UiFactory.Img(name, parent, SpriteFactory.RoundedRect(26), fill, Image.Type.Sliced);
            bg.raycastTarget = true;
            bg.rectTransform.sizeDelta = new Vector2(300f, 84f);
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
            if (Modern != null) { Modern.Show(stars, total, ratingStars, maxRating); Shown?.Invoke(ratingStars); return; }
            title.text = "완주!";
            starsText.text = "별 " + stars + " / " + total;
            string on = ColorUtility.ToHtmlStringRGB(theme.starOn), off = ColorUtility.ToHtmlStringRGB(theme.starOff);
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < maxRating; i++) sb.Append("<color=#").Append(i < ratingStars ? on : off).Append(">★</color>");
            rating.text = sb.ToString();
            progress.text = "경로 재생은 6단계에서 추가됩니다";
            root.SetActive(true);
            Shown?.Invoke(ratingStars);
        }

        /// <summary>세 번째 버튼 "목차로"를 더한다. 버튼 셋이 한 줄에 들어가게 자리를 다시 잡는다</summary>
        public void EnableMenu()
        {
            if (cardRt == null || cardRt.Find("MenuButton") != null) return;
            var undo = (RectTransform)cardRt.Find("UndoButton"); var retry = (RectTransform)cardRt.Find("RetryButton");
            foreach (var b in new[] { undo, retry }) if (b != null) b.sizeDelta = new Vector2(220f, 84f);
            if (undo != null) undo.anchoredPosition = new Vector2(-240f, -180f);
            if (retry != null) retry.anchoredPosition = new Vector2(0f, -180f);
            Button(cardRt, "MenuButton", "목차로", new Vector2(240f, -180f), theme.buttonFill, theme.textPrimary, () => MenuClicked?.Invoke());
        }

        /// <summary>재생 진행 표시 (6단계)</summary>
        public void SetProgress(string text) { if (progress != null) progress.text = text ?? ""; }

        public void Hide() { if (Modern != null) Modern.Hide(); if (root != null) root.SetActive(false); }
    }
}
