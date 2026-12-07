using System;
using Dacapo.V2;
using UnityEngine;

namespace Dacapo.Story
{
    /// <summary>기존 화면과 컷신을 잇는 곳. 기존 파일은 거의 건드리지 않고 정적 연결 자리에 등록한다.</summary>
    public static class StoryHooks
    {
        static bool opening;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            opening = false;
            StageCompleteView.ShowDocuments = ShowStage;
        }

        /// <summary>스테이지 완료 화면 뒤: 이 스테이지의 문서를 처음 한 번만 보여 주고 done 을 부른다.</summary>
        static void ShowStage(int stage, Action done)
        {
            string key = "stage" + stage;
            var docs = StoryDocs.Stage(stage);
            if (StoryProgress.Seen(key) || docs == null || docs.Count == 0) { done(); return; }
            StoryProgress.Mark(key);
            DocumentScreen.Open(docs, true, done);
        }

        /// <summary>튜토리얼을 깬 뒤 "본 스테이지 시작": 1번 조각이면 처음 한 번 튜토리얼 문서를 보여 주고 본 스테이지로 간다.</summary>
        public static void StartAfterLesson()
        {
            if (opening) return; // 문서가 열린 동안 결과 화면 버튼이 또 눌려도 무시
            if (StageSelection.CurrentIndex == 0 && !StoryProgress.Seen("tutorial"))
            {
                opening = true;
                StoryProgress.Mark("tutorial");
                DocumentScreen.Open(StoryDocs.Tutorial, true, () => { opening = false; StageSelection.StartMainStage(); }, false);
                return;
            }
            StageSelection.StartMainStage();
        }
    }
}
