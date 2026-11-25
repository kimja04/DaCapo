using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 조준 모드 (docs/prototype-v2.md 3장 조작). 붙임줄·당김음·글리산도를 고른 뒤 도착 칸을 정하는 동안의 상태입니다.
    /// 다카포·도돌이표는 방향이 필요 없으므로 조준 모드에 들어가지 않습니다 (StarController가 바로 발동).
    ///  - 조준을 시작하면 도착 후보 중 하나가 이미 골라져 있다 (진하게), 나머지 후보는 연하게 보인다
    ///  - 방향키: 그 방향에 있는 후보로 선택을 옮긴다
    ///  - 같은 숫자키를 한 번 더 누르면 고른 칸으로 사용, Esc로 취소
    ///  - 후보 칸을 클릭하면 바로 사용 (마우스 보조)
    /// </summary>
    public sealed class AimState
    {
        public ItemKind? Item { get; private set; }
        /// <summary>도착할 수 있는 칸 (후보)</summary>
        public readonly List<Vector2Int> Targets = new List<Vector2Int>();
        /// <summary>글리산도에서 고른 도착 칸까지 지나가는 경로 (강조용). 다른 아이템은 비어 있음</summary>
        public readonly List<Vector2Int> Path = new List<Vector2Int>();
        Vector2Int current;
        Vector2Int? chosen;
        readonly List<Vector2Int> scratch = new List<Vector2Int>();

        public bool Active { get { return Item.HasValue; } }
        /// <summary>지금 사용하면 가는 도착 칸. 조준 중에는 항상 있음</summary>
        public Vector2Int? Selected { get { return chosen; } }
        public IReadOnlyList<Vector2Int> VisibleTargets => Targets;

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
            chosen = Targets[0];
            ShowGlidePath(puzzle);
            return true;
        }

        public void Cancel()
        {
            Item = null; chosen = null;
            Targets.Clear(); Path.Clear();
        }

        // 글리산도: 고른 도착 칸까지 지나가는 경로를 강조한다
        void ShowGlidePath(StarPuzzle puzzle)
        {
            Path.Clear();
            if (Item != ItemKind.Glissando || !chosen.HasValue) return;
            puzzle.GetGlidePath(chosen.Value, scratch);
            Path.AddRange(scratch);
        }

        /// <summary>
        /// 방향키 입력. 그 방향에 있는 후보로 선택을 옮긴다 (사용은 하지 않음).
        /// false = 그 방향에는 옮길 후보가 없음 (약한 효과음용)
        /// </summary>
        public bool OnDirection(StarPuzzle puzzle, Direction d)
        {
            if (!Item.HasValue || !chosen.HasValue) return false;
            var item = Item.Value;
            Vector2Int? next = item == ItemKind.Syncopation
                ? NearestInDirection(chosen.Value, PuzzleState.ToVector(d))
                : puzzle.TargetInDirection(item, d);
            if (!next.HasValue) return false;
            chosen = next;
            ShowGlidePath(puzzle);
            return true;
        }

        // 후보가 여럿(최대 8곳)인 당김음: 고른 칸에서 dir 쪽에 있는 후보 중 가장 가까운 것.
        // 정면에 가까운 후보(옆으로 벌어진 정도가 앞으로 간 거리 이하)를 먼저 보고, 없으면 그 쪽에 있는 아무 후보나 본다.
        Vector2Int? NearestInDirection(Vector2Int from, Vector2Int dir)
        {
            Vector2Int? best = null; float bestScore = float.MaxValue;
            for (int pass = 0; pass < 2 && !best.HasValue; pass++)
                foreach (var t in Targets)
                {
                    var delta = t - from;
                    int along = delta.x * dir.x + delta.y * dir.y;
                    int sideways = Mathf.Abs(delta.x * dir.y - delta.y * dir.x);
                    if (along <= 0 || (pass == 0 && sideways > along)) continue;
                    float score = along * along + sideways * sideways;
                    if (score < bestScore) { bestScore = score; best = t; }
                }
            return best;
        }

        /// <summary>칸 클릭. 후보 칸이면 그 칸 (바로 사용)</summary>
        public Vector2Int? OnClick(Vector2Int cell)
        {
            if (!Item.HasValue || !Targets.Contains(cell)) return null;
            return cell;
        }

        /// <summary>안내 문구</summary>
        public string Hint()
        {
            if (!Item.HasValue) return "";
            return StarVisuals.ItemName(Item.Value) + ": 방향키로 도착 칸 고르기  ·  " + ((int)Item.Value + 1) + " 한 번 더 누르면 사용  ·  Esc 취소";
        }
    }
}
