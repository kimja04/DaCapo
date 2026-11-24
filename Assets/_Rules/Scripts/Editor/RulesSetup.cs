using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.Rules.EditorTools
{
    /// <summary>
    /// Dacapo > Rules > Setup Scene : Assets/_Rules/Scenes/Rules.unity 를 만들고 엽니다.
    /// 기존 에셋(테마 Theme_Night)은 읽기만 하고 바꾸지 않습니다.
    /// 이 폴더(Assets/_Rules)는 다른 코드가 참조하지 않으므로 통째로 지워도 기존 프로젝트에 영향이 없습니다.
    /// </summary>
    public static class RulesSetup
    {
        public const string ScenePath = "Assets/_Rules/Scenes/Rules.unity";
        const string ThemePath = "Assets/_Project/Data/Themes/Theme_Night.asset";

        [MenuItem("Dacapo/Rules/Setup Scene")]
        public static void Setup()
        {
            if (!EditorApplication.isPlaying && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>에디터를 열면서 씬을 만들고 바로 플레이합니다. (-executeMethod Dacapo.Rules.EditorTools.RulesSetup.OpenAndPlay)</summary>
        public static void OpenAndPlay()
        {
            Build();
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.delayCall += () => { if (!EditorApplication.isPlaying) EditorApplication.EnterPlaymode(); };
        }

        public static void Build()
        {
            Directory.CreateDirectory("Assets/_Rules/Scenes");
            var theme = AssetDatabase.LoadAssetAtPath<StageTheme>(ThemePath);
            if (theme == null) { Debug.LogError("[Rules] 테마를 찾지 못했습니다: " + ThemePath); return; }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var light = Object.FindAnyObjectByType<Light>();
            if (light != null) Object.DestroyImmediate(light.gameObject);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = theme.background;
            }
            var go = new GameObject("RulesBootstrap");
            var boot = go.AddComponent<RulesBootstrap>();
            boot.theme = theme;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Rules] 씬 준비 완료: " + ScenePath + "  (Play를 눌러 확인)");
        }
    }
}
