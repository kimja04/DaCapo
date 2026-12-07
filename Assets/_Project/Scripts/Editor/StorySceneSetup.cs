#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using Dacapo.Story;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// 메뉴 Dacapo > Story > Build Story Scenes
    /// 글씨체 에셋, 프롤로그·엔딩 씬을 만들고 빌드 목록에 넣은 뒤, 시작 화면과 선택 화면에 연결한다.
    /// </summary>
    public static class StorySceneSetup
    {
        const string FontDir = "Assets/_Project/Art/Fonts/";
        const string FontAsset = "Assets/_Project/Resources/StoryFonts.asset";
        const string SceneDir = "Assets/_Project/Scenes/Story/";
        const string TitleScene = "Assets/_Project/Scenes/Title.unity";
        const string SelectScene = "Assets/_Project/Scenes/StageSelect.unity";

        [MenuItem("Dacapo/Story/Build Story Scenes")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            EnsureFonts();
            Directory.CreateDirectory(SceneDir);
            string prologue = CreateScene("Story_Prologue", StoryCutscene.Sequence.Prologue);
            string ending = CreateScene("Story_Ending", StoryCutscene.Sequence.Ending);
            AddToBuild(prologue, 1);
            AddToBuild(ending, 2);
            LinkTitle("Story_Prologue");
            LinkStageSelect("Story_Ending");
            AssetDatabase.SaveAssets();
            Debug.Log("[StorySceneSetup] 스토리 씬을 만들고 연결했습니다.");
        }

        static void EnsureFonts()
        {
            Directory.CreateDirectory("Assets/_Project/Resources");
            var data = AssetDatabase.LoadAssetAtPath<StoryFonts>(FontAsset);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<StoryFonts>();
                AssetDatabase.CreateAsset(data, FontAsset);
            }
            data.pen = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "NanumPenScript-Regular.ttf");
            data.myeongjo = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "NanumMyeongjo-Regular.ttf");
            data.myeongjoBold = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "NanumMyeongjo-ExtraBold.ttf");
            if (data.pen == null || data.myeongjo == null || data.myeongjoBold == null)
                Debug.LogWarning("[StorySceneSetup] 글씨체 파일을 아직 못 읽었습니다: " + FontDir);
            EditorUtility.SetDirty(data);
        }

        static string CreateScene(string name, StoryCutscene.Sequence seq)
        {
            string path = SceneDir + name + ".unity";
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            cam.tag = "MainCamera";
            var c = cam.GetComponent<Camera>();
            c.clearFlags = CameraClearFlags.SolidColor;
            c.backgroundColor = Color.black;
            var go = new GameObject("Story");
            go.AddComponent<StoryCutscene>().sequence = seq;
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        static void AddToBuild(string path, int index)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < list.Count; i++) if (list[i].path == path) { list[i] = new EditorBuildSettingsScene(path, true); EditorBuildSettings.scenes = list.ToArray(); return; }
            list.Insert(Mathf.Min(index, list.Count), new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void LinkTitle(string sceneName)
        {
            var scene = EditorSceneManager.OpenScene(TitleScene, OpenSceneMode.Single);
            var title = Object.FindAnyObjectByType<SimpleTitleScreen>();
            if (title == null) { Debug.LogWarning("[StorySceneSetup] Title 씬에서 SimpleTitleScreen 을 못 찾았습니다."); return; }
            var so = new SerializedObject(title);
            so.FindProperty("cutsceneScene").stringValue = sceneName;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void LinkStageSelect(string sceneName)
        {
            var scene = EditorSceneManager.OpenScene(SelectScene, OpenSceneMode.Single);
            var view = Object.FindAnyObjectByType<StageSelectView>();
            if (view == null) { Debug.LogWarning("[StorySceneSetup] StageSelect 씬에서 StageSelectView 를 못 찾았습니다."); return; }
            var so = new SerializedObject(view);
            so.FindProperty("endingScene").stringValue = sceneName;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }
}
#endif
