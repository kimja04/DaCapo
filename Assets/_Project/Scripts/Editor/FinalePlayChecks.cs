using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
namespace Dacapo.EditorTools
{
    public static class FinalePlayChecks
    {
        [Serializable] class Report { public bool passed;public string[] results;public int beats,stars; }
        static int step,phase;static double next,timeout;static int completedBeats,completedStars;
        static GameController controller;
        static readonly List<string> results=new List<string>();
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static PuzzleState State { get { return (PuzzleState)typeof(GameController).GetField("state",Flags).GetValue(controller); } }
        [MenuItem("Dacapo/Finale/Playtest Full Route %#F11")]
        public static void Run()
        {
            if(!EditorApplication.isPlaying){Debug.LogWarning("Finale 씬 Play 후 실행해주세요.");return;}
            controller=UnityEngine.Object.FindAnyObjectByType<GameController>();
            if(controller==null||State.Stage!=AssetDatabase.LoadAssetAtPath<StageData>(FinalePrototype.StagePath)){Debug.LogWarning("Finale 씬에서 실행해주세요.");return;}
            EditorApplication.update-=Tick;
            typeof(GameController).GetMethod("ResetPuzzle",Flags).Invoke(controller,null);
            step=phase=completedBeats=completedStars=0;next=EditorApplication.timeSinceStartup+.3;results.Clear();EditorApplication.update+=Tick;
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying){Finish("Play 모드 종료");return;}
            if(EditorApplication.timeSinceStartup<next)return;
            try
            {
                if(phase>0)
                {
                    var feedback=controller.GetComponent<RouteFeedback>();
                    if(!feedback.Weight.HasValue)
                    {
                        Require(EditorApplication.timeSinceStartup<timeout,"청음 분석 미확정/시간 초과");
                        next=EditorApplication.timeSinceStartup+.05;return;
                    }
                    if(phase==1)
                    {
                        Require(feedback.Weight.Value>0,"시작 상태의 완주 가능성 누락");
                        var moved=(MoveResult)typeof(GameController).GetMethod("TryMove",Flags).Invoke(controller,new object[]{Direction.Right});
                        Require(moved==MoveResult.Moved,"잘못된 갈림길 테스트 진입 실패");
                        Require(Mathf.Approximately(controller.GetComponent<AudioConductor>().RoutePitch,-.1f),"첫 칸 -0.1반음 누락");
                        typeof(GameController).GetMethod("TryMove",Flags).Invoke(controller,new object[]{Direction.Right});
                        Require(Mathf.Approximately(controller.GetComponent<AudioConductor>().RoutePitch,-.2f),"두 번째 칸 -0.2반음 누락");
                        typeof(GameController).GetMethod("TryMove",Flags).Invoke(controller,new object[]{Direction.Right});
                        phase=2;timeout=EditorApplication.timeSinceStartup+10;next=EditorApplication.timeSinceStartup+.15;return;
                    }
                    Require(feedback.Weight.Value==0,"잘못된 첫 갈림길을 가능하다고 판단");
                    Require(controller.GetComponent<AudioConductor>().RoutePitch<0&&feedback.PitchSemitones<0,"원곡 하강 미적용");
                    foreach(var voice in controller.GetComponents<AudioSource>())Require(voice.clip==null||!voice.clip.name.StartsWith("Route_"),"별도 효과음 소스 잔류");
                    Require(string.IsNullOrEmpty(feedback.Message),"경로 안내 문구 노출");
                    Require(controller.GetComponent<AudioConductor>().Movement.CurrentPitch==0,"피드백이 아이템 음높이를 변경");
                    results.Add("막힌 갈림길의 원곡 하강·효과음 없음·상승 아이템 제거");
                    typeof(GameController).GetMethod("ResetPuzzle",Flags).Invoke(controller,null);Finish(null);return;
                }
                if(step==FinalePrototype.Solution.Length)
                {
                    Require(State.Status==Outcome.Success&&State.BeatsUsed==47&&State.Stars==3,"실제 컨트롤러 해답 실패");
                    results.Add("실제 화면/컨트롤러 경로 47박 3성");
                    CheckArt();results.Add("PNG 교체용 Sprite가 바닥·캐릭터·아이템에 원본 색으로 표시");
                    completedBeats=State.BeatsUsed;completedStars=State.Stars;
                    typeof(GameController).GetMethod("ResetPuzzle",Flags).Invoke(controller,null);
                    phase=1;timeout=EditorApplication.timeSinceStartup+10;next=EditorApplication.timeSinceStartup+.15;return;
                }
                char c=FinalePrototype.Solution[step++];var d=c=='U'?Direction.Up:c=='D'?Direction.Down:c=='L'?Direction.Left:Direction.Right;
                int before=State.BeatsUsed;var result=(MoveResult)typeof(GameController).GetMethod("TryMove",Flags).Invoke(controller,new object[]{d});
                Require(result==MoveResult.Moved,"이동 실패 "+step);
                var slot=State.Beats[before];
                if(slot.Return==ReturnKind.DaCapo)
                {
                    var music=controller.GetComponent<AudioConductor>().Movement;
                    Require(music.PositionSeconds<.1f&&!music.MarkerSample.HasValue,"D.C. 음악 처음 복귀 실패");results.Add("D.C. 실제 음악 커서 0초 복귀");
                }
                if(slot.Return==ReturnKind.Repeat)results.Add("반복 복귀 후 중간 경로를 실제 컨트롤러로 재사용");
                next=EditorApplication.timeSinceStartup+.20;
            }
            catch(Exception e){Finish(e.ToString());}
        }
        static void Require(bool b,string m){if(!b)throw new Exception(m);}
        static void CheckArt()
        {
            var texture=new Texture2D(8,8);var pixels=new Color[64];for(int i=0;i<64;i++)pixels[i]=Color.cyan;
            texture.SetPixels(pixels);texture.Apply();var sprite=Sprite.Create(texture,new Rect(0,0,8,8),Vector2.one*.5f);
            var art=ScriptableObject.CreateInstance<StageArt>();art.floor=art.player=art.rest=sprite;
            var fixture=new GameObject("FinaleArtCheck",typeof(RectTransform));
            try
            {
                var tile=TileView.Create(fixture.transform,"Tile",TileKind.ItemRest,State.Stage.theme,art);tile.SetSize(100);
                tile.SetState(TileState.Normal);Require(tile.transform.Find("ItemIcon").GetComponent<Image>().sprite==sprite,"아이템 Sprite");
                Require(tile.transform.Find("Fill").GetComponent<Image>().sprite==sprite,"바닥 Sprite");
                tile.SetState(TileState.Current,Color.white);var player=tile.transform.Find("Character").GetComponent<Image>();
                Require(player.sprite==sprite&&player.color==Color.white&&player.enabled,"캐릭터 Sprite");
            }
            finally{UnityEngine.Object.Destroy(fixture);UnityEngine.Object.Destroy(art);UnityEngine.Object.Destroy(sprite);UnityEngine.Object.Destroy(texture);}
        }
        static void Finish(string error)
        {
            EditorApplication.update-=Tick;if(error!=null)results.Add("FAIL "+error);
            var report=new Report{passed=error==null,results=results.ToArray(),beats=completedBeats,stars=completedStars};
            File.WriteAllText("Library/DaCapoFinalePlayChecks.json",JsonUtility.ToJson(report,true));
            if(error==null)Debug.Log("DACAPO_FINALE_PLAY: PASS\n"+string.Join("\n",results));else Debug.LogError("DACAPO_FINALE_PLAY: "+error);
        }
    }
}
