using UnityEngine;

namespace Dacapo
{
    /// <summary>UI 효과음 한 칸: 음원 + 볼륨. 음원이 비면 소리 없음</summary>
    [System.Serializable]
    public class UiSfxSlot
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
    }

    /// <summary>
    /// UI 효과음 공용 세트 (docs/sound-design.md "메인 음악과 UI 효과음"). MenuAudioSettings가 이 세트를 씁니다.
    /// 파일은 Assets/_Project/Audio/UI/ (ui_click.wav, ui_page.wav …). 칸이 비면 그 소리는 나지 않습니다.
    /// </summary>
    [CreateAssetMenu(menuName = "Dacapo/UI Sfx Set", fileName = "UiSfxSet")]
    public sealed class UiSfxSet : ScriptableObject
    {
        [Tooltip("버튼 클릭 (시작 화면·허브·선택 창·결과 화면의 모든 버튼)")]
        public UiSfxSlot click = new UiSfxSlot();
        [Tooltip("씬 전환 (종이 넘김). 전환을 시작하는 순간")]
        public UiSfxSlot page = new UiSfxSlot();
        [Tooltip("스테이지 선택 창 열기")]
        public UiSfxSlot selectOpen = new UiSfxSlot();
        [Tooltip("스테이지 선택 창 닫기")]
        public UiSfxSlot selectClose = new UiSfxSlot();
    }
}
