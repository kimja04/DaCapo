using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// 모던 UI를 실제로 플레이하며 화면을 PNG로 저장하는 자동 검사.
    /// 시작 안내 → 평소 → 별 먹기 → 별 개수 글자 → Tab 버튼 → 박 소진 결과 순서로 걷고, 장면마다 저장한다.
    /// 실행: Unity -batchmode -projectPath . -executeMethod Dacapo.EditorTools.ModernCapture.Begin
    /// 결과: Library/ModernCapture/*.png, report.txt
    /// </summary>
    [InitializeOnLoad]
    public static class ModernCapture
    {
        const string Flag = "ModernCaptureRunning";
        const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        const string OutDir = "Library/ModernCapture";

        static GameController controller;
        static Camera cam;
        static RenderTexture rt;
        static IEnumerator routine;
        static double waitUntil;
        static bool entered;
        static double enterAt;
        static readonly List<string> log = new List<string>();

        static ModernCapture() { if (SessionState.GetBool(Flag, false)) EditorApplication.update += Tick; }

        public static void Begin()
        {
            SessionState.SetBool(Flag, true);
            Directory.CreateDirectory(OutDir);
            ModernUiSetup.Build();
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene(ModernUiSetup.ScenePath);
            enterAt = EditorApplication.timeSinceStartup + 5;
            EditorApplication.update -= Tick;
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!SessionState.GetBool(Flag, false)) return;
            if (!EditorApplication.isPlaying)
            {
                if (!entered && EditorApplication.timeSinceStartup > enterAt && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
                {
                    entered = true;
                    EditorApplication.EnterPlaymode();
                }
                return;
            }
            if (EditorApplication.timeSinceStartup < waitUntil) return;
            try
            {
                if (routine == null)
                {
                    controller = UnityEngine.Object.FindAnyObjectByType<GameController>();
                    if (controller == null || ModernHud.Current == null) { waitUntil = EditorApplication.timeSinceStartup + 0.2; return; }
                    routine = Run();
                }
                if (!routine.MoveNext()) { Finish(null); return; }
                if (routine.Current is float seconds) waitUntil = EditorApplication.timeSinceStartup + seconds;
            }
            catch (Exception e) { Finish(e.ToString()); }
        }

        static IEnumerator Run()
        {
            SetupCamera();
            yield return 2.6f;                       // 시작 안내(TAB 글자)가 모일 때까지
            Capture("01_intro_tab_hint");
            yield return 4.4f;                       // 안내가 흩어진 뒤
            Capture("02_idle");
            UnityEngine.Object.FindAnyObjectByType<BackgroundView>().TriggerShootingStar();
            yield return 0.55f;
            Capture("02b_shooting_star");
            yield return 1.0f;

            Move('U'); yield return 0.15f;
            Move('R'); yield return 0.5f;            // 별 1개를 먹은 직후: 별들이 날아오는 중
            Capture("03a_star_gathering");
            yield return 1.0f;
            Capture("03_star_count_1");
            yield return 3.0f;
            Capture("04_count_gone");

            foreach (char c in "RRUURDDDDLL")        // 별 3개를 더 먹는다 (7,1) (8,4) (6,5)
            {
                Move(c);
                yield return 0.18f;
            }
            yield return 1.5f;
            Capture("05_star_count_4");

            ModernHud.Current.SetRevealOverride(true);   // Tab을 누른 상태
            yield return 2.4f;
            Capture("06_tab_buttons");
            ModernHud.Current.SetRevealOverride(false);
            yield return 1.6f;

            // 남은 박을 모두 쓸 때까지 아무 빈 칸으로 이동
            var order = new[] { 'L', 'U', 'R', 'D' };
            for (int i = 0; i < 160 && State.Status == Outcome.Playing; i++)
            {
                for (int k = 0; k < 4; k++)
                    if (TryMove(order[(i + k) % 4]) == MoveResult.Moved) break;
                yield return 0.05f;
            }
            yield return 3.4f;
            Capture("07_result_stuck");

            // 박을 모두 쓴 경우의 결과 카드(별 개수 표시)도 확인한다.
            var result = (ResultPanel)typeof(GameController).GetField("result", Flags).GetValue(controller);
            result.Hide();
            result.Show(Outcome.OutOfBeats, State.TotalBeats, State.TotalBeats, 0, 0f);
            yield return 1.6f;
            Capture("08_result_out_of_beats");
        }

        static PuzzleState State { get { return (PuzzleState)typeof(GameController).GetField("state", Flags).GetValue(controller); } }

        static MoveResult TryMove(char c)
        {
            var d = c == 'U' ? Direction.Up : c == 'D' ? Direction.Down : c == 'L' ? Direction.Left : Direction.Right;
            return (MoveResult)typeof(GameController).GetMethod("TryMove", Flags).Invoke(controller, new object[] { d });
        }

        static void Move(char c)
        {
            var r = TryMove(c);
            if (r != MoveResult.Moved) throw new Exception("이동 실패 '" + c + "' " + r);
        }

        static void SetupCamera()
        {
            var canvas = UnityEngine.Object.FindAnyObjectByType<Canvas>();
            var go = new GameObject("CaptureCam");
            cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 5; cam.nearClipPlane = .01f; cam.farClipPlane = 100;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.enabled = false;
            rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 1;
        }

        static void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(OutDir + "/" + name + ".png", tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
            var s = State;
            log.Add(name + "  beats=" + s.BeatsUsed + "/" + s.TotalBeats + "  stars=" + s.ItemsUsed + "/" + s.ItemsTotal + "  status=" + s.Status);
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Flag, false);
            log.Add(error != null ? "FAIL " + error : "DONE");
            File.WriteAllText(OutDir + "/report.txt", string.Join("\n", log));
            Debug.Log("MODERN_CAPTURE:\n" + string.Join("\n", log));
            if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }
    }
}
