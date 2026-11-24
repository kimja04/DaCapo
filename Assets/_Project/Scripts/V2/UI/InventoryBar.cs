using System;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.V2
{
    /// <summary>
    /// 인벤토리 바 (docs/prototype-v2.md 7장). 화면 아래, 아이템 종류마다 고정 슬롯 5개.
    /// 슬롯: 숫자키, 임시 아이콘(글자), 이름, 개수. 고른 슬롯은 강조, 없는 아이템은 흐리게.
    /// 나들이 중에는 도돌이표 슬롯이 "복귀"로 바뀝니다.
    /// </summary>
    public sealed class InventoryBar
    {
        public event Action<ItemKind> SlotClicked;

        const float SlotWidth = 230f, SlotHeight = 104f, Gap = 18f, Bottom = 24f;

        sealed class Slot
        {
            public Image bg, border;
            public Text key, icon, name, count;
        }

        StageTheme theme;
        readonly Slot[] slots = new Slot[StarMap.ItemTypes];

        public bool HasSlot(ItemKind item) => slots[(int)item] != null;

        public static InventoryBar Build(RectTransform root, StageTheme theme, StarMap map = null)
        {
            var bar = new InventoryBar { theme = theme };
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
            int count = Array.FindAll(available, present => present).Length;
            if (count == 0) return;
            float width = count * SlotWidth + (count - 1) * Gap;
            int column = 0;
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
                rt.anchoredPosition = new Vector2(column++ * (SlotWidth + Gap), 0f);
                var s = new Slot();
                s.bg = rt.gameObject.AddComponent<Image>();
                s.bg.sprite = SpriteFactory.RoundedRect(22); s.bg.type = Image.Type.Sliced; s.bg.color = theme.buttonFill;
                s.border = UiFactory.Img("Border", rt, SpriteFactory.RoundedOutline(22, 3), theme.buttonBorder, Image.Type.Sliced);
                UiFactory.Stretch(s.border.rectTransform);
                s.key = UiFactory.Label("Key", rt, (i + 1).ToString(), 22, theme.textMuted, TextAnchor.UpperLeft, FontStyle.Bold);
                UiFactory.Stretch(s.key.rectTransform); s.key.rectTransform.offsetMin = new Vector2(12f, 0f); s.key.rectTransform.offsetMax = new Vector2(0f, -8f);
                s.icon = UiFactory.Label("Icon", rt, StarVisuals.ItemGlyph(item), 30, StarVisuals.ItemColor(item), TextAnchor.MiddleLeft, FontStyle.Bold);
                UiFactory.Stretch(s.icon.rectTransform); s.icon.rectTransform.offsetMin = new Vector2(40f, 0f);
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

        public void Render(StarPuzzle p, ItemKind? selected)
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
