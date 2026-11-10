using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    public enum RouteCue { None, OnRoute, Deviation, Impossible, Blocked, Recovered, MissingData }
    /// <summary>저장된 분기를 조회하고, 완주 불가능해진 뒤 원곡 자체를 조금씩 낮춘다. 별도 효과음은 없다.</summary>
    public class RouteFeedback : MonoBehaviour
    {
        PuzzleState state;
        HudView hud;
        BoardView board;
        AudioConductor conductor;
        bool missingDataLogged;
        struct PitchFrame { public int beats, wrongSteps; public string key; }
        readonly List<PitchFrame> trail=new List<PitchFrame>();
        public bool Enabled { get; private set; }=true;
        public bool ShowDebug { get; private set; }
        public Reachability[] Choices { get; private set; }=new Reachability[4];
        public float? Weight { get; private set; }
        public RouteCue LastCue { get; private set; }
        public int SoundCount { get { return 0; } }
        public int WrongSteps { get; private set; }
        public float PitchSemitones { get; private set; }
        // 정오답 설명은 표시하지 않는다. 개발용 진단은 Console / F2에만 남긴다.
        public string Message { get { return ""; } }

        public void Init(PuzzleState state,HudView hud,BoardView board)
        {
            this.state=state;this.hud=hud;this.board=board;
            conductor=GetComponent<AudioConductor>();
            Analyze(false);
        }
        public void Analyze(bool audible)
        {
            Choices=new Reachability[4];
            var map=state.Stage.routeMap;
            RouteMap.Entry entry=null;
            var verdict=map==null?Reachability.Unknown:map.Evaluate(state,out entry);
            int legal=0,good=0;
            for(int d=0;d<4;d++)
            {
                if(state.CheckMove((Direction)d)!=MoveResult.Moved)continue;
                legal++;
                bool wins=entry!=null&&(entry.winningMoves&(1<<d))!=0;
                Choices[d]=verdict==Reachability.Unknown?Reachability.Unknown:wins?Reachability.Solvable:Reachability.Impossible;
                if(wins)good++;
            }
            Weight=verdict==Reachability.Unknown?(float?)null:state.Status==Outcome.Success?1f:legal==0?0f:good/(float)legal;
            LastCue=verdict==Reachability.Unknown?RouteCue.MissingData:
                verdict==Reachability.Impossible?RouteCue.Impossible:
                state.Status==Outcome.Success||map.MatchesReference(state)?RouteCue.OnRoute:RouteCue.Deviation;
            if(verdict==Reachability.Unknown&&!missingDataLogged)
            {
                missingDataLogged=true;
                Debug.LogWarning("Dacapo: 저장 경로 데이터 갱신 필요. Dacapo > Bake Saved Route Feedback",this);
            }
            RestoreOrAppendPitch(verdict);
            if(conductor!=null)conductor.SetRoutePitch(Enabled?PitchSemitones:0f);
            Publish();
        }
        void RestoreOrAppendPitch(Reachability verdict)
        {
            string key=state.RouteKey();
            if(state.BeatsUsed==0)trail.Clear();
            int found=trail.FindLastIndex(x=>x.beats==state.BeatsUsed&&x.key==key);
            if(found>=0)
            {
                WrongSteps=trail[found].wrongSteps;
                trail.RemoveRange(found+1,trail.Count-found-1);
            }
            else
            {
                while(trail.Count>0&&trail[trail.Count-1].beats>=state.BeatsUsed)trail.RemoveAt(trail.Count-1);
                int previous=trail.Count==0?0:trail[trail.Count-1].wrongSteps;
                WrongSteps=verdict==Reachability.Impossible&&state.BeatsUsed>0?previous+1:0;
                trail.Add(new PitchFrame{beats=state.BeatsUsed,key=key,wrongSteps=WrongSteps});
            }
            int drops=WrongSteps/Mathf.Max(1,state.Stage.feedbackMovesPerDrop);
            PitchSemitones=-Mathf.Min(drops*Mathf.Max(0,state.Stage.feedbackDropPerMove),Mathf.Max(0,state.Stage.feedbackMaxDrop));
        }
        public void Reject(MoveResult reason)
        {
            // 이동하지 않았으므로 하강 단계도 늘리지 않는다. 기본 타일 흔들림만 유지한다.
            LastCue=RouteCue.Blocked;Publish();
        }
        void Publish()
        {
            hud.SetRouteStatus(Enabled,ShowDebug,Weight);
            hud.SetRouteMessage("",LastCue);
            board.ShowRouteWeights(state,Choices,ShowDebug);
        }
        public void ToggleEnabled(){Enabled=!Enabled;if(conductor!=null)conductor.SetRoutePitch(Enabled?PitchSemitones:0f);Publish();}
        public void ToggleDebug(){ShowDebug=!ShowDebug;Publish();}
        public void ResetBaseline()
        {
            Analyze(false);
        }
    }
}
