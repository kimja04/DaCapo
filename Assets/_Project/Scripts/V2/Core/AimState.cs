using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 조준 모드 (docs/prototype-v2.md 3장 조작). 붙임줄·당김음·글리산도를 고른 뒤 도착 칸을 정하는 동안의 상태입니다.
    /// 다카포·도돌이표는 방향이 필요 없으므로 조준 모드에 들어가지 않습니다 (StarController가 바로 발동).
    ///  - 붙임줄·글리산도: 방향 하나로 착지점을 확정한다. 강조된 칸은 Enter나 같은 숫자키로도 확정할 수 있다.
    ///  - 당김음: 방향을 세 번 입력해 착지점을 확정한다. Esc는 조준을 취소한다.
    ///  - 후보 칸을 클릭하면 바로 사용 (마우스 보조)
    /// </summary>
    public sealed class AimState
    {
        public ItemKind? Item { get; private set; }
        /// <summary>도착할 수 있는 칸 (후보)</summary>
        public readonly List<Vector2Int> Targets = new List<Vector2Int>();
        /// <summary>글리산도 경로 또는 당김음 방향 입력으로 정한 칸 (강조용)</summary>
        public readonly List<Vector2Int> Path = new List<Vector2Int>();
        Vector2Int current;
        Vector2Int? chosen;
        readonly List<Vector2Int> scratch = new List<Vector2Int>();
        readonly List<Vector2Int> syncTargets = new List<Vector2Int>();
        const int SyncSteps = 3;

        public bool Active { get { return Item.HasValue; } }
        /// <summary>선택된 도착 칸. 당김음은 방향 입력을 끝내면 정해진다.</summary>
        public Vector2Int? Selected { get { return chosen; } }
        public IReadOnlyList<Vector2Int> VisibleTargets => Item == ItemKind.Syncopation ? syncTargets : Targets;

        public static bool NeedsTarget(ItemKind item) { return item == ItemKind.Tie || item == ItemKind.Syncopation || item == ItemKind.Glissando; }

        /// <summary>조준을 시작합니다. 대상이 하나도 없으면 false (조준 모드에 들어가지 않음)</summary>
        public bool Begin(StarPuzzle puzzle, ItemKind item)
        {
            Cancel();
            if (!NeedsTarget(item) || !puzzle.CanUse(item)) return false;
            puzzle.GetTargets(item, Targets);
            if (Targets.Count == 0) { Cancel(); return false; }
            Item = item;
            current = puzzle.Current;
            if (item == ItemKind.Syncopation) syncTargets.AddRange(Targets);
            else chosen = Targets[0];
            ShowGlidePath(puzzle);
            return true;
        }

        public void Cancel()
        {
            Item = null; chosen = null;
            Targets.Clear(); Path.Clear(); syncTargets.Clear();
        }

        // 글리산도: 고른 도착 칸까지 지나가는 경로를 강조한다
        void ShowGlidePath(StarPuzzle puzzle)
        {
            Path.Clear();
            if (Item != ItemKind.Glissando || !chosen.HasValue) return;
            puzzle.GetGlidePath(chosen.Value, scratch);
            Path.AddRange(scratch);
        }

        /// <summary>유효한 방향을 기록한다. 착지점이 정해지면 Selected로 확인할 수 있다.</summary>
        public bool OnDirection(StarPuzzle puzzle, Direction direction)
        {
            if (!Item.HasValue) return false;
            if (Item == ItemKind.Syncopation)
            {
                if (Path.Count == SyncSteps) return false;
                var from = Path.Count == 0 ? current : Path[Path.Count - 1];
                var next = from + direction.ToVector();
                int remaining = SyncSteps - Path.Count - 1;
                bool Reaches(Vector2Int target) => Mathf.Abs(target.x - next.x) + Mathf.Abs(target.y - next.y) == remaining;
                if (!syncTargets.Exists(Reaches)) return false;

                Path.Add(next);
                syncTargets.RemoveAll(target => !Reaches(target));
                if (remaining == 0) chosen = next;
                return true;
            }

            var targetInDirection = puzzle.TargetInDirection(Item.Value, direction);
            if (!targetInDirection.HasValue) return false;
            chosen = targetInDirection;
            ShowGlidePath(puzzle);
            return true;
        }

        /// <summary>칸 클릭. 후보 칸이면 그 칸 (바로 사용)</summary>
        public Vector2Int? OnClick(Vector2Int cell)
        {
            if (!Item.HasValue || !(Item == ItemKind.Syncopation ? syncTargets : Targets).Contains(cell)) return null;
            return cell;
        }

        /// <summary>안내 문구</summary>
        public string Hint()
        {
            if (!Item.HasValue) return "";
            return Item == ItemKind.Syncopation
                ? $"당김음: 방향키로 이동 경로 입력 ({Path.Count}/{SyncSteps})  ·  Esc 취소"
                : StarVisuals.ItemName(Item.Value) + ": 방향키로 사용  ·  Esc 취소";
        }
    }
}
