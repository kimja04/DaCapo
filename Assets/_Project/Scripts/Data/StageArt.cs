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
        [Range(0.2f,1f)] public float playerScale=0.70f;
        [Range(0.2f,1f)] public float itemScale=0.78f;
        public Sprite Item(TileKind kind)
        {
            switch(kind){case TileKind.ItemRest:return rest;case TileKind.ItemRepeatStart:return repeatStart;case TileKind.ItemRepeatEnd:return repeatEnd;case TileKind.ItemDaCapo:return daCapo;default:return null;}
        }
    }
}
