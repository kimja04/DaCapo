using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 허브 스테이지 선택 창: 노드(01~05)를 누르면 그 노드의 편지지가 살짝 아래에서 떠오르며 나타나고,
    /// 그 위의 두 박스로 튜토리얼(아이템 연습)과 본 스테이지를 고른다.
    ///  - 박스: 작은 제목 / 추가되는 아이템 이름 / 아이템 아이콘 / 클리어 표시 (튜토리얼은 다이아몬드, 본 스테이지는 편지 조각 2×2)
    ///  - 튜토리얼을 깨기 전에는 본 스테이지 박스가 흑백이고 눌러도 아무 일이 없다.
    ///  - 활성 박스에 마우스를 올리면 테두리가 실링 스탬프 색으로 바뀐다.
    ///  - 오른쪽 위 X 또는 Esc로 닫는다.
    /// </summary>
    public sealed class StageSelectPopup : MonoBehaviour
    {
        public enum Layout { Horizontal, Vertical, DiagonalDown, DiagonalUp }

        [Serializable]
        public class Settings
        {
            [Tooltip("두 박스(튜토리얼·본 스테이지)를 놓는 방향. 좌우 = 튜토리얼 왼쪽, 상하 = 튜토리얼 위, 대각선 = 튜토리얼이 위쪽")]
            public Layout layout = Layout.Horizontal;
            [Tooltip("박스 크기(px). 안의 글자·아이콘·표시는 높이 380 기준으로 비례해 커진다")]
            public Vector2 boxSize = new Vector2(420f, 570f);
            [Tooltip("두 박스 사이 간격(px)")]
            public float boxGap = 72f;
            [Tooltip("튜토리얼 클리어 다이아몬드의 켜진 색")]
            public Color lessonLitColor = new Color(0.61f, 0.88f, 0.36f);
            [Tooltip("편지지 높이(px, 1920×1080 기준). 다섯 장 모두 같은 높이로 그린다.")]
            public float letterHeight = 960f;
            [Tooltip("편지지·박스 가운데의 세로 위치(화면 가운데 기준)")]
            public float letterCenterY = -62f;
            [Tooltip("X 버튼 위치(화면 가운데 기준, 고정). 가로·세로 위치를 설정한다")]
            public Vector2 closeButtonPos = new Vector2(366f, 464f);
            [Tooltip("X 버튼 지름(px)")]
            public float closeButtonSize = 96f;
        }

        /// <summary>창 하나에 보여 줄 내용</summary>
        public struct Entry
        {
            public Sprite letter;
            public string itemName;
            public ItemKind item;
            public bool lessonCleared;
            public int bestStars, totalStars;
            public Action openLesson, openStage;
        }

        // 실링 스탬프(허브 봉랍) 붉은색: 마우스를 올린 활성 박스 테두리
        static readonly Color SealRed = new Color(0.72f, 0.27f, 0.19f);
        const float ShowSeconds = 0.3f, RiseFrom = 80f;

        StageTheme theme;
        StarArt art;
        Settings settings;
        Image dim, letter;
        RectTransform panel;
        CanvasGroup group, closeGroup;
        RectTransform boxLayer;
        float showTime = -1f;

        public bool IsVisible { get { return dim != null && dim.gameObject.activeSelf; } }

        /// <summary>편지지를 정해진 높이로 그렸을 때의 크기 (폭은 그림 비율대로)</summary>
        public static Vector2 LetterSize(Sprite sprite, float height)
        {
            float aspect = sprite != null ? sprite.rect.width / sprite.rect.height : 0.745f;
            return new Vector2(height * aspect, height);
        }

        public static StageSelectPopup Create(RectTransform canvasRoot, StageTheme theme, StarArt art, Settings settings)
        {
            var dim = UiFactory.Img("StageSelect", canvasRoot, null, theme.resultDim);
            UiFactory.Stretch(dim.rectTransform);
            dim.raycastTarget = true;   // 뒤의 노드 버튼 클릭을 막는다
            var popup = dim.gameObject.AddComponent<StageSelectPopup>();
            popup.Build(dim, theme, art, settings);
            dim.gameObject.SetActive(false);
            return popup;
        }

        void Build(Image dimImage, StageTheme t, StarArt a, Settings s)
        {
            dim = dimImage; theme = t; art = a; settings = s;
            panel = UiFactory.Rect("Panel", dim.transform);
            panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
            group = panel.gameObject.AddComponent<CanvasGroup>();
            letter = UiFactory.Img("Letter", panel, null, Color.white);
            letter.preserveAspect = true;
            boxLayer = UiFactory.Rect("Boxes", panel);
            boxLayer.anchorMin = boxLayer.anchorMax = boxLayer.pivot = new Vector2(0.5f, 0.5f);

            // 닫기: 화면 기준 고정 위치 (어느 노드를 열어도 같은 자리). 등장 연출에 끌려가지 않게 바탕에 직접 붙이고 투명도만 함께 바뀐다
            float d = settings.closeButtonSize;
            var close = UiFactory.Img("Close", dim.transform, SpriteFactory.Circle(), theme.buttonFill);
            close.raycastTarget = true;
            close.rectTransform.anchorMin = close.rectTransform.anchorMax = close.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            close.rectTransform.sizeDelta = new Vector2(d, d);
            close.rectTransform.anchoredPosition = settings.closeButtonPos;
            closeGroup = close.gameObject.AddComponent<CanvasGroup>();
            var ring = UiFactory.Img("Ring", close.transform, SpriteFactory.Ring(0.08f), theme.buttonBorder);
            UiFactory.Stretch(ring.rectTransform);
            // ×: 글자 대신 막대 두 개를 ±45° 돌려 겹쳐 원의 정중앙에 둔다
            for (int k = 0; k < 2; k++)
            {
                var bar = UiFactory.Img("XBar" + k, close.transform, SpriteFactory.RoundedRect(4), theme.textPrimary, Image.Type.Sliced);
                bar.rectTransform.anchorMin = bar.rectTransform.anchorMax = bar.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                bar.rectTransform.sizeDelta = new Vector2(d * 0.46f, d * 0.1f);
                bar.rectTransform.anchoredPosition = Vector2.zero;
                bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, k == 0 ? 45f : -45f);
            }
            var closeButton = close.gameObject.AddComponent<Button>();
            closeButton.targetGraphic = close;
            closeButton.onClick.AddListener(Hide);
        }

        public void Show(Entry e)
        {
            for (int i = boxLayer.childCount - 1; i >= 0; i--) Destroy(boxLayer.GetChild(i).gameObject);
            letter.sprite = e.letter;
            letter.enabled = e.letter != null;
            letter.rectTransform.sizeDelta = LetterSize(e.letter, settings.letterHeight);

            Vector2 size = settings.boxSize;
            float dx = (size.x + settings.boxGap) * 0.5f, dy = (size.y + settings.boxGap) * 0.5f;
            Vector2 lessonPos, stagePos;
            switch (settings.layout)
            {
                case Layout.Vertical: lessonPos = new Vector2(0f, dy); stagePos = new Vector2(0f, -dy); break;
                case Layout.DiagonalDown: lessonPos = new Vector2(-dx, dy * 0.35f); stagePos = new Vector2(dx, -dy * 0.35f); break;
                case Layout.DiagonalUp: lessonPos = new Vector2(-dx, -dy * 0.35f); stagePos = new Vector2(dx, dy * 0.35f); break;
                default: lessonPos = new Vector2(-dx, 0f); stagePos = new Vector2(dx, 0f); break;
            }

            bool stageUnlocked = e.lessonCleared;
            var lesson = MakeBox("Lesson", lessonPos, "Tutorial", e, true, e.openLesson);
            AddGem(lesson, e.lessonCleared);
            var stage = MakeBox("Stage", stagePos, "Stage", e, stageUnlocked, e.openStage);
            AddStars(stage, stageUnlocked ? e.bestStars : 0, Mathf.Clamp(e.totalStars, 1, 4), stageUnlocked);

            if (!dim.gameObject.activeSelf) MenuAudio.SelectOpen();   // 선택 창 열기 소리
            dim.gameObject.SetActive(true);
            dim.transform.SetAsLastSibling();
            showTime = 0f;
            Animate(0f);
        }

        public void Hide()
        {
            if (dim == null) return;
            if (dim.gameObject.activeSelf) MenuAudio.SelectClose();   // 선택 창 닫기 소리 (열려 있을 때만)
            dim.gameObject.SetActive(false);
        }

        void Update()
        {
            if (showTime >= 0f)
            {
                showTime += Time.unscaledDeltaTime;
                Animate(Mathf.Clamp01(showTime / ShowSeconds));
                if (showTime >= ShowSeconds) showTime = -1f;
            }
            var kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame) Hide();
        }

        // 투명 → 선명, 조금 아래 → 제자리 (끝으로 갈수록 느려지는 곡선)
        void Animate(float t)
        {
            float e = 1f - (1f - t) * (1f - t) * (1f - t);
            group.alpha = e;
            closeGroup.alpha = e;
            panel.anchoredPosition = new Vector2(0f, settings.letterCenterY - RiseFrom * (1f - e));
            var c = theme.resultDim; c.a *= e; dim.color = c;
        }

        // ---------------- 박스 ----------------

        Color BoxFill(bool active)
        {
            var warm = Color.Lerp(theme.resultCard, new Color(0.55f, 0.43f, 0.30f), 0.22f);   // 팝업 카드색보다 조금 밝은 갈색
            return active ? warm : Gray(warm);
        }

        static Color Gray(Color c)
        {
            float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
            return new Color(l, l, l, c.a);
        }

        RectTransform MakeBox(string name, Vector2 pos, string caption, Entry e, bool active, Action onClick)
        {
            // 마우스를 올렸을 때만 켜지는 은은한 붉은 빛 (박스 뒤, 사방 18px 크게)
            Image glow = null;
            if (active)
            {
                glow = UiFactory.Img(name + "Glow", boxLayer, ModernGlow.SoftRect(), Color.clear, Image.Type.Sliced);
                glow.rectTransform.sizeDelta = settings.boxSize + Vector2.one * 36f;
                glow.rectTransform.anchoredPosition = pos;
            }
            var bg = UiFactory.Img(name, boxLayer, SpriteFactory.RoundedRect(18), BoxFill(active), Image.Type.Sliced);
            bg.raycastTarget = true;
            var rt = bg.rectTransform;
            rt.sizeDelta = settings.boxSize;
            rt.anchoredPosition = pos;
            Color edge = active ? Color.Lerp(theme.buttonBorder, Color.white, 0.15f) : Gray(theme.buttonBorder);
            var border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(18, 3), edge, Image.Type.Sliced);
            UiFactory.Stretch(border.rectTransform);

            Color ink = active ? theme.textPrimary : new Color(0.55f, 0.55f, 0.55f);
            Color muted = active ? theme.textMuted : new Color(0.45f, 0.45f, 0.45f);
            float h = settings.boxSize.y, k = Scale;
            // 작은 제목(Tutorial / Stage): 필기체 폰트가 있으면 그 폰트로. 필기체는 같은 크기에서 작아 보여 키운다
            var captionText = Line(rt, "Caption", caption, Mathf.RoundToInt((art != null && art.scriptFont != null ? 34 : 22) * k), muted, h * 0.5f - 34f * k, FontStyle.Normal);
            if (art != null && art.scriptFont != null) captionText.font = art.scriptFont;
            Line(rt, "Item", e.itemName, Mathf.RoundToInt(32 * k), ink, h * 0.5f - 76f * k, FontStyle.Bold);

            // 아이템 아이콘: 그림 묶음의 흰색 아이콘에 강조색(비활성은 회색)을 곱함. 그림이 없으면 글자
            Color iconColor = active ? StarVisuals.ItemColor(e.item) : new Color(0.5f, 0.5f, 0.5f);
            var iconSprite = art != null ? art.ItemIcon(e.item) : null;
            if (iconSprite != null)
            {
                var icon = UiFactory.Img("Icon", rt, iconSprite, iconColor);
                icon.preserveAspect = true;
                icon.rectTransform.sizeDelta = Vector2.one * (104f * k);
                icon.rectTransform.anchoredPosition = new Vector2(0f, 10f * k);
            }
            else Line(rt, "Icon", StarVisuals.ItemGlyph(e.item), Mathf.RoundToInt(40 * k), iconColor, 10f * k, FontStyle.Bold);

            var button = bg.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.transition = Selectable.Transition.None;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.interactable = active;
            if (active && onClick != null) button.onClick.AddListener(() => onClick());
            if (active)
            {
                // 마우스를 올리면 테두리를 실링 스탬프 색으로 (유니티 기본 EventTrigger 사용)
                // 테두리는 3px → 5px로 굵어지고 붉어지며, 뒤의 빛이 켜진다
                var thin = border.sprite;
                var thick = SpriteFactory.RoundedOutline(18, 5);
                var trigger = bg.gameObject.AddComponent<EventTrigger>();
                AddTrigger(trigger, EventTriggerType.PointerEnter, () =>
                {
                    border.sprite = thick; border.color = SealRed;
                    glow.color = new Color(SealRed.r, SealRed.g, SealRed.b, 0.35f);
                });
                AddTrigger(trigger, EventTriggerType.PointerExit, () =>
                {
                    border.sprite = thin; border.color = edge;
                    glow.color = Color.clear;
                });
            }
            return rt;
        }

        static Text Line(RectTransform box, string name, string text, int size, Color color, float y, FontStyle style)
        {
            var t = UiFactory.Label(name, box, text ?? "", size, color, TextAnchor.MiddleCenter, style);
            t.rectTransform.sizeDelta = new Vector2(box.sizeDelta.x - 24f, size + 16f);
            t.rectTransform.anchoredPosition = new Vector2(0f, y);
            return t;
        }

        // 박스 안 요소의 배율: 박스 높이 380일 때 1 (지금 기본 570 → 1.5)
        float Scale { get { return settings.boxSize.y / 380f; } }
        float StatusY { get { return -settings.boxSize.y * 0.5f + 78f * Scale; } }

        // 튜토리얼 클리어 표시: 다이아몬드 하나. 꺼짐은 어두운 회색, 켜짐은 지정 색 + 빛 번짐(코드로 만든 흐린 원)
        void AddGem(RectTransform box, bool lit)
        {
            Color on = settings.lessonLitColor;
            float k = Scale;
            if (lit)
            {
                var glow = UiFactory.Img("GemGlow", box, SpriteFactory.SoftCircle(), new Color(on.r, on.g, on.b, 0.385f));   // 처음 0.55에서 30% 줄임
                glow.rectTransform.sizeDelta = Vector2.one * (130f * k);
                glow.rectTransform.anchoredPosition = new Vector2(0f, StatusY);
            }
            var sprite = art != null ? art.lessonGem : null;
            var gem = UiFactory.Img("Gem", box, sprite != null ? sprite : SpriteFactory.RoundedRect(6), lit ? on : new Color(0.24f, 0.24f, 0.24f));
            gem.preserveAspect = true;
            gem.rectTransform.sizeDelta = Vector2.one * ((sprite != null ? 76f : 44f) * k);
            gem.rectTransform.anchoredPosition = new Vector2(0f, StatusY);
            if (sprite == null) gem.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        }

        // 본 스테이지 표시: 편지 조각(별 그림)을 2×2로. 얻은 최고 별 수만큼 원래 색, 나머지는 어두운 회색
        void AddStars(RectTransform box, int got, int total, bool active)
        {
            var sprite = art != null ? art.star : null;
            float cell = 50f * Scale, gap = 10f * Scale;
            for (int i = 0; i < total; i++)
            {
                int col = i % 2, row = i / 2;
                bool lit = active && i < got;
                Color c = lit ? Color.white : new Color(0.22f, 0.22f, 0.22f, 0.95f);
                Graphic g;
                if (sprite != null)
                {
                    var img = UiFactory.Img("Star" + (i + 1), box, sprite, c);
                    img.preserveAspect = true;
                    g = img;
                }
                else g = UiFactory.Label("Star" + (i + 1), box, "★", Mathf.RoundToInt(40 * Scale), lit ? StarVisuals.StarColor : c, TextAnchor.MiddleCenter);
                g.rectTransform.sizeDelta = new Vector2(cell, cell);
                g.rectTransform.anchoredPosition = new Vector2((col - 0.5f) * (cell + gap), StatusY + (0.5f - row) * (cell + gap) - 6f * Scale);
            }
        }

        static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action action)
        {
            var entry = new EventTrigger.Entry { eventID = type };
            entry.callback.AddListener(_ => action());
            trigger.triggers.Add(entry);
        }
    }
}
