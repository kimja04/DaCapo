using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Dacapo.EditorTools
{
    public static class SavedRouteChecks
    {
        [Serializable] class Report {public int passed;public string[] results;}
        static readonly List<string> results=new List<string>();
        static void Require(bool b,string message){if(!b)throw new Exception(message);}
        [MenuItem("Dacapo/Validate Song Feedback Rules %#F5")]
        public static void RunSongRules(){Run();ItemRulesChecks.Run();FinaleChecks.Run();}
        static void Check(string name,Action action){try{action();results.Add("PASS "+name);}catch(Exception e){results.Add("FAIL "+name+": "+e.Message);}}
        [MenuItem("Dacapo/Validate Saved Routes %#F7")]
        public static void Run()
        {
            results.Clear();RouteMapBaker.EnsureDefaults();
            Check("Stage01/Finale 사전 저장·사용 설정·정답 조회",()=>
            {
                foreach(string path in new[]{"Assets/_Project/Data/Stages/Stage01.asset",FinalePrototype.StagePath})
                {
                    var stage=AssetDatabase.LoadAssetAtPath<StageData>(path);
                    Require(stage.routeFeedback&&stage.routeMap!=null&&stage.routeMap.Matches(stage),"저장 연결/설정 "+path);
                    var state=new PuzzleState(stage);Require(stage.routeMap.Evaluate(state,out _) == Reachability.Solvable,"초기 정답 누락");
                    Walk(state,stage.routeMap.ReferenceRoute);Require(state.Status==Outcome.Success,"예시 정답 실패");
                }
            });
            Check("저장된 표와 독립 탐색의 일치: 반복·다카포·쉼·음높이",()=>
            {
                string[] layouts={"S[.]G\n..r..","S^D.G\n.r...","S.rG\n...."};int[] budgets={7,8,5};
                for(int i=0;i<layouts.Length;i++)
                {
                    var stage=ScriptableObject.CreateInstance<StageData>();stage.layout=layouts[i];stage.totalBeats=budgets[i];
                    var map=RouteMapBaker.Bake(stage,false);
                    try
                    {
                        var pending=new Stack<PuzzleState>();pending.Push(new PuzzleState(stage));var seen=new HashSet<string>();
                        while(pending.Count>0)
                        {
                            var state=pending.Pop();if(!seen.Add(state.SearchKey()))continue;
                            var search=new RouteSearch(state,100000);while(!search.Done)search.Step(1000);
                            Require(search.Result!=Reachability.Unknown&&map.Evaluate(state,out _)==search.Result,"상태별 결과 불일치 "+state.RouteKey());
                            if(state.Status!=Outcome.Playing)continue;
                            for(int d=0;d<4;d++)if(state.CheckMove((Direction)d)==MoveResult.Moved){var next=state.CopyForSearch();next.TryMove((Direction)d);pending.Push(next);}
                        }
                        Require(seen.Count>10,"검사 상태 부족");
                    }
                    finally{UnityEngine.Object.DestroyImmediate(map);UnityEngine.Object.DestroyImmediate(stage);}
                }
            });
            Check("틀린 첫 갈림길 즉시 불가능 조회, 이후 경로도 유지",()=>
            {
                var stage=AssetDatabase.LoadAssetAtPath<StageData>(FinalePrototype.StagePath);var state=new PuzzleState(stage);
                Walk(state,"R");Require(stage.routeMap.Evaluate(state,out _)==Reachability.Impossible,"틀린 첫 수 누락");
                Walk(state,"R");Require(stage.routeMap.Evaluate(state,out _)==Reachability.Impossible,"연속 틀린 수 누락");
            });
            Check("예시와 다른 정답 경로도 완주 가능으로 유지",()=>
            {
                var stage=AssetDatabase.LoadAssetAtPath<StageData>(FinalePrototype.StagePath);var prefix=AlternativePrefix(stage);
                Require(prefix.Length>0,"대체 경로 없음");var state=new PuzzleState(stage);Walk(state,prefix);
                Require(stage.routeMap.Evaluate(state,out _)==Reachability.Solvable&&!stage.routeMap.MatchesReference(state),"대체 경로 오답 판정");
            });
            Check("도돌이표 구간 범위·복귀·Undo·초기화",()=>
            {
                var stage=AssetDatabase.LoadAssetAtPath<StageData>(FinalePrototype.StagePath);var state=new PuzzleState(stage);
                Walk(state,"UUUURRDD");
                Require(state.IsRepeatSegment(new Vector2Int(1,2))&&state.IsRepeatSegment(new Vector2Int(2,2))&&state.IsRepeatSegment(new Vector2Int(2,4)),"구간 표시 누락");
                Require(!state.IsRepeatSegment(new Vector2Int(0,3)),"기호 이전 길까지 표시");
                Walk(state,"RR");Require(!state.HasRepeatMarker&&!state.IsRepeatSegment(new Vector2Int(2,2))&&!state.IsVisited(new Vector2Int(2,2)),"복귀 해제");
                state.Undo();Require(state.HasRepeatMarker&&state.IsRepeatSegment(new Vector2Int(2,2)),"Undo 구간 복원");
                state.Reset();Require(!state.IsRepeatSegment(stage.Start),"초기화 잔류");
            });
            Check("맵 변경 시 저장 데이터 무효화",()=>
            {
                var stage=ScriptableObject.CreateInstance<StageData>();stage.layout="S.G";stage.totalBeats=2;var map=RouteMapBaker.Bake(stage,false);
                try{stage.totalBeats=3;Require(!map.Matches(stage)&&map.Evaluate(new PuzzleState(stage),out _)==Reachability.Unknown,"낡은 표 사용");}
                finally{UnityEngine.Object.DestroyImmediate(map);UnityEngine.Object.DestroyImmediate(stage);}
            });
            Write("Library/DaCapoSavedRouteChecks.json");
        }
        static void Walk(PuzzleState state,string route)
        {foreach(char c in route)Require(state.TryMove(Dir(c))==MoveResult.Moved,"이동 거절 "+c+" at "+state.Current);}
        static Direction Dir(char c){return c=='U'?Direction.Up:c=='D'?Direction.Down:c=='L'?Direction.Left:Direction.Right;}
        static string AlternativePrefix(StageData stage)
        {
            var state=new PuzzleState(stage);var prefix=new System.Text.StringBuilder();string reference=stage.routeMap.ReferenceRoute;
            for(int step=0;step<reference.Length;step++)
            {
                Require(stage.routeMap.Evaluate(state,out var entry)==Reachability.Solvable,"예시 상태 누락");
                for(int d=0;d<4;d++)if((entry.winningMoves&(1<<d))!=0&&"UDLR"[d]!=reference[step])
                    return prefix.ToString()+"UDLR"[d];
                prefix.Append(reference[step]);state.TryMove(Dir(reference[step]));
            }
            return "";
        }
        static void Write(string path)
        {
            var report=new Report{passed=results.FindAll(x=>x.StartsWith("PASS")).Count,results=results.ToArray()};
            File.WriteAllText(path,JsonUtility.ToJson(report,true));
            if(report.passed==results.Count)Debug.Log("DACAPO_SAVED_ROUTES: "+report.passed+"/"+results.Count+" PASS\n"+string.Join("\n",results));
            else Debug.LogError("DACAPO_SAVED_ROUTES FAILED\n"+string.Join("\n",results));
        }

        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static GameController live;
        static int phase;
        static double next;
        static int sounds;
        static PuzzleState LiveState {get{return (PuzzleState)typeof(GameController).GetField("state",Flags).GetValue(live);}}
        static RouteFeedback Feedback {get{return live.GetComponent<RouteFeedback>();}}
        static AudioConductor Music {get{return live.GetComponent<AudioConductor>();}}
        static void NoStepSound()
        {
            Require(Feedback.SoundCount==0,"별도 효과음 재생");
            foreach(var voice in live.GetComponents<AudioSource>())
                Require(voice.clip==null||!voice.clip.name.StartsWith("Route_"),"별도 경로 효과음 소스가 남음");
        }
        [MenuItem("Dacapo/Validate Saved Feedback (Play Mode) %#F6")]
        public static void RunLive()
        {
            if(!EditorApplication.isPlaying){Debug.LogWarning("Finale 씬 Play 후 실행해주세요.");return;}
            live=UnityEngine.Object.FindAnyObjectByType<GameController>();
            if(live==null||LiveState.Stage.name!="StageFinale"){Debug.LogWarning("Finale 씬에서 실행해주세요.");return;}
            results.Clear();phase=0;EditorApplication.update-=LiveTick;
            ResetLive();next=EditorApplication.timeSinceStartup+.1;EditorApplication.update+=LiveTick;
        }
        static void ResetLive(){typeof(GameController).GetMethod("ResetPuzzle",Flags).Invoke(live,null);}
        static void MoveLive(char c)
        {Require((MoveResult)typeof(GameController).GetMethod("TryMove",Flags).Invoke(live,new object[]{Dir(c)})==MoveResult.Moved,"실제 이동 실패 "+c);}
        static Color Outline(int x,int y)
        {
            var board=(BoardView)typeof(GameController).GetField("board",Flags).GetValue(live);
            var tiles=(TileView[,])typeof(BoardView).GetField("tiles",Flags).GetValue(board);
            return tiles[x,y].transform.Find("Outline").GetComponent<Image>().color;
        }
        static void NoRouteHints()
        {
            Require(string.IsNullOrEmpty(Feedback.Message),"경로 정오답 문구 노출");
            var hud=(HudView)typeof(GameController).GetField("hud",Flags).GetValue(live);
            foreach(string name in new[]{"routeMessage","routeStatus"})
                Require(!((Text)typeof(HudView).GetField(name,Flags).GetValue(hud)).gameObject.activeSelf,"경로 안내 HUD 노출 "+name);
            var board=(BoardView)typeof(GameController).GetField("board",Flags).GetValue(live);
            var tiles=(TileView[,])typeof(BoardView).GetField("tiles",Flags).GetValue(board);
            Require(!tiles[LiveState.Current.x,LiveState.Current.y].transform.Find("RouteFeedbackFlash").GetComponent<Image>().enabled,"경로 경고 색 노출");
        }
        static void UndoLive(){typeof(GameController).GetMethod("UndoMove",Flags).Invoke(live,null);}
        static void LiveTick()
        {
            if(!EditorApplication.isPlaying){FinishLive("Play 종료");return;}
            if(EditorApplication.timeSinceStartup<next)return;
            try
            {
                switch(phase++)
                {
                    case 0:
                        sounds=Feedback.SoundCount;MoveLive('R');
                        Require(Feedback.Weight==0&&Feedback.LastCue==RouteCue.Impossible&&Mathf.Approximately(Music.RoutePitch,-.1f)&&Feedback.WrongSteps==1,"첫 칸 -0.1반음 누락");
                        MoveLive('R');Require(Mathf.Approximately(Music.RoutePitch,-.2f)&&Feedback.WrongSteps==2,"두 번째 칸 -0.2반음 누락");
                        MoveLive('R');Require(Mathf.Approximately(Music.RoutePitch,-.3f)&&Feedback.WrongSteps==3,"세 번째 칸 -0.3반음 누락");
                        NoRouteHints();
                        // GetOutputData의 첫 호출은 기록 버퍼를 준비한다. 다음 오디오 블록을 기다려 검사한다.
                        foreach(var voice in live.GetComponents<AudioSource>())if(voice.isPlaying)voice.GetOutputData(new float[1024],0);
                        NoStepSound();next=EditorApplication.timeSinceStartup+.4;break;
                    case 1:
                        AudioSource source=null;
                        foreach(var voice in live.GetComponents<AudioSource>())if(voice.isPlaying&&(source==null||voice.volume>source.volume))source=voice;
                        Require(source!=null&&source.clip.name.Contains("_Pitch-")&&source.pitch==1f,"원곡 하강 버전 재생 또는 속도 유지 실패");
                        var pcm=new float[1024];source.GetOutputData(pcm,0);float peak=0;foreach(float sample in pcm)peak=Mathf.Max(peak,Mathf.Abs(sample));
                        Require(peak>.001f,"실제 원곡 PCM 출력 없음: "+peak);
                        NoStepSound();results.Add("PASS 한 칸마다 -0.1/-0.2/-0.3반음·원곡 PCM 출력·속도 유지");next=EditorApplication.timeSinceStartup+.1;break;
                    case 2:
                        sounds=Feedback.SoundCount;MoveLive('U');Require(Mathf.Approximately(Music.RoutePitch,-.4f),"네 번째 칸 -0.4반음 누락");
                        MoveLive('U');Require(Mathf.Approximately(Music.RoutePitch,-.5f),"다섯 번째 칸 -0.5반음 누락");MoveLive('L');
                        Require(Feedback.Weight==0&&Feedback.LastCue==RouteCue.Impossible&&Mathf.Approximately(Music.RoutePitch,-.6f),"여섯 번째 칸 -0.6반음 누락");
                        Require(Feedback.WrongSteps==6&&Mathf.Approximately(Feedback.PitchSemitones,-.6f),"한 칸 간격 하강 누락");
                        Feedback.Analyze(false);Require(Feedback.WrongSteps==6,"같은 상태 조회로 중복 하강");
                        int unchanged=Feedback.SoundCount;
                        typeof(GameController).GetMethod("TryMove",Flags).Invoke(live,new object[]{Direction.Down});
                        Require(Feedback.WrongSteps==6&&Feedback.SoundCount==unchanged,"거절 입력이 음높이를 낮춤");
                        NoRouteHints();
                        results.Add("PASS 4~6칸도 0.1반음 누적, 중복 조회·거절 입력 제외");
                        UndoLive();Require(Mathf.Approximately(Feedback.PitchSemitones,-.5f),"6→5칸 Undo 높이");
                        UndoLive();Require(Mathf.Approximately(Feedback.PitchSemitones,-.4f),"5→4칸 Undo 높이");
                        UndoLive();Require(Mathf.Approximately(Feedback.PitchSemitones,-.3f),"4→3칸 Undo 높이");
                        UndoLive();Require(Mathf.Approximately(Feedback.PitchSemitones,-.2f),"3→2칸 Undo 높이");
                        UndoLive();Require(Mathf.Approximately(Feedback.PitchSemitones,-.1f),"2→1칸 Undo 높이");
                        UndoLive();Require(Feedback.WrongSteps==0&&Feedback.PitchSemitones==0,"정상 경로 높이 복구");
                        MoveLive('R');ResetLive();Require(Feedback.WrongSteps==0&&Feedback.PitchSemitones==0,"초기화 후 하강 잔류");
                        Require(Music.RoutePitch==0&&LiveState.PitchSemitones==0,"원곡 초기화 또는 삭제 아이템 효과 잔류");
                        results.Add("PASS Undo 단계별 원곡 높이 복구·Reset·상승 아이템 제거");
                        float max=LiveState.Stage.feedbackMaxDrop;
                        try
                        {
                            LiveState.Stage.feedbackMaxDrop=1;Feedback.ToggleEnabled();unchanged=Feedback.SoundCount;
                            foreach(char c in "RRRUULLLUUU")MoveLive(c);
                            Require(Feedback.PitchSemitones==-1&&Feedback.SoundCount==unchanged,"최대 하강 또는 음소거 실패");
                            Require(Music.RoutePitch==0&&Music.Movement.IsPlaying,"F3가 원곡까지 꺼버림");NoStepSound();
                        }
                        finally{LiveState.Stage.feedbackMaxDrop=max;if(!Feedback.Enabled)Feedback.ToggleEnabled();ResetLive();}
                        results.Add("PASS 하강 한도·F3는 원곡 음높이만 복원하고 재생 유지");
                        ResetLive();foreach(char c in "UUUURRDD")MoveLive(c);
                        Require(LiveState.Stage.theme.repeatPathColor.a>.9f,"도돌이표 색이 투명함");
                        Require(Outline(2,2)==LiveState.Stage.theme.repeatPathColor,"화면 경로 색 불일치");
                        Require(Outline(0,3)!=LiveState.Stage.theme.repeatPathColor,"이전 길까지 같은 색");
                        MoveLive('R');MoveLive('R');Require(!LiveState.HasRepeatMarker&&Outline(2,2)!=LiveState.Stage.theme.repeatPathColor,"복귀 후 색 미해제");
                        typeof(GameController).GetMethod("UndoMove",Flags).Invoke(live,null);Require(Outline(2,2)==LiveState.Stage.theme.repeatPathColor,"Undo 후 색 미복원");
                        results.Add("PASS 실제 타일 청록 구간·복귀 해제·Undo 복원");
                        ResetLive();foreach(char c in AlternativePrefix(LiveState.Stage))MoveLive(c);
                        Require(Feedback.LastCue==RouteCue.Deviation&&Feedback.Weight>0&&Feedback.WrongSteps==0&&Feedback.PitchSemitones==0,"실제 대체 정답 경로 오답 판정");
                        NoRouteHints();
                        results.Add("PASS 다른 정답 경로의 정상 음높이·안내 문구 없음");
                        ResetLive();bool rest=false;
                        foreach(char c in LiveState.Stage.routeMap.ReferenceRoute)
                        {
                            int before=Feedback.SoundCount;MoveLive(c);
                            if(LiveState.Beats[LiveState.Beats.Count-1].Kind!=BeatKind.Rest)continue;
                            Require(Feedback.SoundCount==before&&Feedback.PitchSemitones==0,"쉼표 무음에 이동음 추가");rest=true;break;
                        }
                        Require(rest,"쉼표 검사 누락");NoStepSound();results.Add("PASS 쉼표·복귀·Undo도 별도 효과음 없음");
                        ResetLive();EditorApplication.update-=LiveTick;Write("Library/DaCapoSavedFeedbackPlayChecks.json");break;
                }
            }
            catch(Exception e){FinishLive(e.ToString());}
        }
        static void FinishLive(string error)
        {EditorApplication.update-=LiveTick;results.Add("FAIL "+error);Write("Library/DaCapoSavedFeedbackPlayChecks.json");}
    }
}
