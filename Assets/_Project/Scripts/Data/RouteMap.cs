using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Dacapo
{
    /// <summary>모든 합법 상태를 사전 조사한 뒤 완주 가능한 상태만 저장한다. 누락 상태는 완주 불가다.</summary>
    public sealed class RouteMap : ScriptableObject
    {
        public const string RulesVersion="repeat-release-dc-no-pitch-item-v3-second-marker-free";
        [Serializable] public sealed class Entry
        {
            public string key;
            public int winningMoves,legalMoves;
        }
        [SerializeField] string signature;
        [SerializeField] bool complete;
        [SerializeField] string referenceRoute;
        [SerializeField] int analyzedStates;
        [SerializeField] List<Entry> winningStates=new List<Entry>();
        Dictionary<string,Entry> lookup;
        public int AnalyzedStates { get {return analyzedStates;} }
        public int WinningStates { get {return winningStates.Count;} }
        public string ReferenceRoute { get {return referenceRoute??"";} }
        public bool Matches(StageData stage){return complete&&signature==Signature(stage);}
        public static string Signature(StageData stage)
        {
            string text=RulesVersion+"|"+stage.layout+"|"+stage.totalBeats+"|"+stage.requireAllItems;
            using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","");
        }
        public Reachability Evaluate(PuzzleState state,out Entry entry)
        {
            entry=null;if(!Matches(state.Stage))return Reachability.Unknown;
            if(lookup==null){lookup=new Dictionary<string,Entry>();foreach(var item in winningStates)lookup.Add(item.key,item);}
            return lookup.TryGetValue(state.RouteKey(),out entry)?Reachability.Solvable:Reachability.Impossible;
        }
        public void SetData(StageData stage,List<Entry> entries,int examined,string reference)
        {
            signature=Signature(stage);winningStates=entries;analyzedStates=examined;referenceRoute=reference;complete=true;lookup=null;
        }
        public bool MatchesReference(PuzzleState state)
        {
            if(string.IsNullOrEmpty(referenceRoute))return true;
            int step=0;var previous=state.Stage.Start;
            foreach(var beat in state.Beats)
            {
                if(beat.Kind!=BeatKind.Move)continue;
                var delta=beat.EntryCell-previous;
                char d=delta.y<0?'U':delta.y>0?'D':delta.x<0?'L':'R';
                if(step>=referenceRoute.Length||referenceRoute[step++]!=d)return false;
                previous=beat.Cell;
            }
            return true;
        }
        void OnEnable(){lookup=null;}
    }
}
