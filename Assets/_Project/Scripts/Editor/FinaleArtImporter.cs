using UnityEditor;
namespace Dacapo.EditorTools
{
    /// <summary>이 폴더에 새로 가져온 그림만 설정. 기존 에셋 설정은 변경하지 않는다.</summary>
    public class FinaleArtImporter : AssetPostprocessor
    {
        void OnPreprocessTexture()
        {
            if(!assetPath.StartsWith("Assets/_Project/Art/"))return;
            var importer=(TextureImporter)assetImporter;
            if(!importer.importSettingsMissing)return;
            importer.textureType=TextureImporterType.Sprite;
            importer.spriteImportMode=SpriteImportMode.Single;
            importer.alphaIsTransparency=true;
            importer.mipmapEnabled=false;
        }
    }
}
