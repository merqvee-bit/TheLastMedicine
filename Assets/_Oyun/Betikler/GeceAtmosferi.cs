using UnityEngine;
using UnityEngine.Rendering;

/// Gecenin ışık, sis ve gökyüzü ayarları tek yerde.
/// Inspector'da değer değişince sahne hemen güncellenir.
/// Renk ayarı (kontrast, doygunluk, kumlanma) "Renk_Ayari" objesindeki Volume'dadır.
[ExecuteAlways]
public class GeceAtmosferi : MonoBehaviour
{
    static readonly int TepeRengi = Shader.PropertyToID("_TepeRengi");

    [Header("Ay ışığı (yönü: Ay_Isigi objesini döndür)")]
    [SerializeField] Light ayIsigi;
    [SerializeField] Color ayRengi = new Color(0.62f, 0.72f, 0.86f);
    [SerializeField, Range(0f, 2f)] float aySiddeti = 1.1f;

    [Header("Gölgede kalan yerlerin rengi")]
    [SerializeField] Color ortamRengi = new Color(0.23f, 0.27f, 0.34f);

    [Header("Sis (metre)")]
    [SerializeField] Color sisRengi = new Color(0.19f, 0.235f, 0.27f);
    [SerializeField, Min(0f)] float sisBaslangici = 4f;
    [SerializeField, Min(1f)] float sisBitisi = 75f;

    [Header("Gökyüzü (ufuk, sis renginde başlar)")]
    [SerializeField] Material gokyuzu;
    [SerializeField] Color gokyuzuTepeRengi = new Color(0.075f, 0.1f, 0.14f);

    void OnEnable() => Uygula();
    void OnValidate() => Uygula();

    void Uygula()
    {
        // SAHNE.md, ortam sözleşmesi: "Ortam" kökü varken sis, ışık ve gökyüzünü OrtamYonetici belirler; bu yalnız yedektir.
        if (FindAnyObjectByType<OrtamYonetici>(FindObjectsInactive.Include) != null) return;
        if (ayIsigi != null)
        {
            ayIsigi.color = ayRengi;
            ayIsigi.intensity = aySiddeti;
        }

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ortamRengi;

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = sisRengi;
        RenderSettings.fogStartDistance = sisBaslangici;
        RenderSettings.fogEndDistance = sisBitisi;

        if (gokyuzu != null)
        {
            gokyuzu.SetColor(TepeRengi, gokyuzuTepeRengi);
            RenderSettings.skybox = gokyuzu;
        }
    }
}
