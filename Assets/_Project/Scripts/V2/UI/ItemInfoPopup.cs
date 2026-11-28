using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 아이템 설명 팝업: 스테이지 안에서 아이템을 우클릭하면 그 아이템의 게임 상 기능을 한 화면으로 보여 줍니다.
    /// 오른쪽 위 X, 아래 "Space를 눌러 닫기" 버튼, 또는 Space 키로 닫습니다. (모양은 아이템 연습 팝업과 같음)
    /// </summary>
    public sealed class ItemInfoPopup
    {
        GameObject root;
        Text title, body;

        public bool IsVisible { get { return root != null && root.activeSelf; } }

        public static ItemInfoPopup Build(RectTransform canvasRoot, StageTheme theme)
        {
            var popup = new ItemInfoPopup();
            popup.Create(canvasRoot, theme);
            return popup;
        }

        void Create(RectTransform canvasRoot, StageTheme theme)
        {
            var dim = UiFactory.Img("ItemInfo", canvasRoot, null, theme.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // 뒤의 보드·슬롯 클릭을 막는다
            root = dim.gameObject;

            var card = UiFactory.Img("ItemInfoCard", dim.transform, SpriteFactory.RoundedRect(36), theme.resultCard, Image.Type.Sliced);
            card.rectTransform.anchorMin = new Vector2(0.18f, 0.5f);
            card.rectTransform.anchorMax = new Vector2(0.82f, 0.5f);
            card.rectTransform.sizeDelta = new Vector2(0f, 420f);
            var border = UiFactory.Img("Border", card.transform, SpriteFactory.RoundedOutline(36, 4), theme.resultBorder, Image.Type.Sliced);
            UiFactory.Stretch(border.rectTransform);

            title = Line(card.rectTransform, "Title", 52, 120f, 74f, theme.textPrimary, FontStyle.Bold);
            body = Line(card.rectTransform, "Effect", 32, 0f, 150f, theme.textPrimary, FontStyle.Normal);

            // 오른쪽 위 닫기 칸
            var close = Button(card.rectTransform, "Close", "×", new Vector2(64f, 64f), theme.buttonFill, theme.textPrimary, 40, Hide);   // 아이템 바와 같은 글꼴 기호
            close.anchorMin = close.anchorMax = close.pivot = Vector2.one;
            close.anchoredPosition = new Vector2(-20f, -20f);

            var closeWide = Button(card.rectTransform, "CloseSpace", "Space를 눌러 닫기", new Vector2(380f, 72f), theme.playFill, theme.playIcon, 30, Hide);
            closeWide.anchoredPosition = new Vector2(0f, -140f);
            root.SetActive(false);
        }

        static Text Line(RectTransform card, string name, int size, float y, float height, Color color, FontStyle style)
        {
            var label = UiFactory.Label(name, card, "", size, color, TextAnchor.MiddleCenter, style);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            label.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            label.rectTransform.sizeDelta = new Vector2(-96f, height);
            label.rectTransform.anchoredPosition = new Vector2(0f, y);
            return label;
        }

        static RectTransform Button(RectTransform parent, string name, string text, Vector2 size, Color fill, Color ink, int fontSize, Action onClick)
        {
            var bg = UiFactory.Img(name, parent, SpriteFactory.RoundedRect(24), fill, Image.Type.Sliced);
            bg.raycastTarget = true;
            bg.rectTransform.sizeDelta = size;
            var label = UiFactory.Label("Label", bg.rectTransform, text, fontSize, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(label.rectTransform);
            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => onClick());
            return bg.rectTransform;
        }

        public void Show(string heading, string effect)
        {
            title.text = heading ?? "";
            body.text = effect ?? "";
            root.transform.SetAsLastSibling();   // 결과 화면·HUD보다 위
            root.SetActive(true);
        }

        public void Hide() { if (root != null) root.SetActive(false); }
    }
}
