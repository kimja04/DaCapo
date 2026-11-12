using System.IO;
using UnityEditor;
using UnityEngine;
namespace Dacapo.EditorTools
{
    /// <summary>
    /// 꿈속 연습실 그림(Assets/_Project/Art/Dream/*.png)을 Art_Rehearsal 의 칸에 자동으로 끼워 넣는다.
    /// 그림 파일을 같은 이름으로 덮어쓰면 다음 실행 때 그대로 반영된다. (Tools/ArtGen/render.sh 로 다시 만들 수도 있음)
    /// </summary>
    public static class DreamArtSetup
    {
        public const string Folder="Assets/_Project/Art/Dream/";
        static Sprite Load(string name){return AssetDatabase.LoadAssetAtPath<Sprite>(Folder+name+".png");}

        static void Configure(string name)
        {
            string path=Folder+name+".png";
            var imp=AssetImporter.GetAtPath(path) as TextureImporter;
            if(imp==null)return;
            bool big=name.StartsWith("board")||name=="bg";
            bool dirty=imp.textureType!=TextureImporterType.Sprite||imp.spriteImportMode!=SpriteImportMode.Single||imp.mipmapEnabled
                ||imp.maxTextureSize!=4096||imp.textureCompression!=TextureImporterCompression.Uncompressed||imp.wrapMode!=TextureWrapMode.Clamp
                ||imp.filterMode!=FilterMode.Bilinear||imp.alphaIsTransparency!=(name!="bg");
            if(!dirty)return;
            imp.textureType=TextureImporterType.Sprite;imp.spriteImportMode=SpriteImportMode.Single;
            imp.mipmapEnabled=false;imp.maxTextureSize=4096;imp.textureCompression=TextureImporterCompression.Uncompressed;
            imp.wrapMode=TextureWrapMode.Clamp;imp.filterMode=FilterMode.Bilinear;imp.alphaIsTransparency=name!="bg";
            imp.spritePixelsPerUnit=100;
            imp.SaveAndReimport();
        }

        [MenuItem("Dacapo/Finale/Apply Dream Art")]
        public static void Apply()
        {
            if(!Directory.Exists(Folder.TrimEnd('/')))return;
            string[] names={"bg","board_color","board_gray","furn_color","furn_gray","item_r","item_open","item_close","item_dc","goal","beam","start","player","hint_box","hint_arrow","note_0","note_1","note_2"};
            foreach(var n in names)Configure(n);
            var art=AssetDatabase.LoadAssetAtPath<StageArt>(FinalePrototype.ArtPath);
            var theme=AssetDatabase.LoadAssetAtPath<StageTheme>(FinalePrototype.ThemePath);
            if(art==null||Load("board_color")==null||Load("board_gray")==null)return;

            art.background=Load("bg");art.boardColor=Load("board_color");art.boardGray=Load("board_gray");
            art.boardPad=16f/84f;art.boardSlab=24f/84f;art.boardPadTop=72f/84f;art.furnExtend=60f/84f;
            art.furnColor=Load("furn_color");art.furnGray=Load("furn_gray");
            art.floor=null;art.wall=null;
            art.rest=Load("item_r");art.repeatStart=Load("item_open");art.repeatEnd=Load("item_close");art.daCapo=Load("item_dc");
            art.goal=Load("goal");art.goalBeam=Load("beam");art.start=Load("start");art.player=Load("player");
            art.hintBox=Load("hint_box");art.hintArrow=Load("hint_arrow");
            art.noteGlyphs=new[]{Load("note_0"),Load("note_1"),Load("note_2")};
            art.itemScale=1.5f;art.goalScale=2f;art.startScale=1f;art.playerScale=2f;
            EditorUtility.SetDirty(art);

            if(theme!=null)
            {
                theme.rehearsalRoom=false;
                theme.background=C("#02030B");
                theme.pathStart=C("#8A81C4");theme.pathMid=C("#B58B9B");theme.pathEnd=C("#E9AE73");theme.repeatPathColor=C("#62D5BC");
                theme.textPrimary=C("#F4EEFF");theme.textMuted=C("#CFC8FF");
                theme.resultDim=new Color(0.02f,0.015f,0.08f,0.38f);
                theme.lightGlowAlpha=0.55f;theme.lightFlash=0.35f;
                EditorUtility.SetDirty(theme);
            }
            ApplySong();
            AssetDatabase.SaveAssets();
        }

        /// <summary>마지막 합주 전용 음원(96BPM·47박 = 29.375초)을 스테이지에 연결한다. (Tools/MusicGen/compose.py 로 만든 파일)</summary>
        public const string SongPath="Assets/_Project/Audio/Finale_Dream_96bpm.wav";
        static void ApplySong()
        {
            var importer=AssetImporter.GetAtPath(SongPath) as AudioImporter;
            if(importer==null)return;
            var settings=importer.defaultSampleSettings;
            if(settings.loadType!=AudioClipLoadType.DecompressOnLoad||settings.compressionFormat!=AudioCompressionFormat.PCM)
            {
                // 피치 변형 클립을 만들려면 원본 샘플을 읽을 수 있어야 하므로 압축하지 않고 메모리에 풀어 둔다.
                settings.loadType=AudioClipLoadType.DecompressOnLoad;settings.compressionFormat=AudioCompressionFormat.PCM;
                settings.preloadAudioData=true;importer.defaultSampleSettings=settings;importer.SaveAndReimport();
            }
            var clip=AssetDatabase.LoadAssetAtPath<AudioClip>(SongPath);
            var stage=AssetDatabase.LoadAssetAtPath<StageData>(FinalePrototype.StagePath);
            if(clip==null||stage==null)return;
            if(stage.song!=clip||!stage.smoothMusicPause){stage.song=clip;stage.smoothMusicPause=true;EditorUtility.SetDirty(stage);}
        }
        static Color C(string hex){ColorUtility.TryParseHtmlString(hex,out var c);return c;}
    }
}
