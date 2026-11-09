using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    public enum Direction { Up, Down, Left, Right }
    public enum MoveResult { Moved, OutOfBounds, Wall, AlreadyVisited, NoBeatsLeft, Finished }
    public enum BeatKind { Move, Rest }
    public enum Outcome { Playing, Success, EarlyArrival, OutOfBeats, Stuck }

    /// <summary>한 번의 이동/쉼. 도돌이표 이동은 들어간 칸(EntryCell)과 돌아온 칸(Cell)을 함께 기록합니다.</summary>
    public readonly struct BeatSlot
    {
        public readonly Vector2Int Cell, EntryCell;
        public readonly BeatKind Kind;
        public readonly int Slice, PitchSemitones;
        public bool IsTeleport { get { return EntryCell != Cell; } }
        public BeatSlot(Vector2Int cell, BeatKind kind, int slice, int pitchSemitones = 0, Vector2Int? entryCell = null)
        {
            Cell = cell; EntryCell = entryCell ?? cell; Kind = kind;
            Slice = slice; PitchSemitones = pitchSemitones;
        }
    }
    public readonly struct PathStep
    {
        public readonly Vector2Int Cell;
        public readonly int Beat;
        public PathStep(Vector2Int cell, int beat) { Cell = cell; Beat = beat; }
    }

    /// <summary>
    /// 이동 1회=1박. 쉼표는 추가 1박. ^는 이후 음높이를 올립니다.
    /// 먼저 먹은 도돌이표의 칸/음악 위치를 저장하고, 다음 기호를 먹으면 그 칸으로 즉시 돌아옵니다.
    /// 순간이동 자체는 추가 횟수를 쓰지 않으며 지나온 칸은 지우지 않습니다. 아이템은 1회용입니다.
    /// </summary>
    public class PuzzleState
    {
        static readonly Direction[] AllDirections = { Direction.Up, Direction.Down, Direction.Left, Direction.Right };
        readonly StageData stage;
        readonly List<BeatSlot> slots = new List<BeatSlot>();
        readonly List<PathStep> path = new List<PathStep>();
        readonly HashSet<Vector2Int> collected = new HashSet<Vector2Int>();
        readonly Stack<Snapshot> history = new Stack<Snapshot>();
        int nextSlice = 1, repeatSlice;
        Vector2Int repeatCell;
        public int PitchSemitones { get; private set; }
        public bool HasRepeatMarker { get; private set; }
        public Vector2Int? RepeatMarker { get { return HasRepeatMarker ? repeatCell : (Vector2Int?)null; } }
        public event Action Changed;
        public event Action<MoveResult> MoveRejected;

        public PuzzleState(StageData stage) { this.stage = stage; Rebuild(); }
        public IReadOnlyList<BeatSlot> Beats { get { return slots; } }
        public IReadOnlyList<PathStep> Path { get { return path; } }
        public Vector2Int Current { get { return path[path.Count - 1].Cell; } }
        public int BeatsUsed { get { return slots.Count; } }
        public int TotalBeats { get { return stage.totalBeats; } }
        public bool AtGoal { get { return Current == stage.Goal; } }
        public Outcome Status { get; private set; }
        /// <summary>별점에는 이동 규칙 아이템만 포함합니다. 음높이 아이템의 획득 기록은 효과/복원용으로 유지합니다.</summary>
        public int ItemsTotal { get { return stage.CountTiles(TileKind.ItemRest) + stage.CountTiles(TileKind.ItemRepeatStart) + stage.CountTiles(TileKind.ItemRepeatEnd); } }
        public int ItemsUsed
        {
            get
            {
                int count = 0;
                foreach (var cell in collected)
                    if (stage.GetKind(cell.x, cell.y) != TileKind.ItemPitchUp) count++;
                return count;
            }
        }
        public int Stars { get { return Status != Outcome.Success ? 0 : ItemsTotal == 0 || ItemsUsed >= ItemsTotal ? 3 : ItemsUsed > 0 ? 2 : 1; } }

        public static Vector2Int ToVector(Direction d)
        {
            switch (d)
            {
                case Direction.Up: return new Vector2Int(0, -1);
                case Direction.Down: return new Vector2Int(0, 1);
                case Direction.Left: return new Vector2Int(-1, 0);
                default: return new Vector2Int(1, 0);
            }
        }
        public MoveResult TryMove(Direction dir)
        {
            var target = Current + ToVector(dir);
            var result = AtGoal ? MoveResult.Finished : BeatsUsed >= TotalBeats ? MoveResult.NoBeatsLeft : Probe(target);
            if (result != MoveResult.Moved) { MoveRejected?.Invoke(result); return result; }
            history.Push(Capture());
            var kind = stage.GetKind(target.x, target.y);
            bool fresh = StageData.IsItem(kind) && collected.Add(target);
            if (fresh && kind == TileKind.ItemPitchUp)
                PitchSemitones = Mathf.Clamp(PitchSemitones + stage.pitchUpSemitones, 0, 12);
            var destination = target;
            int slice = nextSlice;
            if (fresh && (kind == TileKind.ItemRepeatStart || kind == TileKind.ItemRepeatEnd))
            {
                if (!HasRepeatMarker)
                {
                    repeatCell = target; repeatSlice = slice; HasRepeatMarker = true;
                }
                else
                {
                    destination = repeatCell; slice = repeatSlice; HasRepeatMarker = false;
                }
            }
            slots.Add(new BeatSlot(destination, BeatKind.Move, slice, PitchSemitones, target));
            nextSlice = NextSlice(slice);
            if (fresh && kind == TileKind.ItemRest && BeatsUsed < TotalBeats)
            {
                slots.Add(new BeatSlot(destination, BeatKind.Rest, 0, PitchSemitones));
                nextSlice = NextSlice(nextSlice);
            }
            Rebuild(); Changed?.Invoke(); return MoveResult.Moved;
        }
        int NextSlice(int slice) { return slice % Mathf.Max(1, TotalBeats) + 1; }
        public bool Undo()
        {
            if (history.Count == 0) return false;
            var s = history.Pop();
            slots.Clear(); slots.AddRange(s.Slots); collected.Clear(); collected.UnionWith(s.Collected);
            repeatCell = s.RepeatCell; repeatSlice = s.RepeatSlice; HasRepeatMarker = s.HasMarker;
            nextSlice = s.NextSlice; PitchSemitones = s.Pitch;
            Rebuild(); Changed?.Invoke(); return true;
        }
        public void Reset()
        {
            slots.Clear(); collected.Clear(); history.Clear();
            nextSlice = 1; repeatSlice = PitchSemitones = 0; HasRepeatMarker = false;
            Rebuild(); Changed?.Invoke();
        }
        void Rebuild()
        {
            path.Clear(); path.Add(new PathStep(stage.Start, 0));
            for (int i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                if (slot.Kind != BeatKind.Move) continue;
                if (slot.IsTeleport) path.Add(new PathStep(slot.EntryCell, i + 1));
                path.Add(new PathStep(slot.Cell, i + 1));
            }
            Status = Evaluate();
        }
        Outcome Evaluate()
        {
            if (AtGoal) return BeatsUsed == TotalBeats ? Outcome.Success : Outcome.EarlyArrival;
            if (BeatsUsed >= TotalBeats) return Outcome.OutOfBeats;
            foreach (var d in AllDirections) if (Probe(Current + ToVector(d)) == MoveResult.Moved) return Outcome.Playing;
            return Outcome.Stuck;
        }
        MoveResult Probe(Vector2Int target)
        {
            if (target.x < 0 || target.y < 0 || target.x >= stage.Width || target.y >= stage.Height) return MoveResult.OutOfBounds;
            if (stage.GetKind(target.x, target.y) == TileKind.Wall || stage.GetKind(target.x, target.y) == TileKind.Void) return MoveResult.Wall;
            foreach (var step in path) if (step.Cell == target) return MoveResult.AlreadyVisited;
            return MoveResult.Moved;
        }
        sealed class Snapshot
        {
            public List<BeatSlot> Slots;
            public HashSet<Vector2Int> Collected;
            public Vector2Int RepeatCell;
            public int RepeatSlice, NextSlice, Pitch;
            public bool HasMarker;
        }
        Snapshot Capture()
        {
            return new Snapshot { Slots = new List<BeatSlot>(slots), Collected = new HashSet<Vector2Int>(collected),
                RepeatCell = repeatCell, RepeatSlice = repeatSlice, HasMarker = HasRepeatMarker,
                NextSlice = nextSlice, Pitch = PitchSemitones };
        }
    }
}
