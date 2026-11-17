using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > V2 > Setup Scene
    ///  1) 소리 설정(Audio/V2/StarSoundSettings.asset)이 없으면 만들고 기존 음원 에셋을 연결합니다 (기존 에셋은 읽기만 함).
    ///  2) StarStage01의 Theme·Sound 칸이 비어 있으면 채웁니다.
    ///  3) 씬(Scenes/StarPrototype.unity)을 만들고 StarBootstrap을 배치한 뒤 엽니다.
    /// 이미 있는 설정 에셋은 덮어쓰지 않습니다. 씬이 이미 있으면 다시 만들지 물어봅니다.
    /// </summary>
    public static class StarSceneSetup
    {
        public const string ScenePath = "Assets/_Project/Scenes/StarPrototype.unity";
        public const string SoundPath = "Assets/_Project/Audio/V2/StarSoundSettings.asset";
        const string ThemePath = "Assets/_Project/Data/Themes/Theme_CosmicNebula.asset";
        const string ChordSetPath = "Assets/_Project/Audio/Chords/ChordSet_Eb.asset";
        const string SongPath = "Assets/_Project/Audio/Stage01/Stage01Song.asset";
        const string MixerPath = "Assets/_Project/Audio/DacapoMixer.mixer";
        const string SfxSoftPath = "Assets/_Project/Audio/SFX/sfx_dissonance_soft.wav";
        const string SfxHardPath = "Assets/_Project/Audio/SFX/sfx_dissonance_hard.wav";

        [MenuItem("Dacapo/V2/Setup Scene")]
        public static void Setup()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(StarSolverMenu.DefaultStagePath);
            if (stage == null) { Debug.LogError("StarStage01이 없습니다: " + StarSolverMenu.DefaultStagePath); return; }

            var sound = EnsureSound();
            bool dirty = false;
            if (stage.theme == null) { stage.theme = AssetDatabase.LoadAssetAtPath<StageTheme>(ThemePath); dirty = true; }
            if (stage.sound == null) { stage.sound = sound; dirty = true; }
            if (dirty) EditorUtility.SetDirty(stage);

            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Dacapo V2", ScenePath + "이(가) 이미 있습니다. 새로 만들까요?", "새로 만들기", "그대로 열기"))
            {
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene(ScenePath);
                return;
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var light = Object.FindAnyObjectByType<Light>();
            if (light != null) Object.DestroyImmediate(light.gameObject);
            var cam = Camera.main;
            if (cam != null)
            {
                cam.orthographic = true;
                cam.clearFlags = CameraClearFlags.SolidColor;
                if (stage.theme != null) cam.backgroundColor = stage.theme.background;
            }
            var go = new GameObject("StarBootstrap");
            go.AddComponent<StarBootstrap>().stage = stage;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = stage;
            Debug.Log("[V2] 씬 준비 완료: " + ScenePath + "  (Play를 눌러 확인)");
        }

        static StarSoundSettings EnsureSound()
        {
            var existing = AssetDatabase.LoadAssetAtPath<StarSoundSettings>(SoundPath);
            if (existing != null) return existing;
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Audio/V2")) AssetDatabase.CreateFolder("Assets/_Project/Audio", "V2");
            var s = ScriptableObject.CreateInstance<StarSoundSettings>();
            s.chords = AssetDatabase.LoadAssetAtPath<ChordSet>(ChordSetPath);
            s.backingSong = AssetDatabase.LoadAssetAtPath<StemSong>(SongPath);
            var groups = AssetDatabase.LoadAllAssetsAtPath(MixerPath).OfType<AudioMixerGroup>().ToArray();
            s.backingGroup = groups.FirstOrDefault(g => g.name == "Backing");
            s.chordsGroup = groups.FirstOrDefault(g => g.name == "Chords");
            s.sfxGroup = groups.FirstOrDefault(g => g.name == "SFX");
            s.sfxSoft = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxSoftPath);
            s.sfxHard = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxHardPath);
            AssetDatabase.CreateAsset(s, SoundPath);
            Debug.Log("[V2] 소리 설정을 만들었습니다: " + SoundPath +
                (s.chords == null || s.backingSong == null ? "  ※ 연결하지 못한 음원이 있습니다. Inspector에서 확인하세요." : ""));
            return s;
        }
    }
}
