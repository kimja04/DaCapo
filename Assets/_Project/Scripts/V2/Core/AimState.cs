using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 조준 모드 (docs/prototype-v2.md 3장 조작). 붙임줄·당김음·글리산도를 고른 뒤 도착 칸을 정하는 동안의 상태입니다.
    /// 다카포·도돌이표는 방향이 필요 없으므로 조준 모드에 들어가지 않습니다 (StarController가 바로 발동).
    ///  - 붙임줄·글리산도: 방향키 하나로 확정
    ///  - 당김음: 방향키 세 번으로 한 칸씩 경로를 정함. 끝점은 나이트 이동 후보 중 하나
    ///  - 강조된 칸 클릭으로도 확정
    /// </summary>
    public sealed class AimState
    {
        public ItemKind? Item { get; private set; }
        /// <summary>도착할 수 있는 칸</summary>
        public readonly List<Vector2Int> Targets = new List<Vector2Int>();
        /// <summary>글리산도 경로 또는 당김음에서 입력한 칸을 순서대로 저장</summary>
        public readonly List<Vector2Int> Path = new List<Vector2Int>();
        public const int SyncopationSteps = 3;
        Vector2Int syncopationOrigin;
        readonly List<Vector2Int> knightTargets = new List<Vector2Int>();
        readonly List<Vector2Int> scratch = new List<Vector2Int>();

        public bool Active { get { return Item.HasValue; } }
        public IReadOnlyList<Vector2Int> VisibleTargets => Item == ItemKind.Syncopation ? knightTargets : Targets;

        public static bool NeedsTarget(ItemKind item) { return item == ItemKind.Tie || item == ItemKind.Syncopation || item == ItemKind.Glissando; }

        /// <summary>조준을 시작합니다. 대상이 하나도 없으면 false (조준 모드에 들어가지 않음)</summary>
        public bool Begin(StarPuzzle puzzle, ItemKind item)
        {
            Cancel();
            if (!NeedsTarget(item) || !puzzle.CanUse(item)) return false;
            Item = item;
            puzzle.GetTargets(item, Targets);
            if (item == ItemKind.Syncopation)
            {
                syncopationOrigin = puzzle.Current;
                knightTargets.AddRange(Targets);
            }
            if (item == ItemKind.Glissando)
                foreach (var t in Targets)
                {
                    puzzle.GetGlidePath(t, scratch);
                    Path.AddRange(scratch);
                }
            return Targets.Count > 0;
        }

        public void Cancel()
        {
            Item = null;
            Targets.Clear(); Path.Clear(); knightTargets.Clear();
        }

        /// <summary>
        /// 방향키 입력. 확정되면 도착 칸, 아직이면 null.
        /// rejected = 그 방향으로는 갈 수 없음 (약한 효과음용)
        /// </summary>
        public Vector2Int? OnDirection(StarPuzzle puzzle, Direction d, out bool rejected)
        {
            rejected = false;
            if (!Item.HasValue) return null;
            var item = Item.Value;
            if (item == ItemKind.Tie || item == ItemKind.Glissando)
            {
                var t = puzzle.TargetInDirection(item, d);
                rejected = !t.HasValue;
                return t;
            }
            if (Path.Count >= SyncopationSteps) return null;
            var next = SyncopationCursor + PuzzleState.ToVector(d);
            int remaining = SyncopationSteps - 1 - Path.Count;
            scratch.Clear();
            foreach (var target in knightTargets)
            {
                var delta = target - next;
                if (Mathf.Abs(delta.x) + Mathf.Abs(delta.y) == remaining) scratch.Add(target);
            }
            if (scratch.Count == 0) { rejected = true; return null; }
            knightTargets.Clear();
            knightTargets.AddRange(scratch);
            Path.Add(next);
            return remaining == 0 ? next : (Vector2Int?)null;
        }

        Vector2Int SyncopationCursor => Path.Count == 0 ? syncopationOrigin : Path[Path.Count - 1];

        /// <summary>칸 클릭. 강조된 칸이면 그 칸</summary>
        public Vector2Int? OnClick(Vector2Int cell)
        {
            var targets = Item == ItemKind.Syncopation ? knightTargets : Targets;
            if (!Item.HasValue || !targets.Contains(cell)) return null;
            if (Item == ItemKind.Syncopation)
            {
                var cursor = SyncopationCursor;
                // 클릭은 이미 입력한 구간을 유지하고 남은 칸만 채운다.
                while (cursor != cell)
                {
                    var delta = cell - cursor;
                    if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.y))
                        cursor.x += System.Math.Sign(delta.x);
                    else
                        cursor.y += System.Math.Sign(delta.y);
                    Path.Add(cursor);
                }
            }
            return cell;
        }

        /// <summary>안내 문구</summary>
        public string Hint()
        {
            if (!Item.HasValue) return "";
            string name = StarVisuals.ItemName(Item.Value);
            if (Item.Value == ItemKind.Syncopation)
                return name + " " + Path.Count + "/" + SyncopationSteps +
                    "  ·  방향키로 한 칸씩 또는 강조된 칸 클릭  ·  Esc 취소";
            return name + ": 방향키 또는 강조된 칸 클릭  ·  Esc 또는 같은 숫자키로 취소";
        }
    }
}
