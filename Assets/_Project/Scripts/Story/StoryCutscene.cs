using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>프롤로그·엔딩 씬에 놓는 컴포넌트. 시작하면 책상 화면으로 컷신을 틀고, 끝나면 선택 화면으로 넘어간다.</summary>
    public sealed class StoryCutscene : MonoBehaviour
    {
        public enum Sequence { Prologue, Ending }
        public Sequence sequence = Sequence.Prologue;

        void Start()
        {
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            if (sequence == Sequence.Prologue)
            {
                DocumentScreen.Open(StoryDocs.Prologue, false, () => SceneFader.Go(StageSelection.SelectScene), false);
            }
            else
            {
                DocumentScreen.OpenEnding(() =>
                {
                    StageProgress.EndingSeen = true;
                    SceneFader.Go(StageSelection.SelectScene, 0.01f, 0.8f);
                });
            }
        }
    }
}
