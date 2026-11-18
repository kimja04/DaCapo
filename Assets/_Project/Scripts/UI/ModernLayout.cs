using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 모던 UI의 화면 배치 약속. 1920x1080 기준이고 좌표 원점은 화면 가운데(위가 +)입니다.
    /// 맵(BoardView), 상단 숨김 HUD(ModernHud), 배경(BackgroundView)이 같은 값을 써서 서로 어긋나지 않게 합니다.
    /// </summary>
    public static class ModernLayout
    {
        /// <summary>정방형 맵 한 변</summary>
        public const float MapSize = 900f;
        /// <summary>맵과 박 테두리 사이 간격</summary>
        public const float RingGap = 16f;
        public const float RingThickness = 3f;

        /// <summary>박 테두리 한 변 길이</summary>
        public static float RingSide { get { return MapSize + RingGap * 2f; } }

        /// <summary>왼쪽 빈 공간 가운데: 별 개수가 글자로 모이는 자리</summary>
        public static readonly Vector2 CountCenter = new Vector2(-713f, 0f);
        /// <summary>오른쪽 빈 공간 가운데: Tab 안내가 모이는 자리</summary>
        public static readonly Vector2 ButtonsCenter = new Vector2(713f, 0f);
        /// <summary>오른쪽 빈 공간의 버튼 자리 (되돌리기, 처음부터, 재생)</summary>
        public static readonly Vector2[] ButtonSlots =
        {
            new Vector2(713f, 190f), new Vector2(713f, 0f), new Vector2(713f, -190f)
        };
    }
}
