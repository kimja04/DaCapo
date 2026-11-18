using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Dacapo
{
    public enum Direction { Up, Down, Left, Right }
    public enum MoveResult { Moved, OutOfBounds, Wall, AlreadyVisited, NoBeatsLeft, Finished }
    public enum BeatKind { Move, Rest }
    public enum Outcome { Playing, Success, EarlyArrival, OutOfBeats, Stuck, MissingItems }
    public enum ReturnKind { None, Repeat, DaCapo }
    public readonly struct BeatSlot
    {
        public readonly Vector2Int Cell, EntryCell;
        public readonly BeatKind Kind;
        public readonly int Slice, PitchSemitones;
        public readonly ReturnKind Return;
        public bool IsTeleport { get { return EntryCell != Cell; } }
        public BeatSlot(Vector2Int cell, BeatKind kind, int slice, int pitchSemitones = 0, Vector2Int? entryCell = null, ReturnKind returnKind = ReturnKind.None)
        { Cell=cell; EntryCell=entryCell??cell; Kind=kind; Slice=slice; PitchSemitones=pitchSemitones; Return=returnKind; }
    }
    public readonly struct PathStep
    {
        public readonly Vector2Int Cell; public readonly int Beat;
        public PathStep(Vector2Int cell,int beat) { Cell=cell; Beat=beat; }
    }
    /// <summary>박 기록과 현재 막힌 길을 분리. 반복은 길만 열며 수집/박 수는 유지한다.</summary>
    public class PuzzleState
    {
        static readonly Direction[] AllDirections={Direction.Up,Direction.Down,Direction.Left,Direction.Right};
        readonly StageData stage;
        readonly bool recordHistory;
        readonly List<BeatSlot> slots=new List<BeatSlot>();
        readonly List<PathStep> path=new List<PathStep>();
        readonly HashSet<Vector2Int> collected=new HashSet<Vector2Int>();
        readonly Stack<Snapshot> history=new Stack<Snapshot>();
        int nextSlice=1,repeatSlice,repeatPathCount;
        Vector2Int repeatCell;
        public int PitchSemitones { get; private set; }
        public bool HasRepeatMarker { get; private set; }
        public Vector2Int? RepeatMarker { get { return HasRepeatMarker?repeatCell:(Vector2Int?)null; } }
        public StageData Stage { get { return stage; } }
        public event Action Changed;
        public event Action<MoveResult> MoveRejected;
        public PuzzleState(StageData stage,bool recordHistory=true)
        { this.stage=stage; this.recordHistory=recordHistory; path.Add(new PathStep(stage.Start,0)); Status=Evaluate(); }
        public IReadOnlyList<BeatSlot> Beats { get { return slots; } }
        public IReadOnlyList<PathStep> Path { get { return path; } }
        public Vector2Int Current { get { return path[path.Count-1].Cell; } }
        public int BeatsUsed { get { return slots.Count; } }
        public int TotalBeats { get { return stage.totalBeats; } }
        public bool AtGoal { get { return Current==stage.Goal; } }
        public Outcome Status { get; private set; }
        public int ItemsTotal { get { return stage.CountTiles(TileKind.ItemRest)+stage.CountTiles(TileKind.ItemRepeatStart)+stage.CountTiles(TileKind.ItemRepeatEnd)+stage.CountTiles(TileKind.ItemDaCapo); } }
        public int ItemsUsed { get { int n=0; foreach(var c in collected) if(stage.GetKind(c.x,c.y)!=TileKind.ItemPitchUp)n++; return n; } }
        public int Stars { get { return Status!=Outcome.Success?0:ItemsTotal==0||ItemsUsed>=ItemsTotal?3:ItemsUsed>0?2:1; } }
        public bool IsCollected(Vector2Int cell) { return collected.Contains(cell); }
        public bool IsVisited(Vector2Int cell) { foreach(var s in path)if(s.Cell==cell)return true; return false; }
        public bool IsRepeatSegment(Vector2Int cell)
        {
            if(!HasRepeatMarker)return false;
            for(int i=Mathf.Max(0,repeatPathCount-1);i<path.Count;i++)if(path[i].Cell==cell)return true;
            return false;
        }
        public MoveResult CheckMove(Direction direction)
        {return AtGoal?MoveResult.Finished:BeatsUsed>=TotalBeats?MoveResult.NoBeatsLeft:Probe(Current+ToVector(direction));}
        public static Vector2Int ToVector(Direction d)
        { switch(d){case Direction.Up:return new Vector2Int(0,-1);case Direction.Down:return new Vector2Int(0,1);case Direction.Left:return new Vector2Int(-1,0);default:return new Vector2Int(1,0);} }
        public MoveResult TryMove(Direction dir)
        {
            var target=Current+ToVector(dir);
            var result=CheckMove(dir);
            if(result!=MoveResult.Moved){MoveRejected?.Invoke(result);return result;}
            if(recordHistory)history.Push(Capture());
            var kind=stage.GetKind(target.x,target.y);
            bool fresh=StageData.IsItem(kind)&&collected.Add(target);
            var destination=target;int slice=nextSlice;var jump=ReturnKind.None;bool firstMarker=false;
            if(fresh&&(kind==TileKind.ItemRepeatStart||kind==TileKind.ItemRepeatEnd))
            {
                if(!HasRepeatMarker){repeatCell=target;repeatSlice=slice;HasRepeatMarker=true;firstMarker=true;}
                else
                {
                    destination=repeatCell;slice=repeatSlice;HasRepeatMarker=false;jump=ReturnKind.Repeat;
                    // 첫 기호까지만 방문 상태로 남기고, 첫 기호 이후부터 두 번째 기호 칸까지 모두 해제한다.
                    path.RemoveRange(repeatPathCount,path.Count-repeatPathCount);
                }
            }
            if(fresh&&kind==TileKind.ItemDaCapo)
            {destination=stage.Start;slice=1;jump=ReturnKind.DaCapo;path.Clear();HasRepeatMarker=false;repeatPathCount=0;}
            slots.Add(new BeatSlot(destination,BeatKind.Move,slice,PitchSemitones,target,jump));
            int beat=slots.Count;
            if(jump==ReturnKind.DaCapo)path.Add(new PathStep(destination,beat));
            else if(jump==ReturnKind.Repeat)path.Add(new PathStep(destination,beat)); // 두 번째 기호 칸은 길에 남기지 않는다(다시 지나갈 수 있음)
            else path.Add(new PathStep(target,beat));
            if(firstMarker)repeatPathCount=path.Count;
            nextSlice=NextSlice(slice);
            if(fresh&&kind==TileKind.ItemRest&&BeatsUsed<TotalBeats)
            {slots.Add(new BeatSlot(destination,BeatKind.Rest,0,PitchSemitones));nextSlice=NextSlice(nextSlice);}
            Status=Evaluate();Changed?.Invoke();return MoveResult.Moved;
        }
        int NextSlice(int slice){return slice%Mathf.Max(1,TotalBeats)+1;}
        public bool Undo(){if(history.Count==0)return false;Restore(history.Pop());Changed?.Invoke();return true;}
        public void Reset()
        {
            slots.Clear();collected.Clear();history.Clear();path.Clear();path.Add(new PathStep(stage.Start,0));
            nextSlice=1;repeatSlice=repeatPathCount=PitchSemitones=0;HasRepeatMarker=false;Status=Evaluate();Changed?.Invoke();
        }
        Outcome Evaluate()
        {
            if(AtGoal)
            {
                if(BeatsUsed!=TotalBeats)return Outcome.EarlyArrival;
                if(stage.requireAllItems&&ItemsUsed<ItemsTotal)return Outcome.MissingItems;
                return Outcome.Success;
            }
            if(BeatsUsed>=TotalBeats)return Outcome.OutOfBeats;
            foreach(var d in AllDirections)if(Probe(Current+ToVector(d))==MoveResult.Moved)return Outcome.Playing;
            return Outcome.Stuck;
        }
        MoveResult Probe(Vector2Int target)
        {
            if(target.x<0||target.y<0||target.x>=stage.Width||target.y>=stage.Height)return MoveResult.OutOfBounds;
            if(stage.GetKind(target.x,target.y)==TileKind.Wall)return MoveResult.Wall;
            return IsVisited(target)?MoveResult.AlreadyVisited:MoveResult.Moved;
        }
        sealed class Snapshot
        {
            public List<BeatSlot> Slots;public List<PathStep> Path;public HashSet<Vector2Int> Collected;
            public Vector2Int RepeatCell;public int RepeatSlice,NextSlice,Pitch,RepeatPathCount;public bool HasMarker;
        }
        Snapshot Capture(){return new Snapshot{Slots=new List<BeatSlot>(slots),Path=new List<PathStep>(path),Collected=new HashSet<Vector2Int>(collected),RepeatCell=repeatCell,RepeatSlice=repeatSlice,NextSlice=nextSlice,Pitch=PitchSemitones,RepeatPathCount=repeatPathCount,HasMarker=HasRepeatMarker};}
        void Restore(Snapshot s)
        {
            slots.Clear();slots.AddRange(s.Slots);path.Clear();path.AddRange(s.Path);collected.Clear();collected.UnionWith(s.Collected);
            repeatCell=s.RepeatCell;repeatSlice=s.RepeatSlice;nextSlice=s.NextSlice;PitchSemitones=s.Pitch;repeatPathCount=s.RepeatPathCount;HasRepeatMarker=s.HasMarker;Status=Evaluate();
        }
        public PuzzleState CopyForSearch(){var copy=new PuzzleState(stage,false);copy.Restore(Capture());return copy;}
        public string SearchKey()
        {
            var key=new StringBuilder();key.Append(BeatsUsed).Append(':').Append(Current.x).Append(',').Append(Current.y).Append(':').Append(HasRepeatMarker?repeatPathCount:-1).Append(':');
            foreach(var p in path)key.Append(p.Cell.y*stage.Width+p.Cell.x).Append(',');
            key.Append('|');var ids=new List<int>();foreach(var c in collected)ids.Add(c.y*stage.Width+c.x);ids.Sort();foreach(var id in ids)key.Append(id).Append(',');return key.ToString();
        }
        /// <summary>진행에 영향을 주는 방문 집합과 첫 마커 이전 집합을 저장. 음악 조각/음높이는 판정과 독립.</summary>
        public string RouteKey()
        {
            var key=new StringBuilder();
            key.Append(BeatsUsed).Append(':').Append(Current.y*stage.Width+Current.x).Append(':')
                .Append(HasRepeatMarker?repeatCell.y*stage.Width+repeatCell.x:-1).Append('|');
            var visited=new SortedSet<int>();var prefix=new SortedSet<int>();
            for(int i=0;i<path.Count;i++)
            {
                int id=path[i].Cell.y*stage.Width+path[i].Cell.x;visited.Add(id);
                if(HasRepeatMarker&&i<repeatPathCount)prefix.Add(id);
            }
            foreach(int id in visited)key.Append(id).Append(',');key.Append('|');
            foreach(int id in prefix)key.Append(id).Append(',');key.Append('|');
            var items=new SortedSet<int>();foreach(var c in collected)items.Add(c.y*stage.Width+c.x);
            foreach(int id in items)key.Append(id).Append(',');
            return key.ToString();
        }
    }
}
