using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 버튼 클릭 소리 표시. MenuAudio가 씬의 모든 Button에 자동으로 붙이고 클릭 소리를 연결합니다.
    /// 소리를 내지 않을 버튼에는 미리 붙이고 Mute를 켜 두면 됩니다.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UiClickSound : MonoBehaviour
    {
        [Tooltip("켜면 이 버튼은 클릭 소리를 내지 않음")]
        public bool mute;
        [HideInInspector] public bool hooked;
    }
}
