using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>스테이지 선택 화면 씬(StageSelect.unity)을 만든다. 화면 자체는 재생할 때 StageSelectView 가 코드로 그린다</summary>
    public static class StageSelectSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/StageSelect.unity";
        const string ThemePath = "Assets/_Project/Data/Themes/Theme_Night.asset";
        const string StagePath = "Assets/_Project/Data/Stages/V2/ItemShowcase.asset";

        [MenuItem("Dacapo/UI/Build Stage Select Scene")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var theme = AssetDatabase.LoadAssetAtPath<StageTheme>(ThemePath);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = theme != null ? theme.background : Color.black;
            cam.orthographic = true;
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var view = new GameObject("StageSelect").AddComponent<StageSelectView>();
            view.theme = theme;
            // 팀원 스테이지가 들어오기 전까지는 다섯 조각 모두 아이템 확인판 스테이지로 연결해 둔다
            var stage = AssetDatabase.LoadAssetAtPath<ScriptableObject>(StagePath);
            view.slots = new StageSelectView.Slot[StageProgress.Count];
            for (int i = 0; i < view.slots.Length; i++)
                view.slots[i] = new StageSelectView.Slot { title = "스테이지 " + (i + 1), stage = stage, scene = "ItemShowcase" };

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild(ScenePath, 1);
            Debug.Log("[StageSelect] 씬을 만들었습니다: " + ScenePath);
        }

        /// <summary>빌드 씬 목록에 넣는다 (이미 있으면 그대로). index = 넣을 자리 (타이틀 다음)</summary>
        static void AddToBuild(string path, int index)
        {
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            index = Mathf.Clamp(index, 0, list.Count);
            list.Insert(index, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }
    }
}
