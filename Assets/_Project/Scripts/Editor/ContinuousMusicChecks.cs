using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>Play 모드에서 실제 DSP/AudioSource를 사용하는 짧은 통합 검사입니다.</summary>
    public static class ContinuousMusicChecks
    {
        [Serializable] class Report { public string utc; public int passed; public string[] results; }
        static IEnumerator<double> routine;
        static double deadline;
        static readonly List<string> results = new List<string>();
        static GameObject fixture, legacyFixture, boundaryFixture;
        static StageData stage;
        static StageTheme theme;
        static AudioClip song;

        [MenuItem("Dacapo/Validate Continuous Music (Play Mode)")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("음악 통합 검사는 Play 모드에서 실행해 주세요."); return; }
            if (routine != null) return;
            results.Clear(); routine = Scenario(); deadline = 0;
            EditorApplication.update += Tick;
        }
        static void Tick()
        {
            if (!EditorApplication.isPlaying) { Complete("검사 중 Play 모드가 종료되었습니다."); return; }
            if (AudioSettings.dspTime < deadline) return;
            try
            {
                if (!routine.MoveNext()) { Complete(null); return; }
                deadline = routine.Current;
            }
            catch (Exception e) { Complete(e.ToString()); }
        }
        static void Require(bool value, string text) { if (!value) throw new Exception(text); }
        static void Pass(string text) { results.Add("PASS " + text); }
        static double After(double seconds) { return AudioSettings.dspTime + seconds; }
        static void Move(PuzzleState state, AudioConductor audio, Direction direction = Direction.Right)
        {
            int before = state.BeatsUsed;
            Require(state.TryMove(direction) == MoveResult.Moved, "검사 경로 이동 실패: " + state.Current);
            audio.HandleMovement(state, before);
        }

        static IEnumerator<double> Scenario()
        {
            stage = ScriptableObject.CreateInstance<StageData>();
            theme = ScriptableObject.CreateInstance<StageTheme>();
            stage.theme = theme; stage.bpm = 120; stage.totalBeats = 80;
            stage.continuousMusic = true; stage.musicIdleDelay = 0.25f;
            stage.musicFadeSeconds = 0.04f; stage.pauseMusicOnBeat = false;
            stage.layout = "S.....^[].............................G";
            const int rate = 24000;
            var pcm = new float[rate * 2];
            for (int i = 0; i < pcm.Length; i++) pcm[i] = 0.01f * Mathf.Sin(2f * Mathf.PI * 220f * i / rate);
            song = AudioClip.Create("ContinuousMusicTest", pcm.Length, 1, rate, false);
            song.SetData(pcm, 0); stage.song = song;
            fixture = new GameObject("DaCapo_Music_Test") { hideFlags = HideFlags.HideAndDontSave };
            var audio = fixture.AddComponent<AudioConductor>(); audio.Init(stage);
            var music = audio.Movement; var state = new PuzzleState(stage);
            Move(state, audio);
            yield return After(0.15);
            int firstSample = music.PositionSamples;
            for (int i = 0; i < 3; i++)
            {
                Move(state, audio); yield return After(0.12);
                Require(music.IsPlaying && music.SourceStarts == 1 && music.PauseCount == 0, "일반 이동이 재생을 재시작했습니다.");
            }
            Require(music.PositionSamples > firstSample, "음악 시계가 진행되지 않았습니다.");
            Pass("빠른 일반 이동 4회 동안 시작 1회, 멈춤 0회, 샘플 연속 진행");
            yield return After(0.45);
            Require(music.IsPaused && !music.IsPlaying, "입력 대기 후 일시정지 실패");
            int pausedSample = music.PositionSamples;
            yield return After(0.12);
            Require(music.PositionSamples == pausedSample, "일시정지 중 음악 위치가 변했습니다.");
            Move(state, audio);
            Require(Math.Abs(music.PositionSamples - pausedSample) < rate * 0.08, "재개 시 음악 위치를 건너뛰었습니다.");
            yield return After(0.1);
            Require(music.IsPlaying && music.SourceStarts == 1, "같은 위치에서 재개 실패");
            Pass("입력 대기 일시정지와 같은 샘플 위치에서 재개");
            int beforePitch = music.PositionSamples;
            Move(state, audio);audio.SetRoutePitch(-1);
            Require(audio.RoutePitch == -1 && Math.Abs(music.PositionSamples - beforePitch) < rate * 0.08, "음높이 전환 시 음악 위치가 바뀌었습니다.");
            yield return After(0.1);
            Require(music.IsPlaying && audio.RoutePitch == -1, "음높이 전환 실패");
            Pass("음높이 상승 시 시간 위치를 유지하며 전환");
            Move(state, audio); int mark = music.MarkerSample ?? -1;
            Require(mark >= 0, "첫 도돌이표 실제 샘플 저장 실패");
            yield return After(0.12);
            Move(state, audio);
            Require(state.Current == new Vector2Int(7, 0) && !music.MarkerSample.HasValue, "두 번째 도돌이표 복귀 실패");
            Require(Math.Abs(music.PositionSamples - mark) < rate * 0.08 && music.IsPlaying, "저장한 음악 샘플 복귀 실패");
            Pass("첫 도돌이표의 실제 샘플 위치로 복귀");
            Require(state.Undo(), "되돌리기 실패"); audio.UndoMovement();
            Require(music.MarkerSample == mark && music.CurrentPitch == 0 && music.IsPaused, "음악/마커/음높이 되돌리기 실패");
            state.Reset(); audio.ResetMovement();
            Require(music.PositionSamples == 0 && music.CurrentPitch == 0 && !music.MarkerSample.HasValue && !music.IsPlaying, "음악 초기화 실패");
            Pass("되돌리기 및 초기화 시 음악 위치·음높이·도돌이표 복원");
            stage.layout = "Sr.....G"; state = new PuzzleState(stage);
            Move(state, audio); yield return After(0.08);
            Require(music.IsPaused, "쉼표 무음 실패");
            yield return After(0.14); Move(state, audio);
            Require(!music.IsPlaying, "쉼표 구간 중 이동으로 무음이 취소되었습니다.");
            yield return After(0.18); Move(state, audio);
            yield return After(0.16);
            Require(music.IsPlaying, "쉼표 이후 이어 재생 실패");
            Pass("쉼표 1박 무음 유지 후 이어 재생");
            audio.StartPerformance(state.Beats); yield return After(0.6);
            Require(!music.IsPlaying, "경로 연주 중 이동 음악이 중복 재생되었습니다.");
            audio.StopPerformance(false);
            Move(state, audio); yield return After(0.06);
            Require(music.IsPlaying, "경로 연주 이후 이동 음악 재개 실패");
            music.Finish(false); yield return After(0.1);
            Require(music.IsPaused, "실패 후 음악 멈춤 실패");
            Pass("수동 경로 연주와 이동 음악 분리, 실패 시 정지");
            stage.continuousMusic = false;
            legacyFixture = new GameObject("DaCapo_Legacy_Music_Test") { hideFlags = HideFlags.HideAndDontSave };
            var legacy = legacyFixture.AddComponent<AudioConductor>(); legacy.Init(stage);
            Require(!legacy.ContinuousMusicEnabled, "기존 방식 전환 실패");
            var oldState = new PuzzleState(stage); Move(oldState, legacy);
            yield return After(0.15);
            Require(!legacyFixture.GetComponent<AudioSource>().isPlaying, "기존 한 박 재생 종료 실패");
            Pass("continuousMusic 해제로 기존 조각 재생 복원");
            stage.continuousMusic = true; stage.pauseMusicOnBeat = true;
            stage.musicIdleDelay = 0.1f; stage.layout = "S.....................................G";
            boundaryFixture = new GameObject("DaCapo_Boundary_Music_Test") { hideFlags = HideFlags.HideAndDontSave };
            var boundaryAudio = boundaryFixture.AddComponent<AudioConductor>(); boundaryAudio.Init(stage);
            var boundaryMusic = boundaryAudio.Movement; var boundaryState = new PuzzleState(stage);
            Move(boundaryState, boundaryAudio); yield return After(0.16);
            Require(boundaryMusic.IsPlaying && !boundaryMusic.IsPaused, "박 경계 전에 음악이 멈췄습니다.");
            yield return After(0.48);
            Require(boundaryMusic.IsPaused && boundaryMusic.PositionSeconds > 0.45f && boundaryMusic.PositionSeconds < 0.65f, "박 경계 정지 실패");
            Pass("대기 시간 이후 다음 BPM 박 경계에서 정지");
            Move(boundaryState, boundaryAudio); boundaryMusic.Finish(true);
            yield return After(0.25);
            Require(boundaryMusic.IsPlaying && !boundaryMusic.IsPaused, "클리어 후 곡이 중간에 멈췄습니다.");
            yield return After(song.length - boundaryMusic.PositionSeconds + 0.15);
            Require(!boundaryMusic.IsPlaying && !boundaryMusic.IsPaused, "클리어 후 곡이 반복되거나 강제 일시정지되었습니다.");
            Pass("클리어 후 남은 곡 재생 및 자연 종료");
            boundaryAudio.ResetMovement(); boundaryState = new PuzzleState(stage);
            Move(boundaryState, boundaryAudio);
            for (int i = 0; i < 24; i++) { yield return After(0.09); Move(boundaryState, boundaryAudio); }
            Require(boundaryMusic.IsPlaying && boundaryMusic.SourceStarts == 1 && boundaryMusic.PauseCount == 0, "곡 반복 중 재시작/멈춤 발생");
            Pass("곡 길이보다 오래 이동해도 끊김 없이 반복");
        }
        static void Complete(string failure)
        {
            EditorApplication.update -= Tick; routine?.Dispose(); routine = null;
            if (failure != null) results.Add("FAIL " + failure);
            var report = new Report { utc = DateTime.UtcNow.ToString("o"), passed = results.FindAll(x => x.StartsWith("PASS")).Count, results = results.ToArray() };
            File.WriteAllText("Library/DaCapoContinuousMusicChecks.json", JsonUtility.ToJson(report, true));
            if (failure == null) Debug.Log("DACAPO_CONTINUOUS_MUSIC: " + report.passed + "/" + results.Count + " PASS\n" + string.Join("\n", results));
            else Debug.LogError("DACAPO_CONTINUOUS_MUSIC FAILED\n" + string.Join("\n", results));
            if (fixture != null) { fixture.GetComponent<AudioConductor>()?.StopAll(); UnityEngine.Object.Destroy(fixture); }
            if (legacyFixture != null) { legacyFixture.GetComponent<AudioConductor>()?.StopAll(); UnityEngine.Object.Destroy(legacyFixture); }
            if (boundaryFixture != null) { boundaryFixture.GetComponent<AudioConductor>()?.StopAll(); UnityEngine.Object.Destroy(boundaryFixture); }
            if (stage != null) UnityEngine.Object.Destroy(stage);
            if (theme != null) UnityEngine.Object.Destroy(theme);
            if (song != null) UnityEngine.Object.Destroy(song);
        }
    }
}
