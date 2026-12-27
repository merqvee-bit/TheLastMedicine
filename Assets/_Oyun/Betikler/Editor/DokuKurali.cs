using UnityEditor;
using UnityEngine;

/// Assets/_Oyun altına gelen her doku PS1 ayarlarıyla içe alınır:
/// Point filtre (keskin piksel), mipmap yok, sıkıştırma yok.
public class DokuKurali : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith("Assets/_Oyun/")) return;

        var ayar = (TextureImporter)assetImporter;
        ayar.filterMode = FilterMode.Point;
        ayar.mipmapEnabled = false;
        ayar.textureCompression = TextureImporterCompression.Uncompressed;
    }
}
