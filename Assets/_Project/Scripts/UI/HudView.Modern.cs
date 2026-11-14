using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// HudView의 모던 UI 부분. 테마의 modernUi 가 켜져 있으면 상단 바 대신 ModernHud(숨김 HUD)를 만든다.
    /// 게임 규칙 쪽(GameController)은 기존과 똑같이 이벤트(UndoClicked 등)와 SetBeats/SetItems 만 사용합니다.
    /// </summary>
    public partial class HudView
    {
        ModernHud modern;

        void CreateModern(RectTransform root, StageData stage)
        {
            modern = ModernHud.Create(root, this, stage);
        }

        // ModernHud(별 아이콘 클릭, Space 키)가 기존 버튼 이벤트를 그대로 발생시키기 위한 통로
        public void RaiseUndo() { UndoClicked?.Invoke(); }
        public void RaiseReset() { ResetClicked?.Invoke(); }
        public void RaisePlay() { PlayClicked?.Invoke(); }
    }
}
