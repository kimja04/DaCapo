using System;
using System.Collections.Generic;

namespace Dacapo.V2
{
    /// <summary>
    /// 체크포인트 (StarStage.checkpoints, docs/sound-design.md "악기 층 모드").
    /// 퍼즐이 바뀔 때마다 행동 기록이 정답 경로 중 하나의 앞부분과 같고(경로 이탈 0) 걸음 수가 체크포인트의 걸음과 같으면 발동합니다.
    /// 발동하면 퍼즐 상태를 통째로 저장하고 Reached를 알립니다. 체크포인트마다 한 번만 발동합니다 (처음부터 하면 다시).
    /// R(StarController)은 마지막으로 도달한 체크포인트의 저장본으로 돌아갑니다. 모든 음악 모드에서 씁니다.
    /// </summary>
    public sealed class CheckpointTracker
    {
        readonly StarPuzzle puzzle;
        readonly AnswerRoute route;
        readonly List<StageCheckpoint> list = new List<StageCheckpoint>();
        StarPuzzle.Snapshot saved;
        bool restoring;

        /// <summary>체크포인트에 도달했을 때 (번호 0부터, 그 체크포인트)</summary>
        public event Action<int, StageCheckpoint> Reached;

        /// <summary>마지막으로 도달한 체크포인트 번호 (0부터, 없으면 -1)</summary>
        public int ReachedIndex { get; private set; } = -1;
        public int Count { get { return list.Count; } }
        /// <summary>돌아갈 체크포인트가 있는지</summary>
        public bool HasSaved { get { return saved != null; } }
        /// <summary>마지막 체크포인트의 저장본 (없으면 null)</summary>
        public StarPuzzle.Snapshot Saved { get { return saved; } }

        public CheckpointTracker(StarPuzzle puzzle, StarStage stage)
        {
            this.puzzle = puzzle;
            route = AnswerRoute.ForStage(stage);
            if (stage != null && stage.checkpoints != null)
                foreach (var cp in stage.checkpoints) if (cp != null) list.Add(cp);
            puzzle.Changed += Check;
        }

        public void Detach() { puzzle.Changed -= Check; }

        void Check()
        {
            if (restoring || list.Count == 0 || route.IsEmpty) return;
            // 완주한 상태는 저장하지 않는다 (R이 결과 화면으로 돌아가지 않게)
            if (puzzle.IsFinished) return;
            var records = puzzle.Records;
            int steps = AnswerRoute.StepCount(records);
            if (route.OffSteps(records, puzzle.Map, null) != 0) return;
            for (int i = ReachedIndex + 1; i < list.Count; i++)
            {
                if (list[i].step != steps) continue;
                ReachedIndex = i;
                saved = puzzle.Save();
                Reached?.Invoke(i, list[i]);
                return;
            }
        }

        /// <summary>마지막 체크포인트로 돌아갑니다. 저장본이 없으면 false (부르는 쪽이 처음부터)</summary>
        public bool RestoreLast()
        {
            if (saved == null) return false;
            restoring = true;
            try { puzzle.Restore(saved); }
            finally { restoring = false; }
            return true;
        }

        /// <summary>처음부터: 도달 기록을 지웁니다</summary>
        public void Clear()
        {
            saved = null;
            ReachedIndex = -1;
        }

        public string StatusText()
        {
            if (list.Count == 0) return "";
            return "  ·  체크포인트 " + (ReachedIndex + 1) + "/" + list.Count;
        }
    }
}
