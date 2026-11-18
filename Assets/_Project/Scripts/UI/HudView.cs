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
    public partial class HudView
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
        Text routeStatus;
        Text routeMessage;
        Text completeLabel;
        Image[] beatSegments;   // 꿈속 연습실 HUD의 47칸 진행 막대

        public static HudView Build(RectTransform canvasRoot, StageData stage)
        {
            var hud = new HudView { theme = stage.theme };
            hud.Create(canvasRoot, stage);
            return hud;
        }

        // ---------------------------------------------------------------------------
        // 꿈속 연습실 HUD (전체복구 시안): 유리 패널 3버튼 + 큰 박 카운터 + 47칸 진행 막대.
        // 좌표는 1920x1080 시안 기준(왼쪽 위가 원점)입니다.
        // ---------------------------------------------------------------------------
        static readonly Color Glass = new Color(0.12f, 0.10f, 0.24f, 0.92f);
        static readonly Color SegOff = new Color(0.165f, 0.145f, 0.282f, 1f);

        static RectTransform TopLeft(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        static Sprite FadeSprite(bool topDark)
        {
            var tex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int i = 0; i < 64; i++)
            {
                float t = i / 63f; // 0 = 아래, 1 = 위
                float a = (topDark ? t : 1f - t);
                tex.SetPixel(0, i, new Color(0.02f, 0.016f, 0.05f, 0.85f * a));
            }
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, 1, 64), new Vector2(0.5f, 0.5f), 100f);
        }

        void GlassPanel(Transform parent, string name, float x, float y, float w, float h, Color border)
        {
            var rt = TopLeft(name, parent, x, y, w, h);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.RoundedRect(6); bg.type = Image.Type.Sliced; bg.color = Glass; bg.raycastTarget = false;
            var line = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(6, 2), border, Image.Type.Sliced);
            UiFactory.Stretch(line.rectTransform);
        }

        void DreamButton(Transform parent, string name, float x, IconKind icon, Color accent, Action onClick)
        {
            var rt = TopLeft(name, parent, x, 34f, 104f, 104f);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = SpriteFactory.RoundedRect(6); bg.type = Image.Type.Sliced; bg.color = Glass;
            var line = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(6, 2), new Color(accent.r, accent.g, accent.b, 0.55f), Image.Type.Sliced);
            UiFactory.Stretch(line.rectTransform);
            var under = UiFactory.Img("Underline", rt, null, accent);
            under.rectTransform.anchorMin = new Vector2(0.1f, 0f); under.rectTransform.anchorMax = new Vector2(0.9f, 0f);
            under.rectTransform.pivot = new Vector2(0.5f, 0f); under.rectTransform.sizeDelta = new Vector2(0f, 3f);
            under.rectTransform.anchoredPosition = new Vector2(0f, 3f);
            var iconImg = UiFactory.Img("Icon", rt, SpriteFactory.Icon(icon), accent);
            iconImg.rectTransform.sizeDelta = new Vector2(58f, 58f);
            iconImg.rectTransform.anchoredPosition = new Vector2(0f, 4f);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            var colors = button.colors;
            colors.normalColor = Color.white; colors.highlightedColor = new Color(1.25f, 1.25f, 1.35f, 1f);
            colors.selectedColor = Color.white; colors.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            button.onClick.AddListener(() => onClick());
        }

        void CreateDream(RectTransform root, StageData stage)
        {
            var top = UiFactory.Img("TopFade", root, FadeSprite(true), Color.white);
            top.rectTransform.anchorMin = new Vector2(0f, 1f); top.rectTransform.anchorMax = new Vector2(1f, 1f);
            top.rectTransform.pivot = new Vector2(0.5f, 1f); top.rectTransform.sizeDelta = new Vector2(0f, 186f);
            var bottom = UiFactory.Img("BottomFade", root, FadeSprite(false), Color.white);
            bottom.rectTransform.anchorMin = new Vector2(0f, 0f); bottom.rectTransform.anchorMax = new Vector2(1f, 0f);
            bottom.rectTransform.pivot = new Vector2(0.5f, 0f); bottom.rectTransform.sizeDelta = new Vector2(0f, 130f);

            var label = UiFactory.Label("StageLabel", root, stage.stageLabel + (stage.requireAllItems ? "  /  모든 기호 사용" : ""), 24,
                new Color(0.70f, 0.66f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            var lr = label.rectTransform; lr.anchorMin = lr.anchorMax = lr.pivot = new Vector2(0f, 1f);
            lr.sizeDelta = new Vector2(980f, 36f); lr.anchoredPosition = new Vector2(64f, -34f);
            var title = UiFactory.Label("Title", root, stage.title, 66, new Color(0.96f, 0.93f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
            var tr = title.rectTransform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f);
            tr.sizeDelta = new Vector2(980f, 86f); tr.anchoredPosition = new Vector2(64f, -70f);

            DreamButton(root, "UndoButton", 1048f, IconKind.Undo, new Color(0.27f, 0.83f, 0.75f), () => UndoClicked?.Invoke());
            DreamButton(root, "ResetButton", 1180f, IconKind.Restart, new Color(0.50f, 0.61f, 1f), () => ResetClicked?.Invoke());
            DreamButton(root, "PlayButton", 1312f, IconKind.Play, new Color(1f, 0.64f, 0.36f), () => PlayClicked?.Invoke());

            GlassPanel(root, "CounterPanel", 1444f, 26f, 444f, 120f, new Color(0.54f, 0.51f, 0.77f, 0.7f));
            counter = UiFactory.Label("BeatCounter", root, "", 36, theme.textMuted, TextAnchor.MiddleLeft);
            var cr = counter.rectTransform; cr.anchorMin = cr.anchorMax = cr.pivot = new Vector2(0f, 1f);
            cr.sizeDelta = new Vector2(400f, 84f); cr.anchoredPosition = new Vector2(1474f, -30f);
            var segRoot = TopLeft("BeatBar", root, 1474f, 118f, 384f, 14f);
            beatSegments = new Image[stage.totalBeats];
            float seg = 384f / Mathf.Max(1, stage.totalBeats);
            for (int i = 0; i < beatSegments.Length; i++)
            {
                var sr = TopLeft("Seg" + i, segRoot, i * seg, 0f, seg - 1.2f, 14f);
                beatSegments[i] = sr.gameObject.AddComponent<Image>();
                beatSegments[i].color = SegOff; beatSegments[i].raycastTarget = false;
            }
            SetBeats(0, stage.totalBeats);

            completeLabel = UiFactory.Label("Complete", root, "기억이 모두 돌아왔습니다  ·  " + stage.totalBeats + "박 정확히 도착", 28,
                new Color(1f, 0.91f, 0.66f), TextAnchor.MiddleCenter, FontStyle.Bold);
            var cl = completeLabel.rectTransform; cl.anchorMin = new Vector2(0f, 1f); cl.anchorMax = new Vector2(1f, 1f);
            cl.pivot = new Vector2(0.5f, 1f); cl.sizeDelta = new Vector2(0f, 40f); cl.anchoredPosition = new Vector2(0f, -152f);
            completeLabel.gameObject.SetActive(false);

            itemStatus = UiFactory.Label("ItemStatus", root, "", 27, new Color(0.93f, 0.90f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            var ir = itemStatus.rectTransform; ir.anchorMin = new Vector2(0f, 0f); ir.anchorMax = new Vector2(1f, 0f);
            ir.pivot = new Vector2(0.5f, 0f); ir.sizeDelta = new Vector2(-128f, 44f); ir.anchoredPosition = new Vector2(0f, 64f);
            var legend = UiFactory.Label("ItemLegend", root,
                "쉼표 +1박  |  도돌이표: 첫 위치 복귀·중간 길 해제  |  D.C.: 출발 복귀·길 해제  |  Z 되돌리기 · R 초기화",
                21, new Color(0.66f, 0.61f, 1f), TextAnchor.MiddleCenter);
            var lg = legend.rectTransform; lg.anchorMin = new Vector2(0f, 0f); lg.anchorMax = new Vector2(1f, 0f);
            lg.pivot = new Vector2(0.5f, 0f); lg.sizeDelta = new Vector2(-128f, 36f); lg.anchoredPosition = new Vector2(0f, 16f);

            routeStatus = UiFactory.Label("RouteStatus", root, "", 20, theme.textMuted, TextAnchor.MiddleRight);
            routeStatus.rectTransform.anchorMin = routeStatus.rectTransform.anchorMax = new Vector2(1, 1);
            routeStatus.rectTransform.pivot = new Vector2(1, 1);
            routeStatus.rectTransform.anchoredPosition = new Vector2(-64, -157);
            routeStatus.rectTransform.sizeDelta = new Vector2(1100, 28);
            routeMessage = UiFactory.Label("RouteMessage", root, "", 25, theme.textMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
            routeMessage.rectTransform.anchorMin = new Vector2(0, 0); routeMessage.rectTransform.anchorMax = new Vector2(1, 0);
            routeMessage.rectTransform.pivot = new Vector2(.5f, 0); routeMessage.rectTransform.anchoredPosition = new Vector2(0, 112);
            routeMessage.rectTransform.sizeDelta = new Vector2(-128, 32);
            routeMessage.gameObject.SetActive(false);
        }

        void Create(RectTransform root, StageData stage)
        {
            if (stage.theme != null && stage.theme.modernUi) { CreateModern(root, stage); return; }   // 모던 UI: HudView.Modern.cs
            if (stage.art != null && stage.art.Dream) { CreateDream(root, stage); return; }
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

            var label = UiFactory.Label("StageLabel", titleBlock, stage.stageLabel+(stage.requireAllItems?" / 모든 기호 사용":""), 26, theme.textMuted, TextAnchor.UpperLeft);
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
                "쉼표: 1회 쉬기     |     도돌이표: 두 번째를 먹으면 첫 위치로 복귀     |     Z 되돌리기 · R 초기화",
                23, theme.textMuted, TextAnchor.MiddleCenter);
            legend.rectTransform.anchorMin = new Vector2(0f, 0f);
            legend.rectTransform.anchorMax = new Vector2(1f, 0f);
            legend.rectTransform.pivot = new Vector2(0.5f, 0f);
            legend.rectTransform.sizeDelta = new Vector2(-128f, 40f);
            legend.rectTransform.anchoredPosition = new Vector2(0f, 20f);
            legend.text="쉼표 +1박  |  도돌이표: 첫 위치 복귀·중간 길 해제  |  D.C.: 출발 복귀·길 해제  |  Z 되돌리기 · R 초기화";
            legend.fontSize=21;
            routeStatus=UiFactory.Label("RouteStatus",root,"",20,theme.textMuted,TextAnchor.MiddleRight);
            routeStatus.rectTransform.anchorMin=routeStatus.rectTransform.anchorMax=new Vector2(1,1);
            routeStatus.rectTransform.pivot=new Vector2(1,1);
            routeStatus.rectTransform.anchoredPosition=new Vector2(-64,-157);
            routeStatus.rectTransform.sizeDelta=new Vector2(1100,28);
            routeMessage=UiFactory.Label("RouteMessage",root,"",25,theme.textMuted,TextAnchor.MiddleCenter,FontStyle.Bold);
            routeMessage.rectTransform.anchorMin=new Vector2(0,0);routeMessage.rectTransform.anchorMax=new Vector2(1,0);
            routeMessage.rectTransform.pivot=new Vector2(.5f,0);routeMessage.rectTransform.anchoredPosition=new Vector2(0,112);
            routeMessage.rectTransform.sizeDelta=new Vector2(-128,32);
        }

        public void SetItems(PuzzleState state)
        {
            if (modern != null) { modern.SetItems(state.ItemsUsed, state.ItemsTotal); return; }
            string repeat = state.HasRepeatMarker ? "도돌이표 소지 · 다음 기호에서 복귀" : "도돌이표 대기";
            if (state.Beats.Count > 0 && state.Beats[state.Beats.Count - 1].IsTeleport) repeat = "도돌이표 발동 · 첫 위치로 복귀!";
 if (completeLabel != null) completeLabel.gameObject.SetActive(state.AtGoal && state.Status == Outcome.Success);
            itemStatus.text = "별점 아이템 " + state.ItemsUsed + " / " + state.ItemsTotal + "     |     " + repeat;
        }

        public void SetRouteStatus(bool enabled,bool debug,float? weight)
        {
            if (modern != null) return;
            string detail=debug?" · 정답 선택 "+(weight.HasValue?Mathf.RoundToInt(weight.Value*100)+"%":"저장 데이터 없음"):"";
            routeStatus.gameObject.SetActive(debug);
            routeStatus.text="개발용 · 청음 "+(enabled?"ON":"OFF")+" (F3)"+detail;
        }
        public void SetRouteMessage(string message,RouteCue cue)
        {
            if (modern != null) return;
            // 경로의 정답 여부를 글이나 경고 색으로 알려주지 않는다.
            routeMessage.text="";
            routeMessage.gameObject.SetActive(false);
        }

        /// <summary>"13 / 16 박" 표시를 갱신합니다. 숫자 색은 진행에 따라 보라 → 주황으로 변합니다.</summary>
        public void SetBeats(int used, int total)
        {
            if (modern != null) { modern.SetBeats(used, total); return; }
            if (beatSegments != null)
            {
                for (int i = 0; i < beatSegments.Length; i++)
                    beatSegments[i].color = i < used ? theme.PathColor(i / (float)Mathf.Max(1, total)) : SegOff;
                counter.text = "<size=76><color=#FFFFFF>" + used + "</color></size> <size=36><color=#CFC8FF>/ " + total + " 박</color></size>";
                return;
            }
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
