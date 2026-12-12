using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 공용 아이템 효과음 세트 (docs/sound-design.md "아이템 효과"). 곡 에셋(FragmentSong)의 Item Fx > Shared Set에 연결하면,
    /// 곡 에셋의 효과음 칸이 비어 있을 때 이 세트의 것을 씁니다 (곡 에셋에 넣은 게 우선).
    /// 아이템을 쓰는 순간 바로 SFX 그룹으로 울립니다. 칸이 비면 소리 없음.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/V2/Item Sfx Set", fileName = "ItemSfxSet")]
    public class ItemSfxSet : ScriptableObject
    {
        public ItemSfxSlot tieSfx = new ItemSfxSlot();
        [Tooltip("글리산도: 오른쪽·위로 갈 때 (올라가는 글리산도)")]
        public ItemSfxSlot glissandoUpSfx = new ItemSfxSlot();
        [Tooltip("글리산도: 왼쪽·아래로 갈 때 (내려가는 글리산도)")]
        public ItemSfxSlot glissandoDownSfx = new ItemSfxSlot();
        public ItemSfxSlot syncopationSfx = new ItemSfxSlot();
        [Tooltip("도돌이표: 놓을 때와 조기 복귀할 때 (자동 복귀는 소리 없음)")]
        public ItemSfxSlot repeatSfx = new ItemSfxSlot();
        public ItemSfxSlot daCapoSfx = new ItemSfxSlot();

        public ItemSfxSlot SfxOf(ItemKind item, bool up)
        {
            return Pick(item, up, tieSfx, glissandoUpSfx, glissandoDownSfx, syncopationSfx, repeatSfx, daCapoSfx);
        }

        /// <summary>아이템 → 칸 (곡 에셋과 공용 세트가 같이 씀)</summary>
        public static ItemSfxSlot Pick(ItemKind item, bool up, ItemSfxSlot tie, ItemSfxSlot glissUp, ItemSfxSlot glissDown,
            ItemSfxSlot syncopation, ItemSfxSlot repeat, ItemSfxSlot daCapo)
        {
            switch (item)
            {
                case ItemKind.Tie: return tie;
                case ItemKind.Glissando: return up ? glissUp : glissDown;
                case ItemKind.Syncopation: return syncopation;
                case ItemKind.Repeat: return repeat;
                case ItemKind.DaCapo: return daCapo;
            }
            return null;
        }
    }
}
