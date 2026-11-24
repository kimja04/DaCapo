using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.Rules.EditorTools
{
    /// <summary>
    /// 규칙 퍼즐을 실제로 플레이하며 화면을 PNG로 저장하는 자동 검사 (스테이지마다 최단 풀이를 걷는다).
    /// 문장이 맞물릴 때, 변신, 침묵, 클리어 순간과 클리어 카드를 저장하고, 그때 울린 소리 종류를 보고서에 적는다.
    /// 실행: Unity -batchmode -quit 없이 -executeMethod Dacapo.Rules.EditorTools.RulesCapture.Begin  (그래픽 필요, -nographics 쓰지 않음)
    /// 결과: Library/RulesCapture/*.png, report.txt
    /// </summary>
    [InitializeOnLoad]
    public static class RulesCapture
    {
        const string Flag = "RulesCaptureRunning";
        const string OutDir = "Library/RulesCapture";

        static Camera cam;
        static RenderTexture rt;
        static IEnumerator routine;
        static double waitUntil;
        static bool entered;
        static double enterAt;
        static RulesController controller;
        static readonly List<string> log = new List<string>();

        static RulesCapture() { if (SessionState.GetBool(Flag, false)) EditorApplication.update += Tick; }

        public static void Begin()
        {
            SessionState.SetBool(Flag, true);
            Directory.CreateDirectory(OutDir);
            RulesSetup.Build();
            EditorSceneManager.OpenScene(RulesSetup.ScenePath);
            enterAt = EditorApplication.timeSinceStartup + 4;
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
                    controller = RulesController.Current;
                    if (controller == null) { waitUntil = EditorApplication.timeSinceStartup + 0.3; return; }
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
            yield return 2.2f;
            log.Add("audio ready: " + (controller.Audio != null && controller.Audio.Ready));
            for (int i = 0; i < RuleStages.All.Length; i++)
            {
                controller.LoadStage(i);
                yield return 1.0f;
                string tag = "s" + (i + 1);
                log.Add(tag + " 시작할 때 깔린 신스 수: " + (controller.Audio != null ? controller.Audio.SynthsOn : -1));
                Capture(tag + "_00_start");
                string sol = RuleStages.All[i].Solution;
                int shots = 0;
                for (int k = 0; k < sol.Length; k++)
                {
                    Dir d; RuleWorld.TryDir(sol[k], out d);
                    var r = controller.TryMove(d);
                    string ev = controller.Audio != null ? controller.Audio.LastEvent : "-";
                    log.Add(tag + " move " + (k + 1) + " " + sol[k] + " " + r.Outcome + " ev=" + ev + " played=" + (controller.Audio != null ? controller.Audio.PlayedCount : 0) + " prog=" + (controller.Audio != null ? controller.Audio.Progress : -1) +
                        (r.Formed.Count > 0 ? " formed" + r.Formed.Count : "") + (r.Transformed > 0 ? " transformed" + r.Transformed : "") + (r.Broken.Count > 0 ? " broken" + r.Broken.Count : ""));
                    if (r.Outcome == MoveOutcome.Blocked) throw new Exception(tag + " 풀이 " + (k + 1) + "번째 수가 막힘");
                    if (r.Won) { yield return 0.22f; Capture(tag + "_" + (k + 1).ToString("00") + "_win"); break; }
                    yield return 0.2f;
                    if ((r.Formed.Count > 0 || r.Transformed > 0 || r.YouRemoved > 0) && shots < 3)
                    {
                        shots++;
                        yield return 0.25f;
                        Capture(tag + "_" + (k + 1).ToString("00") + (r.Transformed > 0 ? "_transform" : "_rule"));
                    }
                }
                yield return 1.9f;
                log.Add(tag + " 클리어 뒤 깔린 신스 수: " + (controller.Audio != null ? controller.Audio.SynthsOn : -1));
                Capture(tag + "_99_clear");
            }
            // 침묵에 닿는 경우 (스테이지 3: 처음 규칙 상태에서 위로 올라가면 사라지는지) 와 막힘
            controller.LoadStage(0);
            yield return 0.6f;
            var blocked = controller.TryMove(Dir.Left);
            log.Add("s1 blocked-test: " + blocked.Outcome);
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
            log.Add("saved " + name + "  rules=[" + controller.World.DescribeRules() + "] moves=" + controller.World.Moves + " cleared=" + controller.Cleared);
        }

        static void Finish(string error)
        {
            EditorApplication.update -= Tick;
            SessionState.SetBool(Flag, false);
            log.Add(error != null ? "FAIL " + error : "DONE");
            File.WriteAllText(OutDir + "/report.txt", string.Join("\n", log));
            Debug.Log("RULES_CAPTURE:\n" + string.Join("\n", log));
            if (Application.isBatchMode) EditorApplication.Exit(error == null ? 0 : 1);
            else EditorApplication.ExitPlaymode();
        }
    }
}
