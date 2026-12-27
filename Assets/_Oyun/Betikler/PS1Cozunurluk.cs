using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Kameraya takılır. Sahneyi düşük çözünürlükte çizdirir, URP sonucu
/// Nearest (URP_Oyun varlığındaki "Upscaling Filter") ile ekrana büyütür.
/// Screen Space - Overlay tuvaller büyütmeden sonra çizildiği için UI net kalır.
[RequireComponent(typeof(Camera))]
public class PS1Cozunurluk : MonoBehaviour
{
    public enum IcCozunurluk { _640x360 = 360, _480x270 = 270 }

    [Tooltip("Sahnenin iç çözünürlüğü. 640x360 = varsayılan, 480x270 = daha kaba PS1 görünümü.")]
    [SerializeField] IcCozunurluk cozunurluk = IcCozunurluk._640x360;

    /// Menüden değiştirmek için: PS1Cozunurluk.Secim = PS1Cozunurluk.IcCozunurluk._480x270
    public static IcCozunurluk? Secim;

    Camera kamera;
    UniversalRenderPipelineAsset urp;
    float eskiOlcek;

    void OnEnable()
    {
        kamera = GetComponent<Camera>();
        urp = UniversalRenderPipeline.asset;
        eskiOlcek = urp.renderScale;
    }

    void Update()
    {
        // Tam sayı kat: her oyun pikseli ekranda eşit kare olur (1080p'de 640x360 için 3x3, 480x270 için 4x4).
        int hedefYukseklik = (int)(Secim ?? cozunurluk);
        int kat = Mathf.Max(1, Mathf.RoundToInt((float)kamera.pixelHeight / hedefYukseklik));
        float olcek = 1f / kat;
        if (!Mathf.Approximately(urp.renderScale, olcek)) urp.renderScale = olcek;
    }

    void OnDisable()
    {
        // renderScale bir proje dosyasında durur; editörde Play'den çıkınca eski değere dön.
        urp.renderScale = eskiOlcek;
    }
}
