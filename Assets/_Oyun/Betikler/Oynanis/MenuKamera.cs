using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// Ana menünün kamerası. Ayrı kamera kurmaz: oyunun Main Camera'sını (PS1 çözünürlüğü, sis ve renk ayarıyla) sürer.
/// Menüde kamera sokaktan eve ve lambaya bakar, çok yavaş sağa sola kayar.
/// "Başla" denince kamera Veronica'nın gözüne doğru süzülür, ekran kısa süre kararır (duvardan geçiş görünmez)
/// ve oyun açılır. Yeri ve baktığı nokta "Oynanışı Kur" tarafından evin ve lambanın yerinden hesaplanır.
[DefaultExecutionOrder(200)] // OyuncuKamera'dan ve OyunYoneticisi'nden sonra
public class MenuKamera : MonoBehaviour
{
    [SerializeField, Tooltip("Menüde kameranın durduğu yer (dünya)")] Vector3 konum = new Vector3(-45.5f, 1.5f, -39.5f);
    [SerializeField, Tooltip("Menüde kameranın baktığı nokta (dünya)")] Vector3 hedef = new Vector3(-55f, 2f, -47f);
    [SerializeField, Range(30, 80)] float gorusAcisi = 50f;
    [SerializeField, Tooltip("Yavaş kaymanın genişliği (m)")] float kaymaGenligi = 0.35f;
    [SerializeField, Tooltip("Bir gidiş gelişin süresi (sn)")] float kaymaSuresi = 24f;
    [SerializeField, Tooltip("'Başla'dan sonra göze süzülme ve kararma (sn)")] float gecisSuresi = 0.9f;
    [SerializeField, Tooltip("Oyun açılırken karanlıktan çıkış (sn)")] float acilmaSuresi = 0.5f;
    [SerializeField, Tooltip("Ekranı karartan en üstteki siyah resim")] Image perde;

    /// "Başla"dan oyunun açılmasına kadar doğru.
    public bool Geciyor { get; private set; }

    OyuncuKamera oyuncuKamera;
    Oyuncu oyuncu;
    Camera kam;
    float oyunAcisi;

    void Start()
    {
        GameObject o = GameObject.FindWithTag("Player");
        if (o == null) { enabled = false; return; }
        oyuncuKamera = o.GetComponent<OyuncuKamera>();
        oyuncu = o.GetComponent<Oyuncu>();
        kam = oyuncuKamera.Kamera;
        oyunAcisi = kam.fieldOfView;

        OyunYoneticisi oyun = OyunYoneticisi.Ornek;
        if (oyun != null && oyun.Durum == OyunYoneticisi.Hal.Baslamadi)
        {
            oyuncuKamera.DisKontrol = true;
            kam.fieldOfView = gorusAcisi;
            Perde(0);
            Yerles(0);
        }
        else StartCoroutine(Acil()); // "Yeniden başlat": menü yok, oyun karanlıktan açılır
    }

    void LateUpdate()
    {
        // Finalde kamerayı FinalSahnesi sürer.
        if (OyunYoneticisi.Ornek == null || OyunYoneticisi.Ornek.Durum != OyunYoneticisi.Hal.Baslamadi) return;
        if (oyuncuKamera == null || !oyuncuKamera.DisKontrol || Geciyor) return;
        Yerles(Time.unscaledTime);
    }

    void Yerles(float zaman)
    {
        Quaternion bakis = Quaternion.LookRotation(hedef - konum);
        float kayma = Mathf.Sin(zaman * 2f * Mathf.PI / Mathf.Max(1f, kaymaSuresi)) * kaymaGenligi;
        kam.transform.SetPositionAndRotation(konum + bakis * Vector3.right * kayma, bakis);
    }

    /// Kamerayı oyuncunun gözüne götürür, sonra bitince()'yi çağırır (oyunu başlatır).
    public void OyunaGec(System.Action bitince)
    {
        if (Geciyor) return;
        if (oyuncuKamera == null || !isActiveAndEnabled) { bitince?.Invoke(); return; }
        StartCoroutine(Gec(bitince));
    }

    IEnumerator Gec(System.Action bitince)
    {
        Geciyor = true;
        Vector3 basKonum = kam.transform.position;
        Quaternion basDonus = kam.transform.rotation;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, gecisSuresi))
        {
            float s = Mathf.SmoothStep(0, 1, t);
            Transform kafa = oyuncu.Kafa;
            kam.transform.SetPositionAndRotation(Vector3.Lerp(basKonum, kafa.position, s), Quaternion.Slerp(basDonus, kafa.rotation, s));
            kam.fieldOfView = Mathf.Lerp(gorusAcisi, oyunAcisi, s);
            // Yolun başında görüntü açık, yarısında tam karanlık: kaldırımdaki eşya ve duvar karanlıkta geçilir.
            Perde(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.1f, 0.5f, t)));
            yield return null;
        }
        Perde(1);
        kam.fieldOfView = oyunAcisi;
        oyuncuKamera.DisKontrol = false;
        Geciyor = false;
        bitince?.Invoke();
        yield return Acil();
    }

    IEnumerator Acil()
    {
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / Mathf.Max(0.05f, acilmaSuresi))
        {
            Perde(1f - Mathf.SmoothStep(0, 1, t));
            yield return null;
        }
        Perde(0);
    }

    void Perde(float koyuluk)
    {
        if (perde == null) return;
        perde.color = new Color(0, 0, 0, koyuluk);
        perde.enabled = koyuluk > 0.001f;
    }
}
