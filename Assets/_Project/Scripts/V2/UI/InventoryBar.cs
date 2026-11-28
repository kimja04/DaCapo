using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 인벤토리 바 (docs/prototype-v2.md 7장). 화면 아래, 스테이지에서 사용할 수 있는 아이템 슬롯.
    /// 슬롯: 숫자키, 임시 아이콘(글자), 이름, 개수. 고른 슬롯은 강조, 없는 아이템은 흐리게.
    /// 나들이 중에는 도돌이표 슬롯이 이동 전 "취소", 이동 후 "복귀"로 바뀝니다.
    /// </summary>
    public sealed class InventoryBar
    {
        public event Action<ItemKind> SlotClicked;

        const float SlotWidth = 230f, SlotHeight = 104f, Gap = 18f, Bottom = 24f;
        // 모던 UI: 꽉 찬 상자 대신 가는 테두리만 있는 낮은 슬롯. 고른 슬롯은 조준 색(민트)으로 빛난다.
        const float ModernWidth = 204f, ModernHeight = 86f, ModernGap = 12f, ModernBottom = 34f;
        /// <summary>모던 UI 아이템 바 전체 가로 길이 (정방형 맵이 이 폭에 맞춰 양쪽으로 넓어진다)</summary>
        public const float ModernTotalWidth = StarMap.ItemTypes * ModernWidth + (StarMap.ItemTypes - 1) * ModernGap;

        sealed class Slot
        {
            public Image bg, border, glow;
            public Text key, name, count;
            public Graphic icon;   // 글자(Text) 또는 그림(Image). 색만 바꾸므로 둘 다 Graphic으로 다룬다
        }

        StageTheme theme;
        StarArt art;   // 아이템 바 아이콘 그림 (없으면 글자)
        bool modern;
        readonly Slot[] slots = new Slot[StarMap.ItemTypes];

        public bool HasSlot(ItemKind item) => slots[(int)item] != null;

        /// <summary>화면 좌표가 어느 아이템 슬롯 위인지 (우클릭 설명용). 캔버스가 Overlay라 카메라는 null</summary>
        public bool TryGetSlot(Vector2 screenPoint, out ItemKind item)
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null || !RectTransformUtility.RectangleContainsScreenPoint(slots[i].bg.rectTransform, screenPoint, null)) continue;
                item = (ItemKind)i;
                return true;
            }
            item = default;
            return false;
        }

        public static InventoryBar Build(RectTransform root, StageTheme theme, StarMap map = null, StarArt art = null)
        {
            var bar = new InventoryBar { theme = theme, art = art, modern = theme.modernUi };
            bar.Create(root, map);
            return bar;
        }

        void Create(RectTransform root, StarMap map)
        {
            var panel = UiFactory.Rect("InventoryBar", root);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0f);
            panel.pivot = new Vector2(0.5f, 0f);
            var available = new bool[StarMap.ItemTypes];
            if (map == null) Array.Fill(available, true);
            else for (int cell = 0; cell < map.CellCount; cell++)
                if (StarMap.TryItemOf(map.KindAt(cell), out var kind)) available[(int)kind] = true;
            if (!Array.Exists(available, present => present)) return;
            // 슬롯 자리는 아이템 번호로 고정한다 (5칸 폭, 다카포 1번 … 도돌이표 5번). 맵에 없는 아이템 자리는 비워 둔다
            const int columns = StarMap.ItemTypes;
            if (modern) { CreateModern(panel, available, columns); return; }
            float width = columns * SlotWidth + (columns - 1) * Gap;
            panel.sizeDelta = new Vector2(width, SlotHeight);
            panel.anchoredPosition = new Vector2(0f, Bottom);
            for (int i = 0; i < StarMap.ItemTypes; i++)
            {
                var item = (ItemKind)i;
                if (!available[i]) continue;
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
                slots[i] = s;
            }
        }

        void CreateModern(RectTransform panel, bool[] available, int columns)
        {
            float width = columns * ModernWidth + (columns - 1) * ModernGap;
            panel.sizeDelta = new Vector2(width, ModernHeight);
            panel.anchoredPosition = new Vector2(0f, ModernBottom);
            for (int i = 0; i < StarMap.ItemTypes; i++)
            {
                if (!available[i]) continue;
                var item = (ItemKind)i;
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
                s.icon = Icon(rt, item, 30, new Vector2(38f, 0f), new Vector2(38f, 0f), 44f);
                s.name = UiFactory.Label("Name", rt, StarVisuals.ItemName(item), 18, theme.textMuted, TextAnchor.LowerLeft);
                UiFactory.Stretch(s.name.rectTransform); s.name.rectTransform.offsetMin = new Vector2(38f, 9f);
                s.count = UiFactory.Label("Count", rt, "", 32, theme.textPrimary, TextAnchor.MiddleRight);
                UiFactory.Stretch(s.count.rectTransform); s.count.rectTransform.offsetMax = new Vector2(-18f, 0f);
                var button = rt.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.targetGraphic = s.bg;
                button.navigation = new Navigation { mode = Navigation.Mode.None };
                button.onClick.AddListener(() => SlotClicked?.Invoke(item));
                slots[i] = s;
            }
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
                var item = (ItemKind)i;
                var s = slots[i];
                if (s == null) continue;
                bool returnSlot = item == ItemKind.Repeat && p.InExcursion;
                int count = p.Count(item);
                bool available = returnSlot || count > 0;
                bool isSelected = selected.HasValue && selected.Value == item;
                s.count.text = returnSlot ? "" : "×" + count;
                s.name.text = returnSlot ? (p.CanCancelRepeat ? "취소" : "복귀 (" + p.ExcursionLeft + ")") : "";
                if (s.icon is Text) s.icon.rectTransform.offsetMin = new Vector2(38f, returnSlot ? 10f : 0f);
                else s.icon.rectTransform.anchoredPosition = new Vector2(38f, returnSlot ? 10f : 0f);
                float alpha = available ? 1f : 0.3f;
                var c = StarVisuals.ItemColor(item);
                s.icon.color = new Color(c.r, c.g, c.b, alpha);
                s.count.color = new Color(theme.textPrimary.r, theme.textPrimary.g, theme.textPrimary.b, available ? 1f : 0.35f);
                s.name.color = new Color(theme.textMuted.r, theme.textMuted.g, theme.textMuted.b, available ? 1f : 0.45f);
                s.key.color = new Color(theme.textMuted.r, theme.textMuted.g, theme.textMuted.b, available ? 0.8f : 0.35f);

                // 맵과 같은 틴팅된 유리 칸: 유리 색 면 + 빛나는 금빛 테두리. 고른 칸은 유리 안에 따뜻한 빛이 차오른다.
                var glass = Color.Lerp(theme.mapBase, theme.ringColor, 0.25f);
                var edge = Color.Lerp(theme.mapLine, Color.white, 0.25f);
                // 가진 칸은 차분하게(옅은 테두리), 없는 칸은 더 흐리게. 고른 칸만 빛이 차올라 확실히 구분된다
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
                    s.icon.color = Color.white;
                    s.count.color = Color.white;
                }
                s.border.color = border; s.bg.color = fill; s.glow.color = glow;
            }
        }

        public void Render(StarPuzzle p, ItemKind? selected)
        {
            if (modern) { RenderModern(p, selected); return; }
            for (int i = 0; i < slots.Length; i++)
            {
                var item = (ItemKind)i;
                var s = slots[i];
                if (s == null) continue;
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
                s.border.color = isSelected ? StarVisuals.AimTarget : returnSlot ? StarVisuals.ReturnPoint : theme.buttonBorder;
                s.bg.color = isSelected ? Color.Lerp(theme.buttonFill, StarVisuals.AimTarget, 0.25f) : theme.buttonFill;
            }
        }
    }
}
