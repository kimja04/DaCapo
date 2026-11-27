using UnityEditor;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// 개발 편의: 재생 중에 코드나 스테이지 에셋이 바뀌면 재생을 멈췄다가 같은 씬으로 다시 재생합니다. 아이템 확인판 씬을 열어 둔 채 재생 전이면 바로 재생합니다.
    /// 화면은 재생 시작 때 한 번 만들어지므로, 이렇게 해야 고친 내용이 바로 보입니다. (메뉴 Dacapo > Replay On Change로 끄고 켬)
    /// </summary>
    [InitializeOnLoad]
    static class ReplayOnChange
    {
        const string Menu = "Dacapo/Replay On Change";
        const string PrefKey = "Dacapo.ReplayOnChange";
        const string Pending = "Dacapo.ReplayOnChange.Pending";
        const string ShowcaseScene = "Assets/_Project/Scenes/ItemShowcase.unity";

        static bool Enabled { get { return EditorPrefs.GetBool(PrefKey, true); } }

        static ReplayOnChange()
        {
            AssemblyReloadEvents.afterAssemblyReload += Restart;
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Pending, false))
                {
                    SessionState.SetBool(Pending, false);
                    EditorApplication.delayCall += EditorApplication.EnterPlaymode;
                }
            };
        }

        public static void Restart()
        {
            if (!Enabled || EditorApplication.isCompiling) return;
            if (!EditorApplication.isPlayingOrWillChangePlaymode)
            {
                // 재생 전이어도 아이템 확인판 씬을 열어 둔 상태라면 바로 재생해서 바뀐 화면을 보여 준다
                if (UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene().path == ShowcaseScene)
                    EditorApplication.delayCall += EditorApplication.EnterPlaymode;
                return;
            }
            if (!EditorApplication.isPlaying) return;
            SessionState.SetBool(Pending, true);
            EditorApplication.delayCall += EditorApplication.ExitPlaymode;
        }

        [MenuItem(Menu)]
        static void Toggle() { EditorPrefs.SetBool(PrefKey, !Enabled); }

        [MenuItem(Menu, true)]
        static bool ToggleCheck() { UnityEditor.Menu.SetChecked(Menu, Enabled); return true; }
    }

    /// <summary>재생 중에 스테이지 데이터(맵 등)가 바뀌어도 다시 재생</summary>
    sealed class ReplayOnStageChange : AssetPostprocessor
    {
        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            foreach (var path in imported)
                if (path.StartsWith("Assets/_Project/Data/Stages/")) { ReplayOnChange.Restart(); return; }
        }
    }
}
