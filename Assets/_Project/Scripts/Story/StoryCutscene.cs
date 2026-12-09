using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>프롤로그·엔딩 씬에 놓는 컴포넌트. 시작하면 책상 화면으로 컷신을 틀고, 끝나면 선택 화면으로 넘어간다.</summary>
    public sealed class StoryCutscene : MonoBehaviour
    {
        public enum Sequence { Prologue, Ending }
        public Sequence sequence = Sequence.Prologue;
        /// <summary>true 면 프롤로그를 피아노 모자이크 연출로, false 면 예전 책상 문서 화면으로 보여 준다</summary>
        public const bool UsePianoDive = true;

        void Start()
        {
            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            if (sequence == Sequence.Prologue && UsePianoDive)
            {
                // 피아노 모자이크 속으로 들어가며 스토리 사진을 보고, 다시 안쪽으로 빨려 들어가 스테이지 맵으로 이어진다
                DeskPhoto.FromTitle = false;
                var ids = new System.Collections.Generic.List<string>();
                foreach (var d in StoryDocs.Prologue) ids.Add(d.id);
                PianoDive.Play(ids, () =>
                {
                    // DiveHandoff 막이 남아 있어, 스테이지 맵이 만들어지면 서서히 걷히며 앞으로 다가오듯 나타난다
                    UnityEngine.SceneManagement.SceneManager.LoadScene(StageSelection.SelectScene);
                });
            }
            else if (sequence == Sequence.Prologue)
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
