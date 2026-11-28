using UnityEngine;

namespace Dacapo
{
    /// <summary>
    /// 스테이지 선택 화면과 게임 화면 사이에서 주고받는 값.
    ///  - 선택 화면에서 조각을 누르면 Pending 에 고른 스테이지를 적고 게임 씬으로 넘어간다.
    ///  - 게임 씬(StarBootstrap)은 Pending 이 있으면 그 스테이지를 쓰고, 별 사이로 빨려 들어온 연출(WarpArrival)을 붙인다.
    ///  - 완주하면 StageProgress 에 깬 표시를 남기고, 결과 화면의 "목차로"로 선택 화면에 돌아간다.
    /// </summary>
    public static class StageSelection
    {
        public const string SelectScene = "StageSelect";

        /// <summary>선택 화면에서 고른 스테이지 (StarStage). 게임 씬이 읽고 나면 그대로 둔다 (다시 하기 때도 같은 스테이지)</summary>
        public static ScriptableObject PendingStage;
        /// <summary>지금 하고 있는 스테이지 번호 (0~4). 선택 화면을 거치지 않았으면 -1</summary>
        public static int CurrentIndex = -1;
        /// <summary>선택 화면에서 막 넘어왔으면 true. 게임 씬이 도착 연출을 한 번 하고 끈다</summary>
        public static bool Arriving;
        /// <summary>방금 깬 스테이지 번호 (선택 화면이 그 조각을 밝히는 연출을 한 번 하고 끈다). 없으면 -1</summary>
        public static int JustCleared = -1;
        /// <summary>완료 화면에서 "목차로"로 돌아올 때 그 스테이지 번호 (선택 화면이 그 조각에서 빠져나오는 연출을 한 번 하고 끈다). 없으면 -1</summary>
        public static int ReturningFrom = -1;
    }

    /// <summary>스테이지를 깼는지 기억한다 (이 컴퓨터에 저장)</summary>
    public static class StageProgress
    {
        public const int Count = 5;
        static string Key(int i) { return "Dacapo.Stage" + i + ".Cleared"; }

        public static bool IsCleared(int i) { return PlayerPrefs.GetInt(Key(i), 0) > 0; }
        public static int Rating(int i) { return PlayerPrefs.GetInt(Key(i), 0); }

        /// <summary>앞 스테이지를 깼으면 열린다 (첫 스테이지는 처음부터 열림)</summary>
        public static bool IsOpen(int i) { return i == 0 || IsCleared(i - 1) || IsCleared(i); }

        public static int ClearedCount()
        {
            int n = 0;
            for (int i = 0; i < Count; i++) if (IsCleared(i)) n++;
            return n;
        }

        public static void MarkCleared(int i, int rating)
        {
            if (i < 0 || i >= Count) return;
            bool first = !IsCleared(i);
            PlayerPrefs.SetInt(Key(i), Mathf.Max(1, Mathf.Max(rating, Rating(i))));
            PlayerPrefs.Save();
            if (first) StageSelection.JustCleared = i;
        }

        /// <summary>엔딩으로 넘어가는 연출을 이미 봤는지 (다섯 조각을 다 깬 직후 한 번만 자동으로 나온다)</summary>
        public static bool EndingSeen
        {
            get { return PlayerPrefs.GetInt("Dacapo.EndingSeen", 0) > 0; }
            set { PlayerPrefs.SetInt("Dacapo.EndingSeen", value ? 1 : 0); PlayerPrefs.Save(); }
        }

        public static void ResetAll()
        {
            for (int i = 0; i < Count; i++) PlayerPrefs.DeleteKey(Key(i));
            PlayerPrefs.DeleteKey("Dacapo.EndingSeen");
            PlayerPrefs.Save();
        }
    }
}
