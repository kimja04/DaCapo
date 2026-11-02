using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo
{
    /// <summary>
    /// 화면 맨 위 한 줄: [스테이지 이름 + 제목]  ......  [되돌리기] [처음부터] [재생]  [사용한 박 / 전체 박]
    /// 버튼을 누르면 아래 이벤트(UndoClicked 등)가 발생합니다.
    /// 이 클래스는 "그리기"만 담당하고, 눌렀을 때 무슨 일이 일어날지는 다른 곳(GameController)이 정합니다.
    /// </summary>
    public class HudView
    {
        public event Action UndoClicked;
        public event Action ResetClicked;
        public event Action PlayClicked;

        const float BarHeight = 112f;     // 제목 영역 높이 = 버튼 높이
        const float SideMargin = 64f;
        const float TopMargin = 40f;

        StageTheme theme;
        Text counter;
        Text itemStatus;

        public static HudView Build(RectTransform canvasRoot, StageData stage)
        {
            var hud = new HudView { theme = stage.theme };
            hud.Create(canvasRoot, stage);
            return hud;
        }

        void Create(RectTransform root, StageData stage)
        {
            // 맨 위 가로 막대 (화면 위쪽에 붙고, 좌우 여백 64)
            var bar = UiFactory.Rect("TopBar", root);
            bar.anchorMin = new Vector2(0f, 1f);
            bar.anchorMax = new Vector2(1f, 1f);
            bar.pivot = new Vector2(0.5f, 1f);
            bar.sizeDelta = new Vector2(-SideMargin * 2f, BarHeight);
            bar.anchoredPosition = new Vector2(0f, -TopMargin);

            // 왼쪽: 스테이지 이름 + 제목
            var titleBlock = UiFactory.Rect("TitleBlock", bar);
            titleBlock.anchorMin = titleBlock.anchorMax = new Vector2(0f, 0.5f);
            titleBlock.pivot = new Vector2(0f, 0.5f);
            titleBlock.sizeDelta = new Vector2(1000f, BarHeight);
            titleBlock.anchoredPosition = Vector2.zero;

            var label = UiFactory.Label("StageLabel", titleBlock, stage.stageLabel, 28, theme.textMuted, TextAnchor.UpperLeft);
            label.rectTransform.anchorMin = new Vector2(0f, 1f);
            label.rectTransform.anchorMax = new Vector2(1f, 1f);
            label.rectTransform.pivot = new Vector2(0f, 1f);
            label.rectTransform.sizeDelta = new Vector2(0f, 36f);
            label.rectTransform.anchoredPosition = Vector2.zero;

            var title = UiFactory.Label("Title", titleBlock, stage.title, 60, theme.textPrimary, TextAnchor.LowerLeft, FontStyle.Bold);
            title.rectTransform.anchorMin = new Vector2(0f, 0f);
            title.rectTransform.anchorMax = new Vector2(1f, 0f);
            title.rectTransform.pivot = new Vector2(0f, 0f);
            title.rectTransform.sizeDelta = new Vector2(0f, 76f);
            title.rectTransform.anchoredPosition = Vector2.zero;

            // 오른쪽 끝: 박 카운터
            counter = UiFactory.Label("BeatCounter", bar, "", 36, theme.textMuted, TextAnchor.MiddleRight);
            counter.rectTransform.anchorMin = counter.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            counter.rectTransform.pivot = new Vector2(1f, 0.5f);
            counter.rectTransform.sizeDelta = new Vector2(380f, BarHeight);
            counter.rectTransform.anchoredPosition = Vector2.zero;
            SetBeats(0, stage.totalBeats);

            // 카운터 왼쪽: 버튼 3개 (오른쪽에서부터 배치)
            float x = -(380f + 36f);
            AddButton(bar, "PlayButton", x, IconKind.Play, theme.playFill, null, theme.playIcon, () => PlayClicked?.Invoke());
            x -= BarHeight + 20f;
            AddButton(bar, "ResetButton", x, IconKind.Restart, theme.buttonFill, theme.buttonBorder, theme.buttonIcon, () => ResetClicked?.Invoke());
            x -= BarHeight + 20f;
            AddButton(bar, "UndoButton", x, IconKind.Undo, theme.buttonFill, theme.buttonBorder, theme.buttonIcon, () => UndoClicked?.Invoke());
            itemStatus = UiFactory.Label("ItemStatus", root, "", 27, theme.textPrimary, TextAnchor.MiddleCenter);
            itemStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
            itemStatus.rectTransform.anchorMax = new Vector2(1f, 0f);
            itemStatus.rectTransform.pivot = new Vector2(0.5f, 0f);
            itemStatus.rectTransform.sizeDelta = new Vector2(-128f, 42f);
            itemStatus.rectTransform.anchoredPosition = new Vector2(0f, 68f);
            var legend = UiFactory.Label("ItemLegend", root,
                "쉼표: 1회 쉬기     |     도돌이표: 두 번째를 먹으면 첫 위치로 복귀     |     # : +" + stage.pitchUpSemitones + "반음     |     Z 되돌리기 · R 초기화",
                23, theme.textMuted, TextAnchor.MiddleCenter);
            legend.rectTransform.anchorMin = new Vector2(0f, 0f);
            legend.rectTransform.anchorMax = new Vector2(1f, 0f);
            legend.rectTransform.pivot = new Vector2(0.5f, 0f);
            legend.rectTransform.sizeDelta = new Vector2(-128f, 40f);
            legend.rectTransform.anchoredPosition = new Vector2(0f, 20f);
        }

        public void SetItems(PuzzleState state)
        {
            string repeat = state.HasRepeatMarker ? "도돌이표 소지 · 다음 기호에서 복귀" : "도돌이표 대기";
            if (state.Beats.Count > 0 && state.Beats[state.Beats.Count - 1].IsTeleport) repeat = "도돌이표 발동 · 첫 위치로 복귀!";
            itemStatus.text = "별점 아이템 " + state.ItemsUsed + " / " + state.ItemsTotal + "     |     음높이 +" + state.PitchSemitones + "반음     |     " + repeat;
        }

        /// <summary>"13 / 16 박" 표시를 갱신합니다. 숫자 색은 진행에 따라 보라 → 주황으로 변합니다.</summary>
        public void SetBeats(int used, int total)
        {
            string big = ColorUtility.ToHtmlStringRGB(theme.PathColor(used / (float)Mathf.Max(1, total)));
            string small = ColorUtility.ToHtmlStringRGB(theme.textMuted);
            string usedText = "<size=80><color=#" + big + ">" + used + "</color></size> ";
            string totalText = "<size=36><color=#" + small + ">/ " + total + " 박</color></size>";
            counter.text = usedText + totalText;
        }

        void AddButton(RectTransform parent, string name, float x, IconKind icon,
            Color fillColor, Color? borderColor, Color iconColor, Action onClick)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(BarHeight, BarHeight);
            rt.anchoredPosition = new Vector2(x, 0f);

            const int radius = 28;
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.RoundedRect(radius);
            bg.type = Image.Type.Sliced;
            bg.color = fillColor;

            if (borderColor.HasValue)
            {
                var border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(radius, 3), borderColor.Value, Image.Type.Sliced);
                UiFactory.Stretch(border.rectTransform);
            }

            var iconImg = UiFactory.Img("Icon", rt, SpriteFactory.Icon(icon), iconColor);
            iconImg.rectTransform.sizeDelta = new Vector2(60f, 60f);

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None }; // 방향키가 버튼 선택을 옮기지 않게
            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = Color.white;
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
        }
    }
}
