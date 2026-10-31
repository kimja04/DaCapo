using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo
{
    public enum Direction { Up, Down, Left, Right }

    /// <summary>이동을 시도한 결과. Moved가 아니면 "왜 못 갔는지"를 알려 줍니다.</summary>
    public enum MoveResult { Moved, OutOfBounds, Wall, AlreadyVisited, NoBeatsLeft, Finished }

    /// <summary>한 박에 한 일. Move=옆 칸으로 이동, Rest=제자리에서 쉼(쉼표 아이템)</summary>
    public enum BeatKind { Move, Rest }

    /// <summary>지금 퍼즐이 어떤 상태인가. Playing이 아니면 더 이상 이동할 수 없고 결과 화면이 나옵니다.</summary>
    public enum Outcome
    {
        Playing,       // 진행 중
        Success,       // 마지막 박에 정확히 도착
        EarlyArrival,  // 마지막 박보다 일찍 도착 (실패)
        OutOfBeats,    // 박을 다 썼는데 도착하지 못함 (실패)
        Stuck          // 더 이상 갈 곳이 없음 (실패)
    }

    /// <summary>
    /// 한 박의 기록. 이 기록의 목록(PuzzleState.Beats)이 곧 "내가 만든 곡의 악보"입니다.
    /// 화면은 이것으로 길을 그리고, 오디오는 이것으로 연주합니다.
    /// </summary>
    public readonly struct BeatSlot
    {
        public readonly Vector2Int Cell;   // 이 박이 끝났을 때 캐릭터가 있는 칸
        public readonly BeatKind Kind;
        public readonly int Slice;         // 곡의 몇 번째 조각을 들려줄지 (1부터, 0이면 무음)

        public BeatSlot(Vector2Int cell, BeatKind kind, int slice)
        {
            Cell = cell;
            Kind = kind;
            Slice = slice;
        }
    }

    /// <summary>길 위의 한 칸: 어느 칸에, 몇 박째에 들어갔는가 (출발 칸은 0박)</summary>
    public readonly struct PathStep
    {
        public readonly Vector2Int Cell;
        public readonly int Beat;

        public PathStep(Vector2Int cell, int beat)
        {
            Cell = cell;
            Beat = beat;
        }
    }

    /// <summary>
    /// 퍼즐의 "현재 상황"과 "규칙"을 담당합니다. 화면(UI)과 소리는 전혀 모릅니다.
    ///
    /// 화면 코드와 일부러 분리했습니다.
    ///  - 규칙을 바꾸고 싶을 때(퍼즐 로직 담당 팀원)는 이 파일만 고치면 되고,
    ///  - 화면을 바꾸고 싶을 때(UI)는 이 파일을 건드릴 필요가 없습니다.
    /// 화면은 아래 이벤트(Changed, MoveRejected)를 듣고 알아서 다시 그립니다.
    ///
    /// 규칙
    ///  1) 한 번 이동 = 1박. 벽, 이미 밟은 칸, 맵 밖으로는 갈 수 없다.
    ///  2) 쉼표 아이템 칸에 도착하면 그 자리에서 1박을 자동으로 쉰다. (아이템은 1회용)
    ///  3) 마지막 박(전체 박 수)에 정확히 도착점에 있어야 성공. 일찍 도착해도, 못 도착해도 실패.
    ///  4) 더 이상 갈 곳이 없으면 실패(막다른 길). 되돌리기로 다시 시도할 수 있다.
    /// </summary>
    public class PuzzleState
    {
        static readonly Direction[] AllDirections = { Direction.Up, Direction.Down, Direction.Left, Direction.Right };

        readonly StageData stage;
        readonly List<BeatSlot> slots = new List<BeatSlot>();
        readonly List<PathStep> path = new List<PathStep>();

        /// <summary>이동, 되돌리기, 처음부터 등으로 상황이 바뀔 때마다 발생</summary>
        public event Action Changed;
        /// <summary>이동하려 했지만 막혔을 때 발생 (이유를 함께 전달)</summary>
        public event Action<MoveResult> MoveRejected;

        public PuzzleState(StageData stage)
        {
            this.stage = stage;
            Rebuild();
        }

        /// <summary>지금까지의 모든 박 (악보)</summary>
        public IReadOnlyList<BeatSlot> Beats { get { return slots; } }
        /// <summary>지나온 칸들. [0]은 출발 칸, 마지막은 현재 칸</summary>
        public IReadOnlyList<PathStep> Path { get { return path; } }
        public Vector2Int Current { get { return path[path.Count - 1].Cell; } }
        public int BeatsUsed { get { return slots.Count; } }
        public int TotalBeats { get { return stage.totalBeats; } }
        public bool AtGoal { get { return Current == stage.Goal; } }
        public Outcome Status { get; private set; }

        /// <summary>맵에 놓인 아이템 칸의 전체 개수</summary>
        public int ItemsTotal { get { return stage.CountTiles(TileKind.ItemRest); } }

        /// <summary>지금까지 사용한(밟은) 아이템 칸의 개수</summary>
        public int ItemsUsed
        {
            get
            {
                int count = 0;
                for (int i = 1; i < path.Count; i++) // [0]은 출발 칸이라 제외
                    if (stage.GetKind(path[i].Cell.x, path[i].Cell.y) == TileKind.ItemRest) count++;
                return count;
            }
        }

        /// <summary>
        /// 별 점수 (성공했을 때만 1~3, 그 외에는 0).
        ///  - 박자만 맞춰 도착          : 별 1개
        ///  - 주어진 아이템 중 일부 사용 : 별 2개
        ///  - 주어진 아이템 모두 사용     : 별 3개  (맵에 아이템이 없으면 도착만으로 3개)
        /// 연습맵(1스테이지)은 아이템이 쉼표 1개뿐이고 정확한 박에 도착하려면 반드시 써야 하므로,
        /// 클리어하면 항상 별 3개가 된다.
        /// </summary>
        public int Stars
        {
            get
            {
                if (Status != Outcome.Success) return 0;
                int total = ItemsTotal;
                if (total == 0) return 3;
                int used = ItemsUsed;
                if (used >= total) return 3;
                return used > 0 ? 2 : 1;
            }
        }

        public static Vector2Int ToVector(Direction d)
        {
            switch (d)
            {
                case Direction.Up: return new Vector2Int(0, -1);    // 맨 윗줄이 y=0 이라서 위쪽은 y가 줄어든다
                case Direction.Down: return new Vector2Int(0, 1);
                case Direction.Left: return new Vector2Int(-1, 0);
                default: return new Vector2Int(1, 0);
            }
        }

        public MoveResult TryMove(Direction dir)
        {
            MoveResult result;
            if (AtGoal) result = MoveResult.Finished;
            else if (BeatsUsed >= TotalBeats) result = MoveResult.NoBeatsLeft;
            else result = Probe(dir);

            if (result != MoveResult.Moved)
            {
                MoveRejected?.Invoke(result);
                return result;
            }

            var target = Current + ToVector(dir);
            int beat = slots.Count + 1;
            slots.Add(new BeatSlot(target, BeatKind.Move, beat));

            // 쉼표 아이템 칸: 도착하면 남은 박이 있는 한 1박을 그 자리에서 쉰다 (소리는 무음)
            if (stage.GetKind(target.x, target.y) == TileKind.ItemRest && slots.Count < TotalBeats)
                slots.Add(new BeatSlot(target, BeatKind.Rest, 0));

            Rebuild();
            Changed?.Invoke();
            return MoveResult.Moved;
        }

        /// <summary>마지막 행동을 취소합니다. (쉼표 칸에 들어간 것은 이동+쉼 한 묶음으로 취소) 취소할 게 없으면 false</summary>
        public bool Undo()
        {
            if (slots.Count == 0) return false;
            var last = slots[slots.Count - 1];
            slots.RemoveAt(slots.Count - 1);
            if (last.Kind == BeatKind.Rest && slots.Count > 0) slots.RemoveAt(slots.Count - 1);
            Rebuild();
            Changed?.Invoke();
            return true;
        }

        /// <summary>출발점으로 돌아가 처음부터 다시 시작합니다.</summary>
        public void Reset()
        {
            slots.Clear();
            Rebuild();
            Changed?.Invoke();
        }

        // ---- 내부 계산 ----

        // 박 기록(slots)으로부터 길(path)과 현재 상태(Status)를 다시 계산한다.
        void Rebuild()
        {
            path.Clear();
            path.Add(new PathStep(stage.Start, 0));
            for (int i = 0; i < slots.Count; i++)
                if (slots[i].Kind == BeatKind.Move) path.Add(new PathStep(slots[i].Cell, i + 1));
            Status = Evaluate();
        }

        Outcome Evaluate()
        {
            if (AtGoal) return BeatsUsed == TotalBeats ? Outcome.Success : Outcome.EarlyArrival;
            if (BeatsUsed >= TotalBeats) return Outcome.OutOfBeats;
            foreach (var d in AllDirections)
                if (Probe(d) == MoveResult.Moved) return Outcome.Playing;
            return Outcome.Stuck;
        }

        // 그 방향으로 한 칸 갈 수 있는지만 살펴본다 (실제로 움직이지는 않음)
        MoveResult Probe(Direction dir)
        {
            var target = Current + ToVector(dir);
            if (target.x < 0 || target.y < 0 || target.x >= stage.Width || target.y >= stage.Height)
                return MoveResult.OutOfBounds;
            if (stage.GetKind(target.x, target.y) == TileKind.Wall) return MoveResult.Wall;
            foreach (var step in path)
                if (step.Cell == target) return MoveResult.AlreadyVisited;
            return MoveResult.Moved;
        }
    }
}
