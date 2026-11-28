#if UNITY_EDITOR
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Dacapo
{
    /// <summary>개발용: 재생 중 정해진 시각마다 메인 카메라 화면을 Temp/TitleCapture/run_XXs.png 로 저장한다 (게임 뷰가 가려져 있어도 됨)</summary>
    public sealed class IntroTimedCapture : MonoBehaviour
    {
        public float[] times = { 1f, 4f, 5.5f, 7f, 8.5f, 9.6f, 11f, 13f, 15f, 16.5f, 17.5f, 19f, 21f, 22.5f, 24f, 26f, 28f, 29.5f, 31f, 32.5f, 34f, 36f, 38f, 39.5f, 40.6f, 41.6f, 42.6f };
        [Tooltip("이 시각에 문을 자동으로 연다 (캡처용)")] public float autoOpenDoor = 30f;
        bool opened;
        int next;
        float t;

        /// <summary>에디터 1회용 스크립트가 SessionState 플래그를 켜 두면 재생 시작 때 스스로 생긴다 (재생 진입 때 도메인이 다시 로드되어도 동작)</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (!UnityEditor.SessionState.GetBool("Dacapo.IntroTimedCapture", false)) return;
            UnityEditor.SessionState.SetBool("Dacapo.IntroTimedCapture", false);
            var c = new GameObject("TimedCapture").AddComponent<IntroTimedCapture>();
            var custom = UnityEditor.SessionState.GetString("Dacapo.IntroTimedCaptureTimes", "");
            UnityEditor.SessionState.EraseString("Dacapo.IntroTimedCaptureTimes");
            if (!string.IsNullOrEmpty(custom)) c.times = System.Array.ConvertAll(custom.Split(','), s => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture));
        }

        void Update()
        {
            t += Time.deltaTime;
            if (next >= times.Length) { Debug.Log("[TimedCapture] done"); enabled = false; return; }
            if (!opened && t >= autoOpenDoor) { opened = true; var d = FindAnyObjectByType<IntroDirector>(); if (d != null) d.OpenDoorNow(); }
            if (t < times[next]) return;
            var cam = Camera.main;
            if (cam != null) Save(cam, "run_" + times[next].ToString("00.0") + "s");
            next++;
        }

        static void Save(Camera cam, string name)
        {
            const int W = 1280, H = 720;
            Directory.CreateDirectory("Temp/TitleCapture");
            var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            var prev = RenderTexture.active; RenderTexture.active = rt;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
            RenderTexture.active = prev;
            File.WriteAllBytes(Path.Combine("Temp/TitleCapture", name + ".png"), tex.EncodeToPNG());
            Destroy(tex); rt.Release(); Destroy(rt);
        }
    }
}
#endif
