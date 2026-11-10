using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>실제 DSP 시계로 교차 전환/완전 무음/자동 재개/전환 중 입력을 검증한다.</summary>
    public static class SmoothMusicChecks
    {
        [Serializable] class Report { public string utc; public int passed; public string[] results; }
        static readonly List<string> results = new List<string>();
        static IEnumerator<double> routine;
        static double deadline;
        static GameObject fixture;
        static StageData stage;
        static StageTheme theme;
        static AudioClip clip;
        static AudioConductor audio;
        static PuzzleState state;
        static readonly float[] output = new float[1024];
        static float OutputPower()
        {
            float power=0;
            foreach(var source in fixture.GetComponents<AudioSource>())
            {
                if(!source.isPlaying)continue;
                source.GetOutputData(output,0);
                foreach(float sample in output)power+=sample*sample/output.Length;
            }
            return power;
        }
        static MovementMusic Music { get { return audio.Movement; } }

        [MenuItem("Dacapo/Validate Smooth Music (Play Mode) %#F8")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("Play 모드에서 실행해주세요."); return; }
            if (routine != null) return;
            results.Clear(); routine = Scenario(); deadline = 0;
            EditorApplication.update += Tick;
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) { Complete("검사 중 Play 종료"); return; }
            if (AudioSettings.dspTime < deadline) return;
            try
            {
                if (!routine.MoveNext()) { Complete(null); return; }
                deadline = routine.Current;
            }
            catch (Exception e) { Complete(e.ToString()); }
        }
        static double After(double seconds) { return AudioSettings.dspTime + seconds; }
        static void Require(bool b, string message) { if (!b) throw new Exception(message); }
        static void Pass(string message) { results.Add("PASS " + message); }
        static void Move()
        {
            int before = state.BeatsUsed;
            Require(state.TryMove(Direction.Right) == MoveResult.Moved, "검사 이동 실패 " + state.Current);
            audio.HandleMovement(state, before);
        }
        static void Reset(string layout)
        {
            audio.ResetMovement(); stage.layout = layout + "\n" + new string('.',layout.Length); state = new PuzzleState(stage);
        }
        static IEnumerator<double> Scenario()
        {
            stage = ScriptableObject.CreateInstance<StageData>();
            theme = ScriptableObject.CreateInstance<StageTheme>();
            stage.theme = theme; stage.totalBeats = 100; stage.bpm = 120;
            stage.musicIdleDelay = 2f; stage.musicFadeSeconds = 0.16f;
            stage.musicRepeatFadeSeconds = 0.24f; stage.musicRestFadeSeconds = 0.12f;
            stage.musicPitchFadeSeconds = .22f;
            stage.pauseMusicOnBeat = false; stage.continuousMusic = true;
            stage.layout = "S.[]...^^^...G\n..............";
            const int rate = 24000;
            var pcm = new float[rate * 4];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = .01f * Mathf.Sin(2 * Mathf.PI * 220 * i / rate);
            clip = AudioClip.Create("SmoothMusicCheck", pcm.Length, 1, rate, false); clip.SetData(pcm, 0); stage.song = clip;
            fixture = new GameObject("DaCapo_Smooth_Music_Check") { hideFlags = HideFlags.HideAndDontSave };
            audio = fixture.AddComponent<AudioConductor>(); audio.Init(stage); state = new PuzzleState(stage);

            Move(); yield return After(.18); Move(); int marker = Music.MarkerSample ?? -1;
            yield return After(.13); Move();
            Require(Math.Abs(Music.PositionSamples - marker) < rate * .08, "복귀 목표 샘플 변경");
            double repeatAt=AudioSettings.dspTime;
            yield return After(.10);
            Require(Music.ActiveTailCount == 1 && Music.ActiveVolume > .1f && Music.ActiveVolume < .95f, "복귀 교차 구간 누락: tails="+Music.ActiveTailCount+", gain="+Music.ActiveVolume+", power="+Music.TotalVoicePower+", elapsed="+(AudioSettings.dspTime-repeatAt)+", playing="+Music.IsPlaying);
            Require(Math.Abs(Music.TotalVoicePower - 1f) < .06f, "교차 전환 gain 곡선 불일치");
            yield return After(.20);
            Require(Music.IsPlaying && Music.ActiveTailCount == 0 && Music.ActiveVolume > .99f, "복귀 페이드 완료 실패");
            Pass("저장 음악 위치 유지·sin/cos 교차 전환·중간 전력 유지");

            Reset("S.^.........G"); Move(); yield return After(.20);
            OutputPower(); yield return After(.06); float baseline=OutputPower();
            Require(baseline>1e-7f,"PCM 검사 기준 소리 없음");
            int pauses=Music.PauseCount, beforePitch=Music.PositionSamples;
            Move();audio.SetRoutePitch(-.5f);
            Require(Music.IsPreparingPitch&&Music.ActiveTailCount>0&&Music.TotalVoicePower>.95f,"새 음 준비 중 이전 음을 보존하지 않음");
            float minimum=baseline; double until=AudioSettings.dspTime+.45;
            while(AudioSettings.dspTime<until)
            {
                yield return After(.012); minimum=Mathf.Min(minimum,OutputPower());
                Require(Music.TotalVoicePower>.8f,"음높이 교차 전환의 출력 이득 하락");
            }
            Require(minimum>baseline*.03f,"음높이 전환 중 PCM 무음/심한 출력 저하: min="+minimum+", baseline="+baseline);
            Require(!Music.IsPreparingPitch&&Music.IsPlaying&&Music.ActiveTailCount==0&&audio.RoutePitch==-.5f&&Music.PauseCount==pauses,"음높이 재생/전환 완료 실패");
            Require(Music.PositionSamples>beforePitch,"음높이 전환 후 음악 위치 진행 누락");
            Pass("원곡 하강: 새 음 진행까지 이전 음 유지·전환 전후 PCM 연속 출력·일시정지 없음");

            Reset("S.^^^.......G"); Move(); yield return After(.15);
            Move();audio.SetRoutePitch(-.5f); yield return After(.012); Move();audio.SetRoutePitch(-1); yield return After(.012); Move();audio.SetRoutePitch(-1.5f);
            Require(Music.ActiveTailCount >= 1 && Music.TotalVoicePower>.8f, "연속 전환이 들리는 이전 꼬리를 잘랐습니다.");
            yield return After(.35);
            Require(Music.IsPlaying && Music.ActiveTailCount == 0 && audio.RoutePitch == -1.5f, "연속 전환 마무리 실패");
            Pass("빠른 연속 음높이 전환에서 이전 소리 꼬리 보존·소스 재사용");

            Reset("S.^r.......G"); Move(); yield return After(.15);
            Move();audio.SetRoutePitch(-.5f); yield return After(.012); Move();
            Require(Music.IsResting, "쉼표 시작 실패");
            yield return After(.18);
            Require(Music.IsRestSilent && Music.IsPaused && Music.ActiveTailCount == 0 && Music.TotalVoicePower == 0f, "전환 꼬리가 쉼표 무음으로 샜습니다.");
            int silent = Music.PositionSamples; int starts = Music.SourceStarts;
            Move(); yield return After(.25);
            Require(Music.IsRestSilent && Music.PositionSamples == silent, "쉼표 중 입력이 한 박 무음을 취소");
            yield return After(.29);
            Require(Music.IsPlaying && !Music.IsResting && Music.SourceStarts == starts, "같은 소스 자동 재개 실패");
            Require(Music.PositionSamples > silent && Music.PositionSamples - silent < rate * .35f, "재개 위치 건너뛰기");
            Pass("교차 전환 중 쉼표: 전체 소리 페이드·완전 무음 한 박·같은 위치 자동 재개");

            Reset("Sr^[]......G"); Move(); yield return After(.08);
            Require(Music.IsRestSilent, "첫 칸 쉼표 무음 실패");
            Move();audio.SetRoutePitch(-.5f); Move(); int restMarker = Music.MarkerSample ?? -1; Move();
            Require(Music.IsResting && !Music.IsPlaying && Music.TotalVoicePower == 0f, "무음 중 음높이/도돌이표가 소리를 켰습니다.");
            yield return After(.55);
            Require(Music.IsPlaying && audio.RoutePitch == -.5f && Music.PositionSamples >= restMarker, "무음 중 효과 예약 후 재개 실패");
            Pass("쉼표 중 음높이·도돌이표 입력도 무음 유지 후 저장 위치에서 재개");

            // 유휴 시간보다 한 박 쉼이 길어도 자동으로 한 번 이어져야 한다.
            audio.StopAll(); UnityEngine.Object.Destroy(fixture);
            stage.musicIdleDelay = .1f; stage.layout = "Sr.......G";
            fixture = new GameObject("DaCapo_Short_Idle_Check") { hideFlags = HideFlags.HideAndDontSave };
            audio = fixture.AddComponent<AudioConductor>(); audio.Init(stage); state = new PuzzleState(stage);
            Move(); yield return After(.56);
            Require(Music.IsPlaying && !Music.IsResting, "짧은 유휴 설정에서 쉼 뒤 자동 재개 실패");
            Pass("추가 이동 없이 쉼표 후 자동 재개, 유휴 시계는 재개부터 계산");

            Reset("Srr........G"); Move(); yield return After(.08); Move(); yield return After(.55);
            Require(Music.IsRestSilent && !Music.IsPlaying, "연속 쉼표가 두 번째 한 박을 생략");
            yield return After(.43);
            Require(Music.IsPlaying, "연속 쉼표 후 재개 실패");
            Pass("빠르게 연속 획득한 쉼표는 무음 박 수 누적");

            Reset("Sr.........G"); Move(); yield return After(.05);
            Require(state.Undo(), "Undo 실패"); audio.UndoMovement();
            yield return After(.60);
            Require(!Music.IsPlaying && !Music.IsResting && Music.TotalVoicePower == 0f, "Undo 이후 쉼 예약이 다시 켜짐");
            Move(); audio.ResetMovement(); state.Reset(); yield return After(.60);
            Require(!Music.IsPlaying && !Music.IsResting && Music.PositionSamples == 0 && Music.ActiveTailCount == 0, "Reset 이후 예약 잔류");
            Pass("Undo/Reset이 쉼·전환 꼬리·자동 재개 예약을 취소");
        }
        static void Complete(string failure)
        {
            EditorApplication.update -= Tick; routine?.Dispose(); routine = null;
            if (failure != null) results.Add("FAIL " + failure);
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = results.FindAll(x => x.StartsWith("PASS")).Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoSmoothMusicChecks.json", JsonUtility.ToJson(report, true));
            if (failure == null) Debug.Log("DACAPO_SMOOTH_MUSIC: " + report.passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_SMOOTH_MUSIC FAILED\n" + string.Join("\n", results));
            if (audio != null) audio.StopAll();
            if (fixture != null) UnityEngine.Object.Destroy(fixture);
            if (stage != null) UnityEngine.Object.Destroy(stage);
            if (theme != null) UnityEngine.Object.Destroy(theme);
            if (clip != null) UnityEngine.Object.Destroy(clip);
        }
    }
}
