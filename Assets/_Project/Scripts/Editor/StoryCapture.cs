#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Dacapo.Story;
using UnityEditor;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// 메뉴 Dacapo > Story > Capture Documents
    /// 편집 모드에서 임시 카메라와 RenderTexture 로 문서 화면을 찍어 Temp/StoryCapture/&lt;문서id&gt;_&lt;써진정도&gt;.png 로 저장한다.
    /// </summary>
    public static class StoryCapture
    {
        const string OutDir = "Temp/StoryCapture";

        [MenuItem("Dacapo/Story/Capture Documents")]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir, "*.png")) File.Delete(f);

            var jobs = new List<KeyValuePair<StoryDocument, float[]>>();
            foreach (var d in StoryDocs.Prologue) jobs.Add(Job(d, 0.35f, 1f));
            var breakup = FindStageDoc("letter_breakup");
            foreach (var d in StoryDocs.Tutorial) jobs.Add(Job(d, 1f));
            for (int i = 0; i < 5; i++)
                foreach (var d in StoryDocs.Stage(i))
                    jobs.Add(d.special == DocSpecial.RecFull ? Job(d, 0.1f, 0.6f, 1f) : Job(d, 1f));

            var cam = new GameObject("StoryCaptureCam", typeof(Camera)).GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.orthographic = true;
            var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;

            int n = 0;
            foreach (var job in jobs)
                foreach (float r in job.Value)
                { Shoot(cam, rt, DocumentScreen.CreatePreview(job.Key, r), job.Key.id + "_" + Mathf.RoundToInt(r * 100f)); n++; }

            // 쓰는 도중(잉크 번짐)과 종이가 내려앉는 중
            if (breakup != null)
            {
                foreach (float r in new[] { 0.2f, 0.5f })
                { Shoot(cam, rt, DocumentScreen.CreatePreview(breakup, r), "ink_" + breakup.id + "_" + Mathf.RoundToInt(r * 100f)); n++; }
                Shoot(cam, rt, DocumentScreen.CreateLandingPreview(breakup, 0.4f), "landing_" + breakup.id); n++;
            }
            foreach (var d in StoryDocs.Tutorial)
                if (d.kind == DocKind.Official) { Shoot(cam, rt, DocumentScreen.CreateLandingPreview(d, 0.4f), "landing_" + d.id); n++; break; }

            // 앞서 읽은 문서가 쌓인 더미
            for (int i = 0; i < 5; i++)
            { Shoot(cam, rt, DocumentScreen.CreatePilePreview(new List<StoryDocument>(StoryDocs.Stage(i))), "pile_stage" + i); n++; }

            // 엔딩: 악보집 + 티켓 + 답장
            Shoot(cam, rt, DocumentScreen.CreateEndingPreview(0.5f), "ending_50"); n++;
            Shoot(cam, rt, DocumentScreen.CreateEndingPreview(1f), "ending_100"); n++;

            cam.targetTexture = null;
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[StoryCapture] " + n + "장 저장: " + OutDir);
        }

        static StoryDocument FindStageDoc(string id)
        {
            for (int i = 0; i < 5; i++)
                foreach (var d in StoryDocs.Stage(i))
                    if (d.id == id) return d;
            return null;
        }

        static KeyValuePair<StoryDocument, float[]> Job(StoryDocument d, params float[] reveals)
        {
            return new KeyValuePair<StoryDocument, float[]>(d, reveals);
        }

        static void Shoot(Camera cam, RenderTexture rt, DocumentScreen screen, string name)
        {
            var canvas = screen.Canvas;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 10f;
            Canvas.ForceUpdateCanvases();
            cam.Render();            // 첫 번째는 글자 모양을 만드는 용도
            Canvas.ForceUpdateCanvases();
            cam.Render();

            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(screen.gameObject);
        }
    }
}
#endif
