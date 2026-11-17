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
        static readonly Color[] Colors =
        {
            new Color(1.00f, 0.62f, 0.36f), // 다카포: 주황
            new Color(0.55f, 0.85f, 1.00f), // 붙임줄: 하늘
            new Color(0.80f, 0.60f, 1.00f), // 당김음: 보라
            new Color(0.45f, 0.95f, 0.70f), // 글리산도: 초록
            new Color(1.00f, 0.85f, 0.40f), // 도돌이표: 노랑
        };

        public static readonly Color StarColor = new Color(1.00f, 0.84f, 0.42f);
        public static readonly Color PitchColor = new Color(1.00f, 0.55f, 0.75f);
        public static readonly Color AimTarget = new Color(0.50f, 1.00f, 0.80f, 0.85f);
        public static readonly Color AimPath = new Color(0.50f, 1.00f, 0.80f, 0.30f);
        public static readonly Color ReturnPoint = new Color(1.00f, 0.85f, 0.40f);

        public static string ItemName(ItemKind item) { return Names[(int)item]; }
        public static string ItemGlyph(ItemKind item) { return Glyphs[(int)item]; }
        public static Color ItemColor(ItemKind item) { return Colors[(int)item]; }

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
