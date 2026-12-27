using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// Kazanınca oynayan kısa final (Belgeler/Notlar/final_sozlesme.md): Veronica annesinin başına oturur, ekran kararır,
/// siren başlar, şehrin dışında sürü kameraya koşar, oyunun adı çıkar; sonra bilinen kazanma ekranı gelir.
/// E ya da Boşluk geçer. OyunYoneticisi "Final" durumundayken çalışır; FikirAyarlari.finalSahnesi kapalıysa hiç başlamaz.
/// Kamerayı kendisi sürer (OyuncuKamera.DisKontrol), ayrı kamera kurmaz. Sahneyi "Oynanışı Kur" bağlar.
public class FinalSahnesi : MonoBehaviour
{
    public enum Asama { Yok, Kararma, Oturma, Siren, Suru, Yazi }

    [Header("Süreler (sn)")]
    [SerializeField, Tooltip("Oyundan odaya geçerken kararma")] float gecis = 0.5f;
    [SerializeField] float oturma = 7.5f;
    [SerializeField, Tooltip("Karanlıkta yalnız siren")] float karanlik = 2f;
    [SerializeField, Tooltip("Sürünün kameraya varması")] float suruSuresi = 12f;
    [SerializeField] float yaziSuresi = 3f;

    [Header("Kurulumun bağladıkları")]
    [SerializeField] GameObject anne;
    [SerializeField, Tooltip("Annenin baş kemiği; kamera oraya bakar")] Transform anneBasi;
    [SerializeField, Tooltip("Baş kemiği yoksa bakılan yer (dünya)")] Vector3 bakisYeri;
    [SerializeField, Tooltip("Ayakta ve otururken gözün yeri (dünya)")] Vector3 ayakta, oturan;
    [SerializeField] Suru suru;
    [SerializeField, Tooltip("Ekranı karartan siyah resim (MenuKamera ile ortak)")] Image perde;
    [SerializeField] GameObject katman;
    [SerializeField] Image logo;
    [SerializeField, Tooltip("Komodindeki telsiz")] Transform telsizEsyasi;
    [SerializeField] Text ipucu;
    [SerializeField, Tooltip("Veronica'nın finaldeki sözü (kötü sonla ortak yazı)")] Text yazi;
    [SerializeField, Tooltip("Sandalyeye oturunca konuştuğu an (sn)")] float sozAni = 3.7f;

    [Header("Sürü kamerası")]
    [SerializeField, Tooltip("Başta ve sonda kameranın boyu (m)")] Vector2 kameraBoyu = new Vector2(2.1f, 1.05f);
    [SerializeField, Tooltip("Başta dar açı: uzaktaki kalabalık yoğun görünür; sürü yaklaştıkça açılır")] Vector2 suruGorusAcisi = new Vector2(26f, 54f);
    [SerializeField, Tooltip("Ortam ışığının çarpanı: yakındakiler seçilsin")] float suruOrtamIsigi = 1.7f;
    [SerializeField, Tooltip("Sisin başladığı ve bittiği uzaklık (m)")] Vector2 suruSisi = new Vector2(10f, 88f);

    public Asama Simdi { get; private set; }
    public Suru Suru => suru;
    public GameObject Anne => anne;
    public AudioSource Siren { get; private set; }
    public AudioSource Kalabalik { get; private set; }
    public AudioSource VeronicaSes { get; private set; }

    Oyuncu oyuncu;
    OyuncuKamera kontrol;
    Camera kam;
    Action bitince;
    Coroutine akis;
    float basladi, oyunAcisi;

    void Awake()
    {
        katman.SetActive(false);
        Siren = Kaynak("Ses_Siren");
        Kalabalik = Kaynak("Ses_Suru");
        VeronicaSes = Kaynak("Ses_VeronicaFinal");
        // Anne oyunun başından beri yatağındadır; final ve açılış kapalıysa hiç görünmez.
        if (anne != null) anne.SetActive(FikirAyarlari.Aktif.finalSahnesi || FikirAyarlari.Aktif.acilisSahnesi || FikirAyarlari.Aktif.kotuSon);
    }

    // ---- Açılışın ve kötü sonun da kullandıkları (AcilisSahnesi, KotuSon) ----

    public KlipOynatici AnneKlibi => anne.GetComponent<KlipOynatici>();
    /// Komodindeki telsiz (kötü sonda kamera ona döner)
    public Transform TelsizEsyasi => telsizEsyasi;

    /// Oyunun adı (0 görünmez, 1 tam)
    public void LogoSaydamligi(float a) => Saydamlik(logo, Mathf.Clamp01(a));

    /// Şehrin zombileri kapanır: ne ses çıkarırlar ne de çizilirler.
    public static void ZombileriKapat()
    {
        ZombiSiniri sinir = FindAnyObjectByType<ZombiSiniri>();
        if (sinir != null) sinir.enabled = false;
        foreach (Zombi z in FindObjectsByType<Zombi>(FindObjectsSortMode.None)) z.gameObject.SetActive(false);
    }

    /// Sandalyeden kalkınca gözün yeri
    public Vector3 AyaktaYer => ayakta;

    /// "E / Boşluk: geç" yazısı (logo görünmez)
    public void IpucuGoster(bool goster)
    {
        if (katman.activeSelf == goster) return;
        Saydamlik(logo, 0f);
        katman.SetActive(goster);
    }

    AudioSource Kaynak(string ad)
    {
        AudioSource s = new GameObject(ad).AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false;
        return s;
    }

    /// Finali oynatır, sonunda (ya da geçilince) "bitince"yi çağırır.
    public void Basla(Action bitince)
    {
        this.bitince = bitince;
        GameObject o = GameObject.FindWithTag("Player");
        oyuncu = o.GetComponent<Oyuncu>();
        kontrol = o.GetComponent<OyuncuKamera>();
        kam = kontrol.Kamera;
        oyunAcisi = kam.fieldOfView;
        basladi = Time.unscaledTime;

        ZombileriKapat();

        katman.SetActive(true);
        Saydamlik(logo, 0f);
        akis = StartCoroutine(Akis());
    }

    void Update()
    {
        if (Simdi != Asama.Yok && Girdi.Gec && Time.unscaledTime - basladi > 0.3f) Bitir();
    }

    IEnumerator Akis()
    {
        Simdi = Asama.Kararma;
        yield return Gecis(gecis, Perde);

        Simdi = Asama.Oturma;
        KamerayiAl();
        bool konusacak = FikirAyarlari.Aktif.veronicaSozleri;
        SesAyarlari.VeronicaSatiri soz = VeronicaSesi.Satir(VeronicaSesi.Soz.Final);
        float sozSuresi = soz.klip != null ? soz.klip.length + 0.4f : Sesler.Ayar.veronicaYaziSuresi;
        float oturma = Mathf.Max(this.oturma, konusacak ? sozAni + sozSuresi + 1f : 0f); // uzun kayıt kesilmesin
        for (float t = 0; t < oturma; t += Time.deltaTime)
        {
            OturmaKamerasi(Mathf.Min(t, this.oturma));
            if (konusacak && t >= sozAni)
            {
                bool basla = yazi.text == "" && t < sozAni + sozSuresi;
                yazi.text = t < sozAni + sozSuresi ? "VERONICA:  " + soz.cumle : "";
                if (basla && soz.klip != null)
                {
                    VeronicaSes.clip = soz.klip;
                    VeronicaSes.volume = Sesler.Ayar.veronicaSeviyesi;
                    VeronicaSes.Play();
                }
            }
            Perde(Mathf.Max(1f - t / 0.8f, Mathf.InverseLerp(oturma - 1f, oturma, t)));
            yield return null;
        }

        Simdi = Asama.Siren;
        yazi.text = "";
        Perde(1f);
        Sesler.Cal(Sesler.Ayar.sirenUzak, Siren);
        SuruKamerasi(0f);
        suru.Hazirla(suruSuresi);
        for (float t = 0; t < karanlik; t += Time.deltaTime)
        {
            SesSeviyesi(0.35f * t / karanlik, 0f);
            yield return null;
        }

        Simdi = Asama.Suru;
        Sesler.Cal(Sesler.Ayar.suru, Kalabalik);
        for (float t = 0; t < suruSuresi; t += Time.deltaTime)
        {
            float s = t / suruSuresi;
            suru.Ilerlet(suruSuresi - t);
            SuruKamerasi(s);
            SesSeviyesi(Mathf.Lerp(0.35f, 1f, s), Mathf.Lerp(0.12f, 1f, s));
            Perde(1f - t / 1.5f);
            yield return null;
        }

        // En öndekiler vardı: görüntü ve bütün sesler (rüzgar dahil) birden kesilir.
        Simdi = Asama.Yazi;
        Perde(1f);
        SesleriKes();
        AudioListener.pause = true;
        suru.Kapat();
        yield return new WaitForSeconds(0.7f);
        yield return Gecis(0.6f, a => Saydamlik(logo, a));
        yield return new WaitForSeconds(yaziSuresi - 0.6f);
        yield return Gecis(0.4f, a => Saydamlik(logo, 1f - a));
        Bitir();
    }

    // Kazanma ekranının arkasında annenin odası kalır.
    void Bitir()
    {
        StopCoroutine(akis);
        Simdi = Asama.Yok;
        yazi.text = "";
        SesleriKes();
        suru.Kapat();
        katman.SetActive(false);
        KamerayiAl();
        OturmaKamerasi(oturma);
        bitince?.Invoke();
        StartCoroutine(PerdeyiAc());
    }

    IEnumerator PerdeyiAc()
    {
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
        {
            Perde(1f - t);
            yield return null;
        }
        Perde(0f);
    }

    void KamerayiAl() => kontrol.SahneyeVer();

    void OturmaKamerasi(float t) => OturmaKadraji(kam, oyunAcisi, t, t);

    /// t: 0 ayakta, 3,6'da oturmuş, 7,5'te annenin yüzüne yaklaşmış. nefes: kameranın hafif iniş çıkışının zamanı.
    public void OturmaKadraji(Camera k, float normalAci, float t, float nefes)
    {
        Vector3 bas = anneBasi != null ? anneBasi.position : bakisYeri;
        float inis = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1f, 3.6f, t));
        float donus = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.4f, 3.4f, t));
        Vector3 yer = Vector3.Lerp(ayakta, oturan, inis);
        yer.y -= Mathf.Sin(inis * Mathf.PI) * 0.05f; // otururken hafifçe çöker
        yer.y += Mathf.Sin(nefes * 1.6f) * 0.006f;  // nefes
        // Önce sandalyeye bakar, otururken annenin yüzüne döner.
        Quaternion ilk = Quaternion.LookRotation(Vector3.Lerp(oturan + Vector3.down * 0.5f, bas, 0.45f) - ayakta);
        Quaternion son = Quaternion.LookRotation(bas - yer);
        k.transform.SetPositionAndRotation(yer, Quaternion.Slerp(ilk, son, donus));
        k.fieldOfView = Mathf.Lerp(normalAci, normalAci * 0.72f, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(2.5f, oturma, t)));
    }

    void SuruKamerasi(float s)
    {
        // Yer titremesi: sürü yaklaştıkça artar.
        float guc = s * s * s * 0.03f, z = Time.time * 14f;
        Vector3 titreme = new Vector3(Mathf.PerlinNoise(z, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, z) - 0.5f, 0) * guc;
        Transform k = suru.transform;
        kam.transform.SetPositionAndRotation(k.TransformPoint(new Vector3(0.5f - s, Mathf.Lerp(kameraBoyu.x, kameraBoyu.y, s), -0.6f + s * 0.6f) + titreme), k.rotation * Quaternion.Euler(Mathf.Lerp(0.5f, -4f, s), 0, 0));
        kam.fieldOfView = Mathf.Lerp(suruGorusAcisi.x, suruGorusAcisi.y, s * s);
        // Ortam sisi Update'te yazar; burası ondan sonra çalışır.
        RenderSettings.fogStartDistance = suruSisi.x;
        RenderSettings.fogEndDistance = suruSisi.y;
        RenderSettings.ambientLight *= suruOrtamIsigi;
    }

    void SesSeviyesi(float siren, float kalabalik)
    {
        Siren.volume = siren * Sesler.Ayar.sirenUzak.seviye;
        Kalabalik.volume = kalabalik * Sesler.Ayar.suru.seviye;
    }

    void SesleriKes()
    {
        Siren.Stop();
        Kalabalik.Stop();
        VeronicaSes.Stop();
    }

    static IEnumerator Gecis(float sure, Action<float> uygula)
    {
        for (float t = 0; t < 1f; t += Time.deltaTime / sure)
        {
            uygula(t);
            yield return null;
        }
        uygula(1f);
    }

    void Perde(float koyuluk)
    {
        perde.color = new Color(0, 0, 0, Mathf.Clamp01(koyuluk));
        perde.enabled = koyuluk > 0.001f;
    }

    static void Saydamlik(Image resim, float a)
    {
        Color c = resim.color;
        c.a = a;
        resim.color = c;
    }
}
