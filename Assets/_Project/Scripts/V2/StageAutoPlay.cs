#if UNITY_EDITOR
using UnityEngine;

namespace Dacapo.V2
{
    /// <summary>
    /// 개발용 (편집기에서만): 게임 화면이 뜨면 솔버로 찾은 풀이를 한 행동씩 두어 완주까지 가고,
    /// 정해 둔 시간 뒤 완료 화면에서 목차로 돌아간다. 완료 화면·워프 연출을 캡처로 확인할 때 쓴다.
    /// SessionState "Dacapo.AutoPlayStage" 를 켜 두면 재생 시작 때 스스로 생긴다.
    /// </summary>
    public sealed class StageAutoPlay : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (!UnityEditor.SessionState.GetBool("Dacapo.AutoPlayStage", false)) return;
            UnityEditor.SessionState.SetBool("Dacapo.AutoPlayStage", false);
            var go = new GameObject("StageAutoPlay");
            DontDestroyOnLoad(go);
            var a = go.AddComponent<StageAutoPlay>();
            a.leaveAfter = UnityEditor.SessionState.GetFloat("Dacapo.AutoPlayLeaveAfter", -1f);
        }

        float leaveAfter = -1f;
        StarController seen;
        StarSolution plan;
        int next;
        float wait, finishedAt = -1f;
        bool done;

        void Update()
        {
            var c = StarController.Current;
            if (done || c == null || c.Puzzle == null) return;
            if (c != seen) { seen = c; plan = null; next = 0; wait = 1.2f; }
            var p = c.Puzzle;
            if (p.IsFinished)
            {
                if (finishedAt < 0f) { finishedAt = Time.time; Debug.Log("[AutoPlay] 완주됨 (행동 " + next + "/" + (plan != null ? plan.Actions.Count : 0) + ")"); }
                if (leaveAfter > 0f && Time.time - finishedAt > leaveAfter)
                {
                    var view = FindAnyObjectByType<StageCompleteView>();
                    if (view != null) view.Leave();
                    done = true;
                }
                return;
            }
            wait -= Time.deltaTime;
            if (wait > 0f) return;
            if (plan == null)
            {
                var solver = new StarSolver(p.Map, new SolverOptions { secondsPerQuery = 8.0 });
                var r = solver.MinMoves(p.Map.StarMask, p.Map.Budget, false, "autoplay");
                if (!r.Found || r.Solutions.Count == 0) { Debug.LogWarning("[AutoPlay] 풀이를 못 찾았습니다"); done = true; return; }
                plan = r.Solutions[0];
                Debug.Log("[AutoPlay] 행동 " + plan.Actions.Count + "개");
            }
            if (next < plan.Actions.Count) { p.TryAction(plan.Actions[next++]); wait = 0.3f; }
            else if (!p.IsFinished) p.Finish();
        }
    }
}
#endif
