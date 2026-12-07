using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Dacapo.V2.EditorTools
{
    /// <summary>
    /// Dacapo > V2 > Setup Concept Star Art: 1차본 칸·아이템 그림으로 StarArt 파일을 만들고,
    /// Brain 씬 6개의 StarBootstrap "Art" 칸에 넣고, 공백(_) 테스트 스테이지를 만듭니다.
    /// 다시 실행하면 같은 파일을 갱신합니다. 기존 스테이지 파일과 테마는 건드리지 않습니다.
    /// </summary>
    public static class StarArtSetup
    {
        const string TileDir = "Assets/_Project/Art/Concept/Tiles";
        const string ItemDir = "Assets/_Project/Art/Concept/Items";
        const string LetterDir = "Assets/_Project/Art/Concept/Letters";
        const string HubScene = "Assets/_Project/Scenes/BrainHub.unity";
        public const string ArtPath = "Assets/_Project/Data/Art/V2/StarArt_Concept.asset";
        const string SourceStagePath = "Assets/_Project/Data/Stages/V2/Brain/BrainStage01.asset";
        public const string VoidTestPath = "Assets/_Project/Data/Stages/V2/Design/BrainStage_VoidTest.asset";
        static readonly string[] ItemFiles = { "dacapo", "tie", "syncopation", "glissando", "repeat" };   // ItemKind 순서
        static readonly string[] BrainScenes =
        {
            "Assets/_Project/Scenes/Brain/BrainTutorial.unity",
            "Assets/_Project/Scenes/Brain/BrainStage01.unity",
            "Assets/_Project/Scenes/Brain/BrainStage02.unity",
            "Assets/_Project/Scenes/Brain/BrainStage03.unity",
            "Assets/_Project/Scenes/Brain/BrainStage04.unity",
            "Assets/_Project/Scenes/Brain/BrainStage05.unity",
        };

        // BrainStage01의 바깥 벽을 공백으로 바꾼 맵. 안쪽 벽(#)은 그대로 두어 벽과 공백을 함께 본다.
        const string VoidTestLayout = "___.___\n_*.~#*_\n_.#S#._\n_*...._\n____.*_";

        public const string GuidePath = "Assets/_Project/Data/Stages/V2/Design/ItemGuide_Brain.asset";
        static readonly string[] LessonPaths =
        {
            "Assets/_Project/Data/Stages/V2/Brain/BrainLessonTie.asset",
            "Assets/_Project/Data/Stages/V2/Brain/BrainLessonGlissando.asset",
            "Assets/_Project/Data/Stages/V2/Brain/BrainLessonRepeat.asset",
            "Assets/_Project/Data/Stages/V2/Brain/BrainLessonSyncopation.asset",
            "Assets/_Project/Data/Stages/V2/Brain/BrainTutorial.asset",          // 다카포
        };
        // feature/UI 규격: 판 가로 폭 = 아래 아이템 바 전체 폭(5 × 204 + 4 × 12 = 1068px) → 좌우 여백 (1920 − 1068) / 2 = 426.
        // 배경 종이(x 약 270~1650) 안에 들어가고, 왼쪽 별 개수·남은 이동 표시(최대 약 244px) 자리도 남는다.
        // 합칠 때는 feature/UI의 InventoryBar.ModernTotalWidth를 쓰는 방식으로 바꿔도 같은 값이다.
        const float ConceptSideMargin = 426f;

        [MenuItem("Dacapo/V2/Setup Concept Star Art")]
        public static void Setup()
        {
            var art = CreateArt();
            var guide = CreateItemGuide();
            AssignToBrainScenes(art, guide);
            AssignToHub(art);
            CreateVoidTestStage();
            Debug.Log("StarArtSetup: " + ArtPath + ", " + GuidePath + " 생성, Brain 씬 " + BrainScenes.Length + "개 연결, " + VoidTestPath + " 생성");
        }

        public static ItemGuide CreateItemGuide()
        {
            EnsureFolder("Assets/_Project/Data/Stages/V2/Design");
            var guide = AssetDatabase.LoadAssetAtPath<ItemGuide>(GuidePath);
            if (guide == null)
            {
                guide = ScriptableObject.CreateInstance<ItemGuide>();
                AssetDatabase.CreateAsset(guide, GuidePath);
            }
            guide.lessons = new StarStage[LessonPaths.Length];
            for (int i = 0; i < LessonPaths.Length; i++)
            {
                guide.lessons[i] = AssetDatabase.LoadAssetAtPath<StarStage>(LessonPaths[i]);
                if (guide.lessons[i] == null) Debug.LogWarning("StarArtSetup: 연습 스테이지 없음 " + LessonPaths[i]);
            }
            EditorUtility.SetDirty(guide);
            AssetDatabase.SaveAssets();
            return guide;
        }

        public static StarArt CreateArt()
        {
            EnsureFolder("Assets/_Project/Data/Art/V2");
            var art = AssetDatabase.LoadAssetAtPath<StarArt>(ArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<StarArt>();
                art.cellGap = 0f;   // 1차본 바닥은 오선이 칸 끝까지 이어지므로 칸을 붙인다
                AssetDatabase.CreateAsset(art, ArtPath);
            }
            if (art.boardSideMargin < ConceptSideMargin) art.boardSideMargin = ConceptSideMargin;   // 더 크게 바꿔 둔 값은 유지
            art.floor = LoadSprite(TileDir + "/floor.png");
            art.floorVisited = LoadSprite(TileDir + "/floor_visited.png");
            art.wall = LoadSprite(TileDir + "/wall.png");
            art.player = LoadSprite(TileDir + "/player.png");
            art.star = LoadSprite(TileDir + "/star.png");
            art.start = LoadSprite(TileDir + "/start.png");
            art.lessonGem = LoadSprite(LetterDir + "/lesson_gem.png");
            art.scriptFont = AssetDatabase.LoadAssetAtPath<Font>("Assets/_Project/Art/Fonts/DancingScript.ttf");
            if (art.scriptFont == null) Debug.LogWarning("StarArtSetup: 필기체 폰트 없음 Assets/_Project/Art/Fonts/DancingScript.ttf");
            art.items = new Sprite[StarMap.ItemTypes];
            art.itemIcons = new Sprite[StarMap.ItemTypes];
            for (int i = 0; i < ItemFiles.Length; i++)
            {
                art.items[i] = LoadSprite(ItemDir + "/item_" + ItemFiles[i] + ".png");
                art.itemIcons[i] = LoadSprite(ItemDir + "/item_" + ItemFiles[i] + "_white.png");
            }
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            return art;
        }

        /// <summary>
        /// 씬 파일의 StarBootstrap에 art 줄과 itemGuide 줄을 넣는다 (이미 있으면 바꾼다).
        /// 씬을 열어 다시 저장하지 않으므로 다른 줄은 바뀌지 않는다.
        /// </summary>
        public static void AssignToBrainScenes(StarArt art, ItemGuide guide)
        {
            foreach (var path in BrainScenes)
            {
                if (!File.Exists(path)) { Debug.LogWarning("StarArtSetup: 씬 없음 " + path); continue; }
                string text = File.ReadAllText(path);
                // background 줄이 없는 씬(배경을 허브가 넣어 주는 BrainTutorial)은 hubScene 줄 아래에 넣는다
                string updated = SetField(text, "art", art, "background", "hubScene");
                updated = SetField(updated, "itemGuide", guide, "art");
                if (updated == null) { Debug.LogWarning("StarArtSetup: StarBootstrap 줄을 못 찾음 " + path); continue; }
                if (updated != text) File.WriteAllText(path, updated);
            }
            AssetDatabase.Refresh();
        }

        /// <summary>"  field: {에셋}" 줄을 바꾸거나, 없으면 anchors 중 처음 찾은 줄 바로 아래에 넣는다. 둘 다 없으면 null</summary>
        static string SetField(string text, string field, Object asset, params string[] anchors)
        {
            if (text == null) return null;
            string guid = AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(asset));
            string line = "  " + field + ": {fileID: 11400000, guid: " + guid + ", type: 2}";
            if (Regex.IsMatch(text, @"(?m)^  " + field + @": "))
                return Regex.Replace(text, @"(?m)^  " + field + @": .*?(\r?)$", line + "$1");
            foreach (var anchor in anchors)
                if (Regex.IsMatch(text, @"(?m)^  " + anchor + @": "))
                    return Regex.Replace(text, @"(?m)^(  " + anchor + @": .*?)(\r?)$", "$1$2\n" + line + "$2");
            return null;
        }

        /// <summary>
        /// 허브 씬에 선택 창 그림을 연결한다: BrainHub의 art 줄, 노드 01~05의 letterImage 줄(편지지 1~5).
        /// 노드 블록의 nodeImage 줄 순서가 [튜토리얼, 01, 02, 03, 04, 05]라서 첫 번째(튜토리얼)는 건너뛴다. 줄 단위로만 고친다.
        /// </summary>
        public static void AssignToHub(StarArt art)
        {
            if (!File.Exists(HubScene)) { Debug.LogWarning("StarArtSetup: 허브 씬 없음 " + HubScene); return; }
            string text = File.ReadAllText(HubScene);
            string updated = SetField(text, "art", art, "brainImage");
            if (updated == null) { Debug.LogWarning("StarArtSetup: 허브 씬에서 brainImage 줄을 못 찾음"); return; }

            var letters = new string[5];
            for (int i = 0; i < 5; i++)
            {
                var sprite = LoadSprite(LetterDir + "/stage_letter_0" + (i + 1) + ".png");
                letters[i] = sprite == null ? null : "    letterImage: {fileID: 21300000, guid: " + AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(sprite)) + ", type: 3}";
            }
            updated = Regex.Replace(updated, @"(?m)^    letterImage: .*\r?\n", "");   // 다시 실행할 때를 위해 기존 줄을 지우고 새로 넣는다
            int index = -1;
            updated = Regex.Replace(updated, @"(?m)^(    nodeImage: .*?)(\r?)$", m =>
            {
                index++;
                int letter = index - 1;   // 0번째는 튜토리얼 노드
                if (letter < 0 || letter >= letters.Length || letters[letter] == null) return m.Value;
                return m.Groups[1].Value + m.Groups[2].Value + "\n" + letters[letter] + m.Groups[2].Value;
            });
            if (updated != text) File.WriteAllText(HubScene, updated);
            AssetDatabase.Refresh();
        }

        public static StarStage CreateVoidTestStage()
        {
            EnsureFolder("Assets/_Project/Data/Stages/V2/Design");
            if (AssetDatabase.LoadAssetAtPath<StarStage>(VoidTestPath) == null)
                AssetDatabase.CopyAsset(SourceStagePath, VoidTestPath);
            var stage = AssetDatabase.LoadAssetAtPath<StarStage>(VoidTestPath);
            stage.stageLabel = "VOID TEST";
            stage.title = "공백 테스트";
            stage.layout = VoidTestLayout;
            EditorUtility.SetDirty(stage);
            AssetDatabase.SaveAssets();
            return stage;
        }

        static Sprite LoadSprite(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) { Debug.LogWarning("StarArtSetup: 그림 없음 " + path); return null; }
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteImportMode != SpriteImportMode.Single || importer.mipmapEnabled)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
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
