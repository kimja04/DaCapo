#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// 유니티 창이 뒤에 있어도 Assets/_Project 의 파일 변경을 2초 안에 반영한다.
    /// (유니티는 원래 창이 앞으로 올 때만 파일 변경을 읽는다)
    /// 창이 앞에 있을 때, 재생 중일 때, 컴파일 중일 때는 아무것도 하지 않는다.
    /// </summary>
    [InitializeOnLoad]
    static class BackgroundRefresh
    {
        const double Interval = 2.0;
        static readonly string[] Extensions = { ".cs", ".unity", ".asset", ".ttf", ".otf", ".png", ".prefab", ".mat" };

        static double next;
        static DateTime lastSeen;

        static BackgroundRefresh()
        {
            lastSeen = Latest();
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (now < next) return;
            next = now + Interval;

            if (InternalEditorUtility.isApplicationActive) { lastSeen = Latest(); return; }
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;

            DateTime t = Latest();
            if (t <= lastSeen) return;
            lastSeen = t;
            Debug.Log("[BackgroundRefresh] 파일 변경 감지, AssetDatabase.Refresh");
            AssetDatabase.Refresh();
        }

        static DateTime Latest()
        {
            DateTime best = DateTime.MinValue;
            string root = Path.Combine(Application.dataPath, "_Project");
            if (!Directory.Exists(root)) return best;
            foreach (string f in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
            {
                string ext = Path.GetExtension(f);
                if (Array.IndexOf(Extensions, ext) < 0) continue;
                DateTime w = File.GetLastWriteTimeUtc(f);
                if (w > best) best = w;
            }
            return best;
        }
    }
}
#endif
