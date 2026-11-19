using UnityEditor;
using UnityEngine;

namespace LastService.EditorTools
{
    /// <summary>Import automático del arte en Assets/_Game/Resources/Art: Sprite, sin compresión ni mipmaps.</summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        public const string ArtFolder = "Assets/_Game/Resources/Art";

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.filterMode = FilterMode.Bilinear; // el arte de IA no tiene grilla de píxel exacta
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
        }
    }
}
