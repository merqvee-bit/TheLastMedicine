using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// Ana menüden "Başla" denince oynayan kısa açılış (Belgeler/Notlar/final_sozlesme.md, AÇILIŞ SAHNESİ): Veronica annesinin
/// başında oturur, konuşurlar, kalkıp kapıya döner; oyun oradan başlar. E ya da Boşluk geçer.
/// OyunYoneticisi "Acilis" durumundayken çalışır; "Yeniden başlat" ve FikirAyarlari.acilisSahnesi kapalıyken hiç başlamaz.
/// Oturma kadrajı FinalSahnesi'nindir. Annenin kaydı SesAyarlari.acilis'te; yoksa yalnız yazı çıkar.
public class AcilisSahnesi : MonoBehaviour
{
    [Serializable]
    public class Satir
    {
        [Tooltip("Annenin kaçıncı kaydı (0, 1, 2); -1 ve -2: Veronica'nın birinci ve ikinci sözü")] public int kayit;
        [TextArea] public string metin;
    }

    [SerializeField] Satir[] konusma =
    {
        new Satir { kayit = 0, metin = "Yine uyumadın, değil mi?" },
        new Satir { kayit = -1, metin = "Ateşin düşmüyor. İlacın bitti anne." },
        new Satir { kayit = 1, metin = "Hastanede kalmıştır belki... Ama dışarısı çok tehlikeli." },
        new Satir { kayit = -2, metin = "Çabuk dönerim. Telsiz yanında dursun." },
        new Satir { kayit = 2, metin = "Söz ver bana. Geri dön." },
    };
    [Header("Süreler (sn)")]
    [SerializeField, Tooltip("İlk cümleden önceki sessizlik")] float bas = 1.5f;
    [SerializeField, Tooltip("İki cümlenin arası")] float ara = 0.5f;
    [SerializeField, Tooltip("Yazı en az bu kadar durur")] float enAzYazi = 2.6f;
    [SerializeField, Tooltip("Yazının okunma hızı (harf/sn)")] float okuma = 14f;
    [SerializeField, Tooltip("Ayağa kalkıp kapıya dönme")] float kalkma = 3f;

    [SerializeField, Tooltip("Anne bu cümleden önce öksürür (0'dan sayılır)")] int oksurukSirasi = 2;

    [Header("Kurulumun bağladıkları")]
    [SerializeField] FinalSahnesi final;
    [SerializeField, Tooltip("Kalkınca dönülen yer: evin kapısı (dünya)")] Vector3 evKapisi;
    [SerializeField] Text yazi;
    [SerializeField, Tooltip("Ekranı karartan siyah resim (MenuKamera ile ortak)")] Image perde;
    [SerializeField] Color anneRengi = new Color(0.95f, 0.75f, 0.4f), veronicaRengi = new Color(0.86f, 0.84f, 0.78f);

    public bool Suruyor { get; private set; }
    /// Karanlıktan çıkarken duraklatılmaz: perde duraklatma ekranını örterdi.
    public bool Duraklatilabilir => Suruyor && !perde.enabled;
    /// Söylenen cümlenin sırası (-1: henüz yok) ve kalkıyor mu
    public int Cumle { get; private set; } = -1;
    public bool Kalkiyor { get; private set; }
    public AudioSource Ses { get; private set; }

    Oyuncu oyuncu;
    OyuncuKamera kontrol;
    Camera kam;
    Action bitince;
    float gecen, kalkis, oyunAcisi;
    Vector3 oturanYer;
    Quaternion oturanBakis;
    float oturanAci;
    bool bitiyor;

    void Awake()
    {
        Ses = new GameObject("Ses_Acilis").AddComponent<AudioSource>();
        Ses.transform.SetParent(transform, false);
        Ses.playOnAwake = false;
        yazi.text = "";
    }

    public void Basla(Action bitince)
    {
        this.bitince = bitince;
        GameObject o = GameObject.FindWithTag("Player");
        oyuncu = o.GetComponent<Oyuncu>();
        kontrol = o.GetComponent<OyuncuKamera>();
        kam = kontrol.Kamera;
        oyunAcisi = kam.fieldOfView;
        kontrol.DisKontrol = true;
        final.IpucuGoster(true);
        Suruyor = true;
        Kamera();
        StartCoroutine(Akis());
    }

    void Update()
    {
        if (!Suruyor) return;
        bool duruyor = Time.timeScale == 0f;
        final.IpucuGoster(!duruyor);
        if (duruyor || bitiyor) return;
        gecen += Time.deltaTime;
        if (Kalkiyor) kalkis = Mathf.Min(1f, kalkis + Time.deltaTime / kalkma);
        Kamera();
        if (Girdi.Gec && gecen > 0.3f)
        {
            StopAllCoroutines();
            StartCoroutine(Bitir(true));
        }
    }

    IEnumerator Akis()
    {
        KlipOynatici anneKlibi = FikirAyarlari.Aktif.anneHareketleri ? final.AnneKlibi : null;
        if (anneKlibi != null) anneKlibi.Oynat("Uyanis"); // karanlıktan çıkarken gözünü açar, başını çevirir
        yield return new WaitForSeconds(bas);
        for (int i = 0; i < konusma.Length; i++)
        {
            Satir s = konusma[i];
            if (i == oksurukSirasi && anneKlibi != null && anneKlibi.Oynat("Oksuruk"))
            {
                Sesler.Cal(Sesler.Ayar.oksuruk);
                yield return new WaitForSeconds(anneKlibi.Klip("Oksuruk").length - ara);
            }
            Cumle = i;
            bool anne = s.kayit >= 0;
            yazi.color = anne ? anneRengi : veronicaRengi;
            yazi.text = (anne ? "ANNE:  " : "VERONICA:  ") + s.metin;
            float sure = Mathf.Max(enAzYazi, s.metin.Length / okuma);
            FikirAyarlari f = FikirAyarlari.Aktif;
            AudioClip klip = anne ? (f.acilisSesi ? Kayit(s.kayit) : null) : f.veronicaSozleri ? VeronicaSesi.Satir((VeronicaSesi.Soz)(-1 - s.kayit)).klip : null;
            if (klip != null)
            {
                Ses.clip = klip;
                Ses.volume = anne ? Sesler.Ayar.acilisSeviyesi : Sesler.Ayar.veronicaSeviyesi;
                Ses.Play();
                sure = Mathf.Max(sure, klip.length + 0.3f);
            }
            // Konuşma klibi cümleyle birlikte biter (bir turu ~4 sn, sonunda ağız kapalı).
            if (anne && anneKlibi != null)
            {
                int tur = Mathf.Max(1, Mathf.RoundToInt(sure / 4f));
                anneKlibi.Oynat("Konusma", sure / tur, tur);
            }
            yield return new WaitForSeconds(sure);
            yazi.text = "";
            yield return new WaitForSeconds(ara);
        }
        AyagaKaldir();
        yield return new WaitUntil(() => kalkis >= 1f);
        yield return Bitir(false);
    }

    static AudioClip Kayit(int i) => i < Sesler.Ayar.acilis.Length ? Sesler.Ayar.acilis[i] : null;

    // Oyuncunun gövdesi sandalyenin yanına gelir, evin kapısına döner; kamera onun gözüne yükselir.
    void AyagaKaldir()
    {
        if (Kalkiyor) return;
        Kalkiyor = true;
        oturanYer = kam.transform.position;
        oturanBakis = kam.transform.rotation;
        oturanAci = kam.fieldOfView;
        Vector3 yer = final.AyaktaYer;
        yer.y = oyuncu.transform.position.y;
        Vector3 yon = evKapisi - yer;
        oyuncu.Isinla(yer, Mathf.Atan2(yon.x, yon.z) * Mathf.Rad2Deg);
    }

    void Kamera()
    {
        if (!Kalkiyor) { final.OturmaKadraji(kam, oyunAcisi, Mathf.Min(5f + gecen * 0.12f, 7.5f), gecen); return; }
        float yukari = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0f, 0.7f, kalkis)), donus = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.25f, 1f, kalkis));
        kam.transform.SetPositionAndRotation(Vector3.Lerp(oturanYer, oyuncu.Kafa.position, yukari), Quaternion.Slerp(oturanBakis, oyuncu.Kafa.rotation, donus));
        kam.fieldOfView = Mathf.Lerp(oturanAci, oyunAcisi, donus);
    }

    // Geçilince kısa bir kararmayla aynı yere, ayağa. Oyun bir kare sonra başlar: geçen E oyunda etkileşim sayılmaz.
    IEnumerator Bitir(bool gecildi)
    {
        bitiyor = true;
        Ses.Stop();
        final.AnneKlibi.DonguyeDon();
        yazi.text = "";
        if (gecildi) Perde(1f);
        AyagaKaldir();
        yield return null;
        kam.fieldOfView = oyunAcisi;
        final.IpucuGoster(false);
        Suruyor = false;
        kontrol.DisKontrol = false;
        bitince?.Invoke();
        if (!gecildi) yield break;
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
        {
            Perde(1f - t);
            yield return null;
        }
        Perde(0f);
    }

    void Perde(float koyuluk)
    {
        perde.color = new Color(0, 0, 0, koyuluk);
        perde.enabled = koyuluk > 0.001f;
    }
}
