using System;
using Dacapo.V2;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Dacapo
{
    /// <summary>
    /// 스테이지 선택 화면과 게임 화면 사이에서 주고받는 값.
    ///  - 선택 화면에서 조각을 누르면 선택한 스테이지와 연습 데이터를 기록하고 게임 씬으로 넘어간다.
    ///  - 게임 씬(StarBootstrap)은 연습 씬에서 고른 연습 데이터를 연결하고, 별 사이로 빨려 들어온 연출(WarpArrival)을 붙인다.
    ///  - 완주하면 StageProgress 에 깬 표시를 남기고, 결과 화면의 "목차로"로 선택 화면에 돌아간다.
    /// </summary>
    public static class StageSelection
    {
        public const string SelectScene = "StageSelect";

        public const string TutorialScene = "BrainTutorial";
        public static StarStage PendingLesson { get; private set; }
        public static string MainScene { get; private set; }
        /// <summary>고른 조각의 본 스테이지 (튜토리얼에서 본 스테이지 시작 칸 자리를 미리 알아야 할 때 씀)</summary>
        public static StarStage MainStage { get; private set; }

        internal static void Select(int index, string mainScene, StarStage lesson, StarStage mainStage = null)
        {
            CurrentIndex = index;
            MainScene = mainScene;
            MainStage = mainStage;
            PendingLesson = lesson;
            Arriving = true;
        }

        internal static bool IsVisiting(string scene)
        {
            return CurrentIndex >= 0 && scene == (PendingLesson != null ? TutorialScene : MainScene);
        }

        internal static void StartMainStage()
        {
            PendingLesson = null;
            MenuAudio.SceneChanging(MainScene);
            SceneManager.LoadScene(MainScene);
        }

        /// <summary>
        /// 튜토리얼에서 카메라가 쭉 따라 이동한 뒤 배경만 남은 화면에서 본 스테이지로 넘어갈 때.
        /// 본 스테이지는 워프 도착 대신, 칸과 테두리가 아래에서 올라오는 연출(RiseArrival)로 시작한다.
        /// </summary>
        internal static void StartMainStageRise()
        {
            HandoffRise = true;
            StartMainStage();
        }

        internal static void ClearVisit()
        {
            CurrentIndex = -1;
            MainScene = null;
            MainStage = null;
            PendingLesson = null;
            Arriving = false;
            HandoffRise = false;
        }

        /// <summary>튜토리얼에서 이어져 온 본 스테이지면 true. 게임 씬이 올라오는 도착 연출을 한 번 하고 끈다</summary>
        public static bool HandoffRise;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetSession()
        {
            ClearVisit();
            JustCleared = ReturningFrom = -1;
        }
        /// <summary>지금 하고 있는 스테이지 번호 (0~4). 선택 화면을 거치지 않았으면 -1</summary>
        public static int CurrentIndex = -1;
        /// <summary>선택 화면에서 막 넘어왔으면 true. 게임 씬이 도착 연출을 한 번 하고 끈다</summary>
        public static bool Arriving;
        /// <summary>방금 깬 스테이지 번호 (선택 화면이 그 조각을 밝히는 연출을 한 번 하고 끈다). 없으면 -1</summary>
        public static int JustCleared = -1;
        /// <summary>완료 화면에서 "목차로"로 돌아올 때 그 스테이지 번호 (선택 화면이 그 조각에서 빠져나오는 연출을 한 번 하고 끈다). 없으면 -1</summary>
        public static int ReturningFrom = -1;
    }

    /// <summary>게임을 실행한 동안만 스테이지의 최고 기록과 잠금 해제 상태를 기억한다.</summary>
    public static class StageProgress
    {
        public const int Count = 5;
        static readonly int[] ratings = new int[Count];
        static readonly int[] bestStars = new int[Count];

        static bool IsValidIndex(int i) => i >= 0 && i < Count;

        public static bool IsCleared(int i) => Rating(i) > 0;
        public static int Rating(int i) => IsValidIndex(i) ? ratings[i] : 0;
        public static int BestStars(int i) => IsValidIndex(i) ? bestStars[i] : 0;

        /// <summary>처음부터 다시: 게임을 켠 동안 기억하던 것(깬 스테이지, 연습, 본 이야기, 방문 상태)을 모두 지운다</summary>
        public static void NewGame()
        {
            ResetAll();
            StageSelection.ResetSession();
            Dacapo.Story.StoryProgress.Reset();
            BrainHub.ResetLessonProgress();
        }

        /// <summary>앞 스테이지를 깼으면 열린다 (첫 스테이지는 처음부터 열림)</summary>
        public static bool IsOpen(int i) => IsValidIndex(i) && (i == 0 || IsCleared(i - 1) || IsCleared(i));

        public static int ClearedCount()
        {
            int n = 0;
            for (int i = 0; i < Count; i++) if (IsCleared(i)) n++;
            return n;
        }

        public static void MarkCleared(int i, int rating, int stars)
        {
            if (!IsValidIndex(i)) return;
            bool first = !IsCleared(i);
            ratings[i] = Mathf.Max(1, Mathf.Max(rating, ratings[i]));
            bestStars[i] = Mathf.Max(stars, bestStars[i]);
            if (first) StageSelection.JustCleared = i;
        }

        /// <summary>엔딩으로 넘어가는 연출을 이미 봤는지 (다섯 조각을 다 깬 직후 한 번만 자동으로 나온다). 진행과 같이 게임을 켠 동안만 기억</summary>
        public static bool EndingSeen { get; set; }
        internal static bool RouteSoundHintSeen { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            Array.Clear(ratings, 0, ratings.Length);
            Array.Clear(bestStars, 0, bestStars.Length);
            StageSelection.JustCleared = -1;
            EndingSeen = false;
            RouteSoundHintSeen = false;
        }
    }
}
