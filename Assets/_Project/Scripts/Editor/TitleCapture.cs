using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dacapo.EditorTools
{
    /// <summary>개발용: 타이틀 인트로의 주요 카메라 지점을 그림 파일로 찍는다 (편집 모드에서, 씬은 저장하지 않음)</summary>
    public static class TitleCapture
    {
        public static string OutDir = "Temp/TitleCapture";

        [MenuItem("Dacapo/UI/Capture Title Views")]
        public static void CaptureAll()
        {
            Directory.CreateDirectory(OutDir);
            var cam = Camera.main;
            if (cam == null) { Debug.LogWarning("[Capture] 카메라 없음"); return; }
            var p0 = cam.transform.position; var r0 = cam.transform.rotation;
            var sky = RenderSettings.skybox; float exp = sky != null && sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : 1f;
            if (sky != null && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1f);
            var glow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Art/Intro/Generated/RoomWindowGlow.mat");
            Color g0 = glow != null ? glow.GetColor("_BaseColor") : Color.clear;
            if (glow != null) glow.SetColor("_BaseColor", new Color(1f, 0.72f, 0.42f, 0.55f));

            // 새 인트로 (IntroSceneBuilder) 지점
            if (GameObject.Find("Cam_01_Street") != null)
            {
                var street = P("Cam_01_Street");
                Shot(cam, "m1_a_sky", street, P("Look_01_Sky"));
                Shot(cam, "m1_b_window", street, P("Star_Window"));
                Shot(cam, "m1_c_hideout_close", P("Star_Window") + new Vector3(-4f, -2f, 10f), P("Star_Window") + new Vector3(-2.5f, 0f, -1f));
                Shot(cam, "m1_d_street_wide", street + new Vector3(0f, 0f, 0f), street + new Vector3(10f, 2f, -12f));
                Shot(cam, "m2_a_rise", P("Cam_02_RiseB"), P("Look_02_CorridorWindow"));
                Shot(cam, "m2_b_inside", P("Cam_02_Inside"), P("Plant_Focus"));
                Shot(cam, "m2_c_plant", P("Cam_03_Plant"), P("Plant_Focus"));
                Shot(cam, "m2_d_elma", P("Cam_04_Elma"), P("Plant_Focus"));
                Shot(cam, "m2_e_door", P("Cam_05_Door"), P("Look_05_Door"));
                Shot(cam, "m3_a_threshold", P("Cam_06_Threshold"), P("Look_06_Room"));
                Shot(cam, "m3_b_room", P("Cam_06_Room"), P("Look_06_Room"));
                Shot(cam, "m3_c_room_back", P("Cam_07_Desk"), P("Cam_06_Room") + new Vector3(0f, -0.4f, 0f));
                Shot(cam, "m3_d_desk", P("Cam_07_Desk"), P("Look_07_Book"));
                Shot(cam, "m3_e_lean", P("Cam_07_Lean"), P("Look_07_Book"));
            }
            if (glow != null) glow.SetColor("_BaseColor", g0);
            if (sky != null && sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", exp);
            cam.transform.SetPositionAndRotation(p0, r0);
            Debug.Log("[Capture] 완료: " + Path.GetFullPath(OutDir));
        }

        static Vector3 P(string name)
        {
            var go = GameObject.Find(name);
            if (go == null) { Debug.LogWarning("[Capture] 지점 없음: " + name); return Vector3.zero; }
            return go.transform.position;
        }

        public static void Shot(Camera cam, string name, Vector3 pos, Vector3 look)
        {
            const int W = 1280, H = 720;
            Directory.CreateDirectory(OutDir);
            cam.transform.position = pos;
            if ((look - pos).sqrMagnitude > 1e-6f) cam.transform.rotation = Quaternion.LookRotation(look - pos, Vector3.up);
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine(OutDir, name + ".png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex); rt.Release(); Object.DestroyImmediate(rt);
        }
    }
}
