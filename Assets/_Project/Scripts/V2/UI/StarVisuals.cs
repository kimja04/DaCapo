using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 임시 아이콘과 이름 (docs/prototype-v2.md 7장). 그림으로 바꿀 때는 이 파일만 고치면 됩니다.
    /// 아이콘은 글자로 그립니다 (글꼴에 없는 기호는 피함).
    /// </summary>
    public static class StarVisuals
    {
        static readonly string[] Names = { "다카포", "붙임줄", "당김음", "글리산도", "도돌이표" };
        static readonly string[] Glyphs = { "D.C.", "붙임", "당김", "글리", "도돌" };
        // 모든 아이템·이펙트는 한 가지 강조색: 하늘색. 아이템 아이콘(움직임 화살표)과 아이템이 놓인 칸의 유리 틴팅이 같은 색이라
        // 금빛 유리 맵 위에서 아이템 칸이 한눈에 구분된다 (2026-11-28 시안 확정)
        public static readonly Color ItemAccent = new Color(0.61f, 0.80f, 0.95f);

        public static readonly Color StarColor = new Color(1.00f, 0.84f, 0.42f);
        public static readonly Color PitchColor = new Color(1.00f, 0.55f, 0.75f);
        // 조준 표시·안내 글씨도 아이템과 같은 하늘색으로 통일
        public static readonly Color AimTarget = new Color(0.75f, 0.88f, 1.00f, 0.95f);
        public static readonly Color AimPath = new Color(0.75f, 0.88f, 1.00f, 0.50f);
        public static readonly Color ReturnPoint = ItemAccent;

        public static string ItemName(ItemKind item) { return Names[(int)item]; }
        public static string ItemGlyph(ItemKind item) { return Glyphs[(int)item]; }
        public static Color ItemColor(ItemKind item) { return ItemAccent; }

        /// <summary>칸 위에 그릴 글자와 색. 그릴 것이 없으면 false</summary>
        public static bool CellGlyph(CellKind kind, out string glyph, out Color color)
        {
            ItemKind item;
            if (StarMap.TryItemOf(kind, out item)) { glyph = ItemGlyph(item); color = ItemColor(item); return true; }
            if (kind == CellKind.Star) { glyph = "★"; color = StarColor; return true; }
            if (kind == CellKind.PitchUp) { glyph = "^"; color = PitchColor; return true; }
            glyph = null; color = Color.white;
            return false;
        }
    }
}
