using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
namespace Dacapo.EditorTools
{
    public static class FinalePrototype
    {
        public const string StagePath="Assets/_Project/Data/Stages/StageFinale.asset";
        public const string ArtPath="Assets/_Project/Data/Art/Art_Rehearsal.asset";
        public const string ThemePath="Assets/_Project/Data/Themes/Theme_Rehearsal.asset";
        public const string ScenePath="Assets/_Project/Scenes/Finale.unity";
        public const string Solution="UUUURRDDRRRRRRUURRRRDDDDUURRRRRRRDDRRUUUUUURR";
        public const string Layout="....#.....rG\n.##.#.###.#.\n.[....#...#.\n.#.####.#.#.\n....]...#D..\n.##.###.#.#.\nS...#...r...";
        [InitializeOnLoadMethod] static void ScheduleAssets(){EditorApplication.delayCall+=PrepareIfMissing;}
        static void PrepareIfMissing(){if(!EditorApplication.isCompiling&&!EditorApplication.isPlayingOrWillChangePlaymode)Prepare();}
        static Color C(string hex){ColorUtility.TryParseHtmlString(hex,out var c);return c;}
        public static StageData Prepare()
        {
            if(!AssetDatabase.IsValidFolder("Assets/_Project/Data/Art"))AssetDatabase.CreateFolder("Assets/_Project/Data","Art");
            var art=AssetDatabase.LoadAssetAtPath<StageArt>(ArtPath);
            if(art==null){art=ScriptableObject.CreateInstance<StageArt>();AssetDatabase.CreateAsset(art,ArtPath);}
            var theme=AssetDatabase.LoadAssetAtPath<StageTheme>(ThemePath);
            if(theme==null)
            {
                theme=ScriptableObject.CreateInstance<StageTheme>();theme.rehearsalRoom=true;
                theme.background=C("#30231B");theme.floorFill=C("#98744C");theme.floorBorder=C("#3B2A1E");
                theme.wallFill=C("#2A2019");theme.wallMark=C("#6E4E32");theme.goalFill=C("#A35A2F");theme.accent=C("#FFE2A4");
                theme.pathStart=C("#8A81C4");theme.pathMid=C("#B58B9B");theme.pathEnd=C("#E9AE73");
                theme.textPrimary=C("#F1E7CF");theme.textMuted=C("#B7AB90");theme.buttonFill=C("#30231C");theme.buttonBorder=C("#68503A");
                theme.buttonIcon=C("#F1E7CF");theme.playFill=C("#FF9D3C");theme.playIcon=C("#20160F");
                theme.resultCard=C("#33271F");theme.resultBorder=C("#9C784E");theme.visitedBlend=.65f;theme.currentBlend=.6f;
                AssetDatabase.CreateAsset(theme,ThemePath);
            }
            var stage=AssetDatabase.LoadAssetAtPath<StageData>(StagePath);
            if(stage==null)
            {
                stage=ScriptableObject.CreateInstance<StageData>();stage.stageLabel="FINAL STAGE · PROTOTYPE";stage.title="마지막 합주";
                stage.layout=Layout;stage.totalBeats=47;stage.bpm=96;stage.continuousMusic=true;stage.theme=theme;stage.art=art;
                stage.requireAllItems=true;stage.routeFeedback=true;stage.feedbackVolume=.4f;stage.routeSearchNodes=30000;
                AssetDatabase.CreateAsset(stage,StagePath);
            }
            // 프로토타입의 목표를 명시적으로 고정한다. 기존 Stage01에는 적용하지 않는다.
            if(!stage.requireAllItems){stage.requireAllItems=true;EditorUtility.SetDirty(stage);}
            DreamArtSetup.Apply();
            AssetDatabase.SaveAssets();return stage;
        }
        [MenuItem("Dacapo/Finale/Open Prototype %#F9")]
        public static void Open()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){Debug.LogWarning("Play를 종료한 뒤 열어주세요.");return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var stage=Prepare();
            if(!File.Exists(ScenePath))
            {
                if(!AssetDatabase.CopyAsset("Assets/_Project/Scenes/Game.unity",ScenePath))throw new IOException("Game 씬 복사 실패");
            }
            var scene=EditorSceneManager.OpenScene(ScenePath);
            var boot=UnityEngine.Object.FindAnyObjectByType<GameBootstrap>();
            if(boot==null)boot=new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.stage=stage;EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);
            Selection.activeObject=stage;Debug.Log("최종 스테이지 준비: 47박 / D.C.·도돌이표·쉼표 / F2 분석 · F3 청음 피드백");
        }
        [MenuItem("Dacapo/Finale/Select Art Slots")]
        public static void SelectArt(){Prepare();Selection.activeObject=AssetDatabase.LoadAssetAtPath<StageArt>(ArtPath);EditorGUIUtility.PingObject(Selection.activeObject);}
    }
}
