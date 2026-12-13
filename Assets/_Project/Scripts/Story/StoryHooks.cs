using System;
using Dacapo.V2;
using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>기존 화면과 컷신을 잇는 곳. 기존 파일은 거의 건드리지 않고 정적 연결 자리에 등록한다.</summary>
    public static class StoryHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            StageCompleteView.ShowDocuments = ShowStage;
        }

        /// <summary>
        /// 스테이지 완료 화면 뒤: 이 스테이지의 문서를 처음 한 번만 보여 주고 done 을 부른다.
        /// 1번 조각이면 튜토리얼 문서도 (처음 한 번) 이 자리에서 함께, 스테이지 문서 앞에 이어 보여 준다.
        /// </summary>
        static void ShowStage(int stage, Action done)
        {
            var all = new System.Collections.Generic.List<StoryDocument>();
            if (stage == 0 && !StoryProgress.Seen("tutorial"))
            {
                var tut = StoryDocs.Tutorial;
                if (tut != null && tut.Count > 0) all.AddRange(tut);
                StoryProgress.Mark("tutorial");
            }
            string key = "stage" + stage;
            var docs = StoryDocs.Stage(stage);
            if (!StoryProgress.Seen(key) && docs != null && docs.Count > 0)
            {
                all.AddRange(docs);
                StoryProgress.Mark(key);
            }
            if (all.Count == 0) { done(); return; }
            // 완료 화면의 별 조각들 속으로 들어가며 사진을 보고, 끝나면 스테이지 맵으로 이어진다 (결과 화면으로 되돌아가지 않는다)
            PianoDive.PlayFromScreen(StoryDocs.Ids(all), () =>
            {
                StageSelection.ReturningFrom = -1;
                StageSelection.CurrentIndex = -1;
                OpenSelect();
            });
        }

        /// <summary>컷신이 끝난 뒤 스테이지 선택 화면으로</summary>
        internal static void OpenSelect()
        {
            MenuAudio.SceneChanging(StageSelection.SelectScene);   // 스테이지 음악을 줄이며 나감
            UnityEngine.SceneManagement.SceneManager.LoadScene(StageSelection.SelectScene);
        }

        /// <summary>튜토리얼을 깬 뒤 "본 스테이지 시작" (튜토리얼 이야기는 본 스테이지를 끝낸 뒤에 나온다)</summary>
        public static void StartAfterLesson()
        {
            StageSelection.StartMainStage();
        }
    }
}
