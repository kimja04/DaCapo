using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    internal static class BrainPlayStart
    {
        const string TitlePath = "Assets/_Project/Scenes/Title.unity";
        const string CurrentSceneKey = "DaCapo.PlayCurrentScene";
        const string MenuPath = "Dacapo/V2/현재 씬에서 시작";

        [InitializeOnLoadMethod]
        static void Initialize()
        {
            if (!Application.isBatchMode)
                EditorApplication.delayCall += Apply;
        }

        [MenuItem(MenuPath)]
        static void ToggleCurrentScene()
        {
            SessionState.SetBool(CurrentSceneKey, !SessionState.GetBool(CurrentSceneKey, false));
            Apply();
        }

        [MenuItem(MenuPath, true)]
        static bool Validate()
        {
            Menu.SetChecked(MenuPath, SessionState.GetBool(CurrentSceneKey, false));
            return !EditorApplication.isPlayingOrWillChangePlaymode;
        }

        static void Apply()
        {
            EditorSceneManager.playModeStartScene = SessionState.GetBool(CurrentSceneKey, false)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(TitlePath);
        }
    }
}