using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 클리어/실패 결과 화면. 어두운 막 위에 가운데 카드가 떠서 제목, 설명, 버튼 두 개를 보여 줍니다.
    ///  - 성공: 별 점수(1~3개)가 하나씩 차례로 켜지고, 버튼은 [다시 듣기] [처음부터]
    ///  - 실패: 버튼은 [되돌리기] [처음부터]
    /// 무엇이 일어날지는 정하지 않고 이벤트(ListenClicked 등)만 알립니다.
    /// </summary>
    public class ResultPanel : MonoBehaviour
    {
        public event Action ListenClicked;
        public event Action UndoClicked;
        public event Action RetryClicked;

        const float FadeDuration = 0.25f;
        const float StarFirstDelay = 0.45f;  // 카드가 나타난 뒤 첫 별이 켜지기까지(초)
        const float StarStep = 0.30f;        // 별 사이 간격(초)
        const float StarPopDuration = 0.35f; // 별 하나가 튀면서 켜지는 시간(초)
        const int StarCount = 3;

        StageTheme theme;
        RectTransform content;   // 막 + 카드를 담는 상자 (보일 때만 켜짐)
        RectTransform card;
        CanvasGroup group;
        Text titleText, messageText;
        Text leftLabel, rightLabel;
        Action leftAction, rightAction;
        readonly Image[] starImages = new Image[StarCount];

        bool pending;
        float delayTimer, fadeTimer, starClock;
        int earnedStars;

        public bool IsVisible { get { return pending || content.gameObject.activeSelf; } }

        public static ResultPanel Build(RectTransform root, StageTheme theme)
        {
            var holder = UiFactory.Rect("ResultPanel", root);
            UiFactory.Stretch(holder);
            var panel = holder.gameObject.AddComponent<ResultPanel>();
            panel.Create(holder, theme);
            return panel;
        }

        void Create(RectTransform holder, StageTheme t)
        {
            theme = t;

            content = UiFactory.Rect("Content", holder);
            UiFactory.Stretch(content);
            group = content.gameObject.AddComponent<CanvasGroup>();

            // 화면 전체를 덮는 어두운 막 (뒤쪽 클릭도 막는다)
            var dim = UiFactory.Img("Dim", content, null, t.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;

            // 가운데 카드 (높이는 성공/실패에 따라 Show에서 정한다)
            card = UiFactory.Rect("Card", content);
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
            card.sizeDelta = new Vector2(1160f, 560f);
            var cardBg = card.gameObject.AddComponent<Image>();
            cardBg.sprite = SpriteFactory.RoundedRect(48);
            cardBg.type = Image.Type.Sliced;
            cardBg.color = t.resultCard;
            cardBg.raycastTarget = true;
            var cardBorder = UiFactory.Img("Border", card, SpriteFactory.RoundedOutline(48, 4), t.resultBorder, Image.Type.Sliced);
            UiFactory.Stretch(cardBorder.rectTransform);

            titleText = UiFactory.Label("Title", card, "", 96, t.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetRect(titleText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 140f), new Vector2(0f, -48f));

            // 별 3개 (카드 위쪽 가운데)
            var starIcon = SpriteFactory.Icon(IconKind.Star);
            for (int i = 0; i < StarCount; i++)
            {
                var star = UiFactory.Img("Star" + (i + 1), card, starIcon, t.starOff);
                star.rectTransform.anchorMin = star.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                star.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                star.rectTransform.sizeDelta = new Vector2(120f, 120f);
                star.rectTransform.anchoredPosition = new Vector2((i - 1) * 156f, -258f);
                starImages[i] = star;
            }

            messageText = UiFactory.Label("Message", card, "", 38, t.textMuted, TextAnchor.UpperCenter);
            messageText.lineSpacing = 1.2f;

            leftLabel = AddButton(card, "LeftButton", -170f, false, () => { if (leftAction != null) leftAction(); });
            rightLabel = AddButton(card, "RightButton", 170f, true, () => { if (rightAction != null) rightAction(); });

            content.gameObject.SetActive(false);
        }

        static void SetRect(RectTransform rt, Vector2 min, Vector2 max, Vector2 pivot, Vector2 sizeDelta, Vector2 pos)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.pivot = pivot;
            rt.sizeDelta = sizeDelta;
            rt.anchoredPosition = pos;
        }

        // 글자가 들어간 둥근 버튼 하나를 만들고 그 글자(Text)를 돌려준다.
        Text AddButton(RectTransform parent, string name, float x, bool primary, Action onClick)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.sizeDelta = new Vector2(320f, 100f);
            rt.anchoredPosition = new Vector2(x, 56f);

            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.RoundedRect(30);
            bg.type = Image.Type.Sliced;
            bg.color = primary ? theme.playFill : theme.buttonFill;

            if (!primary)
            {
                var border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(30, 3), theme.buttonBorder, Image.Type.Sliced);
                UiFactory.Stretch(border.rectTransform);
            }

            var label = UiFactory.Label("Label", rt, "", 40, primary ? theme.playIcon : theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(label.rectTransform);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
            return label;
        }

        /// <summary>
        /// 결과 화면을 보여 줍니다. delay초 뒤에 부드럽게 나타납니다. (마지막 이동 효과를 먼저 보여 주려는 여유)
        /// stars는 성공했을 때의 별 개수(1~3)이고, 실패일 때는 쓰이지 않습니다.
        /// </summary>
        public void Show(Outcome outcome, int beatsUsed, int totalBeats, int stars, float delay)
        {
            Hide();

            bool success = outcome == Outcome.Success;
            earnedStars = success ? Mathf.Clamp(stars, 0, StarCount) : 0;
            foreach (var star in starImages) star.gameObject.SetActive(success);

            // 성공 카드는 별 때문에 더 높다. 제목과 버튼은 위/아래 기준이라 높이만 바꾸면 된다.
            card.sizeDelta = new Vector2(1160f, success ? 720f : 560f);
            SetRect(messageText.rectTransform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-120f, 150f), new Vector2(0f, success ? -352f : -220f));

            switch (outcome)
            {
                case Outcome.Success:
                    titleText.text = "클리어!";
                    titleText.color = theme.PathColor(1f);
                    messageText.text = totalBeats + "박 정확히 도착했어요.\n" + StarComment(earnedStars);
                    SetButtons("다시 듣기", () => Fire(ListenClicked), "처음부터", () => Fire(RetryClicked));
                    break;
                case Outcome.EarlyArrival:
                    titleText.text = "너무 일찍 도착했어요";
                    titleText.color = theme.failColor;
                    messageText.text = beatsUsed + " / " + totalBeats + "박에 도착했어요.\n마지막 박에 정확히 도착해야 해요.";
                    SetButtons("되돌리기", () => Fire(UndoClicked), "처음부터", () => Fire(RetryClicked));
                    break;
                case Outcome.OutOfBeats:
                    if (theme.modernUi)
                    {
                        // 모던 UI: 도착점이 없으므로 박이 끝나면 모은 별 개수를 보여 준다.
                        titleText.text = "별 " + ModernHud.StarSummary;
                        titleText.color = theme.starColor;
                        messageText.text = "박을 모두 사용했어요.\n처음부터 다시 모아 볼까요?";
                        SetButtons("되돌리기", () => Fire(UndoClicked), "처음부터", () => Fire(RetryClicked));
                        break;
                    }
                    titleText.text = "박이 끝났어요";
                    titleText.color = theme.failColor;
                    messageText.text = "도착점에 닿지 못했어요.\n길을 다시 짜 볼까요?";
                    SetButtons("되돌리기", () => Fire(UndoClicked), "처음부터", () => Fire(RetryClicked));
                    break;
                case Outcome.MissingItems:
                    titleText.text = "아직 남은 기호가 있어요";
                    titleText.color = theme.failColor;
                    messageText.text = "마지막 합주는 쉼표·도돌이표·D.C.를 모두 사용해야 해요.\n음높이 아이템은 클리어 판정에 영향을 주지 않아요.";
                    SetButtons("되돌리기", () => Fire(UndoClicked), "처음부터", () => Fire(RetryClicked));
                    break;
                default: // Stuck
                    titleText.text = "갈 곳이 없어요";
                    titleText.color = theme.failColor;
                    messageText.text = "막다른 길이에요.\n한 걸음 되돌려 볼까요?";
                    SetButtons("되돌리기", () => Fire(UndoClicked), "처음부터", () => Fire(RetryClicked));
                    break;
            }

            pending = true;
            delayTimer = Mathf.Max(0f, delay);
        }

        public void Hide()
        {
            pending = false;
            content.gameObject.SetActive(false);
        }

        static string StarComment(int stars)
        {
            switch (stars)
            {
                case 3: return "별점 대상 아이템을 모두 사용했어요. 완벽해요!";
                case 2: return "별점 대상 아이템을 일부만 사용했어요.";
                default: return "별점 대상 아이템 없이 도착했어요.";
            }
        }

        void SetButtons(string left, Action leftClick, string right, Action rightClick)
        {
            leftLabel.text = left;
            leftAction = leftClick;
            rightLabel.text = right;
            rightAction = rightClick;
        }

        static void Fire(Action action)
        {
            if (action != null) action();
        }

        // 매 프레임 Unity가 불러 줍니다. 기다렸다가 나타나는 동작과 별이 차례로 켜지는 동작을 처리합니다.
        void Update()
        {
            if (pending)
            {
                delayTimer -= Time.deltaTime;
                if (delayTimer > 0f) return;
                pending = false;
                fadeTimer = 0f;
                starClock = 0f;
                group.alpha = 0f;
                ResetStars();
                content.gameObject.SetActive(true);
            }

            if (!content.gameObject.activeSelf) return;

            if (fadeTimer < FadeDuration)
            {
                fadeTimer += Time.deltaTime;
                float t = Mathf.Clamp01(fadeTimer / FadeDuration);
                group.alpha = t;
                float s = Mathf.Lerp(0.92f, 1f, 1f - (1f - t) * (1f - t));
                card.localScale = new Vector3(s, s, 1f);
            }

            UpdateStars();
        }

        void ResetStars()
        {
            foreach (var star in starImages)
            {
                star.color = theme.starOff;
                star.rectTransform.localScale = Vector3.one;
            }
        }

        // 획득한 별이 하나씩 차례로 "톡" 하고 켜진다. 획득하지 못한 별은 어두운 채로 둔다.
        void UpdateStars()
        {
            if (earnedStars <= 0) return;
            starClock += Time.deltaTime;
            for (int i = 0; i < earnedStars; i++)
            {
                float t = Mathf.Clamp01((starClock - (StarFirstDelay + i * StarStep)) / StarPopDuration);
                var star = starImages[i];
                star.color = Color.Lerp(theme.starOff, theme.starOn, t);
                float s = Mathf.LerpUnclamped(0.5f, 1f, EaseOutBack(t));
                star.rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float u = t - 1f;
            return 1f + c3 * u * u * u + c1 * u * u;
        }
    }
}
