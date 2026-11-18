using UnityEditor;
using UnityEngine;
namespace Dacapo.EditorTools
{
    /// <summary>터미널에서 음악 검사(플레이 모드)를 돌린다: Unity -batchmode -executeMethod Dacapo.EditorTools.MusicCheckBatch.Begin</summary>
    [InitializeOnLoad]
    public static class MusicCheckBatch
    {
        const string Flag="MusicCheckBatchRunning";
        static double enterAt,exitAt;static bool entered,ran;
        static MusicCheckBatch(){if(SessionState.GetBool(Flag,false)){EditorApplication.update-=Tick;EditorApplication.update+=Tick;}}
        public static void Begin()
        {
            SessionState.SetBool(Flag,true);FinalePrototype.Prepare();
            enterAt=EditorApplication.timeSinceStartup+6;EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying)
            {
                if(!entered&&EditorApplication.timeSinceStartup>enterAt&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating){entered=true;EditorApplication.EnterPlaymode();}
                return;
            }
            if(!ran){ran=true;ContinuousMusicChecks.Run();exitAt=EditorApplication.timeSinceStartup+90;return;}
            bool done=System.IO.File.Exists("Library/DaCapoContinuousMusicChecks.json");
            if(done&&!smoothStarted){smoothStarted=true;SmoothMusicChecks.Run();exitAt=EditorApplication.timeSinceStartup+90;}
            if(smoothStarted&&!pauseStarted&&System.IO.File.Exists("Library/DaCapoSmoothMusicChecks.json")){pauseStarted=true;SmoothPauseCheck.Run();exitAt=EditorApplication.timeSinceStartup+30;}
            if((pauseStarted&&SmoothPauseCheck.Done)||EditorApplication.timeSinceStartup>exitAt)
            {SessionState.SetBool(Flag,false);EditorApplication.Exit(0);}
        }
        static bool smoothStarted,pauseStarted;
    }
}
