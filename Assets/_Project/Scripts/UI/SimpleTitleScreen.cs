using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dacapo
{
    /// <summary>게임의 첫 씬(Title). 화면을 따로 그리지 않고 곧바로 피아노 조각 인트로(컷신 씬)로 넘긴다.</summary>
    public class SimpleTitleScreen : MonoBehaviour
    {
        [Tooltip("스토리 컷신 씬 이름. 비어 있거나 빌드에 없으면 nextScene으로 간다.")]
        public string cutsceneScene = "";
        public string nextScene = "StageSelect";

        void Start()
        {
            bool cut = !string.IsNullOrEmpty(cutsceneScene) && Application.CanStreamedLevelBeLoaded(cutsceneScene);
            SceneManager.LoadScene(cut ? cutsceneScene : nextScene);
        }
    }
}
