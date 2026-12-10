using System.Collections.Generic;
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 정답 경로 (StarStage.answerRoute)와 플레이어의 행동 기록을 비교합니다 (docs/sound-design.md "경로 이탈 효과").
    ///
    /// 경로 글: 공백으로 나눈 걸음. 화살표(← → ↑ ↓) 앞에 아이템 이름을 붙이면 그 아이템을 쓴 걸음입니다.
    ///   이동 "←", 붙임줄 "붙임↓", 글리산도 "글리←", 당김음 "당김←↓↓", 다카포 "다카포", 도돌이표 놓기 "도돌이", 조기 복귀 "복귀"
    /// 비교: 자동 복귀를 뺀 행동을 순서대로 걸음 하나로 봅니다 (행동 종류 + 방향).
    ///   기록이 정답의 앞부분과 같으면 경로 위(0), 다르면 처음 달라진 걸음부터 센 걸음 수.
    ///   되돌리기로 정답의 앞부분에 돌아오면 다시 0입니다.
    /// </summary>
    public sealed class AnswerRoute
    {
        public struct Step
        {
            public ActionKind Kind;
            public Vector2Int Offset;
            public bool ExactOffset;

            // 화살표 하나로 저장한 기존 경로는 방향만 비교합니다. 여러 개면 도착 칸까지 비교합니다.
            public bool Matches(Step actual)
            {
                if (Kind != actual.Kind) return false;
                if (ExactOffset) return Offset == actual.Offset;
                return Offset.x == System.Math.Sign(actual.Offset.x) &&
                       Offset.y == System.Math.Sign(actual.Offset.y);
            }
        }

        readonly List<Step> steps = new List<Step>();
        readonly List<Step> buffer = new List<Step>();

        public int Count { get { return steps.Count; } }
        public bool IsEmpty { get { return steps.Count == 0; } }
        /// <summary>읽지 못한 글자가 있으면 그 설명 (없으면 null)</summary>
        public string Problem { get; private set; }

        public static AnswerRoute Parse(string text)
        {
            var route = new AnswerRoute();
            if (string.IsNullOrWhiteSpace(text)) return route;
            foreach (var raw in text.Split(new[] { ' ', '\t', '\n', '\r', ',' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                Step step;
                if (TryParseToken(raw, out step)) route.steps.Add(step);
                else route.Problem = (route.Problem == null ? "읽지 못한 걸음: " : route.Problem + ", ") + raw;
            }
            return route;
        }

        static bool TryParseToken(string token, out Step step)
        {
            step = new Step();
            int end = token.Length;
            while (end > 0 && TryArrow(token[end - 1], out var dir))
            {
                step.Offset += dir;
                end--;
            }
            int arrows = token.Length - end;
            bool hasDir = arrows > 0;
            step.ExactOffset = arrows > 1;
            string word = token.Substring(0, end);
            switch (word)
            {
                case "": step.Kind = ActionKind.Move; return arrows == 1;
                case "붙임": case "붙임줄": step.Kind = ActionKind.Tie; return hasDir;
                case "글리": case "글리산도": step.Kind = ActionKind.Glissando; return hasDir;
                case "당김": case "당김음": step.Kind = ActionKind.Syncopation; return hasDir;
                case "다카포": step.Kind = ActionKind.DaCapo; return true;
                case "도돌이": case "도돌이표": step.Kind = ActionKind.RepeatStart; return true;
                case "복귀": step.Kind = ActionKind.RepeatReturn; return true;
            }
            return false;
        }

        static bool TryArrow(char c, out Vector2Int dir)
        {
            switch (c)
            {
                case '←': dir = new Vector2Int(-1, 0); return true;
                case '→': dir = new Vector2Int(1, 0); return true;
                case '↑': dir = new Vector2Int(0, -1); return true;
                case '↓': dir = new Vector2Int(0, 1); return true;
            }
            dir = Vector2Int.zero;
            return false;
        }

        /// <summary>from 칸에서 to 칸으로 간 행동의 실제 이동량</summary>
        public static Step StepOf(ActionKind kind, Vector2Int from, Vector2Int to)
        {
            var d = to - from;
            bool directional = kind == ActionKind.Move || kind == ActionKind.Tie || kind == ActionKind.Glissando || kind == ActionKind.Syncopation;
            return new Step { Kind = kind, Offset = directional ? d : Vector2Int.zero };
        }

        /// <summary>이동 연출 중인 아이템의 걸음 (기록이 생기기 전에 조각을 미리 요청할 때)</summary>
        public static Step StepOfItem(ItemKind item, Vector2Int from, Vector2Int to)
        {
            ActionKind kind;
            switch (item)
            {
                case ItemKind.Tie: kind = ActionKind.Tie; break;
                case ItemKind.Glissando: kind = ActionKind.Glissando; break;
                case ItemKind.Syncopation: kind = ActionKind.Syncopation; break;
                case ItemKind.DaCapo: kind = ActionKind.DaCapo; break;
                default: kind = ActionKind.RepeatReturn; break;   // 연출이 있는 도돌이표 = 조기 복귀
            }
            return StepOf(kind, from, to);
        }

        /// <summary>
        /// 벗어난 걸음 수. 기록(자동 복귀 제외) + pending(진행 중인 연출, 없으면 null)이 정답의 앞부분과 같으면 0,
        /// 다르면 처음 달라진 걸음부터 마지막 걸음까지의 수. 경로가 비어 있으면 늘 0.
        /// </summary>
        public int OffSteps(IReadOnlyList<ActionRecord> records, StarMap map, Step? pending)
        {
            if (IsEmpty) return 0;
            buffer.Clear();
            if (records != null)
                foreach (var r in records)
                    if (!r.Auto) buffer.Add(StepOf(r.Kind, map.CellOf(r.From), map.CellOf(r.Cell)));
            if (pending.HasValue) buffer.Add(pending.Value);
            int same = 0;
            while (same < buffer.Count && same < steps.Count && steps[same].Matches(buffer[same])) same++;
            return buffer.Count - same;
        }
    }
}
