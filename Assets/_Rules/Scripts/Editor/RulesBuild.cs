using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Dacapo.Rules.EditorTools
{
    /// <summary>
    /// Dacapo > Rules > Build Windows Player / Build Mac Player : 규칙 퍼즐만 담은 실행 파일을 만듭니다. 팀원에게 파일로 보내 해 볼 수 있게 하는 용도.
    /// 씬은 Rules.unity 하나만 넣고, 창 크기는 조절 가능한 1440x810으로 시작합니다.
    /// 윈도우용은 Unity Hub에서 6000.6.7f1에 "Windows Build Support (Mono)" 모듈이 설치되어 있어야 합니다.
    /// 배치 실행: Unity -batchmode -quit -projectPath . -executeMethod Dacapo.Rules.EditorTools.RulesBuild.BuildWindows -buildOut Builds/Win
    /// </summary>
    public static class RulesBuild
    {
        [MenuItem("Dacapo/Rules/Build Mac Player")]
        public static void BuildMacMenu() { BuildMac(); }

        [MenuItem("Dacapo/Rules/Build Windows Player")]
        public static void BuildWindowsMenu() { BuildWindows(); }

        static void KeepShader(string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) { Debug.LogWarning("[Build] 셰이더를 찾지 못했습니다: " + shaderName); return; }
            var gs = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>("ProjectSettings/GraphicsSettings.asset");
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        public static void BuildMac() { Build(BuildTarget.StandaloneOSX, "Builds/Mac", "DaCapoRules.app"); }

        public static void BuildWindows() { Build(BuildTarget.StandaloneWindows64, "Builds/Win", "DaCapoRules.exe"); }

        static void Build(BuildTarget target, string defaultOut, string fileName)
        {
            string outDir = defaultOut;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++) if (args[i] == "-buildOut") outDir = args[i + 1];

            RulesSetup.Build();   // Rules.unity를 새로 만들어 저장

            PlayerSettings.productName = "DaCapoRules";
            PlayerSettings.companyName = "DaCapo";
            PlayerSettings.defaultScreenWidth = 1440;
            PlayerSettings.defaultScreenHeight = 810;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
            if (target == BuildTarget.StandaloneOSX) try { EditorUserBuildSettings.SetPlatformSettings("OSXUniversal", "Architecture", "x64arm64"); } catch (Exception e) { Debug.LogWarning("[Build] 아키텍처 설정 실패: " + e.Message); }

            // 빌드에서 후처리 블룸 셰이더가 잘려 나가 경고가 계속 뜨므로 항상 포함시킨다
            KeepShader("Hidden/Universal Render Pipeline/Bloom");

            Directory.CreateDirectory(outDir);
            var opt = new BuildPlayerOptions
            {
                scenes = new[] { RulesSetup.ScenePath },
                locationPathName = Path.Combine(outDir, fileName),
                target = target,
                options = BuildOptions.None,
            };
            var report = BuildPipeline.BuildPlayer(opt);
            var s = report.summary;
            Debug.Log("[Build] 결과: " + s.result + "  크기 " + (s.totalSize / 1048576f).ToString("F1") + "MB  오류 " + s.totalErrors + "  경고 " + s.totalWarnings + "  시간 " + s.totalTime);
            if (Application.isBatchMode) EditorApplication.Exit(s.result == UnityEditor.Build.Reporting.BuildResult.Succeeded ? 0 : 1);
        }
    }
}
