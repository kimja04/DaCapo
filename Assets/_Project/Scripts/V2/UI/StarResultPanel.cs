using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 완주 결과 화면 (docs/prototype-v2.md 7장): 얻은 별 개수, 별점(★ 1~3), 재생 진행 표시(6단계), 체크포인트로(R)·처음부터(Shift+R).
    /// </summary>
    public sealed class StarResultPanel
    {
        /// <summary>체크포인트로 돌아가기 (R)</summary>
        public event Action CheckpointClicked;
        /// <summary>처음부터 다시 하기 (Shift+R)</summary>
        public event Action RestartClicked;

        StageTheme theme;
        StarArt art;            // 그림 묶음이 있으면(Brain 스테이지) 별점 대신 편지 그림으로 보여 준다
        GameObject root;
        Text title, starsText, rating, progress;
        RectTransform letterRow;
        Action startStage;      // 연습 뒤 "본 스테이지 시작" (없으면 null)
        bool startRequested;    // 버튼·Enter가 여러 번 눌려도 한 번만 시작한다

        /// <summary>모던 UI 완료 화면. 있으면 결과를 이 화면이 대신 보여 준다</summary>
        public StageCompleteView Modern;

        public bool IsVisible { get { return Modern != null ? Modern.IsVisible : root != null && root.activeSelf; } }

        /// <summary>다른 화면(모던 완료 화면)의 버튼이 "처음부터"를 부를 때</summary>
        public void RaiseRestart() { RestartClicked?.Invoke(); }
        /// <summary>다른 화면(모던 완료 화면)의 버튼이 "체크포인트로"를 부를 때</summary>
        public void RaiseCheckpoint() { CheckpointClicked?.Invoke(); }

        public static StarResultPanel Build(RectTransform canvasRoot, StageTheme theme, Action returnToMap = null, Action startStage = null, StarArt art = null)
        {
            var panel = new StarResultPanel { theme = theme, art = art };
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
            letterRow = UiFactory.Rect("Letters", card.rectTransform);   // 편지 그림 줄 (별점 자리)
            letterRow.anchoredPosition = new Vector2(0f, 0f);
            progress = Line(card.rectTransform, "Progress", "", 24, theme.textMuted, -80f, FontStyle.Normal);

            float width = returnToMap == null ? 300f : 220f;
            float undoX = returnToMap == null ? -170f : -236f;
            float retryX = returnToMap == null ? 170f : 0f;
            Button(card.rectTransform, "CheckpointButton", "체크포인트로 (R)", new Vector2(undoX, -180f), width, theme.buttonFill, theme.textPrimary, () => CheckpointClicked?.Invoke());
            Button(card.rectTransform, "RestartButton", "처음부터 (Shift+R)", new Vector2(retryX, -180f), width, theme.playFill, theme.playIcon, () => RestartClicked?.Invoke());
            if (returnToMap != null)
                Button(card.rectTransform, "MapSelectButton", "맵 선택", new Vector2(236f, -180f), width, theme.buttonFill, theme.textPrimary, returnToMap);
            this.startStage = startStage;
            if (startStage != null)
                Button(card.rectTransform, "StartStage", "본 스테이지 시작 (Enter)", new Vector2(0f, -280f), 380f, theme.playFill, theme.playIcon, () => TryStartStage());
            root.SetActive(false);
        }

        /// <summary>결과 화면이 보이고 "본 스테이지 시작" 버튼이 있으면 본 스테이지로 넘어간다 (한 번만). Enter와 버튼이 함께 쓴다.</summary>
        public bool TryStartStage()
        {
            if (startStage == null || !IsVisible || startRequested) return false;
            startRequested = true;
            startStage();
            return true;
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
            // "처음부터 (Shift+R)"처럼 긴 글은 버튼 폭에 맞춰 줄인다
            label.resizeTextForBestFit = true; label.resizeTextMinSize = 18; label.resizeTextMaxSize = 30;
            label.rectTransform.offsetMin = new Vector2(10f, 0f); label.rectTransform.offsetMax = new Vector2(-10f, 0f);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
        }

        public void Show(int stars, int total, int ratingStars, int maxRating)
        {
            if (Modern != null) { Modern.Show(stars, total, ratingStars, maxRating); return; }
            title.text = "완주!";
            for (int i = letterRow.childCount - 1; i >= 0; i--)
            {
                var old = letterRow.GetChild(i).gameObject;
                if (Application.isPlaying) UnityEngine.Object.Destroy(old); else UnityEngine.Object.DestroyImmediate(old);
            }
            if (art != null && art.star != null)
            {
                // Brain 스테이지: 편지(별) 수로 통일. 허브 선택 창의 편지 칸과 같은 값(얻은 편지 수)이다
                starsText.text = "편지 " + stars + " / " + total;
                rating.text = "";
                const float size = 84f, gap = 16f;
                float left = -(total - 1) * (size + gap) * 0.5f;
                var earned = new System.Collections.Generic.List<Image>();
                for (int i = 0; i < total; i++)
                {
                    var img = UiFactory.Img("Letter" + (i + 1), letterRow, art.star, i < stars ? Color.white : new Color(0.22f, 0.22f, 0.22f, 0.95f));
                    img.preserveAspect = true;
                    img.rectTransform.sizeDelta = new Vector2(size, size);
                    img.rectTransform.anchoredPosition = new Vector2(left + i * (size + gap), 0f);
                    if (i < stars) earned.Add(img);
                }
                // 얻은 편지가 하나씩 나타나고, 나타날 때마다 종이 넘김 소리 (60%)
                if (Application.isPlaying)
                {
                    var reveal = root.GetComponent<LetterReveal>();
                    if (reveal == null) reveal = root.AddComponent<LetterReveal>();
                    reveal.Begin(earned);
                }
            }
            else
            {
                starsText.text = "별 " + stars + " / " + total;
                string on = ColorUtility.ToHtmlStringRGB(theme.starOn), off = ColorUtility.ToHtmlStringRGB(theme.starOff);
                var sb = new System.Text.StringBuilder();
                for (int i = 0; i < maxRating; i++) sb.Append("<color=#").Append(i < ratingStars ? on : off).Append(">★</color>");
                rating.text = sb.ToString();
            }
            progress.text = "";
            root.SetActive(true);
        }

        /// <summary>재생 진행 표시 (6단계)</summary>
        public void SetProgress(string text) { if (progress != null) progress.text = text ?? ""; }

        public void Hide() { if (Modern != null) Modern.Hide(); if (root != null) root.SetActive(false); }

        /// <summary>얻은 편지를 하나씩 나타나게 하고, 나타날 때마다 종이 넘김 소리 (볼륨 60%)</summary>
        sealed class LetterReveal : MonoBehaviour
        {
            const float First = 0.3f, Gap = 0.35f, Pop = 0.2f;
            readonly System.Collections.Generic.List<Image> items = new System.Collections.Generic.List<Image>();
            float t;
            int sounded;

            public void Begin(System.Collections.Generic.List<Image> earned)
            {
                items.Clear();
                items.AddRange(earned);
                t = 0f;
                sounded = 0;
                foreach (var img in items) { img.canvasRenderer.SetAlpha(0f); img.rectTransform.localScale = Vector3.one * 0.6f; }
            }

            void Update()
            {
                if (items.Count == 0 || t > First + items.Count * Gap + Pop) return;
                t += Time.unscaledDeltaTime;
                while (sounded < items.Count && t >= First + sounded * Gap) { MenuAudio.PageSound(0.6f); sounded++; }
                for (int i = 0; i < items.Count; i++)
                {
                    if (items[i] == null) continue;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - (First + i * Gap)) / Pop));
                    items[i].canvasRenderer.SetAlpha(k);
                    items[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, k);
                }
            }
        }
    }
}
