using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace Dacapo.EditorTools
{
    /// <summary>smoothMusicPause: 한 칸 이동 후 음악이 한 박에 걸쳐 서서히 줄고, 박의 머리에서 멈추는지 확인 (플레이 모드)</summary>
    public static class SmoothPauseCheck
    {
        static GameObject fixture;static StageData stage;static AudioConductor audio;static PuzzleState state;
        static readonly List<float> volumes=new List<float>();static readonly List<string> log=new List<string>();
        static double startedAt;static bool moved;static int stage_;
        public static bool Done{get;private set;}
        public static void Run()
        {
            Done=false;phase2=false;volumes.Clear();log.Clear();moved=false;
            stage=ScriptableObject.CreateInstance<StageData>();
            stage.layout="S.........G";stage.totalBeats=10;stage.bpm=96;stage.continuousMusic=true;stage.musicIdleDelay=0.1f;
            stage.smoothMusicPause=true;stage.pauseMusicOnBeat=true;
            stage.theme=AssetDatabase.LoadAssetAtPath<StageTheme>(FinalePrototype.ThemePath);
            stage.song=AssetDatabase.LoadAssetAtPath<AudioClip>(DreamArtSetup.SongPath);
            fixture=new GameObject("SmoothPauseFixture");audio=fixture.AddComponent<AudioConductor>();audio.Init(stage);
            state=new PuzzleState(stage);startedAt=EditorApplication.timeSinceStartup;
            EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            double t=EditorApplication.timeSinceStartup-startedAt;
            if(!moved&&t>0.3){moved=true;int b=state.BeatsUsed;state.TryMove(Direction.Right);audio.HandleMovement(state,b);startedAt=EditorApplication.timeSinceStartup;return;}
            if(!moved)return;
            var m=audio.Movement;volumes.Add(m.ActiveVolume);
            bool timeout=t>6;
            if(phase2){Phase2(m,t);return;}
            if(m.IsPaused||timeout)
            {
                EditorApplication.update-=Tick;
                int beatSamples=Mathf.RoundToInt(0.625f*stage.song.frequency);
                int mid=0;foreach(var v in volumes)if(v>0.05f&&v<0.95f)mid++;
                float maxV=0;foreach(var v in volumes)maxV=Mathf.Max(maxV,v);
                bool ok=m.IsPaused&&m.PositionSamples%beatSamples==0&&mid>=8&&maxV>0.9f;
                log.Add((ok?"PASS":"FAIL")+" paused="+m.IsPaused+" pos="+m.PositionSamples+" (박 길이 "+beatSamples+" 의 배수: "+(m.PositionSamples%beatSamples==0)+") 중간 음량 프레임="+mid+" 최대="+maxV.ToString("0.00")+" 걸린시간="+t.ToString("0.00")+"s");
                File.WriteAllText("Library/DaCapoSmoothPause.txt",string.Join("\n",log));
                if(ok)
                {   // 2단계: 사라지는 도중(음량 절반 이하)에 다시 움직였을 때 음량이 튀지 않고 부드럽게 올라오는지
                    phase2=true;p2Moved=false;volumes.Clear();stamps.Clear();int b=state.BeatsUsed;state.TryMove(Direction.Right);audio.HandleMovement(state,b);startedAt=EditorApplication.timeSinceStartup;
                    EditorApplication.update+=Tick;return;
                }
                Object.Destroy(fixture);Object.DestroyImmediate(stage);Done=true;
            }
        }
        static bool phase2,p2Moved;static readonly List<double> stamps=new List<double>();static float volAtMove;static double moveAt;
        static void Phase2(MovementMusic m,double t)
        {
            // 첫 이동 직후 재생 → 다음 박 경계에서 사라지기 시작 → 음량이 0.5 아래로 내려가면 두 번째 이동
            volumes.Add(m.ActiveVolume);stamps.Add(EditorApplication.timeSinceStartup);
            if(!p2Moved&&t>0.8&&m.ActiveVolume<0.5f&&m.ActiveVolume>0.1f)
            {
                p2Moved=true;volAtMove=m.ActiveVolume;moveAt=EditorApplication.timeSinceStartup;volumes.Clear();stamps.Clear();
                int b=state.BeatsUsed;state.TryMove(Direction.Right);audio.HandleMovement(state,b);return;
            }
            if(p2Moved&&EditorApplication.timeSinceStartup-moveAt>0.6||t>6)
            {
                EditorApplication.update-=Tick;
                double reach=-1;float maxJump=0;for(int i=0;i<volumes.Count;i++){if(reach<0&&volumes[i]>=0.95f)reach=stamps[i]-moveAt;if(i>0)maxJump=Mathf.Max(maxJump,volumes[i]-volumes[i-1]);}
                bool ok=p2Moved&&reach>=0.15&&maxJump<0.25f;
                log.Add((ok?"PASS":"FAIL")+" [사라지는 중 재이동] 이동 시 음량="+volAtMove.ToString("0.00")+" 0.95 도달="+reach.ToString("0.00")+"s 프레임당 최대 증가="+maxJump.ToString("0.00"));
                File.WriteAllText("Library/DaCapoSmoothPause.txt",string.Join("\n",log));
                Object.Destroy(fixture);Object.DestroyImmediate(stage);Done=true;
            }
        }
    }
}
