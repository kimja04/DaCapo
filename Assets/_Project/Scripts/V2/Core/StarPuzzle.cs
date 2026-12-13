using System;
using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>진행 상황. Blocked = 더 진행할 수 없지만 완주할 수 있음(완주하기 강조), Failed = 더 진행할 수 없고 별이 모자람</summary>
    public enum PlayStatus { Playing, Blocked, Failed, Finished }

    /// <summary>행동이 거부된 이유</summary>
    public enum RejectReason { Finished, NoBudget, Blocked, NoItem, NoTarget, InExcursion, NotInExcursion, CannotFinish }

    /// <summary>
    /// 경로 기록 한 줄 (docs/prototype-v2.md 6-3). 행동 1번마다 1개, 자동 복귀는 따로 1개.
    /// 소리 담당이 칸별 도수와 연주한 패턴을 기록합니다.
    /// </summary>
    public sealed class ActionRecord
    {
        public ActionKind Kind;
        public int From;          // 행동 전 칸
        public int[] Cells;       // 들어간 칸 순서 (글리산도는 지나간 칸 전부, 마지막이 멈춘 칸)
        public int[] Degrees;
        public int LandingPattern;
        public int LandingFill = -1;  // 착지 코드에 고른 fill 번호 (넣지 않았거나 fill 없는 팩이면 -1)
        public int HighFrom;      // Cells 중 이 위치부터 높은 버전으로 울림 (Cells.Length면 전부 낮음)
        public bool Auto;         // 자동 복귀
        public int Cell { get { return Cells[Cells.Length - 1]; } }
        public bool IsHigh(int index) { return index >= HighFrom; }
    }

    /// <summary>
    /// 플레이 중인 퍼즐 하나 (규칙은 StarRules). 되돌리기 기록, 경로 기록, 이벤트를 담당합니다.
    /// 되돌리기 1번 = 행동 1번 (자동 복귀·완주는 그 행동과 묶고, 수동 완주는 따로 1번).
    /// </summary>
    public sealed class StarPuzzle
    {
        internal struct Entry { public StarState State; public int Records; }

        readonly StarMap map;
        StarState state;
        readonly Stack<Entry> history = new Stack<Entry>();
        readonly List<ActionRecord> records = new List<ActionRecord>();
        readonly StepInfo step = new StepInfo();
        readonly int[] buffer = new int[StarRules.MaxTargets];
        readonly List<int> pathBuffer = new List<int>();

        /// <summary>상태가 바뀔 때마다 (행동, 되돌리기, 처음부터, 완주하기)</summary>
        public event Action Changed;
        /// <summary>행동이 거부됐을 때</summary>
        public event Action<RejectReason> Rejected;

        public StarPuzzle(StarStage stage) : this(stage.Map) { }

        public StarPuzzle(StarMap map)
        {
            this.map = map;
            state = StarRules.Initial(map);
        }

        // ---------------- 조회 ----------------

        public StarMap Map { get { return map; } }
        /// <summary>현재 상태의 복사본</summary>
        public StarState State { get { return state; } }
        /// <summary>마지막으로 성공한 행동에서 일어난 일 (되돌리기·처음부터 뒤에는 비어 있음)</summary>
        public StepInfo LastStep { get { return step; } }
        public IReadOnlyList<ActionRecord> Records { get { return records; } }

        public Vector2Int Current { get { return map.CellOf(state.Pos); } }
        public int Stars { get { return StarRules.Stars(map, state); } }
        public int StarsTotal { get { return map.StarsTotal; } }
        public int BudgetUsed { get { return state.Used; } }
        public int BudgetLeft { get { return Mathf.Max(0, map.Budget - state.Used); } }
        public int Count(ItemKind item) { return state.Count(item); }
        public bool PitchUp { get { return state.PitchUp; } }
        public bool InExcursion { get { return state.InExcursion; } }
        public bool CanCancelRepeat => StarRules.CanCancelRepeat(map, state);
        public int ExcursionLeft { get { return state.InExcursion ? state.ExcursionLeft : 0; } }
        public Vector2Int? ReturnPoint { get { return state.InExcursion ? map.CellOf(state.ReturnPos) : (Vector2Int?)null; } }
        public bool IsFinished { get { return state.Finished; } }
        public bool CanFinish { get { return StarRules.CanFinish(map, state); } }
        public bool CanUndo { get { return history.Count > 0; } }
        /// <summary>결과 별점 (얻은 별 기준, StarStage.starRatingThresholds)</summary>
        public int Rating { get { return map.RatingFor(Stars); } }

        public bool IsVisited(Vector2Int c) { return map.InBounds(c.x, c.y) && state.Visited.Get(map.Index(c)); }
        /// <summary>그 칸의 별·아이템·^를 이미 얻었는지 (해당 칸이 아니면 false)</summary>
        public bool IsPicked(Vector2Int c)
        {
            if (!map.InBounds(c.x, c.y)) return false;
            int p = map.PickupOf(map.Index(c));
            return p >= 0 && (state.Picked & (1UL << p)) != 0;
        }

        public PlayStatus Status
        {
            get
            {
                if (state.Finished) return PlayStatus.Finished;
                if (StarRules.HasAnyAction(map, state)) return PlayStatus.Playing;
                return CanFinish ? PlayStatus.Blocked : PlayStatus.Failed;
            }
        }

        /// <summary>아이템을 지금 쓸 수 있는지 (대상이 1곳 이상). 나들이 중 도돌이표는 복귀 가능 여부</summary>
        public bool CanUse(ItemKind item)
        {
            if (item == ItemKind.Repeat && state.InExcursion) return StarRules.Any(map, state, ActionKind.RepeatReturn);
            return StarRules.Any(map, state, StarRules.ActionOf(item));
        }

        /// <summary>조준 모드에서 강조할 도착 칸</summary>
        public void GetTargets(ItemKind item, List<Vector2Int> result)
        {
            result.Clear();
            var kind = item == ItemKind.Repeat && state.InExcursion ? ActionKind.RepeatReturn : StarRules.ActionOf(item);
            int n = StarRules.Targets(map, state, kind, buffer);
            for (int i = 0; i < n; i++) result.Add(map.CellOf(buffer[i]));
        }

        /// <summary>글리산도로 target까지 갈 때 지나가는 칸 (target 포함)</summary>
        public void GetGlidePath(Vector2Int target, List<Vector2Int> result)
        {
            result.Clear();
            if (!map.InBounds(target.x, target.y)) return;
            StarRules.GlidePath(map, state.Pos, map.Index(target), pathBuffer);
            foreach (var i in pathBuffer) result.Add(map.CellOf(i));
        }

        /// <summary>방향에 해당하는 대상 칸 (붙임줄·글리산도). 없으면 null</summary>
        public Vector2Int? TargetInDirection(ItemKind item, Direction direction)
        {
            var d = direction.ToVector();
            var cur = Current;
            var targets = new List<Vector2Int>();
            GetTargets(item, targets);
            foreach (var t in targets)
            {
                var delta = t - cur;
                if (item == ItemKind.Tie && delta == d * 2) return t;
                if (item == ItemKind.Glissando && (delta.x == 0 ? 0 : Math.Sign(delta.x)) == d.x && (delta.y == 0 ? 0 : Math.Sign(delta.y)) == d.y) return t;
            }
            return null;
        }

        /// <summary>당김음: 2칸 갈 방향과 옆으로 1칸 갈 방향 (서로 직각이어야 함)</summary>
        public static Vector2Int? KnightOffset(Direction two, Direction one)
        {
            var a = two.ToVector(); var b = one.ToVector();
            if (a.x * b.x + a.y * b.y != 0) return null;
            return a * 2 + b;
        }

        // ---------------- 행동 ----------------

        public bool TryMove(Direction direction)
        {
            var target = Current + direction.ToVector();
            return TryAct(ActionKind.Move, target);
        }

        /// <summary>도착 칸을 고르는 아이템 (붙임줄, 당김음, 글리산도)</summary>
        public bool TryUse(ItemKind item, Vector2Int target)
        {
            if (item == ItemKind.DaCapo || item == ItemKind.Repeat) return TryUse(item);
            return TryAct(StarRules.ActionOf(item), target);
        }

        /// <summary>방향이 필요 없는 아이템 (다카포, 도돌이표). 나들이 중 도돌이표는 취소 또는 조기 복귀</summary>
        public bool TryUse(ItemKind item)
        {
            if (item == ItemKind.Repeat && state.InExcursion) return TryReturn();
            if (item == ItemKind.DaCapo) return TryAct(ActionKind.DaCapo, map.CellOf(map.StartIndex));
            if (item == ItemKind.Repeat) return TryAct(ActionKind.RepeatStart, Current);
            Reject(RejectReason.NoTarget);
            return false;
        }

        /// <summary>이동 전에는 도돌이표 발동을 취소하고, 이동 후에는 조기 복귀합니다.</summary>
        public bool TryReturn()
        {
            if (!state.InExcursion) { Reject(state.Finished ? RejectReason.Finished : RejectReason.NotInExcursion); return false; }
            // 이동 전에는 도돌이표 시작이 마지막 행동이므로 시작 직전 상태와 기록을 복원한다.
            if (CanCancelRepeat) return Undo();
            return TryAct(ActionKind.RepeatReturn, map.CellOf(state.ReturnPos));
        }

        /// <summary>솔버가 낸 행동을 그대로 해 본다 (자동 시연·테스트용)</summary>
        public bool TryAction(StarAction action) { return TryAct(action.Kind, map.CellOf(action.Target)); }

        bool TryAct(ActionKind kind, Vector2Int target)
        {
            var before = state;
            bool ok = map.InBounds(target.x, target.y) &&
                StarRules.TryApply(map, ref state, new StarAction(kind, map.Index(target)), step);
            if (!ok) { state = before; Reject(ReasonFor(kind)); return false; }

            history.Push(new Entry { State = before, Records = records.Count });
            AddRecords(kind, before);
            // 마지막 별의 획득·음악 기록과 자동 완주를 같은 행동으로 보존한다.
            int autoFinishAt = map.Settings.autoFinishAtStars;
            if (autoFinishAt > 0 && (step.Gained & map.StarMask) != 0 &&
                Stars >= Mathf.Max(autoFinishAt, map.Settings.minStarsToFinish))
                state.Finished = true;
            Changed?.Invoke();
            return true;
        }

        void AddRecords(ActionKind kind, StarState before) { MakeRecords(kind, before, state, step, records); }

        // 행동 하나가 남기는 기록 (자동 복귀가 있으면 하나 더). after = 행동 뒤 상태
        static void MakeRecords(ActionKind kind, in StarState before, in StarState after, StepInfo info, List<ActionRecord> output)
        {
            int main = info.EnteredBeforeReturn;
            var cells = new int[main];
            for (int i = 0; i < main; i++) cells[i] = info.Entered[i];
            int highFrom = before.PitchUp ? 0 : info.PitchIndex >= 0 && info.PitchIndex < main ? info.PitchIndex : main;
            output.Add(new ActionRecord { Kind = kind, From = before.Pos, Cells = cells, HighFrom = highFrom });
            if (info.AutoReturned)
                output.Add(new ActionRecord
                {
                    Kind = ActionKind.RepeatReturn, From = cells.Length > 0 ? cells[cells.Length - 1] : before.Pos,
                    Cells = new[] { after.ReturnPos }, HighFrom = after.PitchUp ? 0 : 1, Auto = true,
                });
        }

        /// <summary>
        /// 행동을 실제로 바꾸지 않고 해 봅니다 (이동 연출용). 성공하면 그 행동이 남길 기록을 output에 채웁니다.
        /// 거부될 행동이면 false이고, 거부 이벤트도 일으키지 않습니다.
        /// </summary>
        public bool Preview(ActionKind kind, Vector2Int target, List<ActionRecord> output)
        {
            output.Clear();
            if (!map.InBounds(target.x, target.y)) return false;
            var after = state;
            var info = new StepInfo();
            if (!StarRules.TryApply(map, ref after, new StarAction(kind, map.Index(target)), info)) return false;
            MakeRecords(kind, state, after, info, output);
            return true;
        }

        /// <summary>
        /// 지금까지 걸어온 길 (출발 칸부터, 맨 끝이 지금 칸). 나들이에서 돌아온 구간과 다카포 이전 구간은 빠집니다.
        /// 반환값 = 나들이 중이면 복귀 지점이 trail에서 차지하는 번호 + 1 (없으면 -1).
        /// extra를 주면 이 기록들이 뒤에 이어진 것으로 계산합니다 (아직 적용하지 않은 행동의 미리보기용).
        /// </summary>
        public int BuildTrail(List<int> trail, IReadOnlyList<ActionRecord> extra = null)
        {
            trail.Clear();
            trail.Add(map.StartIndex);
            int mark = -1;
            for (int i = 0; i < records.Count; i++) TrailStep(trail, ref mark, records[i]);
            if (extra != null) for (int i = 0; i < extra.Count; i++) TrailStep(trail, ref mark, extra[i]);
            return mark;
        }

        void TrailStep(List<int> trail, ref int mark, ActionRecord r)
        {
            switch (r.Kind)
            {
                case ActionKind.DaCapo:
                    trail.Clear(); trail.Add(map.StartIndex); mark = -1;
                    break;
                case ActionKind.RepeatStart:
                    mark = trail.Count;
                    break;
                case ActionKind.RepeatReturn:
                    if (mark >= 1 && mark <= trail.Count) trail.RemoveRange(mark, trail.Count - mark);
                    mark = -1;
                    break;
                default:
                    foreach (var c in r.Cells) if (trail.Count == 0 || trail[trail.Count - 1] != c) trail.Add(c);
                    break;
            }
        }

        RejectReason ReasonFor(ActionKind kind)
        {
            if (state.Finished) return RejectReason.Finished;
            if (kind == ActionKind.RepeatReturn) return RejectReason.NotInExcursion;
            ItemKind item;
            bool needsItem = StarRules.ItemOf(kind, out item);
            if (needsItem && state.Count(item) <= 0) return RejectReason.NoItem;
            if (kind == ActionKind.RepeatStart && state.InExcursion) return RejectReason.InExcursion;
            if (!StarRules.HasBudget(map, state)) return RejectReason.NoBudget;
            return needsItem ? RejectReason.NoTarget : RejectReason.Blocked;
        }

        void Reject(RejectReason reason) { Rejected?.Invoke(reason); }

        /// <summary>완주하기. 별이 minStarsToFinish 이상일 때만</summary>
        public bool Finish()
        {
            if (!CanFinish) { Reject(state.Finished ? RejectReason.Finished : RejectReason.CannotFinish); return false; }
            history.Push(new Entry { State = state, Records = records.Count });
            state.Finished = true;
            step.Clear();
            Changed?.Invoke();
            return true;
        }

        /// <summary>마지막 행동 하나를 취소합니다 (완주하기 포함).</summary>
        public bool Undo()
        {
            if (history.Count == 0) return false;
            var e = history.Pop();
            state = e.State;
            records.RemoveRange(e.Records, records.Count - e.Records);
            step.Clear();
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// 체크포인트용 저장본: 상태 전체(위치, 지나온 칸, 얻은 별·아이템, 인벤토리, 쓴 예산, 도돌이표 나들이, 완주 여부) + 경로 기록 + 내부 되돌리기 기록.
        /// 내부 되돌리기 기록은 "도돌이표를 놓은 직후 다시 누르면 취소"에 쓰입니다.
        /// </summary>
        public sealed class Snapshot
        {
            internal StarState State;
            internal ActionRecord[] Records;
            internal Entry[] History;   // 맨 위(최근)부터
            /// <summary>저장할 때의 쓴 예산</summary>
            public int BudgetUsed { get { return State.Used; } }
            public Vector2Int Cell(StarMap map) { return map.CellOf(State.Pos); }
        }

        /// <summary>지금 상태를 저장합니다 (체크포인트)</summary>
        public Snapshot Save()
        {
            return new Snapshot { State = state, Records = records.ToArray(), History = history.ToArray() };
        }

        /// <summary>저장한 뒤로 달라진 것이 없는지 (그 체크포인트 자리에 그대로 있는지)</summary>
        public bool IsAt(Snapshot snapshot)
        {
            return snapshot != null && records.Count == snapshot.Records.Length && state.Equals(snapshot.State);
        }

        /// <summary>저장한 상태로 돌아갑니다 (체크포인트로 돌아가기, R)</summary>
        public void Restore(Snapshot snapshot)
        {
            if (snapshot == null) return;
            state = snapshot.State;
            records.Clear();
            records.AddRange(snapshot.Records);
            history.Clear();
            for (int i = snapshot.History.Length - 1; i >= 0; i--) history.Push(snapshot.History[i]);
            step.Clear();
            Changed?.Invoke();
        }

        /// <summary>처음부터</summary>
        public void Reset()
        {
            state = StarRules.Initial(map);
            history.Clear();
            records.Clear();
            step.Clear();
            Changed?.Invoke();
        }
    }
}
