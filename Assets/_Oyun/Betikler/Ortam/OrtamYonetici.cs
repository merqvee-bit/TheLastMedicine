using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// "Ortam" kökündeki tek bileşen. Bütün sayıları OrtamAyarlari dosyasından okur.
/// - Sis, ortam rengi, gökyüzü ve ortam malzemeleri: editörde de uygulanır.
/// - Bölgeler: oyuncu bir bölgeye girince sis ve ortam rengi yumuşakça o bölgeninkine geçer.
/// - Şehrin ışıkları (lamba, hastane, polis, ambulans, pencere, ay) yalnız oyun sırasında değişir; sahne dosyasına yazılmaz.
///   Işıklar "Sehir" kökünde adla bulunur: "Şehri Yerleştir" yeniden çalışsa da bağ kopmaz.
/// - URP bir nesneye en çok 8 ek ışık verir ve hastanenin kabuğu bütün katlara değer: oyuncu içerideyken dışarının,
///   dışarıdayken içerinin, bir kattayken öteki katların görünmeyen ışıkları kapanır. Merdivende iki kat
///   birbirine yumuşakça geçer. Fener ve namlu ışığına her zaman iki yer kalır.
[ExecuteAlways]
[DefaultExecutionOrder(100)] // GeceAtmosferi'nden sonra çalışır: sis ve gökyüzünü bu belirler
public class OrtamYonetici : MonoBehaviour
{
    [Serializable]
    public class Lamba
    {
        public string ad;                 // Sehir/Esyalar altındaki obje adı (Lamba_Ev_1)
        public Renderer huzme, hale, yansima, toz;   // lambayla birlikte titrer ve söner
        [NonSerialized] public Light isik;
        [NonSerialized] public Renderer kaynak;
        [NonSerialized] public int kaynakIndeksi = -1;
        [NonSerialized] public float tohum, sonmeBasi = -1, sonrakiSonme;
    }

    [Serializable]
    public class TepeLambasi
    {
        public string yol;                // Sehir altındaki obje yolu (Esyalar/Araba_Polis)
        public string isikMateryali;      // M_ArabaPolis_Isik
        public Renderer hale;
        [NonSerialized] public Light isik;
        [NonSerialized] public Renderer kaynak;
        [NonSerialized] public int kaynakIndeksi = -1;
    }

    /// Parlayan yüzeyin (kadran, haç, neon) ya da ateşin halesi. Yakınında ışık varsa onunla birlikte titrer.
    [Serializable]
    public class ParlayanKayit
    {
        public Renderer hale;
        public int satir;                 // OrtamAyarlari.parlayanHaleler sırası; ateşte -1
        [NonSerialized] public Light isik;
        [NonSerialized] public float enCok;
    }

    /// Hastanenin üst katlarındaki bir ışık (Ortamı Kur koyar) ve tavandaki lamba levhası.
    [Serializable]
    public class KatIsigi
    {
        public Light isik;
        public Renderer levha;            // yoksa boş
        public int kat;                   // 1 ya da 2; 0 = merdiven evi
        public int satir;                 // OrtamAyarlari.katIsiklari sırası
        [NonSerialized] public float tohum;
        [NonSerialized] public Vector2 cizirti;
    }

    /// Girilen ev (dalga2_sozlesme.md, D): içindeki tek ışık ve içinin xz dikdörtgeni.
    [Serializable]
    public class GirilenEv
    {
        public Light isik;
        public Light kapi;                // aralık kapının arkası: ön oda ve sundurma
        public Renderer sizinti, hale;    // eşikten yere düşen leke, kapının sisteki parıltısı
        public Vector4 ic;                // en az x, en az z, en çok x, en çok z
    }

    public OrtamAyarlari ayarlar;

    [Header("Kurulumun bağladıkları (Ortamı Kur doldurur)")]
    public Material gokyuzu;
    public Material[] yerSisiKatmanlari;
    public Material huzme, hale, haleTepe, haleHac, yansima, toz, ucusan;
    public Material haleAtes, alev, kivilcim, duman, pencereIc;
    public Material[] parlayanMalzemeler = new Material[0];   // parlayanHaleler ile aynı sırada
    public ParlayanKayit[] parlayanlar = new ParlayanKayit[0];
    public ParlayanKayit[] atesHaleleri = new ParlayanKayit[0];
    public Transform pencereIcKok;
    public KatIsigi[] katIsiklari = new KatIsigi[0];
    public GirilenEv[] girilenEvler = new GirilenEv[0];
    public Renderer ilacHalesi;
    public Light gozIsigi;
    public Renderer[] cephePencereleri = new Renderer[0];
    /// Veronica'nın evi: salonun ve Veronica'nın odasının ışığı (Isaret_Isik_Ev_Salon, Isaret_Isik_Ev_Veronica)
    public Light salonIsigi, veronicaOdasiIsigi;
    public Material haleIlac, cephePencere, haleEvKapi, evSizinti;
    /// Turuncu dil: eşyanın ışıması ve halesi (prefabların içinde), mermi çıkan sandığın ipucu, ERZAK yazısının ışıması ve halesi
    public Material esyaIsima, ilacIsima, haleEsya, sandikIsima, erzakIsima, haleErzak;
    [Tooltip("Kırmızı haçın merkezi (dünya)")]
    public Vector3 hacMerkezi = new Vector3(45, 16, 49);
    [Tooltip("Floresan uğultusunun her kattaki yeri: zemin, 1, 2")]
    public Vector3[] floresanNoktalari = new Vector3[0];
    public Transform yerSisi;
    public ParticleSystem ucusanlar;
    public Lamba[] lambalar = new Lamba[0];
    public TepeLambasi polis, ambulans;
    public AudioSource sesRuzgar, sesFloresan, sesTabela, sesUzak, sesHastaneIc;
    public AudioSource[] sesAtes = new AudioSource[0];
    [Tooltip("Ateşlerin ve cızırdayan tabelaların yeri: ses kaynağı oyuncuya en yakın olana taşınır")]
    public Vector3[] atesNoktalari = new Vector3[0], tabelaNoktalari = new Vector3[0];

    // İç mekanların xz dikdörtgeni (en az x, en az z, en çok x, en çok z): yer sisi ve uçuşan yapraklar burada yok
    public static readonly Vector4 EvIci = new Vector4(-65f, -56f, -55f, -46.2f);
    public static readonly Vector4 HastaneIci = new Vector4(27f, 47.2f, 63f, 69f);

    // Kat ayrımı (kat_sozlesme.md): dünya yüksekliği, göz hizası. Zemin katta göz 1,7; 1. katta 5,7; 2. katta 9,7 m.
    public const float Kat1Siniri = 3.6f, Kat2Siniri = 7.6f;
    const float GozBoyu = 1.6f;
    // Göz bu yüksekliği geçince oyuncu merdivendedir: dışarının ve deponun ışığı artık görünmez
    const float MerdivenBasi = 2.2f;
    public static int KatBul(float gozYuksekligi) => gozYuksekligi < Kat1Siniri ? 0 : gozYuksekligi < Kat2Siniri ? 1 : 2;

    static readonly int IdIc0 = Shader.PropertyToID("_OrtamIc0"), IdIc1 = Shader.PropertyToID("_OrtamIc1"), IdIc2 = Shader.PropertyToID("_OrtamIc2");
    static readonly int IdYerSisiCarpan = Shader.PropertyToID("_OrtamYerSisiCarpan");
    static readonly int IdGuc = Shader.PropertyToID("_Guc"), IdRenk = Shader.PropertyToID("_Renk");
    static readonly int IdSiddet = Shader.PropertyToID("_Siddet"), IdSisDirenci = Shader.PropertyToID("_SisDirenci");
    static readonly int IdEmisyon = Shader.PropertyToID("_EmissionColor");
    static readonly int IdIsikKonum = Shader.PropertyToID("_OrtamIsikKonum"), IdIsikRenk = Shader.PropertyToID("_OrtamIsikRenk");
    static readonly int IdIsikYon = Shader.PropertyToID("_OrtamIsikYon"), IdIsikSayisi = Shader.PropertyToID("_OrtamIsikSayisi");

    // Ortam ışık dizisi: yer sisi şehrin ışıklarını URP'nin nesne başına listesinden (en çok 8) değil buradan okur.
    // Boy, OrtamOrtak.hlsl'deki ORTAM_EN_COK_ISIK ile aynı olmalı.
    public const int EnCokIsik = 32;
    public const float IsikGorusUzakligi = 45f;   // yer sisi ızgarasının yarıçapı (39 m) + pay: daha uzaktaki ışık sise değmez
    readonly Vector4[] isikKonum = new Vector4[EnCokIsik], isikRenk = new Vector4[EnCokIsik], isikYon = new Vector4[EnCokIsik];
    Light[] sehirIsiklari;
    int[] atesNoktasi, tabelaNoktasi;       // her ses kaynağının durduğu nokta (-1 = boşta)

    // Şu anki (geçişli) sis durumu
    Color sisRengi, ortamRengi;
    float sisBas, sisSon, yerSisiCarpan = 1;
    bool durumVar;

    // Oyun sırasında değiştirilen şehir ışıkları ve ilk halleri (Play'den çıkınca ya da önizleme bitince geri konur)
    readonly Dictionary<string, Light> hastaneIsiklari = new Dictionary<string, Light>();
    readonly Dictionary<string, float> floresanTaban = new Dictionary<string, float>();
    readonly Dictionary<string, Color> floresanRenk = new Dictionary<string, Color>();
    readonly Dictionary<string, Vector2> cizirti = new Dictionary<string, Vector2>();   // x = başlangıç, y = bitiş
    readonly List<(Light l, Color renk, float siddet, float menzil, bool acik, Vector3 yer)> ilkHaller = new List<(Light, Color, float, float, bool, Vector3)>();
    readonly List<Renderer> blokluCiziciler = new List<Renderer>();
    Light ay;
    float ayIlkSiddet, ayIlkGolge; Color ayIlkRenk;
    Renderer pencere; int pencereIndeksi = -1;
    Renderer hac; int hacIndeksi = -1;
    readonly Renderer[] katCizici = new Renderer[3]; readonly int[] katLambaIndeksi = new int[3];
    Color zeminLambaRengi;                  // zemin kattaki sönük tavan panellerinin malzemedeki rengi
    float kat2Karanlik;                     // 1: oyuncu karanlık 2. katta
    float evAgirligi;                       // 1: oyuncu girilen bir evin içinde
    Vector4 yakinEv;                        // oyuncuya en yakın girilen evin içi: yer sisi ve yaprak oraya girmez
    readonly List<Light> hastaneOnuIsiklari = new List<Light>();   // hastanenin kabuğuna değen sokak lambaları
    Transform oyuncu; Light ilacIsigi;      // ilacın kendi ışığı (oynanışın Ilac nesnesinde); ilaç alınınca onunla kapanır
    float hastaneYanip = 1;                 // o anki kattaki lambanın titremesi (uğultu onunla kısılır)
    MaterialPropertyBlock blok;
    ParticleSystem.Particle[] parcaTamponu;
    bool calismaAni;
    float sonrakiUzakSes, sesKisma = 1;

    void OnEnable()
    {
        blok ??= new MaterialPropertyBlock();
        durumVar = false;
        SabitleriUygula();
        if (Application.isPlaying) CalismaAniBasla();
    }

    void OnDisable()
    {
        if (calismaAni) CalismaAniBitir();
    }

    void OnValidate()
    {
        if (isActiveAndEnabled && !Application.isPlaying) SabitleriUygula();
    }

    void Update()
    {
        if (ayarlar == null) return;
        if (!Application.isPlaying) { SabitleriUygula(); return; }
        MalzemeleriUygula();   // ayar dosyası oyun sırasında değişirse hemen görünsün
        Camera kamera = Camera.main;
        if (kamera != null) Kare(kamera.transform.position, Time.time, Time.deltaTime);
    }

    // ---------------- Editörde ve oyunda: sis, gökyüzü, malzemeler ----------------

    /// Bölgesiz (dışarının) sisini yazar ve malzemeleri ayar dosyasından günceller.
    public void SabitleriUygula()
    {
        if (ayarlar == null) return;
        sisRengi = ayarlar.sisRengi; ortamRengi = ayarlar.ortamRengi;
        sisBas = ayarlar.sisBaslangici; sisSon = ayarlar.sisBitisi; yerSisiCarpan = 1;
        SisiYaz();
        MalzemeleriUygula();
        if (!calismaAni) IsikDizisiniYaz(Vector3.zero, false);
    }

    void MalzemeleriUygula()
    {
        var a = ayarlar;
        if (gokyuzu != null)
        {
            gokyuzu.SetColor("_TepeRengi", a.gokTepeRengi);
            gokyuzu.SetFloat("_SisBas", a.gokSisBandi);
            gokyuzu.SetFloat("_SisBoy", a.gokSisYuksekligi);
            gokyuzu.SetColor("_AyRengi", a.ayDiskRengi);
            gokyuzu.SetFloat("_AyBoyu", a.ayBoyu);
            gokyuzu.SetFloat("_AyHalesi", a.ayHalesi);
            gokyuzu.SetColor("_BulutRengi", a.bulutRengi);
            gokyuzu.SetColor("_BulutKenar", a.bulutAyKenari);
            gokyuzu.SetFloat("_BulutOrtusu", a.bulutOrtusu);
            gokyuzu.SetFloat("_BulutHizi", a.bulutHizi);
            gokyuzu.SetFloat("_YildizYog", a.yildizYogunlugu);
            gokyuzu.SetFloat("_YildizPar", a.yildizParlakligi);
            gokyuzu.SetColor("_SiluetRengi", a.siluetRengi);
            gokyuzu.SetFloat("_SiluetYuk", a.siluetYuksekligi);
            gokyuzu.SetFloat("_SiluetKoyu", a.siluetKoyulugu);
            gokyuzu.SetFloat("_PencereSik", a.siluetPencereSikligi);
            gokyuzu.SetColor("_PencereRengi", a.siluetPencereRengi);
            if (RenderSettings.skybox != gokyuzu) RenderSettings.skybox = gokyuzu;
        }

        if (yerSisiKatmanlari != null)
            for (int i = 0; i < yerSisiKatmanlari.Length; i++)
            {
                Material m = yerSisiKatmanlari[i];
                if (m == null) continue;
                // Üst katman daha seyrek, daha iri ve başka yöne kayar: derinlik hissi
                bool alt = i == 0;
                float pay = 2f / Mathf.Max(2, a.yerSisiKatman);   // katman çoğalınca her biri incelir: toplam sis aynı kalır
                m.SetColor("_Renk", new Color(a.yerSisiRengi.r, a.yerSisiRengi.g, a.yerSisiRengi.b, a.yerSisiAlfa * (alt ? 1f : a.yerSisiUstAlfa) * pay));
                m.SetFloat("_Olcek", a.yerSisiOlcegi * (alt ? 1f : 0.65f));
                m.SetVector("_Kayma", alt ? new Vector4(a.yerSisiKayma.x, a.yerSisiKayma.y, 0, 0) : new Vector4(-a.yerSisiKayma.y, a.yerSisiKayma.x, 0, 0) * 0.8f);
                m.SetFloat("_IsikEtkisi", a.yerSisiIsikEtkisi);
                m.SetFloat("_YakinBas", a.yerSisiYakinSolma);
                m.SetFloat("_Kademe", a.yerSisiKademe);
                m.SetFloat("_Titrek", a.yerSisiTitrek);
                m.SetFloat("_Tohum", i * 37.3f);
            }
        if (yerSisi != null)
        {
            // 2 katman: 1 ve 1,8 kat yükseklik (ilk hal). Daha çok katman: 0,5..1,8 kat arasına eşit dağılır.
            int adet = Mathf.Clamp(a.yerSisiKatman, 2, yerSisi.childCount);
            for (int i = 0; i < yerSisi.childCount; i++)
            {
                Transform k = yerSisi.GetChild(i);
                float kat = adet == 2 ? (i == 0 ? 1f : 1.8f) : Mathf.Lerp(0.5f, 1.8f, i / (float)(adet - 1));
                k.localPosition = new Vector3(0, a.yerSisiYuksekligi * kat, 0);
                if (k.gameObject.activeSelf != (i < adet)) k.gameObject.SetActive(i < adet);
            }
        }

        if (huzme != null)
        {
            huzme.SetColor(IdRenk, a.huzmeRengi); huzme.SetFloat(IdGuc, a.huzmeGucu);
            huzme.SetFloat("_DikeySonme", a.huzmeDikeySonme); huzme.SetFloat("_KenarSonme", a.huzmeKenarSonme); huzme.SetFloat("_Kademe", a.huzmeKademe);
            huzme.SetFloat("_DipBas", a.huzmeDipBas); huzme.SetFloat("_DipBoy", a.huzmeDipBoy); huzme.SetFloat("_DipEnAz", a.huzmeDipEnAz);
        }
        if (hale != null) { hale.SetColor(IdRenk, a.lambaRengi); hale.SetFloat(IdGuc, a.haleGucu); hale.SetFloat("_Boyut", a.haleBoyutu); hale.SetFloat("_SisDirenci", a.haleSisDirenci); }
        if (haleTepe != null) { haleTepe.SetFloat("_Boyut", a.tepeHaleBoyutu); haleTepe.SetFloat("_SisDirenci", a.haleSisDirenci); }
        if (haleHac != null) { haleHac.SetColor(IdRenk, a.hacHaleRengi); haleHac.SetFloat(IdGuc, a.hacHaleGucu); haleHac.SetFloat("_Boyut", a.hacHaleBoyutu); haleHac.SetFloat("_SisDirenci", a.hacHaleSisDirenci); }
        if (yansima != null)
        {
            yansima.SetColor(IdRenk, a.yansimaRengi);
            yansima.SetFloat(IdGuc, a.yansimaGucu);
            yansima.SetFloat("_En", a.yansimaEni);
            yansima.SetFloat("_Boy", a.yansimaBoyu);
            yansima.SetFloat("_SuOrani", a.suBirikintisiOrani);
        }
        if (toz != null) toz.SetColor(IdRenk, a.tozRengi);
        if (ucusan != null) ucusan.SetColor(IdRenk, a.ucusanRengi);

        if (parlayanMalzemeler != null && a.parlayanHaleler != null)
            for (int i = 0; i < parlayanMalzemeler.Length && i < a.parlayanHaleler.Length; i++)
            {
                Material m = parlayanMalzemeler[i];
                if (m == null) continue;
                var p = a.parlayanHaleler[i];
                m.SetColor(IdRenk, p.renk); m.SetFloat(IdGuc, p.guc); m.SetFloat("_Boyut", p.boyut); m.SetFloat("_SisDirenci", p.sisDirenci);
                m.SetFloat("_Yuzeyde", p.yuzeyde ? 1f : 0f); m.SetFloat("_EnOrani", p.enOrani > 0.01f ? p.enOrani : 1f);
            }
        if (haleAtes != null) { haleAtes.SetColor(IdRenk, a.atesHaleRengi); haleAtes.SetFloat(IdGuc, a.atesHaleGucu); haleAtes.SetFloat("_Boyut", a.atesHaleBoyutu); haleAtes.SetFloat("_SisDirenci", a.haleSisDirenci); }
        if (alev != null) alev.SetColor(IdRenk, a.alevRengi);
        if (kivilcim != null) kivilcim.SetColor(IdRenk, a.kivilcimRengi);
        if (duman != null) duman.SetColor(IdRenk, a.dumanRengi);
        if (haleEvKapi != null) { haleEvKapi.SetColor(IdRenk, a.evKapiRengi); haleEvKapi.SetFloat("_Boyut", a.evKapiHaleBoyutu); haleEvKapi.SetFloat(IdSisDirenci, a.evKapiHaleSisDirenci); }
        if (evSizinti != null) evSizinti.SetColor(IdRenk, a.evKapiRengi);
        float esya = a.esyaPariltisi ? 1f : 0f, yazi = a.evKapiIsigi ? 1f : 0f;
        if (esyaIsima != null) { esyaIsima.SetColor(IdRenk, a.esyaRengi); esyaIsima.SetFloat(IdGuc, a.esyaIsimasi * esya); }
        if (ilacIsima != null) { ilacIsima.SetColor(IdRenk, a.esyaRengi); ilacIsima.SetFloat(IdGuc, a.esyaIsimasi * esya); }
        if (sandikIsima != null) { sandikIsima.SetColor(IdRenk, a.esyaRengi); sandikIsima.SetFloat(IdGuc, a.esyaIsimasi * a.sandikPayi * esya); }
        if (haleEsya != null) { haleEsya.SetColor(IdRenk, a.esyaRengi); haleEsya.SetFloat(IdGuc, a.esyaHaleGucu * esya); haleEsya.SetFloat("_Boyut", a.esyaHaleBoyutu); }
        if (erzakIsima != null) { erzakIsima.SetColor(IdRenk, a.esyaRengi); erzakIsima.SetFloat(IdGuc, a.erzakIsimasi * yazi); }
        if (haleErzak != null) { haleErzak.SetColor(IdRenk, a.esyaRengi); haleErzak.SetFloat(IdGuc, a.erzakHaleGucu * yazi); haleErzak.SetFloat("_Boyut", a.erzakHaleBoyutu); }
        if (haleIlac != null) { haleIlac.SetColor(IdRenk, a.esyaPariltisi ? a.ilacPariltiRengi : a.ilacIsikRengi); haleIlac.SetFloat(IdGuc, a.ilacHaleGucu); haleIlac.SetFloat("_Boyut", a.ilacHaleBoyutu); haleIlac.SetFloat(IdSisDirenci, 0.85f); }
        if (cephePencere != null) { cephePencere.SetColor("_BaseColor", a.isikliPencereRengi); cephePencere.SetFloat(IdSiddet, a.isikliPencereGucu); cephePencere.SetFloat(IdSisDirenci, 0.45f); }
        if (pencereIc != null) { pencereIc.SetColor(IdRenk, a.pencereIcRengi); pencereIc.SetFloat(IdGuc, a.pencereIcGucu); }
        if (pencereIcKok != null && pencereIcKok.gameObject.activeSelf != (a.pencereIcGucu > 0.001f)) pencereIcKok.gameObject.SetActive(a.pencereIcGucu > 0.001f);

        Shader.SetGlobalVector(IdIc0, EvIci);
        Shader.SetGlobalVector(IdIc1, HastaneIci);
        Shader.SetGlobalFloat(IdYerSisiCarpan, yerSisiCarpan);
    }

    void SisiYaz()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = sisRengi;
        RenderSettings.fogStartDistance = sisBas;
        RenderSettings.fogEndDistance = sisSon;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = ortamRengi;
    }

    // ---------------- Her kare (oyunda Update, editörde görüntü alırken) ----------------

    /// Kamera konumuna göre bölge sisi, yer sisinin ve yaprakların yeri, ışıkların davranışı.
    /// dt <= 0: geçiş beklemeden hedefe atlar (görüntü alma).
    public void Kare(Vector3 kamera, float t, float dt)
    {
        if (ayarlar == null) return;
        if (!calismaAni) CalismaAniBasla();
        var a = ayarlar;

        // Hastanede kat, kameranın değil oyuncunun göz hizasından bulunur (üçüncü şahıs kamerası alçalıp yükselir)
        bool hastanede = Icinde(kamera, HastaneIci);
        float goz = kamera.y;
        if (oyuncu != null && (oyuncu.position - kamera).sqrMagnitude < 25f) goz = oyuncu.position.y + GozBoyu;
        Vector3 bolgeYeri = hastanede ? new Vector3(kamera.x, goz, kamera.z) : kamera;

        // Bölgeler: dışarının sisinden başla, her bölge ağırlığıyla üstüne biner
        Color hs = a.sisRengi, ho = a.ortamRengi; float hb = a.sisBaslangici, hn = a.sisBitisi, hy = 1;
        if (a.bolgeler != null)
            foreach (var b in a.bolgeler)
            {
                Vector3 fark = bolgeYeri - b.merkez, yari = b.boyut * 0.5f;
                Vector3 disari = new Vector3(Mathf.Max(0, Mathf.Abs(fark.x) - yari.x), Mathf.Max(0, Mathf.Abs(fark.y) - yari.y), Mathf.Max(0, Mathf.Abs(fark.z) - yari.z));
                float w = 1f - Mathf.Clamp01(disari.magnitude / b.yumusaklik);
                if (w <= 0) continue;
                w = w * w * (3 - 2 * w);
                hs = Color.Lerp(hs, b.sisRengi, w); ho = Color.Lerp(ho, b.ortamRengi, w);
                hb = Mathf.Lerp(hb, b.sisBaslangici, w); hn = Mathf.Lerp(hn, b.sisBitisi, w); hy = Mathf.Lerp(hy, b.yerSisiCarpani, w);
            }
        // Girilen evin içi: sokağın ortam rengi yerine evinki, yer sisi yok (eşikte 0,6 m'de geçer)
        evAgirligi = 0;
        foreach (var e in girilenEvler)
        {
            float w = 1f - Mathf.SmoothStep(0, 1, DikdortgeneUzaklik(kamera, e.ic) / 0.6f);
            ho = Color.Lerp(ho, a.evOrtamRengi, w); hy = Mathf.Lerp(hy, 0, w);
            evAgirligi = Mathf.Max(evAgirligi, w);
        }
        // 2. kat karanlığı: son merdiven kolunda çıktıkça artar
        kat2Karanlik = hastanede && a.kat2Karanlik && katIsiklari.Length > 0 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Kat2Siniri, 9.4f, goz)) : 0f;
        if (kat2Karanlik > 0)
        {
            ho = Color.Lerp(ho, a.kat2OrtamRengi, kat2Karanlik); hs = Color.Lerp(hs, a.kat2SisRengi, kat2Karanlik);
            hn = Mathf.Lerp(hn, a.kat2SisBitisi, kat2Karanlik);
        }
        float k = dt <= 0 || !durumVar ? 1f : 1f - Mathf.Exp(-a.bolgeGecisHizi * dt);
        sisRengi = Color.Lerp(sisRengi, hs, k); ortamRengi = Color.Lerp(ortamRengi, ho, k);
        sisBas = Mathf.Lerp(sisBas, hb, k); sisSon = Mathf.Lerp(sisSon, hn, k); yerSisiCarpan = Mathf.Lerp(yerSisiCarpan, hy, k);
        durumVar = true;
        SisiYaz();
        Shader.SetGlobalFloat(IdYerSisiCarpan, yerSisiCarpan);

        // Yer sisi ızgarası oyuncuyla gelir (2,5 m adımla: köşe ışığı kaymasın)
        if (yerSisi != null)
            yerSisi.position = new Vector3(Mathf.Round(kamera.x / 2.5f) * 2.5f, 0, Mathf.Round(kamera.z / 2.5f) * 2.5f);
        Ucusanlar(kamera);

        if (ay != null) { ay.color = a.ayRengi; ay.intensity = a.aySiddeti * Mathf.Lerp(1f, a.kat2AyPayi, kat2Karanlik); ay.shadowStrength = a.ayGolgeGucu; }
        if (pencere != null) EmisyonYaz(pencere, pencereIndeksi, a.pencereRengi * a.pencereGucu);
        HastaneIsiklari(hastanede, kamera.z > HastaneIci.y + 7.5f, kamera, goz, t);   // koridor ve arkası: saçak görünmez
        EvIsiklari(kamera, t);
        Shader.SetGlobalFloat("_OrtamEsyaNabiz", EsyaNabzi(t));
        float evUzak = DikdortgeneUzaklik(kamera, EvIci);
        OdaIsigi(salonIsigi, evUzak, a.salonSiddeti, a.salonMenzili);
        OdaIsigi(veronicaOdasiIsigi, evUzak, a.veronicaOdasiSiddeti, a.veronicaOdasiMenzili);
        if (Application.isPlaying) FenerUyumu(dt);
        Lambalar(t);
        Parlayanlar(parlayanlar);
        Parlayanlar(atesHaleleri);
        IsikDizisiniYaz(kamera, true);   // ışıkların o anki (titremiş) hali
        Tepe(polis, a.polisRenk1, a.polisRenk2, a.polisSiddeti, a.polisHizi, t, 0f);
        Tepe(ambulans, a.ambulansRenk1, a.ambulansRenk2, a.ambulansSiddeti, a.ambulansHizi, t, 0.37f);
        if (Application.isPlaying) Sesler(t, dt, kamera, hastanede, KatBul(goz));
    }

    static bool Icinde(Vector3 p, Vector4 r) => p.x > r.x && p.x < r.z && p.z > r.y && p.z < r.w;

    void Ucusanlar(Vector3 kamera)
    {
        if (ucusanlar == null) return;
        // Üst katta da sokak hizasında kalır: kağıt ve yaprak pencerenin önünde, havada doğmasın
        ucusanlar.transform.position = new Vector3(kamera.x, Mathf.Min(kamera.y, 2.5f), kamera.z);
        // İç mekana düşen yaprak ve kağıdı kaldır
        int n = ucusanlar.particleCount;
        if (n == 0) return;
        if (parcaTamponu == null || parcaTamponu.Length < n) parcaTamponu = new ParticleSystem.Particle[ucusanlar.main.maxParticles];
        ucusanlar.GetParticles(parcaTamponu, n);
        bool degisti = false;
        for (int i = 0; i < n; i++)
            if (Icinde(parcaTamponu[i].position, EvIci) || Icinde(parcaTamponu[i].position, HastaneIci) || Icinde(parcaTamponu[i].position, yakinEv)) { parcaTamponu[i].remainingLifetime = 0; degisti = true; }
        if (degisti) ucusanlar.SetParticles(parcaTamponu, n);
    }

    /// Nokta bir iç mekanda mı (ev, hastane, girilen evler)? Adım sesi gibi işler için; yükseklik sayılmaz.
    public bool IcMekanda(Vector3 p)
    {
        if (Icinde(p, EvIci) || Icinde(p, HastaneIci)) return true;
        foreach (var e in girilenEvler) if (Icinde(p, e.ic)) return true;
        return false;
    }

    // El feneri oynanışındır (açıp kapamasına dokunulmaz); burada yalnız şiddeti, ışığın içindeki en yakın zombiye göre kısılır.
    // Işık uzaklığın karesiyle arttığı için 1 m'deki zombi 4 m'dekinin 16 katını alıyordu.
    Light fenerIsigi; float fenerTaban, fenerOrani = 1;
    readonly Collider[] fenerOnu = new Collider[64];
    void FenerUyumu(float dt)
    {
        if (fenerIsigi == null) return;
        var a = ayarlar;
        float hedef = 1;
        if (a.fenerZombiSiniri > 0)   // fener kapalıyken de hesaplanır: zombinin önünde açılınca bir an parlamasın
        {
            Transform f = fenerIsigi.transform;
            float menzil = Mathf.Sqrt(fenerTaban / a.fenerZombiSiniri), enYakin = menzil;   // bundan uzakta kısmak gerekmez
            int n = Physics.OverlapSphereNonAlloc(f.position, menzil, fenerOnu, 1 << Katman.Dusman, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = fenerOnu[i].bounds.center, fark = p - f.position;
                float uzak = fark.magnitude, yaricap = Mathf.Min(fenerOnu[i].bounds.extents.x, fenerOnu[i].bounds.extents.z);
                float d = Mathf.Max(0.3f, uzak - yaricap);   // parçanın yüzü, ortası değil
                if (d >= enYakin) continue;
                float pay = Mathf.Asin(Mathf.Clamp01(yaricap / Mathf.Max(uzak, 0.01f))) * Mathf.Rad2Deg;   // yakındaki parça koniye kenarından girer
                if (Vector3.Angle(fark, f.forward) > fenerIsigi.spotAngle * 0.5f + pay) continue;
                if (Physics.Linecast(f.position, p, 1 << Katman.Zemin | 1 << Katman.Engel, QueryTriggerInteraction.Ignore)) continue;   // duvarın arkasındaki sayılmaz
                enYakin = d;
            }
            hedef = Mathf.Clamp(a.fenerZombiSiniri * enYakin * enYakin / fenerTaban, a.fenerEnAz, 1f);
        }
        fenerOrani = Mathf.Lerp(fenerOrani, hedef, dt <= 0 ? 1f : 1f - Mathf.Exp(-a.fenerUyumHizi * dt));
        fenerIsigi.intensity = fenerTaban * fenerOrani;
    }

    // Veronica'nın evinin oda lambası: yalnız oyuncu evde ya da evin önündeyken açık (sokağın 8 ışık sınırına yük olmaz)
    void OdaIsigi(Light l, float uzak, float siddet, float menzil)
    {
        if (l == null) return;
        float w = ayarlar.evOdaIsiklari ? 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(9f, 14f, uzak)) : 0f;
        l.enabled = w > 0.01f;
        l.color = ayarlar.evOdaRengi; l.range = menzil; l.intensity = siddet * w;
    }

    // Girilen evin ışığı yalnız oyuncu yakındayken açık (sokağın 8 ışık sınırına uzaktan yük olmaz); eski ampul gibi hafifçe oynar
    float EsyaNabzi(float t) => 0.5f - 0.5f * Mathf.Cos(t * 2f * Mathf.PI / Mathf.Max(0.2f, ayarlar.esyaNabizSuresi));

    void EvIsiklari(Vector3 kamera, float t)
    {
        var a = ayarlar;
        float enYakin = float.MaxValue; yakinEv = Vector4.zero;
        for (int i = 0; i < girilenEvler.Length; i++)
        {
            var e = girilenEvler[i];
            float d = DikdortgeneUzaklik(kamera, e.ic);
            if (d < enYakin) { enYakin = d; yakinEv = e.ic; }
            float titrek = Mathf.PerlinNoise(t * 1.3f, i * 7.7f) > 0.3f ? 1f : 0.7f + 0.3f * Mathf.PerlinNoise(t * 14f, i * 3.1f);
            if (e.kapi != null)
            {
                float wk = a.evKapiIsigi ? 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a.evKapiUzakligi * 0.8f, a.evKapiUzakligi, d)) : 0f;
                e.kapi.enabled = wk > 0.01f;
                e.kapi.color = a.evKapiRengi; e.kapi.range = a.evKapiMenzili; e.kapi.intensity = a.evKapiSiddeti * wk * titrek * Mathf.Lerp(0.6f, 1f, d / 2.5f);   // içeri girince kısılır: göz içerinin ışığına alışır
            }
            GucYaz(e.sizinti, a.evKapiIsigi ? a.evSizintiGucu * titrek : 0f);
            GucYaz(e.hale, a.evKapiIsigi ? a.evKapiHaleGucu * titrek : 0f);
            if (e.isik == null) continue;
            float w = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a.evIsikUzakligi * 0.7f, a.evIsikUzakligi, d));
            e.isik.enabled = w > 0.01f;
            e.isik.color = a.evIsikRengi; e.isik.range = a.evIsikMenzili;
            e.isik.intensity = a.evIsikSiddeti * w * titrek;
        }
        Shader.SetGlobalVector(IdIc2, yakinEv);
    }

    // ---------------- Şehrin ışıkları ----------------

    void CalismaAniBasla()
    {
        calismaAni = true;
        blok ??= new MaterialPropertyBlock();
        ilkHaller.Clear(); blokluCiziciler.Clear(); hastaneIsiklari.Clear(); floresanTaban.Clear(); floresanRenk.Clear(); cizirti.Clear();
        var a = ayarlar;
        Transform sehir = GameObject.Find("/Sehir")?.transform;
        if (sehir != null && a != null)
        {
            Transform esyalar = sehir.Find("Esyalar");
            foreach (var l in lambalar)
            {
                Transform kok = esyalar != null ? esyalar.Find(l.ad) : null;
                l.isik = kok != null ? kok.GetComponentInChildren<Light>(true) : null;
                (l.kaynak, l.kaynakIndeksi) = MateryalBul(kok, "M_SokakLambasi_Isik");
                l.tohum = UnityEngine.Random.value * 100f;
                l.sonmeBasi = -1;
                l.sonrakiSonme = Zaman() + UnityEngine.Random.Range(0.3f, 1.2f) * a.sonmeAraligi;
                if (l.isik != null) Sakla(l.isik);
            }
            foreach (var tl in new[] { polis, ambulans })
            {
                if (tl == null || string.IsNullOrEmpty(tl.yol)) continue;
                Transform kok = sehir.Find(tl.yol);
                tl.isik = kok != null ? kok.GetComponentInChildren<Light>(true) : null;
                (tl.kaynak, tl.kaynakIndeksi) = MateryalBul(kok, tl.isikMateryali);
                if (tl.isik != null) Sakla(tl.isik);
            }
            Transform hastane = sehir.Find("Yapilar/Hastane");
            if (hastane != null)
                foreach (Light l in hastane.GetComponentsInChildren<Light>(true))
                {
                    hastaneIsiklari[l.name] = l;
                    floresanTaban[l.name] = l.intensity; floresanRenk[l.name] = l.color;
                    Sakla(l);
                }
            (hac, hacIndeksi) = MateryalBul(hastane, "M_Hastane_Hac");
            for (int k = 1; k <= 2; k++) (katCizici[k], katLambaIndeksi[k]) = MateryalBul(AltindaBul(sehir, "ST_Hastane_Kat" + k), "M_Hastane_Floresan");
            (katCizici[0], katLambaIndeksi[0]) = MateryalBul(AltindaBul(hastane, "ST_Hastane"), "M_Hastane_Floresan");
            if (katCizici[0] != null) zeminLambaRengi = katCizici[0].sharedMaterials[katLambaIndeksi[0]].GetColor(IdEmisyon);
            // Haçın ışığı haçla birlikte yükselir (haçın hemen altında ve önünde, çatıyı boyar)
            if (hastaneIsiklari.TryGetValue("Isik_Hac", out Light hi)) hi.transform.position = hacMerkezi + new Vector3(0, -1.7f, -1.6f);
            hastaneOnuIsiklari.Clear();
            foreach (var l in lambalar)
                if (l.isik != null && DikdortgeneUzaklik(l.isik.transform.position, HastaneIci) < l.isik.range + 2f) hastaneOnuIsiklari.Add(l.isik);
            (pencere, pencereIndeksi) = MateryalBul(sehir.Find("Yapilar/Ev_Veronica"), "M_EvVeronica_Pencere");
        }
        foreach (var k in katIsiklari)
        {
            if (k.isik == null) continue;
            k.tohum = k.satir * 17.3f + 3f; k.cizirti = Vector2.zero;
            Sakla(k.isik);
        }
        oyuncu = Application.isPlaying ? GameObject.FindWithTag("Player")?.transform : null;
        Ilac ilac = FindFirstObjectByType<Ilac>(FindObjectsInactive.Include);
        ilacIsigi = ilac != null ? ilac.GetComponentInChildren<Light>(true) : null;
        if (ilacIsigi != null) Sakla(ilacIsigi);
        if (gozIsigi != null) Sakla(gozIsigi);
        Fener fener = Application.isPlaying ? FindFirstObjectByType<Fener>(FindObjectsInactive.Include) : null;
        fenerIsigi = fener != null ? fener.Isik : null;
        if (fenerIsigi != null) { fenerTaban = fenerIsigi.intensity; fenerOrani = 1; }
        if (salonIsigi != null) Sakla(salonIsigi);
        if (veronicaOdasiIsigi != null) Sakla(veronicaOdasiIsigi);
        foreach (var e in girilenEvler) { if (e.isik != null) Sakla(e.isik); if (e.kapi != null) Sakla(e.kapi); }
        IsiklariTopla();
        ParlayanIsiklariniBul(parlayanlar);
        ParlayanIsiklariniBul(atesHaleleri);
        atesNoktasi = null; tabelaNoktasi = null;

        // Ay: sahnedeki yönlü ışık (Ay_Isigi). Yönüne dokunulmaz.
        ay = RenderSettings.sun;
        if (ay == null)
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { ay = l; break; }
        if (ay != null) { ayIlkRenk = ay.color; ayIlkSiddet = ay.intensity; ayIlkGolge = ay.shadowStrength; }
        if (a != null) sonrakiUzakSes = Zaman() + UnityEngine.Random.Range(a.uzakSesAraligi.x, a.uzakSesAraligi.y);
        SesleriBagla();
    }

    static Transform AltindaBul(Transform kok, string ad)
    {
        if (kok == null) return null;
        foreach (Transform t in kok.GetComponentsInChildren<Transform>(true)) if (t.name == ad) return t;
        return null;
    }

    static float DikdortgeneUzaklik(Vector3 p, Vector4 r)
    {
        float x = Mathf.Max(0, Mathf.Max(r.x - p.x, p.x - r.z)), z = Mathf.Max(0, Mathf.Max(r.y - p.z, p.z - r.w));
        return Mathf.Sqrt(x * x + z * z);
    }

    static float Zaman() => Application.isPlaying ? Time.time : 0f;

    /// Değiştirilen ışıkları ve malzeme bloklarını ilk haline getirir (Play'den çıkış, görüntü almanın sonu).
    public void CalismaAniBitir()
    {
        if (fenerIsigi != null) fenerIsigi.intensity = fenerTaban;   // açık mı kapalı mı olduğuna oynanış karar verir
        foreach (var h in ilkHaller)
            if (h.l != null) { h.l.color = h.renk; h.l.intensity = h.siddet; h.l.range = h.menzil; h.l.enabled = h.acik; h.l.transform.position = h.yer; }
        foreach (var r in blokluCiziciler) if (r != null) r.SetPropertyBlock(null);
        if (ay != null) { ay.color = ayIlkRenk; ay.intensity = ayIlkSiddet; ay.shadowStrength = ayIlkGolge; }
        ilkHaller.Clear(); blokluCiziciler.Clear();
        calismaAni = false;
    }

    void Sakla(Light l) => ilkHaller.Add((l, l.color, l.intensity, l.range, l.enabled, l.transform.position));

    static (Renderer, int) MateryalBul(Transform kok, string materyal)
    {
        if (kok == null) return (null, -1);
        foreach (Renderer r in kok.GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
                if (m[i] != null && m[i].name == materyal) return (r, i);
        }
        return (null, -1);
    }

    void Kaydet(Renderer r) { if (!blokluCiziciler.Contains(r)) blokluCiziciler.Add(r); }

    void EmisyonYaz(Renderer r, int indeks, Color renk)
    {
        if (r == null || indeks < 0) return;
        r.GetPropertyBlock(blok, indeks);
        blok.SetColor(IdEmisyon, renk);
        r.SetPropertyBlock(blok, indeks);
        Kaydet(r);
    }

    void GucYaz(Renderer r, float guc)
    {
        if (r == null) return;
        r.GetPropertyBlock(blok);
        blok.SetFloat(IdGuc, guc);
        r.SetPropertyBlock(blok);
        Kaydet(r);
    }

    // ---------------- Ortam ışık dizisi (yer sisi) ----------------

    void IsiklariTopla()
    {
        var liste = new List<Light>();
        Transform sehir = GameObject.Find("/Sehir")?.transform;
        if (sehir != null)
            foreach (Light l in sehir.GetComponentsInChildren<Light>(true))
                if (l.type == LightType.Point || l.type == LightType.Spot) liste.Add(l);
        sehirIsiklari = liste.ToArray();
    }

    /// Şehrin ışıklarını (yeri, o anki rengi ve şiddeti, koni açısı) gölgelendiricilerin okuduğu genel diziye yazar.
    /// Işıklara dokunmaz, yalnız okur. yakinlar: yalnız kameranın çevresindekiler (oyunda); editörde ilk 32.
    void IsikDizisiniYaz(Vector3 kamera, bool yakinlar)
    {
        if (sehirIsiklari == null || Array.Exists(sehirIsiklari, l => l == null)) IsiklariTopla();
        bool lineer = QualitySettings.activeColorSpace == ColorSpace.Linear;
        int n = 0;
        foreach (Light l in sehirIsiklari)
        {
            if (n >= EnCokIsik) break;
            if (!l.isActiveAndEnabled || l.intensity <= 0.001f || l.range <= 0.01f) continue;
            Vector3 p = l.transform.position;
            if (yakinlar)
            {
                float sinir = IsikGorusUzakligi + l.range;
                if ((p.x - kamera.x) * (p.x - kamera.x) + (p.z - kamera.z) * (p.z - kamera.z) > sinir * sinir) continue;
            }
            Color c = (lineer ? l.color.linear : l.color) * l.intensity;
            float koniA = 0, koniB = 1;   // nokta ışık: koni her yönde 1
            if (l.type == LightType.Spot)
            {
                float cosDis = Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad);
                float cosIc = Mathf.Cos(Mathf.Min(l.innerSpotAngle, l.spotAngle - 0.5f) * 0.5f * Mathf.Deg2Rad);
                koniA = 1f / Mathf.Max(cosIc - cosDis, 0.001f);
                koniB = -cosDis * koniA;
            }
            Vector3 geri = -l.transform.forward;
            isikKonum[n] = new Vector4(p.x, p.y, p.z, 1f / (l.range * l.range));
            isikRenk[n] = new Vector4(c.r, c.g, c.b, koniA);
            isikYon[n] = new Vector4(geri.x, geri.y, geri.z, koniB);
            n++;
        }
        Shader.SetGlobalVectorArray(IdIsikKonum, isikKonum);
        Shader.SetGlobalVectorArray(IdIsikRenk, isikRenk);
        Shader.SetGlobalVectorArray(IdIsikYon, isikYon);
        Shader.SetGlobalFloat(IdIsikSayisi, n);
    }

    // ---------------- Parlayan yüzeylerin ve ateşin halesi ----------------

    void ParlayanIsiklariniBul(ParlayanKayit[] kayitlar)
    {
        if (kayitlar == null) return;
        foreach (var k in kayitlar)
        {
            k.isik = null; k.enCok = 0;
            if (k.hale == null || sehirIsiklari == null) continue;
            float enYakin = 5f * 5f;   // tabelanın ışığı tabelanın yanında durur (market: 3,2 m)
            foreach (Light l in sehirIsiklari)
            {
                float d = (l.transform.position - k.hale.transform.position).sqrMagnitude;
                if (d < enYakin) { enYakin = d; k.isik = l; }
            }
            if (k.isik != null) k.enCok = k.isik.intensity;
        }
    }

    // Hale, yanındaki ışığın o anki şiddetini izler (ışığı başka bir betik titretiyorsa birlikte titrer). Işığa dokunmaz.
    void Parlayanlar(ParlayanKayit[] kayitlar)
    {
        if (kayitlar == null) return;
        var a = ayarlar;
        foreach (var k in kayitlar)
        {
            if (k.hale == null) continue;
            float guc = k.satir >= 0 && a.parlayanHaleler != null && k.satir < a.parlayanHaleler.Length ? a.parlayanHaleler[k.satir].guc : a.atesHaleGucu;
            float oran = 1;
            if (k.isik != null)
            {
                k.enCok = Mathf.Max(k.enCok, k.isik.intensity);
                oran = k.isik.isActiveAndEnabled && k.enCok > 0.0001f ? k.isik.intensity / k.enCok : 0;
            }
            GucYaz(k.hale, guc * oran);
        }
    }

    // Sokak lambaları: bazıları titrer, bazıları arada söner. Hüzme, hale, yansıma ve toz lambayla birlikte değişir.
    void Lambalar(float t)
    {
        var a = ayarlar;
        foreach (var l in lambalar)
        {
            float f = 1;
            if (Array.IndexOf(a.titreyenLambalar, l.ad) >= 0)
            {
                float n = Mathf.PerlinNoise(t * a.titremeHizi, l.tohum);
                f = 1f - a.titremeDerinligi * Mathf.Clamp01((n - 0.35f) * 2.2f);
            }
            if (Array.IndexOf(a.sonenLambalar, l.ad) >= 0 && t > 0)
            {
                if (l.sonmeBasi < 0 && t >= l.sonrakiSonme) l.sonmeBasi = t;
                if (l.sonmeBasi >= 0)
                {
                    float u = (t - l.sonmeBasi) / a.sonmeSuresi;
                    if (u > 1)
                    {
                        l.sonmeBasi = -1;
                        l.sonrakiSonme = t + a.sonmeAraligi * UnityEngine.Random.Range(0.5f, 1.5f);
                    }
                    else
                    {
                        // Sönerken ve yeniden yanarken birkaç kez kesik kesik çakar
                        bool cakma = (u < 0.25f || u > 0.8f) && Mathf.PerlinNoise(t * 30f, l.tohum + 5f) > 0.5f;
                        f *= cakma ? 0.8f : 0.03f;
                    }
                }
            }
            if (l.isik != null)
            {
                l.isik.color = a.lambaRengi;
                l.isik.intensity = a.lambaSiddeti * f;
                l.isik.range = a.lambaMenzili;
            }
            if (l.kaynak != null) EmisyonYaz(l.kaynak, l.kaynakIndeksi, a.lambaRengi * 2.2f * f);
            GucYaz(l.huzme, a.huzmeGucu * f);
            GucYaz(l.hale, a.haleGucu * f);
            GucYaz(l.yansima, a.yansimaGucu * f);
            GucYaz(l.toz, f);
        }
    }

    // Hastane: kat geçişi, 8 ışık sınırı ve floresan titremesi.
    // Göz yüksekliği (goz) -> açık ışıklar; fener ve namlu bunların üstüne iki ışık ekler:
    //   dışarıda      : haç, saçak, lobi, ambulans, hastane önündeki iki lamba
    //   zemin katta   : saçak, lobi, koridor, depo, iki lamba
    //   merdivende    : lobi, koridor, 1. katın koridoru + boya yakın merdiven ışıkları (sonra iki katın koridoru + merdiven)
    //   2. katta      : 2. katın üç ışığı + ilacın kendi ışığı (+ yalnız zombi ve etkileşim katmanına göz ışığı)
    // F7 (OrtamAyarlari.ilacKesintisi). kesintiGuc: ışık çarpanı; acil: ışıklar acil durum renginde.
    float kesintiBasi = -1, kesintiGuc = 1; bool acil;
    /// F7: ışıklar kesik ve sessizlik sürüyor mu. Dönüş zombileri ve müzik bunun bitmesini bekler.
    /// İlacın alındığı AN doğru olur (aynı karede sorulabilir), acil durum ışığı yanınca yanlış. F7 kapalıysa hep yanlış.
    public bool KesintiSuruyor => ayarlar != null && ayarlar.ilacKesintisi && !acil && OyunYoneticisi.Ornek != null && OyunYoneticisi.Ornek.IlacAlindi;
    /// Kesintinin bitmesine kalan süre (sn; sürmüyorsa 0): bitişe denk gelecek ses bununla zamanlanır.
    public float KesintiKalan => !KesintiSuruyor ? 0f : ayarlar.kesintiCakma + ayarlar.kesintiSuresi - (kesintiBasi < 0 ? 0f : Time.time - kesintiBasi);

    void Kesinti(float t)
    {
        var a = ayarlar; var oyun = OyunYoneticisi.Ornek;
        kesintiGuc = 1; acil = false;
        if (!a.ilacKesintisi || oyun == null || !oyun.IlacAlindi) { kesintiBasi = -1; return; }
        if (kesintiBasi < 0) kesintiBasi = t;
        float s = t - kesintiBasi;
        if (s < a.kesintiCakma) { kesintiGuc = Mathf.PerlinNoise(t * 30f, 3f) > 0.5f ? 1f : 0.05f; }
        else if (s < a.kesintiCakma + a.kesintiSuresi) kesintiGuc = 0;
        else
        {
            // Jeneratör: 1,2 sn'de açılır, sonra ağır ağır nefes alır; hiç sönmez
            acil = true;
            kesintiGuc = a.acilGuc * Mathf.SmoothStep(0, 1, (s - a.kesintiCakma - a.kesintiSuresi) / 1.2f) * (0.85f + 0.15f * Mathf.Sin(t * 2.4f));
        }
    }

    void HastaneIsiklari(bool icerde, bool arkada, Vector3 kameraYeri, float goz, float t)
    {
        var a = ayarlar;
        bool katlar = katIsiklari.Length > 0;
        bool yukarida = icerde && katlar && goz > MerdivenBasi;
        static float Yumusak(float bas, float son, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(bas, son, x));
        float w0 = !icerde || !katlar ? 1f : 1f - Yumusak(3.6f, 4.6f, goz);
        // Kat ışıkları ve o katın oda ışıkları: odalarınki yalnız o katta yürürken açık (1. katta göz 5,7; 2. katta 9,7)
        float w1 = !icerde ? 0f : Yumusak(MerdivenBasi, 3.4f, goz) * (1f - Yumusak(8.2f, 9.2f, goz));
        float w1Oda = !icerde ? 0f : Yumusak(4.7f, 5.5f, goz) * (1f - Yumusak(5.9f, 6.4f, goz));
        float w2 = !icerde ? 0f : Yumusak(6.5f, 7.5f, goz);
        float w2Oda = !icerde ? 0f : Yumusak(9.2f, 9.6f, goz);
        int kat = icerde ? KatBul(goz) : 0;
        hastaneYanip = 1;
        Kesinti(t);

        ZeminIsigi("Isik_Koridor", icerde, w0, t);
        ZeminIsigi("Isik_Lobi", true, w0, t);
        ZeminIsigi("Isik_Depo", icerde && !yukarida && (katlar || arkada), 1, t);   // eski tek katlı hastanede saçakla yer değiştirir
        ZeminIsigi("Isik_Sacak", !icerde || (!yukarida && !arkada), 1, t);
        ZeminIsigi("Isik_Hac", !icerde, 1, t);
        foreach (Light l in hastaneOnuIsiklari) if (l != null) l.enabled = !yukarida;
        if (ambulans != null && ambulans.isik != null) ambulans.isik.enabled = !icerde;

        // Üst katların ışıkları ve tavandaki levhaları
        foreach (var k in katIsiklari)
        {
            if (k.isik == null || k.satir >= a.katIsiklari.Length) continue;
            var d = a.katIsiklari[k.satir];
            float f = acil ? kesintiGuc : TitremeCarpani(k, d.titreme, t) * kesintiGuc;   // acil durumda bozuk lamba yok: hepsi yanar
            Color renk = acil ? a.acilRenk : d.renk;
            float w = k.kat == 1 ? d.oda ? w1Oda : w1 : d.oda ? w2Oda : w2;
            if (k.kat == 0) // merdiven: yalnız oyuncunun boyuna yakın olan; zemin katta saçakla yer değiştirir
                w = !icerde || (!yukarida && !arkada) ? 0f : 1f - Yumusak(1.9f, 2.6f, Mathf.Abs(k.isik.transform.position.y - goz));
            if (k.kat == 0 && k.isik.transform.position.y > Kat1Siniri) w *= Yumusak(MerdivenBasi, 2.6f, goz); // depo ve sokak lambaları sönmeden yanmasın
            k.isik.enabled = w > 0.01f;
            float pay = k.kat == 2 ? Mathf.Lerp(1f, a.kat2IsikPayi, kat2Karanlik) : 1f;
            k.isik.color = renk; k.isik.range = k.kat == 2 ? Mathf.Lerp(d.menzil, a.kat2IsikMenzili, kat2Karanlik) : d.menzil; k.isik.intensity = d.siddet * f * w * pay;
            if (k.levha != null)
            {
                k.levha.GetPropertyBlock(blok);
                blok.SetColor("_BaseColor", renk); blok.SetFloat(IdSiddet, d.levha * pay * Mathf.Max(f, 0.06f * Mathf.Min(1, kesintiGuc)));
                k.levha.SetPropertyBlock(blok);
                Kaydet(k.levha);
            }
            if (k.kat == kat && d.titreme == OrtamAyarlari.Titreme.Bozuk) hastaneYanip = f;
        }
        Color lamba = acil || kesintiGuc < 0.5f ? Color.black : new Color(0.9f, 1f, 0.95f);   // kesintiden sonra öteki lambalar ölü
        if (KesintiSuruyor || acil) hastaneYanip *= Mathf.Min(1, kesintiGuc) * (acil ? 0.5f : 1f);   // uğultu susar, kısık döner
        EmisyonYaz(katCizici[0], katLambaIndeksi[0], lamba.maxColorComponent > 0 ? zeminLambaRengi : Color.black);
        EmisyonYaz(katCizici[1], katLambaIndeksi[1], lamba * a.kat1LambaParlakligi);
        EmisyonYaz(katCizici[2], katLambaIndeksi[2], lamba * a.kat2LambaParlakligi * (1f - kat2Karanlik));

        // İlacın ışığı: 1. katın ışıkları tamamen sönmeden yanmaz (merdivende sınır aşılmasın)
        bool ilacVar = ilacIsigi != null && ilacIsigi.gameObject.activeInHierarchy;
        float nabiz = 0.86f + 0.14f * Mathf.Sin(t * 2.1f);
        if (a.esyaPariltisi) nabiz = Mathf.Lerp(0.5f, 1.1f, EsyaNabzi(Zaman()));   // öteki eşyalarla aynı anda parlar
        if (ilacIsigi != null)
        {
            float w = !icerde ? 0f : !katlar ? 1f : w1 > 0.01f ? 0f : Yumusak(9.2f, 9.6f, goz);
            ilacIsigi.enabled = w > 0.01f;
            if (katlar) { ilacIsigi.color = a.esyaPariltisi ? a.ilacPariltiRengi : a.ilacIsikRengi; ilacIsigi.range = a.ilacIsikMenzili; ilacIsigi.intensity = a.ilacIsikSiddeti * nabiz * w; }
        }
        // Gözün karanlığa alışması: 2. katta tam, 1. katta ve girilen evde kısık, merdivende kapalı; oyuncunun 4 m üstünde durur (yakındaki zombi parlamasın, uzaktaki seçilsin)
        if (gozIsigi != null)
        {
            float w = !icerde ? a.gozIsikEv * evAgirligi : !katlar ? 0f : Mathf.Max(Yumusak(9.45f, 9.65f, goz), a.gozIsikKat1 * Yumusak(5.5f, 5.65f, goz) * (1f - Yumusak(5.8f, 5.95f, goz)));
            gozIsigi.enabled = w > 0.01f && a.gozIsikSiddeti > 0;
            gozIsigi.color = a.gozIsikRengi;
            gozIsigi.range = Mathf.Lerp(a.gozIsikMenzili, a.kat2GozMenzili, kat2Karanlik);
            gozIsigi.intensity = Mathf.Lerp(a.gozIsikSiddeti, a.kat2GozSiddeti, kat2Karanlik) * w;
            gozIsigi.transform.position = new Vector3(kameraYeri.x, goz + 4f, kameraYeri.z);
        }
        GucYaz(ilacHalesi, ilacVar ? a.ilacHaleGucu * nabiz : 0f);

        // Kırmızı haç sisten az etkilenir; ışıklı pencerelerden biri (tek numaralı) arada titrer
        if (hac != null && hacIndeksi >= 0)
        {
            hac.GetPropertyBlock(blok, hacIndeksi);
            blok.SetFloat(IdSisDirenci, a.hacSisDirenci);
            hac.SetPropertyBlock(blok, hacIndeksi);
            Kaydet(hac);
        }
        for (int i = 0; i < cephePencereleri.Length; i++)
        {
            if (cephePencereleri[i] == null || i % 4 != 1) continue;
            float n = Mathf.PerlinNoise(t * 7f, i * 5.1f);
            cephePencereleri[i].GetPropertyBlock(blok);
            blok.SetFloat(IdSiddet, a.isikliPencereGucu * (n < 0.32f ? 0.15f : 1f));
            cephePencereleri[i].SetPropertyBlock(blok);
            Kaydet(cephePencereleri[i]);
        }
    }

    // Zemin katın ve cephenin ışığı (dünya sohbetinin koyduğu): açık mı, kat geçişinde ne kadar kısık, cızırdıyor mu
    void ZeminIsigi(string ad, bool acik, float agirlik, float t)
    {
        if (!hastaneIsiklari.TryGetValue(ad, out Light l)) return;
        float f = 1;
        if (Array.IndexOf(ayarlar.floresanTitreyenler, ad) >= 0)
        {
            cizirti.TryGetValue(ad, out Vector2 c);
            f = Cizirti(ref c, ayarlar.floresanAraligi, t, ad.Length);
            cizirti[ad] = c;
            if (ad == "Isik_Koridor") hastaneYanip = f;
        }
        l.enabled = acik && agirlik > 0.01f;
        bool ic = ad == "Isik_Koridor" || ad == "Isik_Lobi" || ad == "Isik_Depo";
        if (floresanRenk.TryGetValue(ad, out Color r)) l.color = ic && acil ? ayarlar.acilRenk : r;
        l.intensity = floresanTaban[ad] * (ic ? acil ? kesintiGuc : f * kesintiGuc : f) * agirlik;
    }

    // Arada bir kısa süre hızla açılıp kapanır. c = cızırtının başı ve sonu
    static float Cizirti(ref Vector2 c, float aralik, float t, float tohum)
    {
        if (c == Vector2.zero || t > c.y)
        {
            float bas = t + UnityEngine.Random.Range(0.4f, 1.6f) * aralik;
            c = new Vector2(bas, bas + UnityEngine.Random.Range(0.25f, 0.9f));
        }
        return t >= c.x && t <= c.y && Mathf.PerlinNoise(t * 45f, tohum) < 0.5f ? 0.05f : 1f;
    }

    float TitremeCarpani(KatIsigi k, OrtamAyarlari.Titreme tur, float t)
    {
        switch (tur)
        {
            case OrtamAyarlari.Titreme.AraSira:
                return Cizirti(ref k.cizirti, ayarlar.floresanAraligi, t, k.tohum);
            case OrtamAyarlari.Titreme.Bozuk:
                // Yavaş dalga: çoğunlukla yanar, birkaç saniyede bir uzunca söner; geçişlerde kesik kesik çakar
                float n = Mathf.PerlinNoise(t * 0.55f, k.tohum);
                if (n > 0.46f) return Mathf.PerlinNoise(t * 9f, k.tohum + 9f) > 0.3f ? 1f : 0.75f;
                if (n < 0.34f) return 0.1f;
                return Mathf.PerlinNoise(t * 26f, k.tohum + 5f) > 0.5f ? 0.9f : 0.1f;
            case OrtamAyarlari.Titreme.Nabiz:
                return 0.8f + 0.2f * Mathf.Sin(t * 0.9f + k.tohum);
            default: return 1f;
        }
    }

    // Polis ve ambulans: iki renk sırayla çakar (her rengin yarısında iki kısa çakış)
    void Tepe(TepeLambasi tl, Color r1, Color r2, float siddet, float hiz, float t, float kayma)
    {
        if (tl == null) return;
        float faz = Mathf.Repeat(t * hiz + kayma, 1f);
        float yarim = Mathf.Repeat(faz, 0.5f) / 0.5f;
        bool acik = yarim < 0.22f || (yarim > 0.36f && yarim < 0.58f);
        Color renk = faz >= 0.5f ? r2 : r1;
        float f = acik ? 1f : 0.06f;
        if (tl.isik != null) { tl.isik.color = renk; tl.isik.intensity = siddet * f; }
        if (tl.kaynak != null) EmisyonYaz(tl.kaynak, tl.kaynakIndeksi, renk * 2.5f * f);
        if (tl.hale != null)
        {
            tl.hale.GetPropertyBlock(blok);
            blok.SetColor(IdRenk, renk);
            blok.SetFloat(IdGuc, 0.9f * f);
            tl.hale.SetPropertyBlock(blok);
            Kaydet(tl.hale);
        }
    }

    // ---------------- Ortam sesleri (boş yuvalar; ses aşamasında doldurulur) ----------------

    void SesleriBagla()
    {
        var a = ayarlar;
        if (a == null) return;
        Bagla(sesRuzgar, a.ruzgarSesi, a.ruzgarDuzeyi);
        Bagla(sesFloresan, a.floresanUgultusu, a.floresanDuzeyi);
        Bagla(sesTabela, a.tabelaCizirtisi, a.tabelaDuzeyi);
        Bagla(sesHastaneIc, a.hastaneIcSesi, 0);   // içeri girince açılır
        if (sesAtes != null) foreach (var s in sesAtes) Bagla(s, a.varilAtesSesi, a.varilAtesDuzeyi);
        if (sesUzak != null) sesUzak.volume = a.uzakDuzeyi;
    }

    static void Bagla(AudioSource s, AudioClip c, float duzey)
    {
        if (s == null) return;
        s.clip = c; s.volume = duzey; s.loop = true;
        if (Application.isPlaying && c != null && !s.isPlaying) s.Play();
    }

    void Sesler(float t, float dt, Vector3 kamera, bool hastanede, int kat)
    {
        var a = ayarlar;
        // Hastanenin içinde rüzgar kısılır, iç ortam sesi açılır (yumuşak geçiş)
        float adim = dt <= 0 ? 1f : a.sesGecisHizi * dt;
        // F7: kesintide ortam 0,3 sn'de tam susar, ışık dönünce kendi hızıyla geri gelir
        bool sus = KesintiSuruyor;
        sesKisma = Mathf.MoveTowards(sesKisma, sus ? 0f : 1f, dt <= 0 ? 1f : dt / (sus ? 0.3f : 1f));
        if (sus && dt > 0) adim = Mathf.Max(a.ruzgarDuzeyi, a.hastaneIcDuzeyi) * dt / 0.3f;
        if (sesRuzgar != null) sesRuzgar.volume = Mathf.MoveTowards(sesRuzgar.volume, sus ? 0f : hastanede ? a.ruzgarIcDuzeyi : a.ruzgarDuzeyi, adim);
        if (sesHastaneIc != null) sesHastaneIc.volume = Mathf.MoveTowards(sesHastaneIc.volume, hastanede && !sus ? a.hastaneIcDuzeyi : 0f, adim);
        // Floresan uğultusu oyuncunun katındaki lambadan gelir; lamba çakınca kısılır
        if (sesFloresan != null)
        {
            if (!hastanede) kat = 0;
            if (kat < floresanNoktalari.Length) sesFloresan.transform.position = floresanNoktalari[kat];
            sesFloresan.volume = a.floresanDuzeyi * sesKisma * (hastaneYanip > 0.5f ? 1f : 0.3f) * (kat == 1 ? a.floresanKatOrani.x : kat == 2 ? a.floresanKatOrani.y : 1f);
        }
        if (sesTabela != null) sesTabela.volume = a.tabelaDuzeyi;
        if (sesAtes != null) foreach (var s in sesAtes) if (s != null) s.volume = a.varilAtesDuzeyi;
        // Ateş ve tabela: az sayıda kaynak, oyuncuya en yakın noktalara taşınır
        EnYakinaTasi(sesAtes, atesNoktalari, ref atesNoktasi, kamera);
        if (sesTabela != null)
        {
            tekKaynak[0] = sesTabela;
            EnYakinaTasi(tekKaynak, tabelaNoktalari, ref tabelaNoktasi, kamera);
        }

        if (sesUzak == null || a.uzakSesler == null || a.uzakSesler.Length == 0 || sus || t < sonrakiUzakSes) return;
        AudioClip c = a.uzakSesler[UnityEngine.Random.Range(0, a.uzakSesler.Length)];
        if (c != null) { sesUzak.panStereo = UnityEngine.Random.Range(-0.8f, 0.8f); sesUzak.PlayOneShot(c, a.uzakDuzeyi); }
        sonrakiUzakSes = t + UnityEngine.Random.Range(a.uzakSesAraligi.x, a.uzakSesAraligi.y);
    }

    readonly AudioSource[] tekKaynak = new AudioSource[1];

    // Her kaynak bir noktada durur. Durduğu nokta duyulmayacak kadar uzaklaşınca (ya da boştaysa), başka kaynağın
    // tutmadığı en yakın noktaya geçer: geçiş anında kaynak zaten sessizdir, atlama duyulmaz.
    static void EnYakinaTasi(AudioSource[] kaynaklar, Vector3[] noktalar, ref int[] tutulan, Vector3 kamera)
    {
        if (kaynaklar == null || noktalar == null || noktalar.Length == 0) return;
        if (tutulan == null || tutulan.Length != kaynaklar.Length)
        {
            tutulan = new int[kaynaklar.Length];
            for (int i = 0; i < tutulan.Length; i++) tutulan[i] = -1;
        }
        for (int i = 0; i < kaynaklar.Length; i++)
        {
            AudioSource s = kaynaklar[i];
            if (s == null) continue;
            if (tutulan[i] >= 0 && tutulan[i] < noktalar.Length && (noktalar[tutulan[i]] - kamera).magnitude <= s.maxDistance) continue;
            int enIyi = -1; float enYakin = float.MaxValue;
            for (int n = 0; n < noktalar.Length; n++)
            {
                if (Array.IndexOf(tutulan, n) >= 0 && tutulan[i] != n) continue;
                float d = (noktalar[n] - kamera).sqrMagnitude;
                if (d < enYakin) { enYakin = d; enIyi = n; }
            }
            if (enIyi < 0) continue;
            tutulan[i] = enIyi;
            s.transform.position = noktalar[enIyi];
        }
    }
}
