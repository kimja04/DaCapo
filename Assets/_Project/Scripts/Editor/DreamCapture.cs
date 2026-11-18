using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace Dacapo.EditorTools
{
    /// <summary>
    /// 꿈속 연습실 화면을 시안과 비교하기 위한 자동 검사.
    /// 정답 경로를 실제 컨트롤러로 걸으며 0/12/24/36/47박 근처에서 화면을 PNG로 저장하고,
    /// 색 복원 정도(= 박/47)와 이웃 칸 힌트 개수, 완료 문구를 확인한다.
    /// 실행: Unity -batchmode -executeMethod Dacapo.EditorTools.DreamCapture.Begin
    /// 결과: Library/DreamCapture/shot_*.png, report.txt
    /// </summary>
    [InitializeOnLoad]
    public static class DreamCapture
    {
        const string Flag="DreamCaptureRunning";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static int[] Targets{get{return gameScene?new[]{0}:new[]{0,12,24,36,47};}}
        static GameController controller;static BoardView board;static Camera cam;static RenderTexture rt;
        static int step,targetIndex;static double next;static bool started;
        static readonly List<KeyValuePair<double,string>> shots=new List<KeyValuePair<double,string>>();static bool repeatShot,clearShot;
        static readonly List<string> log=new List<string>();
        static PuzzleState State{get{return (PuzzleState)typeof(GameController).GetField("state",Flags).GetValue(controller);}}

        static DreamCapture(){if(SessionState.GetBool(Flag,false))EditorApplication.update+=Tick;}

        /// <summary>기존 Game 씬(꿈속 연습실이 아닌 스테이지)이 그대로 그려지는지 확인용</summary>
        public static void BeginGame(){SessionState.SetBool("DreamCaptureGame",true);Begin();}
        static bool gameScene{get{return SessionState.GetBool("DreamCaptureGame",false);}}
        public static void Begin()
        {
            SessionState.SetBool(Flag,true);
            Directory.CreateDirectory("Library/DreamCapture");
            if(gameScene)UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/_Project/Scenes/Game.unity");else FinalePrototype.Open();
            enterAt=EditorApplication.timeSinceStartup+6;
            EditorApplication.update-=Tick;EditorApplication.update+=Tick;
        }
        static double enterAt;static bool entered;

        static void Tick()
        {
            if(!SessionState.GetBool(Flag,false))return;
            if(!EditorApplication.isPlaying)
            {
                if(!entered&&EditorApplication.timeSinceStartup>enterAt&&!EditorApplication.isCompiling&&!EditorApplication.isUpdating){entered=true;EditorApplication.EnterPlaymode();}
                return;
            }
            if(EditorApplication.timeSinceStartup<next)return;
            try
            {
                if(!started)
                {
                    controller=UnityEngine.Object.FindAnyObjectByType<GameController>();
                    board=UnityEngine.Object.FindAnyObjectByType<BoardView>();
                    if(controller==null||board==null){next=EditorApplication.timeSinceStartup+.2;return;}
                    started=true;SetupCamera();step=0;targetIndex=0;next=EditorApplication.timeSinceStartup+1.5;
                    return;
                }
                if(shots.Count>0)
                {
                    if(EditorApplication.timeSinceStartup>=shots[0].Key){var nm=shots[0].Value;shots.RemoveAt(0);Capture(-1,nm);}
                    next=EditorApplication.timeSinceStartup+.02;return;
                }
                if(clearShot){Finish(null);return;}
                if(targetIndex<Targets.Length&&State.BeatsUsed>=Targets[targetIndex])
                {
                    Capture(Targets[targetIndex]);targetIndex++;next=EditorApplication.timeSinceStartup+.1;return;
                }
                if(!gameScene&&clearShot==false&&step>=FinalePrototype.Solution.Length){Finish(null);return;}
                if(gameScene&&targetIndex>=Targets.Length){Finish(null);return;}
                char c=FinalePrototype.Solution[step++];
                var d=c=='U'?Direction.Up:c=='D'?Direction.Down:c=='L'?Direction.Left:Direction.Right;
                var r=(MoveResult)typeof(GameController).GetMethod("TryMove",Flags).Invoke(controller,new object[]{d});
                if(r!=MoveResult.Moved)throw new Exception("이동 실패 step "+step+" "+r);
                double nowT=EditorApplication.timeSinceStartup;
                if(!repeatShot&&State.Beats[State.BeatsUsed-1].Return==ReturnKind.Repeat){repeatShot=true;shots.Add(new KeyValuePair<double,string>(nowT+0.25,"fx_repeat_a"));shots.Add(new KeyValuePair<double,string>(nowT+0.55,"fx_repeat_b"));}
                if(!clearShot&&State.Status==Outcome.Success){clearShot=true;shots.Add(new KeyValuePair<double,string>(nowT+0.5,"fx_clear_a"));shots.Add(new KeyValuePair<double,string>(nowT+1.4,"fx_clear_b"));shots.Add(new KeyValuePair<double,string>(nowT+3.4,"fx_clear_card"));}
                next=EditorApplication.timeSinceStartup+.05;
            }
            catch(Exception e){Finish(e.ToString());}
        }

        static void SetupCamera()
        {
            var canvas=UnityEngine.Object.FindAnyObjectByType<Canvas>();
            var go=new GameObject("CaptureCam");cam=go.AddComponent<Camera>();
            cam.orthographic=true;cam.orthographicSize=5;cam.nearClipPlane=.01f;cam.farClipPlane=100;
            cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=Color.black;cam.enabled=false;
            rt=new RenderTexture(1920,1080,24,RenderTextureFormat.ARGB32);cam.targetTexture=rt;
            canvas.renderMode=RenderMode.ScreenSpaceCamera;canvas.worldCamera=cam;canvas.planeDistance=1;
        }

        static void Capture(int beat,string name=null)
        {
            var s=State;
            float want=Mathf.Clamp01(s.BeatsUsed/(float)s.TotalBeats);
            // 색이 목표에 도달했는지 (부드럽게 따라가는 값)
            board.SnapColor();Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;var tex=new Texture2D(1920,1080,TextureFormat.RGB24,false);
            tex.ReadPixels(new Rect(0,0,1920,1080),0,0);tex.Apply();RenderTexture.active=null;
            File.WriteAllBytes("Library/DreamCapture/"+(name!=null?name:(gameScene?"game_":"shot_")+s.BeatsUsed.ToString("00"))+".png",tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            int hints=0;foreach(var h in UnityEngine.Object.FindObjectsByType<Image>(FindObjectsInactive.Exclude))if(h.name=="HintBox"&&h.enabled)hints++;
            var complete=GameObject.Find("Complete");
            log.Add("beats="+s.BeatsUsed+" color="+board.ColorAmount.ToString("0.000")+" expected="+want.ToString("0.000")+" hints="+hints+" atGoal="+s.AtGoal+" completeLabel="+(complete!=null));
        }

        static void Finish(string error)
        {
            EditorApplication.update-=Tick;SessionState.SetBool(Flag,false);SessionState.SetBool("DreamCaptureGame",false);
            if(error!=null)log.Add("FAIL "+error);else log.Add("DONE");
            File.WriteAllText("Library/DreamCapture/report.txt",string.Join("\n",log));
            Debug.Log("DREAM_CAPTURE:\n"+string.Join("\n",log));
            if(Application.isBatchMode)EditorApplication.Exit(error==null?0:1);
            else EditorApplication.ExitPlaymode();
        }
    }
}
