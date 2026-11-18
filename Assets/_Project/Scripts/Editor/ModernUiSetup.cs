using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Dacapo.EditorTools
{
    /// <summary>
    /// 모던 UI(밤하늘 + 연노랑, 정방형 맵, 숨김 HUD, 별 파티클)를 확인하는 테스트 스테이지와 씬을 만든다.
    /// 기존 Stage01 / StageFinale 은 건드리지 않고, 아래 새 파일만 만들거나 갱신한다.
    ///   Data/Themes/Theme_Night.asset, Data/Stages/Stage_Square.asset, Scenes/Modern.unity
    /// 메뉴: Dacapo > Modern UI > Open Scene
    /// 배치 실행: Unity -batchmode -quit -executeMethod Dacapo.EditorTools.ModernUiSetup.Build
    /// </summary>
    public static class ModernUiSetup
    {
        public const string ThemePath = "Assets/_Project/Data/Themes/Theme_Night.asset";
        public const string StagePath = "Assets/_Project/Data/Stages/Stage_Square.asset";
        public const string ScenePath = "Assets/_Project/Scenes/Modern.unity";
        const string SongSourceStage = "Assets/_Project/Data/Stages/StageFinale.asset";

        // 9x9 정방형. 가운데(S)에서 시작하고 도착점 없이 별(r) 12개를 흩어 둔다.
        public const string Layout =
            "...r.....\n" +
            ".......r.\n" +
            ".r.......\n" +
            ".....r...\n" +
            "..r.S...r\n" +
            "r.....r..\n" +
            "...r.....\n" +
            ".r.....r.\n" +
            "....r....";

        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }
        static Color C(string hex, float alpha) { var c = C(hex); c.a = alpha; return c; }

        [MenuItem("Dacapo/Modern UI/Open Scene")]
        public static void Open()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("Play를 끝낸 뒤 열어 주세요."); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>에디터를 열면서 모던 씬을 열고 바로 플레이한다. (확인용: -executeMethod Dacapo.EditorTools.ModernUiSetup.OpenAndPlay)</summary>
        public static void OpenAndPlay()
        {
            // Build() 안의 에셋 새로고침이 코드를 강제로 다시 불러오면 이 함수의 나머지 줄은 실행되지 못한다.
            // 그래서 예약을 가장 먼저 기록해 두고, 다시 불러온 뒤(ResumeAutoPlay)에도 씬 열기와 플레이를 이어 간다.
            SessionState.SetBool(AutoPlayFlag, true);
            Build();
            EditorSceneManager.OpenScene(ScenePath);
            EditorApplication.delayCall += EnterPlayWhenReady;
        }

        const string AutoPlayFlag = "ModernAutoPlay";

        [InitializeOnLoadMethod]
        static void ResumeAutoPlay()
        {
            if (!SessionState.GetBool(AutoPlayFlag, false)) return;
            EditorApplication.delayCall += () =>
            {
                if (EditorSceneManager.GetActiveScene().path != ScenePath) EditorSceneManager.OpenScene(ScenePath);
                EnterPlayWhenReady();
            };
        }

        // 스크립트 컴파일/임포트가 끝난 뒤에 플레이한다. (플레이 도중 재컴파일되면 화면 객체의 내부 값이 지워진다)
        static double idleSince;

        static void EnterPlayWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating)
            {
                idleSince = 0;
                EditorApplication.delayCall += EnterPlayWhenReady;
                return;
            }
            if (idleSince == 0) idleSince = EditorApplication.timeSinceStartup;
            if (EditorApplication.timeSinceStartup - idleSince < 4.0)   // 조용한 상태가 4초 이어진 뒤에 시작
            {
                EditorApplication.delayCall += EnterPlayWhenReady;
                return;
            }
            SessionState.SetBool(AutoPlayFlag, false);
            EditorApplication.EnterPlaymode();
        }

        public static void Build()
        {
            EnsureFolder("Assets/_Project/Data/Themes");
            EnsureFolder("Assets/_Project/Data/Stages");
            EnsureFolder("Assets/_Project/Scenes");

            var theme = LoadOrCreate<StageTheme>(ThemePath);
            ApplyTheme(theme);
            EditorUtility.SetDirty(theme);

            var stage = LoadOrCreate<StageData>(StagePath);
            ApplyStage(stage, theme);
            EditorUtility.SetDirty(stage);
            AssetDatabase.SaveAssets();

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
            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.stage = stage;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("MODERN_SETUP_DONE " + ScenePath);
        }

        static void ApplyTheme(StageTheme t)
        {
            t.modernUi = true;
            t.background = C("#080D17");
            t.textPrimary = C("#D7D3CD");
            t.textMuted = C("#9A958C");
            t.mapBase = C("#584638", 0.62f);   // 불투명한 판이 아니라 빛이 고인 유리처럼
            t.mapLine = C("#F2BD7F", 0.40f);
            t.starColor = C("#F0CB7A");
            t.ringColor = C("#F2BD7F");
            t.particleColor = C("#F2BD7F");
            t.dustColor = C("#F2BD7F");     // 배경 별 = 모이는 별과 같은 색
            t.glowStrength = 1f;
            t.atmosphere = 1f;
            t.motion = 1f;
            t.filmGrain = 1f;
            t.accent = C("#F2BD7F");
            t.floorFill = Color.clear;
            t.wallFill = C("#080D17", 0.92f);
            // 지나온 길: 복숭아 → 연노랑 → 회색 (면은 아주 옅게만 칠한다)
            t.pathStart = C("#F2BD7F");
            t.pathMid = C("#F0CB7A");
            t.pathEnd = C("#D7D3CD");
            t.repeatPathColor = C("#D7D3CD");
            t.playerBody = C("#D7D3CD");
            // 결과 카드
            t.resultDim = C("#05080F", 0.72f);
            t.resultCard = C("#1B1712");
            t.resultBorder = C("#584638");
            t.failColor = C("#F2BD7F");
            t.starOn = C("#F0CB7A");
            t.starOff = C("#3A3128");
            t.buttonFill = C("#241E17");
            t.buttonBorder = C("#584638");
            t.buttonIcon = C("#D7D3CD");
            t.playFill = C("#F2BD7F");
            t.playIcon = C("#080D17");
        }

        static void ApplyStage(StageData s, StageTheme theme)
        {
            s.stageLabel = "STAGE 1";
            s.title = "별 모으기";
            s.layout = Layout;
            s.theme = theme;
            s.art = null;
            s.requireAllItems = false;
            s.routeFeedback = false;
            s.routeMap = null;
            s.continuousMusic = true;
            s.totalBeats = 47;
            s.bpm = 96;
            // 곡은 최종 스테이지(47박, 96BPM)의 것을 그대로 빌려 쓴다. 파일은 읽기만 한다.
            var source = AssetDatabase.LoadAssetAtPath<StageData>(SongSourceStage);
            if (source != null && source.song != null)
            {
                s.song = source.song;
                s.totalBeats = source.totalBeats;
                s.bpm = source.bpm;
            }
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
