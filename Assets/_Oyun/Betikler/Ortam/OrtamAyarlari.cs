using System;
using UnityEngine;

/// Ortamın bütün sayıları tek dosyada (Assets/_Oyun/Ortam/OrtamAyarlari.asset).
/// Oyun çalışırken Inspector'dan değiştirilen değer hemen görünür; Play'den çıkınca da kalır (ScriptableObject).
[CreateAssetMenu(menuName = "Oyun/Ortam Ayarları", fileName = "OrtamAyarlari")]
public class OrtamAyarlari : ScriptableObject
{
    [Serializable]
    public class Bolge
    {
        public string ad = "Bolge";
        [Tooltip("Kutunun merkezi ve boyu (dünya, metre)")]
        public Vector3 merkez, boyut = new Vector3(10, 4, 10);
        [Tooltip("Kutunun dışında bu kadar metrede etkisi sıfıra iner. Kapılı iç mekanda küçük tut.")]
        [Min(0.1f)] public float yumusaklik = 4;
        public Color sisRengi = new Color(0.19f, 0.235f, 0.27f);
        [Min(0)] public float sisBaslangici = 4;
        [Min(1)] public float sisBitisi = 75;
        [Tooltip("Gölgede kalan yerlerin rengi")]
        public Color ortamRengi = new Color(0.23f, 0.27f, 0.34f);
        [Tooltip("Bölgede yer sisinin görünürlüğü (1 = olduğu gibi, 0 = yok)")]
        [Range(0, 2)] public float yerSisiCarpani = 1;
    }

    /// Parlayan bir materyalin (adı _Isik ile biten) sisteki halesi: saat kulesinin kadranı, eczane haçı, neon tabela.
    /// "Ortamı Kur" şehirde bu materyali taşıyan yüzeyleri bulur ve her yüzey kümesinin önüne bir hale koyar.
    [Serializable]
    public class ParlayanHale
    {
        [Tooltip("Hale malzemesinin adı: M_Ortam_Hale_<ad>")]
        public string ad = "Hale";
        [Tooltip("Şehirdeki materyalin adı. Sonunda ya da ortasında * olabilir (M_Tabela*_Isik).")]
        public string materyal = "M_X_Isik";
        public Color renk = Color.white;
        [Min(0.1f)] public float boyut = 1.5f;
        [Range(0, 3)] public float guc = 0.45f;
        [Range(0, 1)] public float sisDirenci = 0.7f;
        [Tooltip("Bir nesnede en çok kaç hale (en büyük yüzeyler seçilir)")]
        [Range(1, 8)] public int enCok = 2;
        [Tooltip("Tabela cızırtısı bu halenin yanında da duyulur (neon)")]
        public bool cizirdar;
        [Tooltip("Hale kameraya dönmez, yüzeyin üstünde yatar: köşeden bakınca yüzeyle birlikte daralır (kadran, geniş tabela)")]
        public bool yuzeyde;
        [Tooltip("Halenin eni / boyu. Geniş tabelada 1'den büyük")]
        [Min(0.1f)] public float enOrani = 1f;
    }

    public enum Titreme { Sabit, AraSira, Bozuk, Nabiz }

    /// Hastanenin üst katlarındaki tek bir ışık. Yeri modeldeki boş objeden gelir (kat_sozlesme.md: Isaret_Isik_K1_1).
    [Serializable]
    public class KatIsigi
    {
        [Tooltip("Modeldeki boş objenin adı")]
        public string isaret = "Isaret_Isik_K1_1";
        public Color renk = Color.white;
        [Min(0)] public float siddet = 4;
        [Min(0.1f)] public float menzil = 9;
        [Tooltip("Sabit; AraSira = arada cızırdar; Bozuk = sık sık söner, zor yanar; Nabiz = yavaşça kısılıp açılır")]
        public Titreme titreme;
        [Tooltip("Tavandaki lamba levhasının parlaklığı (0 = levha yok)")]
        [Range(0, 6)] public float levha = 2;
        [Tooltip("Merdivenden görünmeyen oda ışığı: oyuncu merdivendeyken söner, yerini merdiven ışıklarına bırakır (nesne başına 8 ışık sınırı)")]
        public bool oda;
    }

    /// Ayar dosyasının sürümü. "Ortamı Kur" eski dosyayı yükseltir: eksik bölgeleri ekler, eski varsayılanda kalmış
    /// ses seviyelerini düzeltir. Elle değiştirilmiş değere dokunmaz.
    [HideInInspector] public int surum;
    public const int GuncelSurum = 7;

    [Header("Ay ışığı (yönü sahnedeki Ay_Isigi objesinden)")]
    public Color ayRengi = new Color(0.58f, 0.68f, 0.86f);
    [Range(0, 2)] public float aySiddeti = 1.0f;
    [Range(0, 1)] public float ayGolgeGucu = 0.75f;

    [Header("Sis: dışarısı (bölge yoksa)")]
    public Color sisRengi = new Color(0.17f, 0.215f, 0.255f);
    [Min(0)] public float sisBaslangici = 3;
    [Min(1)] public float sisBitisi = 70;
    public Color ortamRengi = new Color(0.22f, 0.26f, 0.33f);

    [Header("Bölgeler (sırayla uygulanır, sonraki öncekinin üstüne)")]
    public Bolge[] bolgeler = new Bolge[0];
    [Tooltip("Bölgeler arası geçişin hızı (saniyede). Büyük = anında.")]
    [Min(0.1f)] public float bolgeGecisHizi = 3;

    [Header("Gökyüzü")]
    public Color gokTepeRengi = new Color(0.05f, 0.07f, 0.105f);
    [Tooltip("Ufukta düz sis renginde kalan bandın yüksekliği: uzaktaki sisli binalar gökyüzüne karışsın")]
    [Range(0, 0.4f)] public float gokSisBandi = 0.1f;
    [Range(0.05f, 1)] public float gokSisYuksekligi = 0.35f;
    public Color ayDiskRengi = new Color(0.8f, 0.86f, 0.9f);
    [Range(0.5f, 10)] public float ayBoyu = 2.6f;
    [Range(0, 1)] public float ayHalesi = 0.2f;
    public Color bulutRengi = new Color(0.075f, 0.095f, 0.13f);
    [Tooltip("Bulutun ay tarafındaki parlak kenarı")]
    public Color bulutAyKenari = new Color(0.2f, 0.23f, 0.28f);
    [Range(0, 1)] public float bulutOrtusu = 0.5f;
    [Range(0, 0.1f)] public float bulutHizi = 0.012f;
    [Range(0, 1)] public float yildizYogunlugu = 0.15f;
    [Range(0, 2)] public float yildizParlakligi = 0.28f;
    [Tooltip("Ufuktaki uzak şehir siluetinin rengi (sis rengine karışır)")]
    public Color siluetRengi = new Color(0.1f, 0.125f, 0.15f);
    [Range(0, 0.3f)] public float siluetYuksekligi = 0.07f;
    [Range(0, 1)] public float siluetKoyulugu = 0.45f;
    [Range(0, 1)] public float siluetPencereSikligi = 0.04f;
    public Color siluetPencereRengi = new Color(0.55f, 0.38f, 0.2f);

    [Header("Yer sisi (yerde sürünen sis katmanı)")]
    public Color yerSisiRengi = new Color(0.3f, 0.35f, 0.4f);
    [Range(0, 1)] public float yerSisiAlfa = 0.24f;
    [Min(0)] public float yerSisiYuksekligi = 0.3f;
    [Range(0.01f, 1)] public float yerSisiOlcegi = 0.09f;
    public Vector2 yerSisiKayma = new Vector2(0.35f, 0.12f);
    [Tooltip("Lambaların yer sisini ne kadar aydınlattığı")]
    [Range(0, 1)] public float yerSisiIsikEtkisi = 0.05f;
    [Tooltip("Oyuncunun dibinde sis yok: bu mesafeden sonra görünmeye başlar (m)")]
    [Min(0)] public float yerSisiYakinSolma = 2.5f;
    [Range(2, 12)] public int yerSisiKademe = 8;
    [Tooltip("Basamakların kenarını piksel gürültüsüyle dağıtır: sisin sert kontur çizgisi kaybolur (0 = sert çizgi)")]
    [Range(0, 1)] public float yerSisiTitrek = 0.9f;
    [Tooltip("Üst katmanın saydamlığı (alt katmana göre)")]
    [Range(0, 1)] public float yerSisiUstAlfa = 0.5f;
    [Tooltip("Sis kaç ince katmandan oluşur. 2 = iki düz katman (duvarda ve arabada düz bir çizgi bırakır). 4 = aynı sis dört ince katmana bölünür: çizgi yumuşak bir geçişe döner.")]
    [Range(2, 4)] public int yerSisiKatman = 4;

    [Header("Lambalar (şehirdeki sokak lambalarının ayarı, yalnız oyun sırasında)")]
    public Color lambaRengi = new Color(1f, 0.72f, 0.4f);
    [Min(0)] public float lambaSiddeti = 60;
    [Min(0)] public float lambaMenzili = 12;
    [Tooltip("Işık hüzmesi (saydam koni) rengi ve gücü")]
    public Color huzmeRengi = new Color(1f, 0.74f, 0.45f);
    [Range(0, 1)] public float huzmeGucu = 0.075f;
    [Tooltip("Hüzmenin yerdeki yarıçapı (m)")]
    [Min(0.2f)] public float huzmeAltYaricap = 1.5f;
    [Tooltip("Hüzmenin aşağı doğru sönmesi: büyük değer ışığı lambanın altında toplar, yere inmeden biter")]
    [Range(0.5f, 5)] public float huzmeDikeySonme = 2.4f;
    [Tooltip("Hüzmenin kenara doğru sönmesi: büyük değer koniyi inceltir (dolu balon yerine ince ışık)")]
    [Range(1, 8)] public float huzmeKenarSonme = 4.5f;
    [Range(3, 16)] public int huzmeKademe = 10;
    [Tooltip("Oyuncu lambanın dibine gelince hüzme solar: bu yatay uzaklıkta en soluk (m)")]
    [Min(0)] public float huzmeDipBas = 3f;
    [Tooltip("Solmanın bittiği ek uzaklık (m). 0 = kapalı")]
    [Min(0)] public float huzmeDipBoy = 6f;
    [Range(0, 1)] public float huzmeDipEnAz = 0.3f;
    [Tooltip("Lamba başının sisteki parıltısı: uzaktan yol gösterir")]
    [Range(0, 3)] public float haleGucu = 0.32f;
    [Min(0.1f)] public float haleBoyutu = 0.55f;
    [Range(0, 1)] public float haleSisDirenci = 0.55f;
    [Header("Kırmızı haçın parıltısı (sisin içinden hedef)")]
    public Color hacHaleRengi = new Color(1f, 0.12f, 0.08f);
    [Range(0, 3)] public float hacHaleGucu = 0.45f;
    [Min(0.1f)] public float hacHaleBoyutu = 4f;
    [Range(0, 1)] public float hacHaleSisDirenci = 0.8f;
    [Tooltip("Polis ve ambulans tepe lambasının parıltısı")]
    [Min(0.1f)] public float tepeHaleBoyutu = 1f;
    [Header("Islak asfalt: lambanın altında, yerde yatan ışık lekesi (bakana doğru uzar)")]
    public Color yansimaRengi = new Color(1f, 0.7f, 0.4f);
    [Range(0, 3)] public float yansimaGucu = 0.45f;
    [Tooltip("Lekenin yarı eni (m)")]
    [Range(0.2f, 2)] public float yansimaEni = 0.55f;
    [Tooltip("Lekenin bakana doğru yarı boyu (m)")]
    [Range(0.2f, 3)] public float yansimaBoyu = 1.3f;
    [Range(0, 1)] public float suBirikintisiOrani = 0.55f;
    [Header("Lambanın altında havada toz")]
    [Range(0, 64)] public int tozAdedi = 18;
    public Color tozRengi = new Color(1f, 0.82f, 0.6f, 0.7f);

    [Header("Parlayan yüzeylerin halesi (saat kulesi kadranı, eczane haçı, neon)")]
    [Tooltip("Yakınında (3,5 m) ışık varsa hale o ışıkla birlikte titrer ve söner")]
    public ParlayanHale[] parlayanHaleler =
    {
        new ParlayanHale { ad = "Kadran", materyal = "M_SaatKulesi_Kadran_Isik", renk = new Color(0.8f, 0.88f, 0.82f), boyut = 1.3f, guc = 0.35f, sisDirenci = 0.8f, enCok = 4, yuzeyde = true },
        new ParlayanHale { ad = "Eczane", materyal = "M_Eczane_Detay_Isik", renk = new Color(0.25f, 1f, 0.5f), boyut = 1.5f, guc = 0.5f, sisDirenci = 0.7f, enCok = 2 },
        new ParlayanHale { ad = "Market", materyal = "M_Market_Detay_Isik", renk = new Color(0.27f, 0.89f, 0.93f), boyut = 1.1f, enOrani = 2.6f, guc = 0.22f, sisDirenci = 0.6f, enCok = 1, cizirdar = true, yuzeyde = true },
        new ParlayanHale { ad = "Neon", materyal = "M_Tabela*_Isik", renk = new Color(1f, 0.25f, 0.6f), boyut = 1.3f, guc = 0.5f, sisDirenci = 0.6f, enCok = 2, cizirdar = true },
    };

    [Header("Varil ateşi (alev, kıvılcım, duman; yeni ışık eklemez)")]
    [Tooltip("Sehir/Esyalar altında adı bunlardan birini içeren ve ışığı olan nesnelere ateş kurulur")]
    public string[] atesAdlari = { "Varil_Ates", "VarilAtes", "Ates_" };
    [Range(0, 40)] public int alevAdedi = 14;
    [Range(0, 30)] public int kivilcimAdedi = 8;
    [Range(0, 20)] public int dumanAdedi = 4;
    [Min(0.05f)] public float alevBoyu = 0.38f;
    public Color alevRengi = new Color(1f, 0.62f, 0.2f);
    public Color kivilcimRengi = new Color(1f, 0.55f, 0.2f);
    public Color dumanRengi = new Color(0.06f, 0.06f, 0.065f, 0.22f);
    public Color atesHaleRengi = new Color(1f, 0.5f, 0.18f);
    [Range(0, 3)] public float atesHaleGucu = 0.3f;
    [Min(0.1f)] public float atesHaleBoyutu = 0.8f;

    [Header("Titreme (lamba obje adları, Sehir/Esyalar altında)")]
    public string[] titreyenLambalar = { "Lamba_Ev_4", "Lamba_Hastane_2", "Lamba_Carsi_3" };
    [Tooltip("Arada tamamen sönen lambalar")]
    public string[] sonenLambalar = { "Lamba_Hastane_2" };
    [Range(0, 1)] public float titremeDerinligi = 0.35f;
    [Range(0.5f, 30)] public float titremeHizi = 9;
    [Tooltip("Ortalama kaç saniyede bir söner")]
    [Min(0.5f)] public float sonmeAraligi = 7;
    [Min(0.05f)] public float sonmeSuresi = 0.6f;

    [Header("Hastane floresanı (ST_Hastane altındaki ışık adları)")]
    public string[] floresanTitreyenler = { "Isik_Koridor", "Isik_Sacak" };
    [Tooltip("Ortalama kaç saniyede bir cızırdayıp söner")]
    [Min(0.5f)] public float floresanAraligi = 5;

    [Header("Hastanenin üst katları (kat, oyuncunun yüksekliğinden bulunur: 3,6 ve 7,6 m)")]
    public KatIsigi[] katIsiklari =
    {
        // 1. kat: yağmalanmış. Bir lamba düzgün, biri arada cızırdar, biri bozuk.
        new KatIsigi { isaret = "Isaret_Isik_K1_1", renk = new Color(0.82f, 1f, 0.9f), siddet = 5f, menzil = 10f, titreme = Titreme.AraSira, levha = 2.2f },
        new KatIsigi { isaret = "Isaret_Isik_K1_2", renk = new Color(0.82f, 1f, 0.9f), siddet = 5.5f, menzil = 10f, titreme = Titreme.Bozuk, levha = 2.2f, oda = true },
        new KatIsigi { isaret = "Isaret_Isik_K1_3", renk = new Color(0.86f, 0.98f, 0.86f), siddet = 4f, menzil = 10f, titreme = Titreme.Sabit, levha = 1.8f, oda = true },
        // 2. kat: elektrik gitmiş, yalnız soğuk ve sönük acil durum ışıkları. Fener bulmayan da yolunu görür.
        new KatIsigi { isaret = "Isaret_Isik_K2_1", renk = new Color(0.5f, 0.72f, 1f), siddet = 2.6f, menzil = 10f, titreme = Titreme.Sabit, levha = 0.7f },
        new KatIsigi { isaret = "Isaret_Isik_K2_2", renk = new Color(0.5f, 0.72f, 1f), siddet = 2.6f, menzil = 10f, titreme = Titreme.Nabiz, levha = 0.7f },
        new KatIsigi { isaret = "Isaret_Isik_K2_3", renk = new Color(0.5f, 0.72f, 1f), siddet = 2.6f, menzil = 10f, titreme = Titreme.Sabit, levha = 0.7f, oda = true },
        // Merdiven evi: yanık floresanlar, kısık soğuk ışık. Yalnız oyuncunun boyuna yakın olanlar açılır.
        new KatIsigi { isaret = "Isaret_Isik_Merdiven_0", renk = new Color(0.62f, 0.85f, 0.9f), siddet = 2.4f, menzil = 6.5f, titreme = Titreme.AraSira, levha = 0 },
        new KatIsigi { isaret = "Isaret_Isik_Merdiven_1", renk = new Color(0.62f, 0.85f, 0.9f), siddet = 2.4f, menzil = 6.5f, titreme = Titreme.Sabit, levha = 0 },
        new KatIsigi { isaret = "Isaret_Isik_Merdiven_2", renk = new Color(0.55f, 0.78f, 1f), siddet = 2.2f, menzil = 6.5f, titreme = Titreme.Nabiz, levha = 0 },
        new KatIsigi { isaret = "Isaret_Isik_Merdiven_3", renk = new Color(0.55f, 0.78f, 1f), siddet = 2.2f, menzil = 6.5f, titreme = Titreme.Sabit, levha = 0 },
    };
    [Tooltip("Modeldeki öteki tavan lambalarının (ışığı olmayanlar) parlaklığı: 1. kat")]
    [Range(0, 2)] public float kat1LambaParlakligi = 0.25f;
    [Tooltip("Aynısı, 2. kat: sönük")]
    [Range(0, 2)] public float kat2LambaParlakligi = 0.04f;
    [Tooltip("İlacın yanındaki küçük sıcak ışık: karanlık katta gözü ilaca çeker. İlaç alınınca kısılır")]
    public Color ilacIsikRengi = new Color(1f, 0.82f, 0.45f);
    [Min(0)] public float ilacIsikSiddeti = 2.2f;
    [Min(0.1f)] public float ilacIsikMenzili = 5f;
    [Range(0, 3)] public float ilacHaleGucu = 0.35f;
    [Min(0.1f)] public float ilacHaleBoyutu = 0.7f;
    [Tooltip("2. katta gözün karanlığa alışması: oyuncunun üstünde duran, YALNIZ zombi ve etkileşim katmanlarını aydınlatan zayıf ışık. Duvarları açmaz; fenersiz de zombi seçilir. 0 = kapalı")]
    [Range(0, 60)] public float gozIsikSiddeti = 22f;
    [Tooltip("Aynı ışığın 1. kattaki payı (orada lambalar yanıyor, az yeter)")]
    [Range(0, 1)] public float gozIsikKat1 = 0.45f;
    [Min(0.1f)] public float gozIsikMenzili = 22f;
    public Color gozIsikRengi = new Color(0.62f, 0.8f, 1f);

    [Header("2. kat gerçekten karanlık (kutuyu boşaltınca eski loş hali döner)")]
    public bool kat2Karanlik = true;
    [Tooltip("Gölgenin rengi. Zifiri değildir: dibindeki duvar ve kapı fenersiz de sezilir")]
    public Color kat2OrtamRengi = new Color(0.08f, 0.1f, 0.13f);
    [Tooltip("Uzak, karanlığın içinde kaybolur")]
    public Color kat2SisRengi = new Color(0.016f, 0.022f, 0.03f);
    [Min(1)] public float kat2SisBitisi = 24f;
    [Tooltip("Acil durum ışıklarının payı ve menzili: bütün katı değil, yalnız altındaki yeri gösteren küçük adacıklar")]
    [Range(0, 1)] public float kat2IsikPayi = 0.4f;
    [Min(0.5f)] public float kat2IsikMenzili = 5.5f;
    [Tooltip("Ay ışığının içeri sızan payı (gölge ayı tam kesmez)")]
    [Range(0, 1)] public float kat2AyPayi = 0.1f;
    [Tooltip("Göz ışığı bu katta: yalnız çok yakındaki zombinin silüeti seçilir")]
    [Range(0, 60)] public float kat2GozSiddeti = 10f;
    [Min(0.1f)] public float kat2GozMenzili = 7.5f;

    [Header("F7: ilaç alınınca hastanenin elektriği kesilir (kutuyu boşaltınca kapanır)")]
    public bool ilacKesintisi = true;
    [Tooltip("Işıklar bu kadar çakıp söner (sn)")]
    [Min(0)] public float kesintiCakma = 0.5f;
    [Tooltip("Karanlık ve sessiz kalan süre (sn). Ortam aydınlığı, göz ışığı ve fener açık kalır: zifiri değildir")]
    [Min(0)] public float kesintiSuresi = 2f;
    [Tooltip("Sonra aynı ışıklar acil durum ışığı olarak döner: rengi ve gücü")]
    public Color acilRenk = new Color(1f, 0.3f, 0.2f);
    [Range(0, 2)] public float acilGuc = 0.8f;

    [Header("Girilen evlerin iç ışığı (Isaret_Isik_1; ev başına tek, gölgesiz ve sönük)")]
    public Color evIsikRengi = new Color(1f, 0.7f, 0.42f);
    [Min(0)] public float evIsikSiddeti = 4.5f;
    [Min(0.1f)] public float evIsikMenzili = 8f;
    [Tooltip("Oyuncu eve bu kadar yaklaşınca ışık açılır (m, duvardan)")]
    [Min(1)] public float evIsikUzakligi = 16f;
    [Tooltip("Evin içinde gölgede kalan yerlerin rengi: sokağın ay ışığı içeri dolmasın, lamba işe yarasın; zifiri de olmasın")]
    public Color evOrtamRengi = new Color(0.27f, 0.265f, 0.275f);
    [Tooltip("Göz ışığının (gozIsikSiddeti) evlerdeki payı: yalnız zombi ve etkileşim katmanı (kapı, ganimet) alır; ev fenerden önce gezilir")]
    [Range(0, 1)] public float gozIsikEv = 0.35f;

    [Header("Girilen evler sokaktan belli olsun: aralık kapıdan sızan sıcak ışık (kutuyu boşaltınca kapanır)")]
    public bool evKapiIsigi = true;
    [Tooltip("Kapı ışığının, yerdeki lekenin ve halenin rengi: sokak lambasından daha turuncu")]
    public Color evKapiRengi = new Color(1f, 0.55f, 0.08f);
    [Tooltip("Kapının arkasındaki gölgesiz ışık: ön odayı ve sundurmayı aydınlatır, sokağın zeminini almaz")]
    [Min(0)] public float evKapiSiddeti = 8f;
    [Min(0.1f)] public float evKapiMenzili = 5.5f;
    [Tooltip("Oyuncu bu kadar yaklaşınca yanar (m). Uzaktan parıltısı zaten görünür")]
    [Min(1)] public float evKapiUzakligi = 40f;
    [Tooltip("Eşikten yere düşen ışık lekesi (ışık değil, çizim)")]
    [Range(0, 3)] public float evSizintiGucu = 1.1f;
    [Tooltip("Kapı aralığının sisteki parıltısı: uzaktan yol gösterir, yaklaşınca söner")]
    [Range(0, 3)] public float evKapiHaleGucu = 1.6f;
    [Min(0.1f)] public float evKapiHaleBoyutu = 3.4f;
    [Range(0, 1)] public float evKapiHaleSisDirenci = 0.9f;
    [Tooltip("ERZAK yazısı ve oku toplanabilir eşyayla aynı turuncuyla ışır: parlaklığı (0 = kapalı, eski boya)")]
    [Range(0, 2)] public float erzakIsimasi = 0.75f;
    [Tooltip("Yazının önündeki turuncu parıltı: yazı yandan okunmazken evi sokağın öbür ucundan belli eder, yaklaşınca söner")]
    [Range(0, 3)] public float erzakHaleGucu = 1f;
    [Min(0.1f)] public float erzakHaleBoyutu = 3f;
    [Tooltip("Ay gölgesinde kalan evin ERZAK yazısının kendi ışıması (0 = kapalı). Değişince Ortamı Kur çalışmalı.")]
    [Range(0, 1)] public float erzakGolgeIsimasi = 0.12f;

    [Header("Toplanabilir eşyalar turuncu parlayıp söner: mermi, bandaj, fener, ilaç (kutuyu boşaltınca kapanır)")]
    public bool esyaPariltisi = true;
    [Tooltip("Turuncu = işine yarar. ERZAK yazısı da bu rengi kullanır. Yeşil 0,45'in altında pembeye, 0,6'nın üstünde sarıya kayar")]
    public Color esyaRengi = new Color(1f, 0.52f, 0.02f);
    [Tooltip("Bir parlayıp sönme (sn)")]
    [Min(0.2f)] public float esyaNabizSuresi = 1.8f;
    [Range(0, 3)] public float esyaIsimasi = 1f;
    [Range(0, 3)] public float esyaHaleGucu = 1f;
    [Min(0.05f)] public float esyaHaleBoyutu = 0.6f;
    [Tooltip("İlacın var olan ışığı ve halesi bu renkte nabız atar: kutu açık renk kalır, dolap turuncu parlar")]
    public Color ilacPariltiRengi = new Color(1f, 0.56f, 0.16f);
    [Tooltip("Mermi çıkan sandığın ipucu, eşyaya göre (0 = kapalı)")]
    [Range(0, 1)] public float sandikPayi = 0.02f;

    [Header("Veronica'nın odalı evi: salonun ve Veronica'nın odasının lambası (annenin odasını komodindeki abajur aydınlatır)")]
    public bool evOdaIsiklari = true;
    public Color evOdaRengi = new Color(1f, 0.68f, 0.38f);
    [Min(0)] public float salonSiddeti = 4f;
    [Min(0.1f)] public float salonMenzili = 5.5f;
    [Min(0)] public float veronicaOdasiSiddeti = 2.2f;
    [Min(0.1f)] public float veronicaOdasiMenzili = 4.5f;

    [Header("El feneri: önündeki zombi yakınsa kısılır (yüzü ve gövdesi beyaza patlamasın)")]
    [Tooltip("Zombinin fenerden alacağı en çok ışık (şiddet / uzaklık karesi). Küçük = yakında daha kısık. 0 = kısma yok")]
    [Min(0)] public float fenerZombiSiniri = 3f;
    [Tooltip("Fener en çok bu orana kadar kısılır: arkadaki yol büsbütün kararmasın")]
    [Range(0.02f, 1)] public float fenerEnAz = 0.1f;
    [Tooltip("Kısılma ve açılma hızı")]
    [Min(0.5f)] public float fenerUyumHizi = 7f;

    [Header("Hastanenin cephesi")]
    [Tooltip("Kırmızı haçın kendisi sisten ne kadar az etkilenir (1 = hiç)")]
    [Range(0, 1)] public float hacSisDirenci = 0.9f;
    [Tooltip("Üst katlarda ışığı açık kalmış pencereler: ön yüzde, hastanenin yerelinde (x; y). Arkasında duvar yoksa konmaz")]
    public Vector2[] isikliPencereler = { new Vector2(8, 13.8f), new Vector2(-12, 17.8f), new Vector2(12, 21.8f), new Vector2(-4, 21.8f) };
    public Color isikliPencereRengi = new Color(0.62f, 0.78f, 0.72f);
    [Range(0, 3)] public float isikliPencereGucu = 0.8f;

    [Header("Tepe lambaları (polis, ambulans)")]
    public Color polisRenk1 = new Color(0.25f, 0.35f, 1f);
    public Color polisRenk2 = new Color(1f, 0.15f, 0.12f);
    [Min(0)] public float polisSiddeti = 9;
    [Min(0.1f)] public float polisHizi = 2.2f;
    public Color ambulansRenk1 = new Color(1f, 0.2f, 0.15f);
    public Color ambulansRenk2 = new Color(0.9f, 0.92f, 1f);
    [Min(0)] public float ambulansSiddeti = 7;
    [Min(0.1f)] public float ambulansHizi = 1.4f;

    [Header("Pencere ışıkları")]
    [Tooltip("Veronica'nın evinin ön penceresi: dışarıdaki tek sıcak, güvenli ışık")]
    public Color pencereRengi = new Color(1f, 0.68f, 0.36f);
    [Range(0, 4)] public float pencereGucu = 2f;
    [Tooltip("Evin pencereleri içeriden: camda dışarının soğuk ay ve sis parıltısı (0 = kapalı, cam simsiyah)")]
    public Color pencereIcRengi = new Color(0.4f, 0.52f, 0.72f);
    [Range(0, 1)] public float pencereIcGucu = 0.2f;

    [Header("Rüzgarda uçuşan kağıt ve yaprak (oyuncunun çevresinde)")]
    [Range(0, 80)] public int ucusanAdedi = 26;
    public Vector3 ruzgar = new Vector3(1.6f, 0f, 0.9f);
    [Range(0, 3)] public float ruzgarSertligi = 1.2f;
    public Color ucusanRengi = new Color(0.68f, 0.64f, 0.56f);

    [Header("Ortam sesleri (seviyeler: Belgeler/Notlar/ses_sozlesme.md; sürekli sesler çok kısık)")]
    public AudioClip ruzgarSesi;
    [Range(0, 1)] public float ruzgarDuzeyi = 0.10f;
    [Tooltip("Oyuncu hastanenin içindeyken rüzgar bu seviyeye iner")]
    [Range(0, 1)] public float ruzgarIcDuzeyi = 0.03f;
    public AudioClip floresanUgultusu;
    [Range(0, 1)] public float floresanDuzeyi = 0.08f;
    [Tooltip("Uğultunun üst katlardaki oranı (1. kat, 2. kat)")]
    public Vector2 floresanKatOrani = new Vector2(1f, 0.35f);
    public AudioClip tabelaCizirtisi;
    [Range(0, 1)] public float tabelaDuzeyi = 0.12f;
    [Tooltip("Varil ateşinin çıtırtısı: en yakın iki ateşte çalar (3B)")]
    public AudioClip varilAtesSesi;
    [Range(0, 1)] public float varilAtesDuzeyi = 0.20f;
    [Tooltip("Hastanenin iç ortamı: yalnız oyuncu içerideyken (2B)")]
    public AudioClip hastaneIcSesi;
    [Range(0, 1)] public float hastaneIcDuzeyi = 0.10f;
    [Tooltip("İçeri girip çıkarken seslerin geçiş hızı (saniyede seviye)")]
    [Min(0.01f)] public float sesGecisHizi = 0.12f;
    [Tooltip("Uzakta silah, köpek, siren: aralıklarla rastgele biri çalar")]
    public AudioClip[] uzakSesler = new AudioClip[0];
    [Range(0, 1)] public float uzakDuzeyi = 0.25f;
    public Vector2 uzakSesAraligi = new Vector2(14, 40);
}
