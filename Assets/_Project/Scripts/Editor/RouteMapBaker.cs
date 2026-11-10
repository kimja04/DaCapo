using System;
using System.Collections.Generic;
using System.IO;
using System.Diagnostics;
using UnityEditor;
using UnityEngine;
using Debug=UnityEngine.Debug;

namespace Dacapo.EditorTools
{
    public static class RouteMapBaker
    {
        const string Folder="Assets/_Project/Data/Routes";
        const int StateLimit=1000000;
        static bool busy;
        [InitializeOnLoadMethod] static void Register()
        {
            EditorApplication.delayCall+=EnsureDefaults;
            EditorApplication.playModeStateChanged+=BeforePlay;
        }
        static void BeforePlay(PlayModeStateChange change)
        {if(change==PlayModeStateChange.ExitingEditMode)EnsureDefaults();}
        [MenuItem("Dacapo/Bake Saved Route Feedback")]
        public static void RebuildDefaults(){BakeDefaults(true);}
        public static void EnsureDefaults(){BakeDefaults(false);}
        static void BakeDefaults(bool force)
        {
            if(busy||EditorApplication.isPlaying||EditorApplication.isCompiling)return;
            busy=true;
            try
            {
                foreach(string guid in AssetDatabase.FindAssets("t:StageData",new[]{"Assets/_Project/Data"}))
                {
                    var stage=AssetDatabase.LoadAssetAtPath<StageData>(AssetDatabase.GUIDToAssetPath(guid));
                    if(stage==null)continue;
                    if(stage.layout!=null&&stage.layout.Contains("^"))
                    {stage.layout=stage.layout.Replace('^','.');EditorUtility.SetDirty(stage);}
                    if(stage.theme!=null&&stage.theme.repeatPathColor.a<.1f)
                    {stage.theme.repeatPathColor=new Color(.384f,.835f,.737f,1);EditorUtility.SetDirty(stage.theme);}
                    bool baseline=stage.name=="Stage01"||stage.name=="StageFinale";
                    if(baseline&&!stage.routeFeedback){stage.routeFeedback=true;EditorUtility.SetDirty(stage);}
                    if(stage.routeFeedback&&(force||stage.routeMap==null||!stage.routeMap.Matches(stage)))Bake(stage);
                }
                AssetDatabase.SaveAssets();
            }
            catch(Exception e){Debug.LogError("경로 저장 실패: "+e);}
            finally{busy=false;EditorUtility.ClearProgressBar();}
        }
        public static RouteMap Bake(StageData stage,bool persist=true)
        {
            var memo=new Dictionary<string,bool>();var winning=new Dictionary<string,RouteMap.Entry>();
            var watch=Stopwatch.StartNew();
            Visit(new PuzzleState(stage,false),memo,winning,stage.name,persist);
            string reference=stage.name=="StageFinale"?FinalePrototype.Solution:stage.name=="Stage01"?"RRURURURRURRRRRR":"";
            if(!ValidReference(stage,reference))reference=BuildReference(stage,winning);
            var map=persist?stage.routeMap:null;
            if(map==null)
            {
                map=ScriptableObject.CreateInstance<RouteMap>();
                if(persist)
                {
                    if(!AssetDatabase.IsValidFolder(Folder))AssetDatabase.CreateFolder("Assets/_Project/Data","Routes");
                    string path=AssetDatabase.GenerateUniqueAssetPath(Folder+"/Routes_"+stage.name+".asset");
                    AssetDatabase.CreateAsset(map,path);
                }
            }
            map.SetData(stage,new List<RouteMap.Entry>(winning.Values),memo.Count,reference);
            if(persist)
            {
                stage.routeMap=map;EditorUtility.SetDirty(map);EditorUtility.SetDirty(stage);AssetDatabase.SaveAssets();
                Debug.Log("DACAPO_ROUTE_BAKE "+stage.name+": "+memo.Count+"개 상태 검사, "+winning.Count+"개 완주 상태 저장 ("+watch.Elapsed.TotalSeconds.ToString("F2")+"초)");
            }
            EditorUtility.ClearProgressBar();return map;
        }
        static bool Visit(PuzzleState state,Dictionary<string,bool> memo,Dictionary<string,RouteMap.Entry> winning,string label,bool progress)
        {
            string key=state.RouteKey();if(memo.TryGetValue(key,out bool cached))return cached;
            if(memo.Count>=StateLimit)throw new InvalidOperationException("상태 한도 초과: 부분 결과는 저장하지 않습니다.");
            if(progress&&memo.Count%2000==0)
                if(EditorUtility.DisplayCancelableProgressBar("정답 분기 사전 저장",label+" · "+memo.Count+"개 상태",Mathf.Min(.95f,memo.Count/(float)StateLimit)))throw new OperationCanceledException("사용자가 경로 저장을 취소했습니다.");
            bool canFinish=state.Status==Outcome.Success;int legal=0,good=0;
            if(state.Status==Outcome.Playing)
                for(int i=0;i<4;i++)
                {
                    if(state.CheckMove((Direction)i)!=MoveResult.Moved)continue;
                    legal|=1<<i;var next=state.CopyForSearch();next.TryMove((Direction)i);
                    if(Visit(next,memo,winning,label,progress)){good|=1<<i;canFinish=true;}
                }
            memo[key]=canFinish;
            if(canFinish)winning[key]=new RouteMap.Entry{key=key,legalMoves=legal,winningMoves=good};
            return canFinish;
        }
        static bool ValidReference(StageData stage,string route)
        {
            if(string.IsNullOrEmpty(route))return false;var state=new PuzzleState(stage,false);
            foreach(char c in route)if(state.TryMove(DirectionOf(c))!=MoveResult.Moved)return false;
            return state.Status==Outcome.Success;
        }
        static Direction DirectionOf(char c){return c=='U'?Direction.Up:c=='D'?Direction.Down:c=='L'?Direction.Left:Direction.Right;}
        static string BuildReference(StageData stage,Dictionary<string,RouteMap.Entry> winning)
        {
            var state=new PuzzleState(stage,false);var route=new System.Text.StringBuilder();
            while(state.Status==Outcome.Playing)
            {
                if(!winning.TryGetValue(state.RouteKey(),out var entry))return "";
                int d=0;while(d<4&&(entry.winningMoves&(1<<d))==0)d++;
                if(d==4)return "";route.Append("UDLR"[d]);state.TryMove((Direction)d);
            }
            return state.Status==Outcome.Success?route.ToString():"";
        }
    }
}
