using UnityEditor;
using UnityEngine;

/// Oynanış seslerinin içe alma kuralı (Assets/_Oyun/Sesler; Ortam klasörü ortam sohbetinindir, ona dokunmaz).
///   - Kısa efektler (WAV): bellekte açık durur (Decompress On Load), çalarken gecikmez; tek kanal (3B'de çalanlar mono olmalı).
///   - Döngüler ve müzik (OGG): sıkıştırılmış durur (Compressed In Memory), bellek az harcar. Müzik çift kanal kalır.
///   Hepsi Vorbis, kalite 0,6: build küçük kalır.
public class SesKurali : AssetPostprocessor
{
    const string Klasor = "Assets/_Oyun/Sesler/";

    public override uint GetVersion() => 2;

    void OnPreprocessAudio()
    {
        if (!assetPath.StartsWith(Klasor) || assetPath.StartsWith(Klasor + "Ortam/")) return;
        AudioImporter ses = (AudioImporter)assetImporter;
        bool dongu = assetPath.EndsWith(".ogg");
        ses.forceToMono = !assetPath.StartsWith(Klasor + "Muzik/");
        ses.loadInBackground = false;
        AudioImporterSampleSettings ayar = ses.defaultSampleSettings;
        ayar.loadType = dongu ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        ayar.compressionFormat = AudioCompressionFormat.Vorbis;
        ayar.quality = 0.6f;
        ayar.preloadAudioData = true;   // kapaliyken ses ilk calmada yuklenir, Web'de gecikir
        ses.defaultSampleSettings = ayar;
    }
}
