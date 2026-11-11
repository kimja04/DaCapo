using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
namespace Dacapo.EditorTools
{
    public static class FinaleChecks
    {
        [Serializable] class Report{public int passed,total;public string[] results;public string solution;public int searchNodes;}
        static readonly List<string> results=new List<string>();
        static void Require(bool b,string m){if(!b)throw new Exception(m);}
        static void Check(string name,Action run){try{run();results.Add("PASS "+name);}catch(Exception e){results.Add("FAIL "+name+": "+e.Message);}}
        static void Walk(PuzzleState s,string route)
        {foreach(char c in route){var d=c=='U'?Direction.Up:c=='D'?Direction.Down:c=='L'?Direction.Left:Direction.Right;Require(s.TryMove(d)==MoveResult.Moved,"이동 실패 "+c+" / "+s.Current);}}
        static void WithStage(string map,Action<PuzzleState> run,int beats=50)
        {var a=ScriptableObject.CreateInstance<StageData>();a.layout=map;a.totalBeats=beats;try{run(new PuzzleState(a));}finally{UnityEngine.Object.DestroyImmediate(a);}}
        [MenuItem("Dacapo/Finale/Validate Rules %#F10")]
        public static void Run()
        {
            results.Clear();int nodes=0;
            Check("반복 중간 경로 해제·끝점 유지·Undo 복원",()=>WithStage("S[.]..G\n.......",s=>
            {
                Walk(s,"RRR");Require(!s.IsVisited(new Vector2Int(2,0)),"중간 길 미해제");Require(!s.IsVisited(new Vector2Int(3,0)),"두 번째 기호 칸도 해제");Require(s.IsVisited(new Vector2Int(1,0)),"첫 기호 칸은 유지");
                Require(s.ItemsUsed==2&&s.BeatsUsed==3,"비용/수집 보존");s.Undo();Require(s.Current==new Vector2Int(2,0)&&s.HasRepeatMarker&&s.ItemsUsed==1,"Undo 실패");
                Walk(s,"RR");Require(s.Current==new Vector2Int(2,0),"해제 칸 재진입 실패");
            }));
            Check("해제된 길의 음높이·쉼표는 재생성하지 않음",()=>WithStage("S[^r]..G\n........",s=>
            {
                Walk(s,"RRRR");int p=s.PitchSemitones,b=s.BeatsUsed,items=s.ItemsUsed;
                Require(!s.IsVisited(new Vector2Int(2,0))&&!s.IsVisited(new Vector2Int(3,0)),"아이템 칸 미해제");
                Walk(s,"RR");Require(s.PitchSemitones==p&&s.BeatsUsed==b+2&&s.ItemsUsed==items,"아이템 중복 발동");
            }));
            Check("D.C.는 길만 해제, 박·수집·음높이 유지 및 Undo",()=>WithStage("S[^D..G\n.......",s=>
            {
                Walk(s,"RRR");Require(s.Current==s.Stage.Start&&!s.HasRepeatMarker&&s.BeatsUsed==3&&s.PitchSemitones==0,"D.C. 복귀/상태");
                Require(!s.IsVisited(new Vector2Int(1,0))&&s.IsCollected(new Vector2Int(3,0)),"D.C. 길/수집");
                Require(s.Beats[2].Return==ReturnKind.DaCapo,"D.C. 오디오 타입");
                s.Undo();Require(s.HasRepeatMarker&&s.Current==new Vector2Int(2,0)&&!s.IsCollected(new Vector2Int(3,0)),"D.C. Undo");
                Walk(s,"RRRRR");Require(s.BeatsUsed==7&&!s.HasRepeatMarker,"소모된 D.C./기호 재발동");
            }));
            Check("StageFinale 47박·5개 별점 아이템·음높이·3성 실제 경로",()=>
            {
                var stage=FinalePrototype.Prepare();var s=new PuzzleState(stage);Walk(s,FinalePrototype.Solution);
                Require(s.Status==Outcome.Success&&s.BeatsUsed==47&&s.ItemsUsed==5&&s.ItemsTotal==5&&s.Stars==3&&s.PitchSemitones==0&&stage.CountTiles(TileKind.ItemPitchUp)==0,"해답 또는 상승 아이템 제거 불일치");
                int repeats=0,dc=0;foreach(var b in s.Beats){if(b.Return==ReturnKind.Repeat)repeats++;if(b.Return==ReturnKind.DaCapo)dc++;}
                Require(repeats==1&&dc==1,"기호 사용 누락");
            });
            Check("최종 목표: 기호 누락은 실패, 음높이는 필수 수집에서 제외",()=>
            {
                WithStage("S.G\nr..",s=>{s.Stage.requireAllItems=true;Walk(s,"RR");Require(s.Status==Outcome.MissingItems,"기호 누락 허용");},2);
                WithStage("S^G",s=>{s.Stage.requireAllItems=true;Walk(s,"RR");Require(s.Status==Outcome.Success,"음높이가 필수 기호에 포함됨");},2);
            });
            Check("탐색: 가능한 상태/불가능 상태/한도초과 미확정 구분",()=>
            {
                WithStage("S.G",s=>{var search=new RouteSearch(s,100);while(!search.Done)search.Step();Require(search.Result==Reachability.Solvable,"가능 경로");},2);
                WithStage("S.G",s=>{var search=new RouteSearch(s,100);while(!search.Done)search.Step();Require(search.Result==Reachability.Impossible,"정확 박 실패");},3);
                WithStage("S.G",s=>{var search=new RouteSearch(s,1);while(!search.Done)search.Step();Require(search.Result==Reachability.Unknown,"미확정을 불가능으로 판단");},2);
            });
            Check("실제 최종 맵 탐색 완료·라이브 상태 불변",()=>
            {
                var s=new PuzzleState(FinalePrototype.Prepare());var before=s.SearchKey();var search=new RouteSearch(s,100000);
                while(!search.Done)search.Step(512);nodes=search.Nodes;
                Require(search.Result==Reachability.Solvable,"탐색이 해답을 못 찾음");Require(s.SearchKey()==before&&s.BeatsUsed==0,"탐색이 원본 변경");
            });
            Check("아트 연결 슬롯과 기존 Stage01 유지",()=>
            {
                var final=FinalePrototype.Prepare();Require(final.art!=null&&final.theme!=null&&final.requireAllItems,"아트 연결/최종 목표");
                var old=AssetDatabase.LoadAssetAtPath<StageData>("Assets/_Project/Data/Stages/Stage01.asset");Require(old!=null&&old.totalBeats==17,"기존 스테이지 변경");
            });
            var report=new Report{passed=results.FindAll(x=>x.StartsWith("PASS")).Count,total=results.Count,results=results.ToArray(),solution=FinalePrototype.Solution,searchNodes=nodes};
            File.WriteAllText("Library/DaCapoFinaleChecks.json",JsonUtility.ToJson(report,true));
            if(report.passed==report.total)Debug.Log("DACAPO_FINALE_CHECKS: "+report.passed+"/"+report.total+" PASS\n"+string.Join("\n",results));
            else Debug.LogError("DACAPO_FINALE_CHECKS FAILED\n"+string.Join("\n",results));
        }
    }
}
