using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Dacapo.Rules.EditorTools
{
    /// <summary>
    /// Dacapo > Rules > Validate Rules : 규칙 엔진이 설계 때 쓴 C++ 탐색기와 같은 결과를 내는지 확인합니다.
    ///  1) 스테이지마다 저장된 최단 풀이를 걸어서 마지막 수에서만 클리어되는지
    ///  2) 풀이의 모든 수에서 판 상태가 C++ 탐색기의 기록(Editor/Reference/dN.txt)과 완전히 같은지
    ///  3) 클리어 가능한 최단 수를 C# 쪽에서 다시 찾아 풀이 길이와 같은지 (스테이지 2는 상태가 너무 많아 건너뜀)
    /// 배치 실행: Unity -batchmode -quit -projectPath . -executeMethod Dacapo.Rules.EditorTools.RulesChecks.Run
    /// </summary>
    public static class RulesChecks
    {
        const string RefDir = "Assets/_Rules/Scripts/Editor/Reference/";
        const string OutFile = "Library/RulesChecks.txt";

        [MenuItem("Dacapo/Rules/Validate Rules")]
        public static void Run()
        {
            var log = new StringBuilder();
            int fail = 0;
            for (int i = 0; i < RuleStages.All.Length; i++)
                fail += CheckStage(i, log);
            log.AppendLine(fail == 0 ? "ALL OK" : "FAILED " + fail);
            File.WriteAllText(OutFile, log.ToString());
            Debug.Log("[Rules 검사]\n" + log);
            if (Application.isBatchMode) EditorApplication.Exit(fail == 0 ? 0 : 1);
        }

        static int CheckStage(int index, StringBuilder log)
        {
            int fail = 0;
            var stage = RuleStages.All[index];
            string name = "스테이지 " + (index + 1) + " " + stage.Title;
            var world = new RuleWorld();
            world.Load(stage.Layout);

            // 1) 풀이 걷기
            var refs = ReadReference(index + 1);
            bool wonEarly = false, wonAtEnd = false, mismatch = false;
            for (int k = 0; k < stage.Solution.Length; k++)
            {
                Dir d; RuleWorld.TryDir(stage.Solution[k], out d);
                var r = world.Move(d);
                if (r.Outcome == MoveOutcome.Blocked) { log.AppendLine(name + ": 풀이 " + (k + 1) + "번째 수가 막힘"); fail++; break; }
                if (r.Won && k < stage.Solution.Length - 1) wonEarly = true;
                if (r.Won && k == stage.Solution.Length - 1) wonAtEnd = true;
                if (refs != null && k < refs.Count && Normalize(world.Dump()) != refs[k])
                {
                    if (!mismatch) log.AppendLine(name + ": C++ 탐색기와 " + (k + 1) + "번째 수의 상태가 다름\n  C#  " + Normalize(world.Dump()) + "\n  C++ " + refs[k]);
                    mismatch = true;
                }
            }
            if (wonEarly) { log.AppendLine(name + ": 풀이 중간에 클리어됨"); fail++; }
            if (!wonAtEnd) { log.AppendLine(name + ": 풀이 끝에서 클리어되지 않음"); fail++; }
            if (mismatch) fail++;
            if (refs == null) log.AppendLine(name + ": 탐색기 기록 없음 (상태 비교 생략)");
            else if (refs.Count != stage.Solution.Length) { log.AppendLine(name + ": 탐색기 기록 수 " + refs.Count + " != 풀이 길이 " + stage.Solution.Length); fail++; }

            // 2) 되돌리기가 상태를 정확히 돌리는지
            string endState = world.Dump();
            for (int k = 0; k < stage.Solution.Length; k++) world.Undo();
            world.Reset();
            world.Load(stage.Layout);
            string startState = world.Dump();
            for (int k = 0; k < stage.Solution.Length; k++) { Dir d; RuleWorld.TryDir(stage.Solution[k], out d); world.Move(d); }
            if (world.Dump() != endState) { log.AppendLine(name + ": 같은 풀이를 두 번 걸었는데 결과가 다름"); fail++; }
            for (int k = 0; k < stage.Solution.Length; k++) world.Undo();
            if (world.Dump() != startState) { log.AppendLine(name + ": 되돌리기가 처음 상태로 돌려놓지 못함"); fail++; }

            // 3) 최단 수 다시 찾기
            if (index != 1)
            {
                int best = Shortest(stage.Layout, 600000);
                if (best != stage.Solution.Length) { log.AppendLine(name + ": 최단 수 " + best + " != 풀이 " + stage.Solution.Length); fail++; }
                else log.AppendLine(name + ": 최단 " + best + "수 확인");
            }
            else log.AppendLine(name + ": 최단 수 탐색 생략 (상태 수가 많음), 풀이 " + stage.Solution.Length + "수");
            if (fail == 0) log.AppendLine(name + ": OK");
            return fail;
        }

        static string Normalize(string dump)
        {
            var parts = new List<string>(dump.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries));
            parts.Sort(StringComparer.Ordinal);
            return string.Join(";", parts.ToArray());
        }

        static List<string> ReadReference(int stageNumber)
        {
            string path = RefDir + "d" + stageNumber + ".txt";
            if (!File.Exists(path)) return null;
            var list = new List<string>();
            foreach (var line in File.ReadAllLines(path))
                if (line.StartsWith("#")) list.Add(Normalize(line.Substring(1).Trim()));
            return list;
        }

        static int Shortest(string layout, int limit)
        {
            var world = new RuleWorld();
            world.Load(layout);
            var seen = new HashSet<string>();
            var frontier = new List<string> { world.Dump() };
            seen.Add(frontier[0]);
            for (int depth = 1; frontier.Count > 0 && seen.Count < limit; depth++)
            {
                var next = new List<string>();
                foreach (var state in frontier)
                    for (int d = 0; d < 4; d++)
                    {
                        world.Restore(state);
                        var r = world.Move((Dir)d);
                        if (r.Outcome == MoveOutcome.Blocked) continue;
                        if (r.Won) return depth;
                        string s = world.Dump();
                        if (seen.Add(s)) next.Add(s);
                    }
                frontier = next;
            }
            return -1;
        }
    }
}
