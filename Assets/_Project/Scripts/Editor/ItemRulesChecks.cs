using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>Dacapo > Validate Item Rules로 실제 Unity 엔진에서 회귀 검사를 실행합니다.</summary>
    public static class ItemRulesChecks
    {
        [Serializable] class Report { public string utc; public int passed; public string[] results; }
        static readonly List<string> results = new List<string>();

        [MenuItem("Dacapo/Validate Item Rules")]
        public static void Run()
        {
            results.Clear();
            Check("삭제된 음높이 아이템은 바닥·획득 효과 없음", PitchAndUndo);
            Check("음높이 획득/미획득과 무관한 1/2/3성 판정", PitchDoesNotAffectScore);
            Check("첫 도돌이표 복귀 + 음악 위치 + 방문 기록 + 재발동 방지", TeleportAndUndo);
            Check("도돌이표 반대 순서와 연속 쌍", ReverseAndMultiplePairs);
            Check("쉼표/정확 도착/별점 회귀", RestAndScore);
            Check("Stage01 실제 경로 17박/모든 아이템/3성", StageSolution);
            Check("원곡 -0.1/-0.2/-0.5/-1/-6반음의 실제 주파수 및 길이 보존", AudioPitch);
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = results.FindAll(s => s.StartsWith("PASS")).Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoItemChecks.json", JsonUtility.ToJson(report, true));
            if (report.passed == results.Count) Debug.Log("DACAPO_ITEM_CHECKS: " + report.passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_ITEM_CHECKS FAILED\n" + string.Join("\n", results));
        }
        static void Check(string name, Action action)
        {
            try { action(); results.Add("PASS " + name); }
            catch (Exception e) { results.Add("FAIL " + name + ": " + e.Message); }
        }
        static void Require(bool condition, string message) { if (!condition) throw new Exception(message); }
        static StageData Stage(string layout, int beats = 20)
        {
            var stage = ScriptableObject.CreateInstance<StageData>(); stage.layout = layout; stage.totalBeats = beats; return stage;
        }
        static void Walk(PuzzleState s, params Direction[] directions)
        {
            foreach (var d in directions) Require(s.TryMove(d) == MoveResult.Moved, "이동 거절: " + d + " at " + s.Current);
        }
        static void PitchAndUndo()
        {
            var stage = Stage("S^^.G");
            try
            {
                var s = new PuzzleState(stage);
                Walk(s, Direction.Right); Require(s.PitchSemitones == 0 && s.Beats[0].PitchSemitones == 0&&stage.GetKind(1,0)==TileKind.Floor, "삭제 아이템 바닥 처리");
                Walk(s, Direction.Right); Require(s.PitchSemitones == 0 && s.ItemsUsed == 0 && s.ItemsTotal == 0, "삭제 아이템 수집/효과 없음");
                s.Undo(); Require(s.PitchSemitones == 0 && s.ItemsUsed == 0, "되돌리기/점수 제외");
                Walk(s, Direction.Right, Direction.Right); Require(s.Beats[2].PitchSemitones == 0, "일반 칸에서도 유지");
                s.Reset(); Require(s.PitchSemitones == 0 && s.ItemsUsed == 0 && s.BeatsUsed == 0, "초기화");
                stage.pitchUpSemitones = 12; Walk(s, Direction.Right, Direction.Right);
                Require(s.PitchSemitones == 0, "기존 설정으로 상승 아이템이 재활성화됨");
            }
            finally { UnityEngine.Object.DestroyImmediate(stage); }
        }
        static void PitchDoesNotAffectScore()
        {
            // 같은 경로에서 ^ 유무만 바꾸어 클리어, 이동 비용, 모든 별점 등급을 비교합니다.
            var layouts = new[] { "S^G\n...", "S^G\nr..", "S^rG\nr...", "S^rG\n.^..", "S.G\n.^." };
            var budgets = new[] { 2, 2, 4, 4, 2 };
            var stars = new[] { 3, 1, 2, 3, 3 };
            for (int i = 0; i < layouts.Length; i++)
            {
                var stage = Stage(layouts[i], budgets[i]);
                var baseline = Stage(layouts[i].Replace('^', '.'), budgets[i]);
                try
                {
                    var actual = new PuzzleState(stage); var plain = new PuzzleState(baseline);
                    for (int step = 1; step < stage.Width; step++)
                    { Walk(actual, Direction.Right); Walk(plain, Direction.Right); }
                    Require(actual.Status == Outcome.Success && plain.Status == Outcome.Success, "클리어 조건 유지");
                    Require(actual.Stars == stars[i] && actual.Stars == plain.Stars, "별점 불변: 사례 " + i);
                    Require(actual.ItemsUsed == plain.ItemsUsed && actual.ItemsTotal == plain.ItemsTotal, "분자/분모에서 모두 제외");
                    Require(actual.BeatsUsed == plain.BeatsUsed, "이동 비용 불변");
                    Require(actual.PitchSemitones == 0, "삭제된 상승 아이템 효과 잔류");
                }
                finally { UnityEngine.Object.DestroyImmediate(stage); UnityEngine.Object.DestroyImmediate(baseline); }
            }
        }
        static void TeleportAndUndo()
        {
            var stage = Stage("S[.]..G\n.......");
            try
            {
                var s = new PuzzleState(stage);
                Walk(s, Direction.Right); Require(s.HasRepeatMarker && s.RepeatMarker == new Vector2Int(1, 0), "마킹");
                Walk(s, Direction.Right, Direction.Right);
                Require(s.Current == new Vector2Int(1, 0) && s.BeatsUsed == 3 && !s.HasRepeatMarker, "두 번째 획득 즉시 0박 복귀");
                Require(s.Beats[2].IsTeleport && s.Beats[2].EntryCell == new Vector2Int(3, 0), "입구/출구 기록");
                Require(s.Beats[2].Slice == s.Beats[0].Slice, "음악 시작점 복귀");
                Require(!s.IsVisited(new Vector2Int(2,0)) && !s.IsVisited(new Vector2Int(3,0)), "중간 길과 두 번째 기호 칸 해제");
                Require(s.ItemsUsed == 2, "한 쌍 점수");
                s.Undo(); Require(s.Current == new Vector2Int(2, 0) && s.HasRepeatMarker && s.ItemsUsed == 1, "발동 전 복원");
                Walk(s, Direction.Right); Require(s.Current == new Vector2Int(1, 0), "재시도");
                Require(s.CheckMove(Direction.Right) == MoveResult.Moved, "두 번째 기호 칸 방향이 막힘");
                Walk(s, Direction.Right, Direction.Right);
                Require(s.Current == new Vector2Int(3, 0) && s.ItemsUsed == 2 && !s.HasRepeatMarker, "두 번째 기호 칸을 다시 지나갈 수 없음/재발동");
                s.Undo(); s.Undo();
                Require(s.Current == new Vector2Int(1, 0), "되돌리기 후 위치");
                Require(s.TryMove(Direction.Left) == MoveResult.AlreadyVisited, "출발 칸도 방문 금지 유지");
                Walk(s, Direction.Down); Require(!s.HasRepeatMarker && s.ItemsUsed == 2, "반복 재발동 없음");
                s.Reset(); Require(!s.HasRepeatMarker && s.Current == stage.Start && s.ItemsUsed == 0, "마커 초기화");
            }
            finally { UnityEngine.Object.DestroyImmediate(stage); }
        }
        static void ReverseAndMultiplePairs()
        {
            var stage = Stage("S].[..G\n.[]....");
            try
            {
                var s = new PuzzleState(stage);
                Walk(s, Direction.Right, Direction.Right, Direction.Right);
                Require(s.Current == new Vector2Int(1, 0), "어느 기호를 먼저 먹어도 첫 위치 저장");
                Walk(s, Direction.Down, Direction.Right);
                Require(s.Current == new Vector2Int(1, 1) && !s.HasRepeatMarker && s.ItemsUsed == 4, "독립적인 두 번째 쌍");
            }
            finally { UnityEngine.Object.DestroyImmediate(stage); }
        }
        static void RestAndScore()
        {
            var stage = Stage("SrG", 3);
            try
            {
                var s = new PuzzleState(stage); Walk(s, Direction.Right);
                Require(s.BeatsUsed == 2 && s.Beats[1].Kind == BeatKind.Rest, "쉼표 비용");
                s.Undo(); Require(s.BeatsUsed == 0 && s.ItemsUsed == 0, "쉼표 일괄 취소");
                Walk(s, Direction.Right, Direction.Right); Require(s.Status == Outcome.Success && s.Stars == 3, "정확 도착/3성");
                stage.totalBeats = 4; var early = new PuzzleState(stage);
                Walk(early, Direction.Right, Direction.Right); Require(early.Status == Outcome.EarlyArrival, "조기 도착 실패");
            }
            finally { UnityEngine.Object.DestroyImmediate(stage); }
        }
        static void StageSolution()
        {
            var stage = AssetDatabase.LoadAssetAtPath<StageData>("Assets/_Project/Data/Stages/Stage01.asset");
            Require(stage != null, "Stage01 없음");
            var s = new PuzzleState(stage);
            Walk(s, Direction.Right, Direction.Right, Direction.Up, Direction.Right, Direction.Up, Direction.Right,
                Direction.Up, Direction.Right, Direction.Right);
            Require(s.Current == new Vector2Int(5, 2) && s.BeatsUsed == 9 && s.PitchSemitones == 0, "도돌이표 실제 위치");
            Walk(s, Direction.Up, Direction.Right, Direction.Right, Direction.Right, Direction.Right, Direction.Right, Direction.Right);
            Require(s.Status == Outcome.Success && s.BeatsUsed == 17 && s.Stars == 3 && s.ItemsUsed == 3 && s.ItemsTotal == 3, "17박 3성 클리어/음높이 제외");
        }
        static void AudioPitch()
        {
            const int rate = 24000;
            var pcm = new float[rate * 2];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = 0.25f * Mathf.Sin(2f * Mathf.PI * 440f * i / rate);
            var original = AudioClip.Create("ItemTest440Hz", pcm.Length, 1, rate, false); original.SetData(pcm, 0);
            try
            {
                foreach (float semitones in new[] { -.1f, -.2f, -.5f, -1f, -6f })
                {
                    var shifted = PitchAudio.CreateVariant(original, semitones);
                    try
                    {
                        Require(shifted != original && shifted.samples == original.samples && shifted.frequency == rate, "길이/속도 보존");
                        var data = new float[pcm.Length]; Require(shifted.GetData(data, 0), "음원 읽기");
                        int begin = rate / 2, end = rate * 3 / 2, crossings = 0;
                        for (int i = begin + 1; i < end; i++)
                        {
                            Require(!float.IsNaN(data[i]) && !float.IsInfinity(data[i]), "유효 샘플");
                            if (data[i - 1] <= 0 && data[i] > 0) crossings++;
                        }
                        double expected = 440.0 * Math.Pow(2.0, semitones / 12.0);
                        Require(Math.Abs(crossings - expected) < (Math.Abs(semitones)<.5f?1.5:5.0), "주파수: " + crossings + "Hz, 기대 " + expected.ToString("F2") + "Hz");
                    }
                    finally { if (shifted != original) UnityEngine.Object.DestroyImmediate(shifted); }
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(original); }
        }
    }
}
