using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 인벤토리 바 (docs/prototype-v2.md 7장). 화면 아래에 1~5번 슬롯을 항상 표시합니다.
    /// 슬롯: 숫자키, 임시 아이콘(글자), 이름, 개수. 고른 슬롯은 강조, 없는 아이템은 흐리게.
    /// 나들이 중에는 도돌이표 슬롯이 이동 전 "취소", 이동 후 "복귀"로 바뀝니다.
    /// </summary>
    public sealed class InventoryBar
    {
        public event Action<ItemKind> SlotClicked;
        public event Action<ItemKind> InfoClicked;

        const float SlotWidth = 230f, SlotHeight = 104f, Gap = 18f, Bottom = 24f;
        // 모던 UI: 꽉 찬 상자 대신 가는 테두리만 있는 낮은 슬롯. 고른 슬롯은 조준 색(민트)으로 빛난다.
        const float ModernWidth = 204f, ModernHeight = 86f, ModernGap = 12f, ModernBottom = 34f;
        /// <summary>모던 UI 아이템 바 전체 가로 길이 (정방형 맵이 이 폭에 맞춰 양쪽으로 넓어진다)</summary>
        public const float ModernTotalWidth = StarMap.ItemTypes * ModernWidth + (StarMap.ItemTypes - 1) * ModernGap;

        sealed class Slot
        {
            public Image bg, border, glow;
            public Text key, name, count, sub;
            public Graphic icon;      // 기존 테마: 글자(Text) 또는 그림(Image)
            public CanvasGroup art;   // 모던: 아이템 그림 (팀원 악보 기호, 하늘색)
        }

        StageTheme theme;
        StarArt art;   // 아이템 바 아이콘 그림 (없으면 글자)
        bool modern;
        static readonly ItemKind[] slotOrder =
        {
            ItemKind.Tie, ItemKind.Glissando, ItemKind.Repeat, ItemKind.Syncopation, ItemKind.DaCapo
        };
        readonly Slot[] slots = new Slot[StarMap.ItemTypes];

        internal static ItemKind ItemAtSlot(int index) => slotOrder[index];
        internal static int KeyFor(ItemKind item) => Array.IndexOf(slotOrder, item) + 1;

        /// <summary>화면 좌표가 어느 아이템 슬롯 위인지 (우클릭 설명용). 캔버스가 Overlay라 카메라는 null</summary>
        public bool TryGetSlot(Vector2 screenPoint, out ItemKind item)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (!RectTransformUtility.RectangleContainsScreenPoint(slots[i].bg.rectTransform, screenPoint, null)) continue;
                item = ItemAtSlot(i);
                return true;
            }
            item = default;
            return false;
        }

        public static InventoryBar Build(RectTransform root, StageTheme theme, StarArt art = null)
        {
            var bar = new InventoryBar { theme = theme, art = art, modern = theme.modernUi };
            bar.Create(root);
            return bar;
        }

        void Create(RectTransform root)
        {
            var panel = UiFactory.Rect("InventoryBar", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            if (modern) { CreateModern(panel); return; }
            float width = StarMap.ItemTypes * SlotWidth + (StarMap.ItemTypes - 1) * Gap;
            panel.sizeDelta = new Vector2(width, SlotHeight);
            panel.anchoredPosition = new Vector2(0f, Bottom);
            for (int i = 0; i < StarMap.ItemTypes; i++)
            {
                var item = ItemAtSlot(i);
                var rt = UiFactory.Rect("Slot" + (i + 1), panel);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(SlotWidth, SlotHeight);
                rt.anchoredPosition = new Vector2(i * (SlotWidth + Gap), 0f);
                var s = new Slot();
                s.bg = rt.gameObject.AddComponent<Image>();
                s.bg.sprite = SpriteFactory.RoundedRect(22); s.bg.type = Image.Type.Sliced; s.bg.color = theme.buttonFill;
                s.border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(22, 3), theme.buttonBorder, Image.Type.Sliced);
                UiFactory.Stretch(s.border.rectTransform);
                s.key = UiFactory.Label("Key", rt, (i + 1).ToString(), 22, theme.textMuted, TextAnchor.UpperLeft, FontStyle.Bold);
                UiFactory.Stretch(s.key.rectTransform); s.key.rectTransform.offsetMin = new Vector2(12f, 0f); s.key.rectTransform.offsetMax = new Vector2(0f, -8f);
                s.icon = Icon(rt, item, 30, new Vector2(40f, 0f), new Vector2(40f, 12f), 50f);
                s.name = UiFactory.Label("Name", rt, StarVisuals.ItemName(item), 22, theme.textPrimary, TextAnchor.LowerLeft);
                UiFactory.Stretch(s.name.rectTransform); s.name.rectTransform.offsetMin = new Vector2(40f, 10f);
                s.count = UiFactory.Label("Count", rt, "", 34, theme.textPrimary, TextAnchor.MiddleRight, FontStyle.Bold);
                UiFactory.Stretch(s.count.rectTransform); s.count.rectTransform.offsetMax = new Vector2(-16f, 0f);
                var button = rt.gameObject.AddComponent<Button>();
                button.targetGraphic = s.bg;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SlotClicked?.Invoke(item));
                AddInfoButton(rt, item);
                slots[i] = s;
            }
        }

        void CreateModern(RectTransform panel)
        {
            panel.sizeDelta = new Vector2(ModernTotalWidth, ModernHeight);
            panel.anchoredPosition = new Vector2(0f, ModernBottom);
            for (int i = 0; i < StarMap.ItemTypes; i++)
            {
                var item = ItemAtSlot(i);
                var s = new Slot();
                float x = i * (ModernWidth + ModernGap);
                // 고른 슬롯 둘레로 번지는 빛 (평소엔 투명). 슬롯 뒤에 그려야 안쪽 글자가 가려지지 않으므로 슬롯과 형제로 먼저 만든다.
                s.glow = UiFactory.Img("Glow" + (i + 1), panel, ModernGlow.SoftRect(), Color.clear, Image.Type.Sliced);
                var g = s.glow.rectTransform;
                g.anchorMin = g.anchorMax = new Vector2(0f, 0.5f);
                g.pivot = new Vector2(0f, 0.5f);
                g.sizeDelta = new Vector2(ModernWidth + 32f, ModernHeight + 32f);
                g.anchoredPosition = new Vector2(x - 16f, 0f);
                var rt = UiFactory.Rect("Slot" + (i + 1), panel);
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 0.5f);
                rt.pivot = new Vector2(0f, 0.5f);
                rt.sizeDelta = new Vector2(ModernWidth, ModernHeight);
                rt.anchoredPosition = new Vector2(x, 0f);
                s.bg = rt.gameObject.AddComponent<Image>();
                s.bg.sprite = SpriteFactory.RoundedRect(6); s.bg.type = Image.Type.Sliced;
                s.border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(6, 2), theme.dustColor, Image.Type.Sliced);
                UiFactory.Stretch(s.border.rectTransform);
                s.border.raycastTarget = false;
                s.key = UiFactory.Label("Key", rt, (i + 1).ToString(), 18, theme.textMuted, TextAnchor.UpperLeft);
                UiFactory.Stretch(s.key.rectTransform); s.key.rectTransform.offsetMin = new Vector2(14f, 0f); s.key.rectTransform.offsetMax = new Vector2(0f, -8f);
                // 왼쪽: 아이템 그림, 가운데: 쉬운 이름(크게) + 악보 이름(작게), 오른쪽: 개수
                bool clean = theme.cleanSpace;   // 깔끔한 우주: 이름·설명·? 단추 없이 아이템 그림(과 개수)만
                var pic = ItemIcons.Build(rt, item, clean ? 62f : 58f, StarVisuals.ItemColor(item));
                pic.anchorMin = pic.anchorMax = clean ? new Vector2(0.5f, 0.5f) : new Vector2(0f, 0.5f);
                pic.anchoredPosition = clean ? new Vector2(-8f, 0f) : new Vector2(48f, -3f);
                s.art = pic.GetComponent<CanvasGroup>();
                s.name = UiFactory.Label("Name", rt, ItemIcons.FriendlyName(item), 17, theme.textPrimary, TextAnchor.MiddleLeft);
                UiFactory.Stretch(s.name.rectTransform); s.name.rectTransform.offsetMin = new Vector2(84f, 14f); s.name.rectTransform.offsetMax = new Vector2(-46f, 0f);
                s.name.horizontalOverflow = HorizontalWrapMode.Wrap; s.name.resizeTextForBestFit = true; s.name.resizeTextMinSize = 12; s.name.resizeTextMaxSize = 17;   // 긴 이름(미끄러지기)도 개수와 겹치지 않게
                s.sub = UiFactory.Label("Sub", rt, StarVisuals.ItemName(item), 13, theme.textMuted, TextAnchor.MiddleLeft);
                UiFactory.Stretch(s.sub.rectTransform); s.sub.rectTransform.offsetMin = new Vector2(84f, 0f); s.sub.rectTransform.offsetMax = new Vector2(-46f, -30f);
                s.count = UiFactory.Label("Count", rt, "", 22, theme.textPrimary, TextAnchor.MiddleRight);
                UiFactory.Stretch(s.count.rectTransform); s.count.rectTransform.offsetMax = new Vector2(-18f, 0f);
                var button = rt.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = s.bg;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SlotClicked?.Invoke(item));
                if (clean) { s.name.gameObject.SetActive(false); s.sub.gameObject.SetActive(false); }
                else AddInfoButton(rt, item);
                slots[i] = s;
            }
        }

        void AddInfoButton(RectTransform slot, ItemKind item)
        {
            var fill = Color.Lerp(theme.buttonFill, theme.buttonBorder, 0.45f);
            var bg = UiFactory.Img("ItemHelp", slot, SpriteFactory.Circle(), fill);
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
            rt.anchoredPosition = new Vector2(-8f, -7f);
            rt.sizeDelta = Vector2.one * 32f;
            bg.raycastTarget = true;

            var label = UiFactory.Label("Label", rt, "?", 22, theme.textPrimary, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiFactory.Stretch(label.rectTransform);
            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = bg;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => InfoClicked?.Invoke(item));
        }

        /// <summary>
        /// 슬롯의 아이템 아이콘. 그림이 있으면 왼쪽 정렬 정사각 그림(크기 picSize, 왼쪽 아래 기준 위치 picAt),
        /// 없으면 지금처럼 글자(textOffset = 글자 영역의 왼쪽·아래 여백).
        /// </summary>
        Graphic Icon(RectTransform slot, ItemKind item, int fontSize, Vector2 textOffset, Vector2 picAt, float picSize)
        {
            var picture = art != null ? art.ItemIcon(item) : null;
            if (picture == null)
            {
                var text = UiFactory.Label("Icon", slot, StarVisuals.ItemGlyph(item), fontSize, StarVisuals.ItemColor(item), TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Stretch(text.rectTransform); text.rectTransform.offsetMin = textOffset;
                return text;
            }
            var image = UiFactory.Img("Icon", slot, picture, StarVisuals.ItemColor(item));
            image.preserveAspect = true;
            image.raycastTarget = false;
            var r = image.rectTransform;
            r.anchorMin = r.anchorMax = new Vector2(0f, 0.5f);
            r.pivot = new Vector2(0f, 0.5f);
            r.sizeDelta = new Vector2(picSize, picSize);
            r.anchoredPosition = new Vector2(picAt.x, picAt.y);
            return image;
        }

        void RenderModern(StarPuzzle p, ItemKind? selected)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                var item = ItemAtSlot(i);
                var s = slots[i];
                bool returnSlot = item == ItemKind.Repeat && p.InExcursion;
                int count = p.Count(item);
                bool available = returnSlot || count > 0;
                bool isSelected = selected.HasValue && selected.Value == item;
                s.count.text = returnSlot ? (theme.cleanSpace ? (p.CanCancelRepeat ? "취소" : "복귀") : "") : "×" + count;
                // 쉬운 이름(처음으로, 넘기 …)을 크게, 악보 이름을 그 아래 작게. 도돌이표 나들이 중에는 복귀 횟수(되돌릴 수 있으면 취소)
                s.name.text = returnSlot ? (p.CanCancelRepeat ? "취소" : "복귀 (" + p.ExcursionLeft + ")") : ItemIcons.FriendlyName(item);
                float alpha = available ? 1f : 0.3f;
                if (s.art != null) s.art.alpha = available ? 1f : 0.32f;
                s.count.color = new Color(theme.textPrimary.r, theme.textPrimary.g, theme.textPrimary.b, available ? 1f : 0.35f);
                s.name.color = new Color(theme.textPrimary.r, theme.textPrimary.g, theme.textPrimary.b, available ? 0.95f : 0.4f);
                if (s.sub != null) s.sub.color = new Color(theme.textMuted.r, theme.textMuted.g, theme.textMuted.b, available ? 0.85f : 0.4f);
                s.key.color = new Color(theme.textMuted.r, theme.textMuted.g, theme.textMuted.b, available ? 0.8f : 0.35f);

                // 맵과 같은 틴팅된 유리 칸: 유리 색 면 + 빛나는 금빛 테두리. 고른 칸은 유리 안에 따뜻한 빛이 차오른다.
                var glass = Color.Lerp(theme.mapBase, theme.ringColor, 0.25f);
                var edge = Color.Lerp(theme.mapLine, Color.white, 0.25f);
                // 가진 칸은 차분하게(옅은 테두리), 없는 칸은 더 흐리게. 고른 칸만 빛이 차올라 확실히 구분된다
                // 깔끔한 우주: 인벤토리 칸은 아이템 포인트 색으로 물든다 (맵 테두리 색과는 별개)
                if (theme.cleanSpace)
                {
                    var pt = StarVisuals.ItemAccent;
                    glass = Color.Lerp(theme.mapBase, pt, 0.35f);
                    edge = Color.Lerp(pt, Color.white, 0.2f);
                }
                Color border = new Color(edge.r, edge.g, edge.b, available ? 0.45f : 0.2f);
                Color fill = new Color(glass.r, glass.g, glass.b, available ? 0.22f : 0.1f);
                Color glow = Color.clear;
                if (returnSlot) { var r = StarVisuals.ReturnPoint; border = new Color(r.r, r.g, r.b, 0.9f); fill = new Color(r.r, r.g, r.b, 0.10f); }
                if (isSelected)
                {
                    var accent = StarVisuals.ItemAccent;                      // 고른 칸은 조준 칸과 같은 연보라로 빛난다
                    var hi = Color.Lerp(accent, Color.white, 0.35f);
                    border = new Color(hi.r, hi.g, hi.b, 1f);
                    fill = new Color(accent.r, accent.g, accent.b, 0.38f);
                    glow = new Color(accent.r, accent.g, accent.b, 0.55f * theme.glowStrength);
                    s.count.color = Color.white;
                    s.name.color = Color.white;
                }
                s.border.color = border; s.bg.color = fill; s.glow.color = glow;
            }
        }

        public void Render(StarPuzzle p, ItemKind? selected)
        {
            if (modern) { RenderModern(p, selected); return; }
            for (int i = 0; i < slots.Length; i++)
            {
                var item = ItemAtSlot(i);
                var s = slots[i];
                bool returnSlot = item == ItemKind.Repeat && p.InExcursion;
                int count = p.Count(item);
                bool available = returnSlot || count > 0;
                bool isSelected = selected.HasValue && selected.Value == item;
                s.count.text = returnSlot ? "" : "×" + count;
                s.name.text = p.CanCancelRepeat && returnSlot ? "취소" :
                    returnSlot ? "복귀 (" + p.ExcursionLeft + ")" : StarVisuals.ItemName(item);
                float alpha = available ? 1f : 0.35f;
                var c = StarVisuals.ItemColor(item);
                s.icon.color = new Color(c.r, c.g, c.b, alpha);
                s.name.color = new Color(theme.textPrimary.r, theme.textPrimary.g, theme.textPrimary.b, alpha);
                s.count.color = s.name.color;
                s.key.color = new Color(theme.textMuted.r, theme.textMuted.g, theme.textMuted.b, alpha);
                s.border.color = isSelected ? StarVisuals.AimTarget : returnSlot ? StarVisuals.ReturnPoint : theme.buttonBorder;
                s.bg.color = isSelected ? Color.Lerp(theme.buttonFill, StarVisuals.AimTarget, 0.25f) : theme.buttonFill;
            }
        }
    }
}
