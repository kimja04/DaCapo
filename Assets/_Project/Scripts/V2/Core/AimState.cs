using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 조준 모드 (docs/prototype-v2.md 3장 조작). 붙임줄·당김음·글리산도를 고른 뒤 도착 칸을 정하는 동안의 상태입니다.
    /// 다카포·도돌이표는 방향이 필요 없으므로 조준 모드에 들어가지 않습니다 (StarController가 바로 발동).
    ///  - 붙임줄·글리산도: 방향키 하나로 확정
    ///  - 당김음: 첫 방향키 = 2칸 갈 방향, 두 번째 방향키 = 옆으로 1칸 (서로 직각). 직각이 아니면 첫 방향을 다시 정함
    ///  - 강조된 칸 클릭으로도 확정
    /// </summary>
    public sealed class AimState
    {
        public ItemKind? Item { get; private set; }
        /// <summary>당김음의 첫 방향 (정했으면)</summary>
        public Direction? KnightFirst { get; private set; }
        /// <summary>도착할 수 있는 칸</summary>
        public readonly List<Vector2Int> Targets = new List<Vector2Int>();
        /// <summary>글리산도가 지나갈 칸 전부 (도착 칸 포함)</summary>
        public readonly List<Vector2Int> Path = new List<Vector2Int>();
        readonly List<Vector2Int> scratch = new List<Vector2Int>();

        public bool Active { get { return Item.HasValue; } }

        public static bool NeedsTarget(ItemKind item) { return item == ItemKind.Tie || item == ItemKind.Syncopation || item == ItemKind.Glissando; }

        /// <summary>조준을 시작합니다. 대상이 하나도 없으면 false (조준 모드에 들어가지 않음)</summary>
        public bool Begin(StarPuzzle puzzle, ItemKind item)
        {
            Cancel();
            if (!NeedsTarget(item) || !puzzle.CanUse(item)) return false;
            Item = item;
            puzzle.GetTargets(item, Targets);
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
            Item = null; KnightFirst = null;
            Targets.Clear(); Path.Clear();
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
            // 당김음
            if (!KnightFirst.HasValue || !StarPuzzle.KnightOffset(KnightFirst.Value, d).HasValue)
            {
                // 첫 방향 (또는 직각이 아닌 방향으로 다시 정함): 그 방향으로 2칸 가는 대상이 있어야 함
                var two = PuzzleState.ToVector(d) * 2;
                bool any = false;
                foreach (var t in Targets)
                {
                    var delta = t - puzzle.Current;
                    if ((two.x != 0 && delta.x == two.x) || (two.y != 0 && delta.y == two.y)) any = true;
                }
                if (!any) { rejected = true; return null; }
                KnightFirst = d;
                return null;
            }
            var target = puzzle.Current + StarPuzzle.KnightOffset(KnightFirst.Value, d).Value;
            if (Targets.Contains(target)) return target;
            rejected = true;
            return null;
        }

        /// <summary>칸 클릭. 강조된 칸이면 그 칸</summary>
        public Vector2Int? OnClick(Vector2Int cell)
        {
            return Item.HasValue && Targets.Contains(cell) ? cell : (Vector2Int?)null;
        }

        /// <summary>안내 문구</summary>
        public string Hint()
        {
            if (!Item.HasValue) return "";
            string name = StarVisuals.ItemName(Item.Value);
            if (Item.Value == ItemKind.Syncopation)
                return KnightFirst.HasValue
                    ? name + ": 옆으로 1칸 갈 방향키 (또는 강조된 칸 클릭)  ·  Esc 취소"
                    : name + ": 2칸 갈 방향키, 이어서 옆으로 1칸 방향키 (또는 강조된 칸 클릭)  ·  Esc 취소";
            return name + ": 방향키 또는 강조된 칸 클릭  ·  Esc 또는 같은 숫자키로 취소";
        }
    }
}
