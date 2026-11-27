using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastService.EditorTools
{
    /// <summary>
    /// Import automático del arte en Assets/_Game/Resources/Art: Sprite, sin compresión ni mipmaps.
    /// La UI (Art/UI) es pixel art: filtro Point y bordes 9-slice para estirar paneles y botones.
    /// </summary>
    public class ArtImportSettings : AssetPostprocessor
    {
        public const string ArtFolder = "Assets/_Game/Resources/Art";
        const string UiFolder = ArtFolder + "/UI";
        const string ScreensFolder = ArtFolder + "/Screens";
        const string BoardFolder = ArtFolder + "/Board";

        // Bordes 9-slice en píxeles (izq, abajo, der, arriba)
        static readonly Dictionary<string, int> Borders = new Dictionary<string, int>
        {
            { "dialogue_box", 28 }, { "nameplate", 16 }, { "button_normal", 16 }, { "button_highlighted", 16 },
            { "button_pressed", 16 }, { "paper", 48 }, { "clue_card", 24 }, { "corkboard", 40 },
            // Corcho de Anotaciones (Art/Board)
            { "deduction_card", 24 }, { "strike", 4 },
        };

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(ArtFolder)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = 100;
            ti.mipmapEnabled = false;
            ti.alphaIsTransparency = true;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;

            // Pantallas completas (1920x1080): comprimidas para que el build web no pese de más.
            if (assetPath.StartsWith(ScreensFolder))
            {
                ti.textureCompression = TextureImporterCompression.Compressed;
                ti.maxTextureSize = 2048;
            }

            // Corcho: el marco, chinches y papeles son pixel art (Point); fotos y pistas ilustradas, Bilinear.
            string file = Path.GetFileNameWithoutExtension(assetPath);
            bool boardPixel = assetPath.StartsWith(BoardFolder) && !file.StartsWith("clue_") && !file.StartsWith("photo_")
                && file != "likes_sheet" && file != "thread_curve"; // estas se escalan: mejor suavizadas
            bool ui = assetPath.StartsWith(UiFolder) || boardPixel;
            ti.filterMode = ui ? FilterMode.Point : FilterMode.Bilinear; // fondos/retratos de IA: Bilinear
            if (assetPath.StartsWith(BoardFolder))
            {
                // Malla rectangular completa: necesaria para el hilo repetido (Tiled) y para escalar sin recortes.
                var full = new TextureImporterSettings();
                ti.ReadTextureSettings(full);
                full.spriteMeshType = SpriteMeshType.FullRect;
                ti.SetTextureSettings(full);
            }
            if (ui && Borders.TryGetValue(Path.GetFileNameWithoutExtension(assetPath), out var b))
            {
                var settings = new TextureImporterSettings();
                ti.ReadTextureSettings(settings);
                settings.spriteMeshType = SpriteMeshType.FullRect;
                settings.spriteBorder = new Vector4(b, b, b, b);
                ti.SetTextureSettings(settings);
            }
        }
    }
}
