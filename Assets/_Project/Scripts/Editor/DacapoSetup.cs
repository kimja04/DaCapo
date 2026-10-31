using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// Unity 상단 메뉴에 "Dacapo" 항목을 추가하는 에디터 전용 도구.
    /// (Editor 폴더 안의 스크립트는 게임에는 포함되지 않고, 에디터에서만 동작합니다.)
    ///
    /// "Dacapo > Setup Game Scene" 을 누르면
    ///   1) 테마 파일(Theme_CosmicNebula)과 스테이지 파일(Stage01)을 만들고
    ///   2) 게임 씬(Game.unity)을 만들어 GameBootstrap을 배치한 뒤
    ///   3) 그 씬을 열어 줍니다.
    /// 이미 파일이 있으면 덮어쓰지 않고 그대로 사용합니다.
    /// </summary>
    public static class DacapoSetup
    {
        const string DataRoot = "Assets/_Project/Data";
        const string ThemePath = DataRoot + "/Themes/Theme_CosmicNebula.asset";
        const string StagePath = DataRoot + "/Stages/Stage01.asset";
        const string ScenePath = "Assets/_Project/Scenes/Game.unity";

        [MenuItem("Dacapo/Setup Game Scene")]
        public static void SetupGameScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder(DataRoot + "/Themes");
            EnsureFolder(DataRoot + "/Stages");
            EnsureFolder("Assets/_Project/Scenes");

            var theme = LoadOrCreate<StageTheme>(ThemePath);
            var stage = LoadOrCreate<StageData>(StagePath);
            if (stage.theme == null)
            {
                stage.theme = theme;
                EditorUtility.SetDirty(stage);
            }

            // 새 씬: 기본으로 카메라와 조명이 들어 있다. 2D UI 게임이라 조명은 지운다.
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

            var root = new GameObject("GameBootstrap");
            var boot = root.AddComponent<GameBootstrap>();
            boot.stage = stage;

            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = stage;

            EditorUtility.DisplayDialog("Dacapo",
                "준비 완료!\n\n위쪽 가운데 ▶(Play) 버튼을 눌러 Game 탭에서 확인하세요.", "확인");
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var created = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(created, path);
            return created;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
