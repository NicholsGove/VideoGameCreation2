// How the soundtrack is imported: Vorbis-compressed (the WAV files would
// otherwise make the build about 110 MB larger), kept compressed in memory
// and decoded as it plays, and loaded only when the game first asks for a
// track. Applies to everything under Assets/Resources/Music.
using UnityEditor;
using UnityEngine;

namespace Farrowgate.EditorTools
{
    sealed class MusicImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Music/")) return;
            var imp = (AudioImporter)assetImporter;
            imp.forceToMono = false;
            imp.loadInBackground = true;
            var s = imp.defaultSampleSettings;
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.55f;
            s.preloadAudioData = false;
            imp.defaultSampleSettings = s;
        }
    }
}
