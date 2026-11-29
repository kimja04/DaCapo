using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 칸과 아이템 그림 묶음. 씬의 StarBootstrap "Art" 칸에 넣으면 코드로 그리던 모양 대신 이 그림을 씁니다.
    /// 비어 있는 칸은 지금처럼 코드로 그립니다. 그림을 넣을 때 Image 색은 흰색이라 원래 색 그대로 나옵니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Star Art", fileName = "StarArt")]
    public class StarArt : ScriptableObject
    {
        [Header("칸")]
        [Tooltip("바닥 칸 (별·아이템·출발 칸의 바닥도 이 그림)")]
        public Sprite floor;
        [Tooltip("지나온 바닥 칸. 비우면 바닥 그림을 씁니다")]
        public Sprite floorVisited;
        [Tooltip("벽 칸")]
        public Sprite wall;
        [Tooltip("켜면 지나온 칸 그림에 지나온 길 색을 입힙니다 (출발→현재 순서가 보임)")]
        public bool tintVisited = true;
        [Tooltip("칸 사이 간격 (칸 크기 대비). 0.08 = 기존, 0 = 칸이 붙어 오선이 이어짐")]
        [Range(0f, 0.2f)] public float cellGap = 0.08f;
        [Tooltip("판 영역의 좌우 여백(px, 1920 기준). 64 = 기존. 426 = feature/UI 규격(판 폭 = 아이템 바 폭 1068px). " +
                 "426 이상이면 판이 규격을 넘지 않는다")]
        [Range(64f, 500f)] public float boardSideMargin = 64f;

        [Header("캐릭터·별·출발")]
        [Tooltip("캐릭터 (멈춰 있을 때와 이동하는 중 모두)")]
        public Sprite player;
        [Tooltip("별 = 편지 조각 (맵 칸 위)")]
        public Sprite star;
        [Tooltip("출발 칸 표시 (캐릭터가 출발 칸을 떠난 뒤 보임)")]
        public Sprite start;

        [Header("허브 선택 창")]
        [Tooltip("튜토리얼 클리어 다이아몬드 (흰색 기반, 색을 곱해 켜고 끔)")]
        public Sprite lessonGem;
        [Tooltip("선택 창 박스 제목(Tutorial / Stage)용 영문 필기체 폰트 (Dancing Script, SIL OFL)")]
        public Font scriptFont;

        [Header("아이템 (순서: 다카포, 붙임줄, 당김음, 글리산도, 도돌이표)")]
        [Tooltip("맵 칸 위에 놓인 아이템 그림")]
        public Sprite[] items = new Sprite[StarMap.ItemTypes];
        [Tooltip("화면 아래 아이템 바 아이콘 (흰색 그림에 아이템 강조색을 곱해 씀)")]
        public Sprite[] itemIcons = new Sprite[StarMap.ItemTypes];

        public Sprite Item(ItemKind kind) { return Pick(items, kind); }
        public Sprite ItemIcon(ItemKind kind) { return Pick(itemIcons, kind); }

        static Sprite Pick(Sprite[] list, ItemKind kind)
        {
            int i = (int)kind;
            return list != null && i < list.Length ? list[i] : null;
        }
    }
}
