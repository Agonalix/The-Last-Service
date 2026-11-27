using UnityEditor;
using UnityEngine;

namespace LastService.EditorTools
{
    /// <summary>
    /// Importación de Resources/Audio: la música se transmite (streaming, Vorbis) para no ocupar memoria;
    /// efectos y voces se descomprimen al cargar para que suenen sin demora. Las voces van en mono.
    /// </summary>
    public class AudioImportSettings : AssetPostprocessor
    {
        const string AudioFolder = "Assets/_Game/Resources/Audio";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioFolder)) return;
            var importer = (AudioImporter)assetImporter;
            var s = importer.defaultSampleSettings;
            if (assetPath.StartsWith(AudioFolder + "/Music"))
            {
                s.loadType = AudioClipLoadType.Streaming;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.6f;
                importer.loadInBackground = true;
            }
            else
            {
                s.loadType = AudioClipLoadType.DecompressOnLoad;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.8f;
                importer.forceToMono = assetPath.StartsWith(AudioFolder + "/Voices");
            }
            importer.defaultSampleSettings = s;
        }
    }
}
