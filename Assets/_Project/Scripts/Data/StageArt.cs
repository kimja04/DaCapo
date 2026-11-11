using UnityEngine;
using UnityEngine.UI;
namespace Dacapo
{
    [CreateAssetMenu(menuName="Dacapo/Stage Art",fileName="Art_Rehearsal")]
    public class StageArt : ScriptableObject
    {
        [Header("배경 / 타일 (원본 색 유지)")]
        public Sprite background;
        public Sprite floor;
        public Sprite wall;
        public Image.Type tileType=Image.Type.Simple;
        [Header("캐릭터 / 시작 / 도착")]
        public Sprite player;
        public Sprite start;
        public Sprite goal;
        [Header("아이템")]
        public Sprite rest;
        public Sprite repeatStart;
        public Sprite repeatEnd;
        [HideInInspector] public Sprite pitchUp; // 이전 에셋 호환용. 게임에서는 사용하지 않음.
        public Sprite daCapo;
        [Range(0.2f,3f)] public float playerScale=0.70f;
        [Range(0.2f,3f)] public float itemScale=0.78f;
        [Range(0.2f,3f)] public float goalScale=0.85f;
        [Range(0.2f,3f)] public float startScale=0.85f;

        [Header("꿈속 연습실 (통짜 맵 그림) — boardColor 가 있으면 켜짐")]
        [Tooltip("색이 모두 돌아온 맵 그림 (바닥+가구+섬 두께)")] public Sprite boardColor;
        [Tooltip("색이 없는 회색 맵 그림. 진행도만큼 boardColor 가 위로 겹쳐 보입니다")] public Sprite boardGray;
        [Tooltip("그림 둘레 여백 (칸 크기 대비)")] public float boardPad=0.190476f;
        [Tooltip("섬 두께 (칸 크기 대비)")] public float boardSlab=0.285714f;
        public Sprite goalBeam;
        public Sprite hintBox;
        public Sprite hintArrow;
        [Tooltip("배경에 떠다니는 음표 모양들 (흰색, 코드에서 색을 입힘)")] public Sprite[] noteGlyphs;
        public bool Dream{get{return boardColor!=null&&boardGray!=null;}}
        public Sprite Item(TileKind kind)
        {
            switch(kind){case TileKind.ItemRest:return rest;case TileKind.ItemRepeatStart:return repeatStart;case TileKind.ItemRepeatEnd:return repeatEnd;case TileKind.ItemDaCapo:return daCapo;default:return null;}
        }
    }
}
