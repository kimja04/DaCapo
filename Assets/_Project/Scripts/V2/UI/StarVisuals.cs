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
        static readonly Color DefaultAccent = new Color(0.61f, 0.80f, 0.95f);
        // 스테이지 테마(깔끔한 우주)가 포인트 색을 정하면 아이템·조준·복귀 표시가 모두 그 색을 따른다. 비우면 기본 하늘색.
        static Color? accentOverride;

        /// <summary>스테이지를 열 때마다 호출한다. null 이면 기본 하늘색으로 되돌린다 (도메인 리로드를 끄면 값이 남기 때문).</summary>
        public static void SetAccent(Color? accent) { accentOverride = accent; }

        public static Color ItemAccent { get { return accentOverride ?? DefaultAccent; } }

        static Color? starOverride;
        /// <summary>스테이지를 열 때마다 호출한다. 깔끔한 우주 테마는 별 색을 바탕에 맞춘 색으로 정한다. null 이면 기본 금빛.</summary>
        public static void SetStarColor(Color? c) { starOverride = c; }
        public static Color StarColor { get { return starOverride ?? new Color(1.00f, 0.84f, 0.42f); } }
        public static readonly Color PitchColor = new Color(1.00f, 0.55f, 0.75f);
        // 조준 표시·안내 글씨도 아이템과 같은 색으로 통일
        public static Color AimTarget
        {
            get
            {
                if (!accentOverride.HasValue) return new Color(0.75f, 0.88f, 1.00f, 0.95f);
                var c = Color.Lerp(accentOverride.Value, Color.white, 0.35f); c.a = 0.95f; return c;
            }
        }
        public static Color AimPath
        {
            get
            {
                if (!accentOverride.HasValue) return new Color(0.75f, 0.88f, 1.00f, 0.50f);
                var c = Color.Lerp(accentOverride.Value, Color.white, 0.35f); c.a = 0.50f; return c;
            }
        }
        public static Color ReturnPoint { get { return ItemAccent; } }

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
