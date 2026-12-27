using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Menü: Oyun > Şehri Yerleştir
/// 1) Blender/Export içindeki yeni FBX ve PNG dosyalarını projeye kopyalar.
/// 2) "Sehir" kökünü aşağıdaki tablolardan baştan kurar: zemin, yollar, kaldırımlar, yapılar, eşyalar, ışıklar.
///    Tekrar çalışınca aynı sonuç çıkar, hiçbir şey çoğalmaz. "Oynanis" köküne dokunmaz.
/// 3) Modeli henüz gelmemiş yapı ve eşyanın yerine adlandırılmış boş obje koyar, uyarı yazar (gri kutu konmaz).
///    Yol ve kaldırım parçası gelmediyse aynı ölçüde geçici parça kullanır.
/// 4) Yol, kaldırım ve hastane önü parçalarını denetler (çakışma, boşluk, ölçek) ve sonucu Console'a yazar.
/// 5) 3. aşama: meydanın taş zemini, harita sınırının tel örgüsü (SinirHatlari), ilan ve notlar (Ilanlar).
public static class SehirYerlestir
{
    const string ModelKlasoru = "Assets/_Oyun/Modeller";
    const string GeciciKlasor = "Assets/_Oyun/Modeller/Gecici";
    const string MateryalKlasoru = "Assets/_Oyun/Materyaller";
    const int ZeminKatmani = 6, EngelKatmani = 7;

    // Ön yüzün (ya da bordürün) baktığı yön, Y ekseninde derece
    const float Kuzey = 0, Dogu = 90, Guney = 180, Bati = 270;

    // ---------------- Yapılar ----------------
    // Obje adı, model adı, doku varyantı (yoksa boş), x, z, ön yüz
    static readonly (string ad, string model, string varyant, float x, float z, float yon)[] Yapilar =
    {
        ("Ev_Veronica",  "ST_Ev_Veronica", "",  -60, -51, Kuzey),
        ("Ev_Kapali_1",  "ST_Ev_Kapali",   "A", -74, -51, Kuzey),
        ("Ev_Kapali_2",  "ST_Ev_Kapali",   "B", -46, -51, Kuzey),
        ("Ev_Kapali_3",  "ST_Ev_Kapali",   "C", -20, -51, Kuzey),
        ("Ev_Kapali_4",  "ST_Ev_Kapali",   "A",   0, -51, Kuzey),
        ("Ev_Kapali_5",  "ST_Ev_Kapali",   "B",  20, -51, Kuzey),
        // Ev Sokağı'nın kuzeyi (3. aşama): ön yüz güneye, yola bakar. Ön duvar z -33,85, kaldırım z -34'te biter.
        ("Ev_Kapali_6",  "ST_Ev_Kapali",   "B", -68, -29, Guney),
        ("Ev_Kapali_7",  "ST_Ev_Kapali",   "C", -54, -29, Guney),
        ("Ev_Kapali_8",  "ST_Ev_Kapali",   "A", -40, -29, Guney),
        // 24 Aralık: Ev Sokağı'nın boşlukları. Yan yana iki ev aynı dokuda değil. Aralarda en az 1,8 m kalır.
        // Girilen evler (dalga2_sozlesme.md): dış ölçü ST_Ev_Kapali ile aynı, içi Ic_Ev_n. Kapı kanadını oynanış koyar.
        ("Ev_Girilir_1", "ST_Ev_Girilir_1", "A", -33, -51, Kuzey),
        ("Ev_Girilir_3", "ST_Ev_Girilir_3", "C",  33, -51, Kuzey),
        ("Ev_IkiKat",    "ST_Ev_IkiKat",   "A",  45, -51, Kuzey),       // Hastane Caddesi'nin güney ucunu kapatır
        ("Ev_Girilir_2", "ST_Ev_Girilir_2", "B", -13.6f, -29, Guney),    // Çarşı ile meydanın arasındaki köşe
        ("Ev_Kapali_13", "ST_Ev_Kapali",   "C",  61.8f, -29, Guney),    // doğu uç, benzinliğin karşısı
        ("Ev_Kapali_14", "ST_Ev_Kapali",   "C", -81.8f, -40, Dogu),     // batı uçta telin arkası: sokak boşluğa açılmaz
        ("Benzinlik",    "ST_Benzinlik",   "",   62, -52, Kuzey),
        ("Market",       "ST_Market",      "",  -14, -12, Bati),
        ("Eczane",       "ST_Eczane",      "",  -14,   5, Bati),
        // Apartman iki ayrı model (carsi_sozlesme.md): A 14x12, B 12x14. A'nın iki duvar rengi var (A ve C):
        // yan yana duranlar farklı renkte.
        ("Apartman_1",   "ST_Apartman_A",  "A", -38, -10, Dogu),
        ("Apartman_2",   "ST_Apartman_A",  "C", -38,  10, Dogu),
        ("Apartman_3",   "ST_Apartman_B",  "",   33, -20, Dogu),
        ("Apartman_4",   "ST_Apartman_B",  "",   33,   8, Dogu),
        ("Apartman_5",   "ST_Apartman_A",  "C",  60, -15, Bati),
        ("Apartman_6",   "ST_Apartman_A",  "A",  60,  10, Bati),
        ("Saat_Kulesi",  "ST_SaatKulesi",  "",   10,  -5, Kuzey),
        ("Hastane",      "ST_Hastane",     "",   45,  58, Guney),
    };

    // ---------------- Yollar (8 m geniş) ----------------
    // Kavşaklar arasındaki düz yollar: obje adı, merkez x, z, uzunluk, yön. Parçalar yolun yerel z ekseninde dizilir.
    static readonly (string ad, float x, float z, float boy, float yon)[] Yollar =
    {
        ("Ev_Sokagi_1",            -52.5f, -40, 47, Dogu),  // x -76..-29
        ("Ev_Sokagi_2",             10,    -40, 62, Dogu),  // x -21..41
        ("Ev_Sokagi_3",             62.5f, -40, 27, Dogu),  // x 49..76
        ("Carsi_Sokagi",           -25,     -5, 62, Kuzey), // z -36..26
        ("Hastane_Caddesi",         45,     -5, 62, Kuzey), // z -36..26
        ("Hastane_Caddesi_Kuzey",   45,     40, 12, Kuzey), // z 34..46, hastanenin girişine
        ("Ust_Sokak",               10,     30, 62, Dogu),  // x -21..41
    };

    static readonly (string ad, float x, float z)[] Kavsaklar =
    {
        ("Kavsak_Ev_Carsi",    -25, -40),  // T: kuzeyi açık
        ("Kavsak_Ev_Hastane",   45, -40),  // T: kuzeyi açık
        ("Kavsak_Ust_Carsi",   -25,  30),  // L: doğusu ve güneyi açık
        ("Kavsak_Ust_Hastane",  45,  30),  // T: batısı, güneyi ve kuzeyi açık
    };

    // ---------------- Kaldırımlar (2 m geniş, üstü y = 0,15) ----------------
    // Düz şeritler: obje adı, dikdörtgen (x1, z1, x2, z2), bordürün baktığı yön.
    // Şerit kavşağın açık yanında köşe karesinden önce (kavşağa 2 m kala) biter.
    // Kavşağın kapalı yanında ve yalnız bir yanı yola bakan köşe karesinde düz devam eder.
    static readonly (string ad, float x1, float z1, float x2, float z2, float bordur)[] Kaldirimlar =
    {
        ("Ev_Guney",      -76, -46,  76, -44, Kuzey),  // iki T kavşağın kapalı güney yanından geçer
        ("Ev_Kuzey_1",    -76, -36, -31, -34, Guney),
        ("Ev_Kuzey_2",    -19, -36,  39, -34, Guney),
        ("Ev_Kuzey_3",     51, -36,  76, -34, Guney),
        ("Carsi_Bati",    -31, -34, -29,  36, Dogu),   // L kavşağın kapalı batı yanı ve dış köşesi dahil
        ("Carsi_Dogu",    -21, -34, -19,  24, Bati),
        ("Ust_Kuzey",     -29,  34,  39,  36, Guney),  // L kavşağın kapalı kuzey yanı dahil
        ("Ust_Guney",     -19,  24,  39,  26, Kuzey),
        ("Hastane_Bati",   39, -34,  41,  24, Dogu),
        ("Hastane_Dogu",   49, -34,  51,  36, Bati),   // Üst Sokak kavşağının kapalı doğu yanı dahil
    };

    // İç köşeler (iki yanı yola bakan 2x2 kare): obje adı, merkez x, z, dönüş.
    // ST_Kaldirim_Kose'nin bordürü yerel +x ve +z'de. Dönüş 0: +x,+z / 90: +x,-z / 180: -x,-z / 270: -x,+z.
    static readonly (string ad, float x, float z, float yon)[] Koseler =
    {
        ("Kose_Ev_Carsi_KB",    -30, -35,  90),
        ("Kose_Ev_Carsi_KD",    -20, -35, 180),
        ("Kose_Ev_Hastane_KB",   40, -35,  90),
        ("Kose_Ev_Hastane_KD",   50, -35, 180),
        ("Kose_Ust_Carsi_GD",   -20,  25, 270),
        ("Kose_Ust_Hastane_GB",  40,  25,   0),
        ("Kose_Ust_Hastane_KB",  40,  35,  90),
    };

    // Hastane önü asfaltı (x 27..63, z 36..47) eksi Hastane Caddesi'nin kuzey ucu (x 41..49, z 36..46)
    static readonly (string ad, float x1, float z1, float x2, float z2)[] Asfaltlar =
    {
        ("Asfalt_HastaneOnu_Bati", 27, 36, 41, 47),
        ("Asfalt_HastaneOnu_Dogu", 49, 36, 63, 47),
        ("Asfalt_HastaneOnu_Giris", 41, 46, 49, 47),
    };

    // Denetim: kaldırım + yol + hastane önü parçalarının birlikte örtmesi gereken alan (birleşim)
    static readonly Rect[] BeklenenAlan =
    {
        Rect.MinMaxRect(-76, -46, 76, -34),  // Ev Sokağı ve iki yanı
        Rect.MinMaxRect(-31, -34, -19, 36),  // Çarşı Sokağı ve L kavşak
        Rect.MinMaxRect(-31,  24, 51, 36),   // Üst Sokak ve iki kavşağı
        Rect.MinMaxRect( 39, -34, 51, 36),   // Hastane Caddesi
        Rect.MinMaxRect( 27,  36, 63, 47),   // hastane önü (caddenin kuzey ucu dahil)
    };

    // ---------------- Eşyalar ----------------
    // Obje adı, model, x, y, z, yön, ayar. y: kaldırım üstü 0,15; yol ve hastane önü 0.
    // ayar "isik": ışıyan materyali ve ışığı açık. Boşsa ışıyan yüzler sönük, ışık yok.
    const string Lamba = "ST_SokakLambasi", Araba = "ST_Araba";
    static readonly (string ad, string model, float x, float y, float z, float yon, string ayar)[] Esyalar =
    {
        // Ev Sokağı (yol z -44..-36). Lamba direği kaldırımın yola 1,4 m uzağında, kolu yola uzanır.
        ("Lamba_Ev_1",       Lamba, -52,   0.15f, -45.4f,   0, "isik"),
        ("Lamba_Ev_2",       Lamba, -36,   0.15f, -34.6f, 180, "isik"),
        ("Lamba_Ev_3",       Lamba, -12,   0.15f, -45.4f,   0, ""),      // kırık
        ("Lamba_Ev_4",       Lamba,   6,   0.15f, -34.6f, 180, "isik"),
        ("Lamba_Ev_5",       Lamba,  26,   0.15f, -45.4f,   0, "isik"),
        ("Lamba_Ev_6",       Lamba,  62,   0.15f, -34.6f, 180, "isik"),
        ("Lamba_Ev_7",       Lamba, -72,   0.15f, -34.6f, 180, ""),      // kırık
        ("Araba_Ev_1",       Araba, -40,   0,     -37.9f,  90, ""),      // kuzey şeritte park etmiş
        ("Araba_Ev_2",       Araba,  14,   0,     -42f,   262, ""),
        ("Araba_Ev_Yanmis",  "ST_Araba_Yanmis", -6, 0, -39.5f, 100, ""),
        ("Valiz_1",          "ST_Valiz",     -45,   0.15f, -45.3f,  20, ""), // kapalı evin önünde bırakılmış
        ("Valiz_2",          "ST_Valiz",     -43.8f,0.15f, -45.5f,  95, ""),
        ("CopKutusu_Ev_1",   "ST_CopKutusu", -55,   0.15f, -45.3f,   0, ""),
        ("CopPoseti_Ev_1",   "ST_CopPoseti", -54,   0.15f, -45.5f,  40, ""),
        ("CopKutusu_Ev_2",   "ST_CopKutusu",  31,   0.15f, -34.8f, 180, ""),
        ("CopPoseti_Ev_2",   "ST_CopPoseti",  32,   0.15f, -35f,    10, ""),

        // Hastane Caddesi (yol x 41..49): araba yığını, polis ışığı
        ("Lamba_Hastane_1",  Lamba, 39.6f, 0.15f, -24,  90, "isik"),
        ("Lamba_Hastane_2",  Lamba, 50.4f, 0.15f,  -6, 270, "isik"),
        ("Lamba_Hastane_3",  Lamba, 39.6f, 0.15f,  10,  90, ""),         // kırık
        ("Lamba_Hastane_4",  Lamba, 50.4f, 0.15f,  20, 270, "isik"),
        // Polis ve Araba_Hastane_1, oynanışın zombi noktalarından (45; -28) ve (43; -16) en az 1,5 m uzakta
        ("Araba_Polis",      "ST_Araba_Polis", 43.2f, 0, -31.5f, 25, "isik"),
        ("Araba_Hastane_1",  Araba, 42.8f, 0, -20.5f,  12, ""),
        ("Araba_Hastane_2",  Araba, 47.2f, 0, -12.5f, 196, ""),
        ("Araba_Hastane_3",  Araba, 45.5f, 0,  -1,     74, "isik"),     // yola çapraz durmuş, farları yanık
        ("Araba_Hastane_Yanmis", "ST_Araba_Yanmis", 46.8f, 0, 6, 150, ""),
        ("Araba_Hastane_4",  Araba, 47,    0,  14,    340, ""),
        ("Araba_Hastane_5",  Araba, 42.8f, 0,  22,    165, ""),

        // Hastane önü (x 27..63, z 36..47; hastane_sozlesme.md 4. bölüm). Lambalar sahanlığın (z 45..47) önünde.
        ("Lamba_HastaneOnu_1", Lamba, 37, 0, 44.4f, 180, "isik"),
        ("Lamba_HastaneOnu_2", Lamba, 53, 0, 44.4f, 180, "isik"),
        ("Ambulans",         "ST_Ambulans", 53,    0, 41.5f,  70, "isik"),  // kapıya yanaşmış
        ("Cadir",            "ST_Cadir",    33.5f, 0, 41,    180, "isik"),  // giriş güneye, içi kısık sıcak ışık
        ("Sedye_1",          "ST_Sedye",    40,    0, 44.5f,  75, ""),      // ikincisi devrik: EkParcalar'da

        // Harita sınırının tel örgüsü SinirHatlari tablosunda. Ev Sokağı'nın iki ucunda telin önündeki beton bloklar:
        ("Sinir_Bati_Blok_1", "ST_BetonBlok", -74.6f, 0, -41.6f, 84, ""),
        ("Sinir_Bati_Blok_2", "ST_BetonBlok", -74.9f, 0, -38.3f, 97, ""),
        ("Sinir_Dogu_Blok_1", "ST_BetonBlok", 74.7f, 0, -42.2f, 93, ""),
        ("Sinir_Dogu_Blok_2", "ST_BetonBlok", 74.4f, 0, -38.9f, 78, ""),
        ("Sinir_Dogu_Blok_3", "ST_BetonBlok", 73.2f, 0, -36.9f, 31, ""),   // itilmiş, yola çapraz

        // Kuru ağaçlar. 1-2: kuzey evlerin arkası; 3 ve 5: Hastane Caddesi'nin batısında apartman araları;
        // 4, 6, 7 ve Dis_*: sınır telinin dışında, sisin içinde derinlik verir (oyuncu ulaşamaz).
        ("Agac_1", "ST_KuruAgac", -61,  0, -21,  20, ""),
        ("Agac_2", "ST_KuruAgac", -47,  0, -21, 150, ""),
        ("Agac_3", "ST_KuruAgac",  33, -0.05f,  -6, 260, ""),
        ("Agac_4", "ST_KuruAgac",  56.3f, -0.05f, 2.2f, 75, ""),
        ("Agac_5", "ST_KuruAgac",  33, -0.05f,  19, 190, ""),
        ("Agac_6", "ST_KuruAgac",  70.5f, -0.05f, -27,  40, ""),
        ("Agac_7", "ST_KuruAgac",  58, -0.05f,  24, 310, ""),
        ("Agac_Dis_1", "ST_KuruAgac", -52, -0.05f,  -8, 100, ""),
        ("Agac_Dis_2", "ST_KuruAgac", -60, -0.05f,  10, 230, ""),
        ("Agac_Dis_3", "ST_KuruAgac", -49, -0.05f,  24,  60, ""),
        ("Agac_Dis_4", "ST_KuruAgac", -66, -0.05f, -14, 330, ""),
        ("Agac_Dis_5", "ST_KuruAgac", -12, -0.05f,  43, 170, ""),
        ("Agac_Dis_6", "ST_KuruAgac",   9, -0.05f,  46,  25, ""),
        ("Agac_Dis_7", "ST_KuruAgac",  21, -0.05f,  42, 280, ""),

        // ---- 3. aşama: Çarşı Sokağı (yol x -29..-21; kaldırım batı x -31..-29, doğu x -21..-19) ----
        // Kimlik: kapalı kepenk, yanıp sönen neon. Zombi şeridi: x -26..-23 boş bırakıldı.
        ("Lamba_Carsi_1",     Lamba, -30.4f, 0.15f, -22,    90, "isik"),
        ("Lamba_Carsi_2",     Lamba, -19.6f, 0.15f, -5.2f, 270, ""),      // kırık; market ile eczanenin arası
        ("Lamba_Carsi_3",     Lamba, -30.4f, 0.15f,  14,    90, "isik"),
        ("Araba_Carsi_1",     Araba, -27.4f, 0,     -14,     8, ""),       // batı şeritte bırakılmış
        ("CopKutusu_Carsi_1", "ST_CopKutusu", -19.8f, 0.15f,  -2.2f, 270, ""),
        ("CopPoseti_Carsi_1", "ST_CopPoseti", -20.4f, 0.15f,  -0.8f,  30, ""),
        ("CopPoseti_Carsi_2", "ST_CopPoseti", -20.3f, 0.15f,  -3.7f, 200, ""),
        ("CopPoseti_Carsi_3", "ST_CopPoseti", -19.7f, 0.15f,  -0.3f, 115, ""),
        ("CopKutusu_Carsi_2", "ST_CopKutusu", -19.8f, 0.15f, -24,    270, ""),
        ("CopPoseti_Carsi_4", "ST_CopPoseti", -20.4f, 0.15f, -25.3f,  70, ""),
        ("Bank_Carsi",        "ST_Bank",      -19.6f, 0.15f,  12.5f, 270, ""),
        ("Valiz_Carsi_1",     "ST_Valiz",     -29.7f, 0.15f,   2,     40, ""),
        ("Valiz_Carsi_2",     "ST_Valiz",     -30.1f, 0.15f,   3.1f, 110, ""),

        // ---- Üst Sokak (yol z 26..34; kaldırım güney z 24..26, kuzey z 34..36) ----
        // Kimlik: askeri kontrol noktası. Beton bloklar zikzak; her sırada en az 3,6 m geçit kalır.
        // Hastaneye 12 m'den yakın ışık konmaz (hastane mesh'i 8 ışık sınırında): yanan lamba yalnız x = 2'de.
        ("Lamba_Ust_1",        Lamba,  2,  0.15f, 35.4f, 180, "isik"),
        ("Lamba_Ust_2",        Lamba, -14, 0.15f, 24.6f,   0, ""),         // kırık
        ("Blok_Ust_1",         "ST_BetonBlok", -6, 0, 27.2f, 90, ""),      // 1. sıra: güney yarı kapalı (z 26,2..30,4)
        ("Blok_Ust_2",         "ST_BetonBlok", -6, 0, 29.4f, 90, ""),
        ("Blok_Ust_3",         "ST_BetonBlok", -2, 0, 30.6f, 90, ""),      // 2. sıra: kuzey yarı kapalı (z 29,6..33,8)
        ("Blok_Ust_4",         "ST_BetonBlok", -2, 0, 32.8f, 90, ""),
        ("Blok_Ust_5",         "ST_BetonBlok", 20, 0, 30.6f, 90, ""),      // 3. sıra: kuzey yarı kapalı
        ("Blok_Ust_6",         "ST_BetonBlok", 20, 0, 32.9f, 84, ""),
        ("Araba_Ust_Yanmis_1", "ST_Araba_Yanmis",  8, 0, 31.6f,  75, ""),
        ("Araba_Ust_Yanmis_2", "ST_Araba_Yanmis", 27, 0, 28.2f, 100, ""),
        ("Valiz_Ust_1",        "ST_Valiz", -3.6f, 0.15f, 34.9f,  15, ""),  // kontrol noktasında bırakılanlar
        ("Valiz_Ust_2",        "ST_Valiz", -4.5f, 0.15f, 35.3f, 140, ""),
        ("Valiz_Ust_3",        "ST_Valiz",  0.6f, 0.15f, 24.9f, 250, ""),
        ("Sedye_Ust",          "ST_Sedye", 12.5f, 0,     27.3f,  80, ""),

        // ---- Meydan (taş zemin x -8..26, z -34..24, üstü y = 0,15). Saat kulesi (10; -5) gelecek: ortası boş ----
        ("Agac_Meydan_1", "ST_KuruAgac", -5,    0.15f, -26,  30, ""),
        ("Agac_Meydan_2", "ST_KuruAgac", -5.5f, 0.15f, -10, 200, ""),
        ("Agac_Meydan_3", "ST_KuruAgac", -4.8f, 0.15f,   6, 110, ""),
        ("Agac_Meydan_4", "ST_KuruAgac", -5.2f, 0.15f,  18, 290, ""),
        ("Agac_Meydan_5", "ST_KuruAgac", 23,    0.15f, -24,  80, ""),
        ("Agac_Meydan_6", "ST_KuruAgac", 23.4f, 0.15f,  -8, 250, ""),
        ("Agac_Meydan_7", "ST_KuruAgac", 22.8f, 0.15f,   8,  10, ""),
        ("Agac_Meydan_8", "ST_KuruAgac", 23.2f, 0.15f,  20, 160, ""),
        ("Bank_Meydan_1", "ST_Bank", 10, 0.15f, -12,   0, ""),             // dördü kuleye bakar
        ("Bank_Meydan_2", "ST_Bank", 10, 0.15f,   2, 180, ""),
        ("Bank_Meydan_3", "ST_Bank",  3, 0.15f,  -5,  90, ""),
        ("Bank_Meydan_4", "ST_Bank", 17, 0.15f,  -5, 270, ""),
        ("CopKutusu_Meydan_1", "ST_CopKutusu", -6.6f, 0.15f, -31,    90, ""),
        ("CopPoseti_Meydan_1", "ST_CopPoseti", -6.3f, 0.15f, -29.6f, 60, ""),
        ("CopKutusu_Meydan_2", "ST_CopKutusu", 24.6f, 0.15f,  21.5f, 270, ""),
        ("Lamba_Meydan_1", Lamba, -7.2f, 0.15f, -18,  90, "isik"),
        ("Lamba_Meydan_2", Lamba, 25.2f, 0.15f,  12, 270, "isik"),
        ("Araba_Meydan_Yanmis", "ST_Araba_Yanmis", 15, 0.15f, -22, 130, ""), // meydana sürülmüş, yanmış
        // Kayıp ilanı duvarı: iki tel örgü paneli, güney yüzü ilanlarla dolu (Ilanlar tablosu)
        ("Tel_Ilan_1",     "ST_TelOrgu",  8.5f, 0.15f, 13,     0, ""),
        ("Tel_Ilan_2",     "ST_TelOrgu", 11.5f, 0.15f, 13,     0, ""),
        ("Valiz_Meydan_1", "ST_Valiz",    9.2f, 0.15f, 12.1f, 200, ""),
        ("Valiz_Meydan_2", "ST_Valiz",   12.6f, 0.15f, 12.3f, 160, ""),

        // ---- 3. grup eşyaları (carsi_sozlesme.md) ----
        // Üst Sokak, askeri kontrol noktası: kum torbalı barikatlar blok sıralarının kapalı yarısında, levhaları
        // yaklaşan oyuncuya bakar (batıdaki batıya, doğudaki doğuya); biri kuzey kaldırımda. Geçitler açık kalır.
        ("Barikat_Ust_1", "ST_Barikat_Askeri", -7.6f, 0,     28.3f, 270, ""),
        ("Barikat_Ust_2", "ST_Barikat_Askeri", 21.6f, 0,     31.7f,  90, ""),
        ("Barikat_Ust_3", "ST_Barikat_Askeri",  8,    0.15f, 35.1f, 180, ""),
        // Variller: ikisinde ateş yanar (kor ışır, üstünde dalgalanan ışık); diğerleri sönük
        ("Varil_Ust_1",   "ST_Varil",           5,    0,     33.4f,  20, "isik"),
        ("Varil_Ust_2",   "ST_Varil",           4.2f, 0,     33.6f, 130, ""),
        ("Varil_Ust_3",   "ST_Varil",          16.5f, 0,     26.7f, 250, "isik"),
        ("Varil_Ust_4",   "ST_Varil",          -7.4f, 0.15f, 24.8f,  70, ""),
        // Kavşak köşelerinde trafik ışıkları, lambaları gelen trafiğe bakar. Biri sarıda takılı (yalnız ışır).
        ("TrafikIsigi_1", "ST_TrafikIsigi", -20.4f, 0.15f, -34.6f,  90, ""),
        ("TrafikIsigi_2", "ST_TrafikIsigi",  39.6f, 0.15f, -34.6f,   0, "isik"),
        ("TrafikIsigi_3", "ST_TrafikIsigi",  50.4f, 0.15f,  24.6f, 270, ""),
        ("PostaKutusu_1", "ST_PostaKutusu", -30.2f, 0.15f,  -3.7f,  90, ""),        // apartman geçidinin yanı
        ("PostaKutusu_2", "ST_PostaKutusu",  -6.8f, 0.15f,  22,     90, ""),        // meydanın köşesi
        ("Stant_Meydan_1", "ST_Stant",       20,    0.15f, -14,    250, ""),        // ayakta kalan tek stant
        // Yıkıntılar: batıdaki apartman geçidinin ağzı (A, geçidi kapatır), telin dışındaki boşluklar
        ("Yikinti_1",     "ST_Yikinti_A",   -31.6f, 0,       0,     90, ""),
        ("Yikinti_2",     "ST_Yikinti_B",    57.6f, -0.05f, -6.9f, 180, ""),
        ("Yikinti_3",     "ST_Yikinti_A",    12,    -0.05f, 41,    310, ""),
        ("Yikinti_4",     "ST_Yikinti_B",   -42,    -0.05f, 30,     40, ""),

        // ---- Hastane Caddesi'nin yanları ----
        ("CopKutusu_Hastane_1", "ST_CopKutusu", 38.2f, -0.05f, -8,     90, ""),
        ("CopPoseti_Hastane_1", "ST_CopPoseti", 38,    -0.05f, -6.6f, 150, ""),
        ("CopPoseti_Hastane_2", "ST_CopPoseti", 37.6f, -0.05f, -9.3f,  20, ""),
        ("Bank_Hastane",        "ST_Bank",      38.4f, -0.05f, -3,     90, ""),
        ("Araba_Dogu_Yanmis",   "ST_Araba_Yanmis", 58.5f, -0.05f, -2.5f, 20, ""), // telin dışında

        // Veronica'nın evinin içi (Belgeler/Notlar/ev_veronica_sozlesme.md; ev yereli + ev (-60, -51), iç taban y = 0,12)
        ("Ev_Yatak_Anne",     "ST_Yatak",     -62.2f,  0.12f, -54.31f,   0, ""),
        ("Ev_Yatak_Veronica", "ST_Yatak",     -56.53f, 0.12f, -54.31f,   0, ""),
        ("Ev_Komodin",        "ST_Komodin",   -63.3f,  0.12f, -55.13f,   0, "isik"), // üstünde abajur
        ("Ev_Sandalye",       "ST_Sandalye",  -61.15f, 0.12f, -53.7f,  270, ""),     // annenin yatağına bakar
    };

    // Yapıya bağlı parçalar (yapının yerel ekseninde): yapı adı, obje adı, model, konum, dönüş (Euler), etkileşim.
    // Kapı Etkilesim katmanında: açma/kapama oynanış sohbetinin işi. Pivot menteşede, içeri 0..-90 derece açılır.
    // Hastane eşyası: hastane_sozlesme.md 4. bölüm (yerel; zemin kat y = 0,1). Barikat, sandık, ilaç ve ilacın
    // depodaki iki dolap oynanışın (OynanisKur); burada yalnız Oda1'deki süs dolabı var.
    const int EtkilesimKatmani = 12;
    static readonly (string yapi, string ad, string model, Vector3 yer, Vector3 aci, bool etkilesim)[] EkParcalar =
    {
        ("Ev_Veronica", "Kapi", "ST_Kapi_Ev", new Vector3(2.6f, 0.12f, 2.35f), Vector3.zero, true),

        // Girilen evlerin sprey yazısı (dalga3_sozlesme.md D): iki pencere sırasının arasında, ok kapıyı gösterir
        ("Ev_Girilir_1", "Isaret_Erzak", "ST_Isaret_Erzak", new Vector3(-0.2f, 2.95f, 3f), Vector3.zero, false),
        ("Ev_Girilir_2", "Isaret_Erzak", "ST_Isaret_Erzak", new Vector3(-0.2f, 2.95f, 3f), Vector3.zero, false),
        ("Ev_Girilir_3", "Isaret_Erzak", "ST_Isaret_Erzak", new Vector3(-0.2f, 2.95f, 3f), Vector3.zero, false),

        ("Hastane", "Yatak_Oda3_1", "ST_HastaneYatagi", new Vector3(15.5f, 0.1f, -9.65f), Vector3.zero, false),
        ("Hastane", "Yatak_Oda3_2", "ST_HastaneYatagi", new Vector3(12f,   0.1f, -9.65f), Vector3.zero, false),
        ("Hastane", "Yatak_Oda3_3", "ST_HastaneYatagi", new Vector3(8.5f,  0.1f, -9.65f), Vector3.zero, false),
        ("Hastane", "Yatak_Oda2_1", "ST_HastaneYatagi", new Vector3(-9f,   0.1f, 9.65f), new Vector3(0, 180, 0), false),
        ("Hastane", "Yatak_Oda2_2", "ST_HastaneYatagi", new Vector3(-12.5f,0.1f, 9.65f), new Vector3(0, 180, 0), false),
        ("Hastane", "Yatak_Oda2_3", "ST_HastaneYatagi", new Vector3(-16f,  0.1f, 9.65f), new Vector3(0, 180, 0), false),
        // Serum askıları baş uçlarında; ikisi devrik (yatağa değil boşluğa düşmüş)
        ("Hastane", "Serum_Oda3_1", "ST_SerumAskisi", new Vector3(16.2f, 0.1f, -10.2f), Vector3.zero, false),
        ("Hastane", "Serum_Oda3_2", "ST_SerumAskisi", new Vector3(12.7f, 0.33f, -10.2f), new Vector3(0, 0, -80), false),
        ("Hastane", "Serum_Oda3_3", "ST_SerumAskisi", new Vector3(9.2f,  0.1f, -10.2f), Vector3.zero, false),
        ("Hastane", "Serum_Oda2_1", "ST_SerumAskisi", new Vector3(-9.7f, 0.1f, 10.2f), Vector3.zero, false),
        ("Hastane", "Serum_Oda2_2", "ST_SerumAskisi", new Vector3(-13.2f,0.33f, 10.2f), new Vector3(0, 0, 80), false),
        ("Hastane", "Serum_Oda2_3", "ST_SerumAskisi", new Vector3(-16.7f,0.1f, 10.2f), Vector3.zero, false),
        ("Hastane", "Sedye_Lobi",    "ST_Sedye", new Vector3(-4.5f, 0.1f, 9f),   new Vector3(0, 20, 0), false),
        ("Hastane", "Sedye_Oda1",    "ST_Sedye", new Vector3(12f,   0.1f, 7f),   new Vector3(0, 90, 0), false),
        ("Hastane", "Sedye_Koridor", "ST_Sedye", new Vector3(8f,    0.1f, 2.3f), new Vector3(0, 90, 0), false),
        ("Hastane", "Dolap_Oda1",    "ST_IlacDolabi", new Vector3(16f, 0.1f, 10.45f),   new Vector3(0, 180, 0), false),
        // Dışarıda devrik sedye (dünya 48,5; 43,5, dönme 200): yan yatmış
        ("Hastane", "Sedye_Disari_Devrik", "ST_Sedye", new Vector3(-3.5f, 0.3f, 14.5f), new Vector3(0, 20, 80), false),
    };

    // Devrik ya da eğik duran eşyalar: obje adı, model, konum, dönüş (Euler), ayar. Çarpışma kutusu eşyayla döner.
    static readonly (string ad, string model, Vector3 yer, Vector3 aci, string ayar)[] EgikEsyalar =
    {
        // Doğu tekerlekleri kaldırıma çıkmış araba (kaldırım 0,15 m: yana 5 derece yatık)
        ("Araba_Carsi_2",        Araba,     new Vector3(-21.7f, 0.07f, 19),  new Vector3(0, 200, -5), ""),
        // Devrilmiş banklar: biri arkaya, biri yüzüstü (yerden yükseklik = bankın yere değen yüzünün yarı kalınlığı)
        ("Bank_Meydan_Devrik_1", "ST_Bank", new Vector3(4.5f,  0.47f, 9.5f), new Vector3(-90, 25, 0), ""),
        ("Bank_Meydan_Devrik_2", "ST_Bank", new Vector3(16.5f, 0.41f, 11),   new Vector3(90, 320, 0), ""),
        // Arkaya devrilmiş stantlar: arka yüz (yerel z -0,6) yerde, ayaklar havada. y = 0,6 + meydan zemini 0,15
        ("Stant_Meydan_Devrik_1", "ST_Stant", new Vector3(5.5f, 0.75f, -23), new Vector3(-90, 35, 0), ""),
        ("Stant_Meydan_Devrik_2", "ST_Stant", new Vector3(18,   0.75f, 5),   new Vector3(-90, 290, 0), ""),
        // Ev Sokağı'nın doğu ucunda yan yatmış otobüs yolu kapatır (carsi_sozlesme.md: dönme z 90, y 1,25;
        // gövde pivotun batısına 3 m uzanır, boyu 12 m: z -45..-33). Arkasında sınır blokları ve tel var.
        ("Otobus",                "ST_Otobus", new Vector3(71, 1.25f, -39),  new Vector3(0, 8, 90), ""),
    };

    // Duvara asılan eşyalar (tabela): obje adı, model, ışının çıktığı nokta, duvarın baktığı yön (derece), ayar.
    // Noktadan duvara doğru 4 m'ye kadar ışın atılır; eşyanın pivotu duvara değdiği noktadır, +z duvardan dışarı bakar.
    static readonly (string ad, string model, float x, float y, float z, float yon, string ayar)[] DuvarEsyalari =
    {
        ("Tabela_Hastane_1", "ST_Tabela", 39.6f, 3f, -22.5f, 90, ""),        // sarı apartmanın dükkanı, sönük
        ("Tabela_Hastane_2", "ST_Tabela", 39.6f, 3f,  10.5f, 90, "isik"),    // yalnız ışır (ışık kaynağı yok)
        ("Tabela_Carsi_1",   "ST_Tabela", -30.4f, 3f,  6.2f, 90, "isik"),    // gri apartmanın zemin katı
    };

    // ---------------- Harita sınırı ----------------
    // Görünmez duvar yok: oyuncuyu tel örgü hattı durdurur (SAHNE.md). Hat adı, başlangıç (x, z), bitiş (x, z).
    // Hat yalnız x ya da z boyunca uzanır. Hattın, modeli yerinde olan bir yapının içinden geçen kısmına panel
    // konmaz (yapı zaten geçilmez): yeni bina gelince tel kendiliğinden kısalır. Halkanın içi (meydan, market,
    // apartman araları) açıktır.
    // ÖLÇÜLDÜ: ST_Ev_Kapali 10x10 tabanı doldurmaz; gövdesi L biçimindedir (ön duvar yerel z 3,0, yandaki ek bölümün
    // önü z 2,0, sundurma z 4,85'e kadar). Bu yüzden hat ön duvarın önünden değil, evin İÇİNDEN geçer (yerel z = 1):
    // güney evlerde z -50, kuzey evlerde z -30. Apartman yanlarında hat ön yüzün 2 m arkasındadır.
    const string SinirModeli = "ST_TelOrgu";
    const float PanelBoyu = 3f;
    const float Sacak = 6f; // çizim sınırının (saçak, sundurma) içinde gerçek duvar en çok bu kadar geride aranır
    static readonly (string ad, float x1, float z1, float x2, float z2)[] SinirHatlari =
    {
        ("Guney",            -76.6f, -50f,    54f,   -50f),    // güney evlerin araları
        // Benzinlik sahası (x 54..70, z -58..-46) oynanır: hat sahanın iki yanından ve dükkanın içinden (z -55) geçer
        ("Benzinlik_Bati",    54f,   -55f,    54f,   -50f),
        ("Benzinlik_Arka",    54f,   -55f,    70f,   -55f),
        ("Benzinlik_Dogu",    70f,   -55f,    70f,   -50f),
        ("Guney_Dogu",        70f,   -50f,    76.6f, -50f),
        ("Bati_Uc",          -76.6f, -50f,   -76.6f, -30f),    // Ev Sokağı'nın batı ucu
        ("Kuzeybati",        -76.6f, -30f,   -33f,   -30f),    // kuzey evlerin araları
        ("Carsi_Bati",       -33f,   -30f,   -33f,    36.6f),
        ("Ust_Kuzey",        -33f,    36.6f,  26.7f,  36.6f),
        ("HastaneOnu_Bati",   26.7f,  36.6f,  26.7f,  48f),    // hastanenin batı duvarına kadar
        ("HastaneOnu_Dogu",   63.3f,  35.6f,  63.3f,  48f),
        ("Kuzeydogu",         55f,    35.6f,  63.3f,  35.6f),
        ("Hastane_Cad_Dogu",  55f,   -30f,    55f,    35.6f),
        ("Guneydogu_Ev",      55f,   -30f,    68f,   -30f),    // Ev_Kapali_13'ün içinden (yerel z = 1)
        ("Guneydogu_Kose",    68f,   -32.5f,  68f,   -30f),
        ("Guneydogu",         68f,   -32.5f,  76.6f, -32.5f),  // otobüsün arkası
        ("Dogu_Uc",           76.6f, -50f,    76.6f, -32.5f),
    };

    // ---------------- İlanlar ve notlar ----------------
    // Duvara, direğe ve tele yapışan 0,45 m'lik düz yüzeyler (çarpışma yok). Dokuları kodla üretilir: Kayip, Not, Karantina.
    // Obje adı, tür, konum, yüzün baktığı yön (derece, 0 = kuzey), yana eğim (derece), ışın.
    // ışın = true: konumdan yüzün tersi yönde 4 m'ye kadar ışın atılır, ilan ilk çarpılan duvara yapışır
    // (duvarın yeri modelden ölçülür; model yoksa ilan atlanır). false: konum ilanın tam yeridir (tel, direk).
    static readonly (string ad, string tur, float x, float y, float z, float yon, float egim, bool isin)[] Ilanlar =
    {
        // Meydan: kayıp ilanı duvarı (Tel_Ilan_1 ve 2, z = 13; ilanlar güney yüzünde)
        ("Ilan_Duvar_1", "Kayip",      7.45f, 1.75f, 12.97f, 180, -4, false),
        ("Ilan_Duvar_2", "Kayip",      8.05f, 1.25f, 12.97f, 180,  6, false),
        ("Ilan_Duvar_3", "Not",        8.75f, 1.8f,  12.97f, 180,  2, false),
        ("Ilan_Duvar_4", "Kayip",      9.35f, 1.35f, 12.97f, 180, -8, false),
        ("Ilan_Duvar_5", "Kayip",     10.2f,  1.7f,  12.97f, 180,  3, false),
        ("Ilan_Duvar_6", "Karantina", 10.9f,  1.2f,  12.97f, 180, -2, false),
        ("Ilan_Duvar_7", "Kayip",     11.6f,  1.78f, 12.97f, 180,  7, false),
        ("Ilan_Duvar_8", "Kayip",     12.35f, 1.3f,  12.97f, 180, -5, false),
        // Saat kulesinin batı yüzündeki ilan panosu (ışınla; kule (10; -5), kaide 4x4)
        ("Ilan_Kule_1",  "Kayip",      7.2f,  1.55f, -5.35f, 270,  4, true),
        ("Ilan_Kule_2",  "Not",        7.2f,  1.4f,  -4.6f,  270, -6, true),
        // Çarşı Sokağı: lamba direkleri ve batı teli
        ("Ilan_Carsi_1", "Kayip",     -30.3f,  1.6f,  -22,    90,  3, false),
        ("Ilan_Carsi_2", "Karantina", -32.97f, 1.5f,  -25,    90, -2, false),
        ("Ilan_Carsi_3", "Kayip",     -19.7f,  1.55f, -5.2f, 270, -5, false),
        ("Ilan_Carsi_4", "Kayip",     -32.97f, 1.45f,  20.3f, 90,  5, false),
        ("Ilan_Carsi_5", "Karantina", -30.3f,  1.6f,   14,    90,  0, false),
        // Binalara (ışınla): apartman girişinde not, market ve eczanenin aradaki geçide bakan yan duvarları
        ("Ilan_Carsi_6", "Not",       -30.5f,  1.45f,  -8.2f,  90, -3, true),
        ("Ilan_Carsi_7", "Karantina", -16.5f,  1.5f,   -5.6f,   0,  2, true),
        ("Ilan_Carsi_8", "Kayip",     -17,     1.5f,   -0.6f, 180,  4, true),
        ("Ilan_Hastane_1", "Karantina", 39.6f, 1.5f,    6,     90, -2, true), // sarı apartmanın dükkan kepengi
        // Üst Sokak: kuzey teli ve lamba direği
        ("Ilan_Ust_1",   "Karantina", -8,      1.5f,  36.57f, 180,  2, false),
        ("Ilan_Ust_2",   "Karantina",  4.5f,   1.45f, 36.57f, 180, -3, false),
        ("Ilan_Ust_3",   "Kayip",      2,      1.6f,  35.3f,  180,  4, false),
        // Ev Sokağı: kapalı evlerin kapısında not ve ilan (ışınla ön duvara), batı uçta karantina afişi
        ("Ilan_Ev_1",    "Not",       -46,     1.5f,  -44.6f,   0,  2, true),
        ("Ilan_Ev_2",    "Not",         0.3f,  1.5f,  -44.6f,   0, -3, true),
        ("Ilan_Ev_3",    "Kayip",     -54.3f,  1.5f,  -35.4f, 180,  3, true),
        ("Ilan_Ev_4",    "Karantina", -76.57f, 1.5f,  -40,     90,  0, false),
    };
    const float IlanBoyu = 0.45f;

    // Çizim sınırı gövdesinden büyük olan yapılar (benzinliğin sahası ve sundurması açık): sınır teli için
    // geçilmez sayılan kısım yalnız buradaki yerel dikdörtgendir (x, z).
    static readonly Dictionary<string, Rect> SinirGovdeleri = new Dictionary<string, Rect>
    {
        ["ST_Benzinlik"] = Rect.MinMaxRect(-5f, -5.9f, 5f, -1.6f), // dükkan (carsi_sozlesme.md)
    };

    // Bir yapının üstüne aynı pivotla konan ek katlar (kat_sozlesme.md). Ayrı mesh: ek ışık sınırı (8) her birine ayrı işler.
    // Boş objeleri (Isaret_...) modelin içindedir; oynanış ve ortam adıyla bulur.
    static readonly (string yapi, string ad, string model)[] Katlar =
    {
        ("Hastane", "Kat1", "ST_Hastane_Kat1"),
        ("Hastane", "Kat2", "ST_Hastane_Kat2"),
    };

    // Yalnız çarpışma olan mesh (merdivenin rampası): MeshCollider kalır, çizilmez.
    const string CarpismaOneki = "Carpisma_";
    static void YapiCarpismasi(GameObject model)
    {
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
        {
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
            if (mf.name.StartsWith(CarpismaOneki)) mf.GetComponent<Renderer>().enabled = false;
        }
    }

    // Bir modele birden çok ışık (hastane). Yerel konum; hepsi gölgesiz nokta ışığı.
    // URP Forward nesne başına en çok 8 ek ışık alır ve hastane tek mesh: bu 5 + önündeki 2 lamba + ambulans = 8.
    static readonly Dictionary<string, (string ad, Vector3 yer, Color renk, float siddet, float menzil)[]> CokluIsiklar =
        new Dictionary<string, (string, Vector3, Color, float, float)[]>
    {
        ["ST_Hastane"] = new[]
        {
            ("Isik_Hac",     new Vector3(0, 26.3f, 10.6f), new Color(1f, 0.16f, 0.12f), 10f, 12f), // haçın altı, çatıyı boyar
            ("Isik_Sacak",   new Vector3(0, 3f, 12f),       new Color(0.85f, 1f, 0.92f), 5f, 6f),   // giriş saçağı
            ("Isik_Lobi",    new Vector3(0, 2.9f, 6.5f),    new Color(0.85f, 1f, 0.92f), 4f, 7f),
            ("Isik_Koridor", new Vector3(-9f, 2.9f, 1.7f),  new Color(0.85f, 1f, 0.92f), 4f, 7f),   // depo kapısına çeker
            ("Isik_Depo",    new Vector3(-12f, 2.9f, -7.5f), new Color(0.85f, 1f, 0.92f), 3f, 6f),  // ilaç dolabının önü
        },
    };

    // Modele bağlı ışıklar. Yalnız model varsa ve ışığı açıksa kurulur: her ışığın görünen bir kaynağı olur.
    // Hepsi gölgesiz ve kısa menzilli (Web bütçesi: gölge veren tek ışık aydır).
    struct IsikTanimi
    {
        public Vector3 yer, aci; public LightType tur; public Color renk; public float siddet, menzil, koni;
        public string titreme; // "neon" ya da "ates": IsikTitreme eklenir (yalnız dünya sohbetinin ışıkları)
    }
    static readonly Color SicakSari = new Color(1f, 0.74f, 0.42f);
    static readonly Dictionary<string, IsikTanimi> ModelIsiklari = new Dictionary<string, IsikTanimi>
    {
        // Lamba başının altından aşağı bakan koni (lamba ışığı yerel yaklaşık 0; 4,9; 1,57)
        [Lamba] = new IsikTanimi { yer = new Vector3(0, 4.8f, 1.57f), aci = new Vector3(90, 0, 0), tur = LightType.Spot,
                                   renk = SicakSari, siddet = 60, menzil = 12, koni = 125 },
        // Farlar (yerel yaklaşık ±0,63; 0,65; 2,12): tek koni, ileri ve hafif aşağı
        [Araba] = new IsikTanimi { yer = new Vector3(0, 0.7f, 2.3f), aci = new Vector3(7, 0, 0), tur = LightType.Spot,
                                   renk = new Color(0.92f, 0.94f, 1f), siddet = 50, menzil = 18, koni = 70 },
        // Tepe lambalarının hemen üstü (polis yerel 0; 1,46; -0,25, ambulans 0; 2,62; 1,15)
        ["ST_Araba_Polis"] = new IsikTanimi { yer = new Vector3(0, 1.8f, -0.25f), tur = LightType.Point,
                                   renk = new Color(0.35f, 0.45f, 1f), siddet = 6, menzil = 7 },
        ["ST_Ambulans"] = new IsikTanimi { yer = new Vector3(0, 2.9f, 1.15f), tur = LightType.Point,
                                   renk = new Color(1f, 0.35f, 0.25f), siddet = 6, menzil = 7 },
        // Çadırın içi: sıcak ve kısık, kapaktan dışarı sızar
        ["ST_Cadir"] = new IsikTanimi { yer = new Vector3(0, 1.6f, 0), tur = LightType.Point,
                                   renk = SicakSari, siddet = 2, menzil = 3.5f },
        // Ön pencerenin önünde verandayı aydınlatan sıcak ışık (kaynağı M_EvVeronica_Pencere)
        ["ST_Ev_Veronica"] = new IsikTanimi { yer = new Vector3(-1.9f, 1.8f, 3.3f), tur = LightType.Point,
                                   renk = SicakSari, siddet = 6, menzil = 4.5f },
        // Abajur (kaynağı M_Mobilya_Isik); evin yerelinde (-3,40; 0,82; -4,18), komodin (-3,30; 0,12; -4,13)
        ["ST_Komodin"] = new IsikTanimi { yer = new Vector3(-0.1f, 0.7f, -0.05f), tur = LightType.Point,
                                   renk = new Color(1f, 0.62f, 0.3f), siddet = 2.5f, menzil = 4.5f },
        // Çatıdaki "MARKET" neonunun 0,9 m önü (tabela yerel 3,1; 4,9; 4,4). Kırpışır: Çarşı Sokağı'nın kimliği.
        ["ST_Market"] = new IsikTanimi { yer = new Vector3(3.1f, 4.7f, 5.3f), tur = LightType.Point,
                                   renk = new Color(0.27f, 0.89f, 0.93f), siddet = 9, menzil = 9, titreme = "neon" },
        // Sundurmanın altındaki dört floresandan tek çalışanı (yerel -1,5; 4,22; 3,2), 0,3 m altında. Titrer.
        ["ST_Benzinlik"] = new IsikTanimi { yer = new Vector3(-1.5f, 3.9f, 3.2f), tur = LightType.Point,
                                   renk = new Color(0.87f, 0.93f, 0.9f), siddet = 7, menzil = 9, titreme = "neon" },
        // Varil ateşi: ağzının hemen üstünde, dalgalanır (Üst Sokak'ın kimliği). Yalnız "isik" ayarlı varilde.
        ["ST_Varil"] = new IsikTanimi { yer = new Vector3(0, 1.15f, 0), tur = LightType.Point,
                                   renk = new Color(1f, 0.55f, 0.2f), siddet = 8, menzil = 7, titreme = "ates" },
        // Cepheye dik asılı yeşil haçın önü (haç yerel -3,7; 4,4; 4,5; sokağa 0,65 m çıkar). Sabit yanar.
        ["ST_Eczane"] = new IsikTanimi { yer = new Vector3(-3.7f, 4.2f, 5.5f), tur = LightType.Point,
                                   renk = new Color(0.3f, 1f, 0.45f), siddet = 6, menzil = 8 },
    };

    // Eşyaların çarpışma kutusu modelin tamamını kaplar; burada sayılanlar hariç (lambanın kolu yolun üstüne uzanır).
    static readonly Dictionary<string, Bounds> OzelKutular = new Dictionary<string, Bounds>
    {
        [Lamba] = new Bounds(new Vector3(0, 2.6f, 0), new Vector3(0.35f, 5.2f, 0.35f)),
        ["ST_KuruAgac"] = new Bounds(new Vector3(0, 1.5f, 0), new Vector3(0.45f, 3f, 0.45f)), // yalnız gövde
    };

    // ---------------- Işıyan materyaller ----------------
    static readonly Dictionary<string, Color> IsimaRenkleri = new Dictionary<string, Color>
    {
        ["M_SokakLambasi_Isik"]   = new Color(1f, 0.78f, 0.48f) * 2.2f,
        ["M_Araba_Far"]           = new Color(1f, 0.97f, 0.9f) * 2f,
        ["M_Hastane_PencereIsik"] = new Color(0.8f, 0.95f, 0.9f) * 1.1f,
        ["M_Hastane_Floresan"]    = new Color(0.9f, 1f, 0.95f) * 2f,
        ["M_EvVeronica_Pencere"]  = new Color(1f, 0.7f, 0.38f) * 1.8f,
        ["M_Mobilya_Isik"]        = new Color(1f, 0.72f, 0.42f) * 1.8f,
        ["M_ArabaPolis_Isik"]     = Color.white * 2.5f,
        ["M_Ambulans_Isik"]       = Color.white * 2.5f,
        // 3. aşama (carsi_sozlesme.md): rengi doku verir, burada yalnız parlaklık ve hafif ton var
        ["M_Market_Detay_Isik"]   = Color.white * 2.4f,                   // camgöbeği neon
        ["M_Eczane_Detay_Isik"]   = Color.white * 2.4f,                   // yeşil haç
        ["M_Apartman_Detay_Isik"] = new Color(0.82f, 0.9f, 1f) * 1.3f,    // soğuk beyaz pencere (TV mavisi)
        ["M_Benzinlik_Detay_Isik"] = Color.white * 2.2f,                  // çalışan tek floresan
    };
    const string HacMateryali = "M_Hastane_Hac"; // sisten az etkilenen ayrı gölgelendirici
    const string KadranMateryali = "M_SaatKulesi_Kadran_Isik"; // saat kulesinin kadranı da aynı gölgelendiriciyi kullanır

    static bool Isiyan(string ad) => ad.EndsWith("_Isik") || ad.EndsWith("_Far") || ad == HacMateryali || IsimaRenkleri.ContainsKey(ad);

    // Çalışma sırasında toplanan bilgiler
    static readonly SortedDictionary<string, List<string>> eksikModeller = new SortedDictionary<string, List<string>>();
    static readonly SortedDictionary<string, int> geciciParcalar = new SortedDictionary<string, int>();
    static readonly List<(Transform t, string model, float en, float boy)> denetimParcalari = new List<(Transform, string, float, float)>();

    [MenuItem("Oyun/Şehri Yerleştir")]
    public static void Calistir()
    {
        ModelleriKopyala();
        eksikModeller.Clear(); geciciParcalar.Clear(); denetimParcalari.Clear();

        // Kök baştan kurulur: tablo dışında elle eklenen hiçbir şey kalmaz.
        GameObject eski = GameObject.Find("/Sehir");
        if (eski != null) Object.DestroyImmediate(eski);
        Transform sehir = Grup("Sehir", null);

        ZeminiKur(Grup("Zemin", sehir));
        YollariKur(Grup("Yollar", sehir));
        KaldirimlariKur(Grup("Kaldirimlar", sehir));

        Transform yapilar = Grup("Yapilar", sehir);
        int dolu = 0;
        foreach (var y in Yapilar)
        {
            // Meydanın taş zemini 0,15 m yüksek: üstündeki yapı (saat kulesi) zemine gömülmesin
            float taban = Meydan.Contains(new Vector2(y.x, y.z)) ? 0.15f : 0;
            GameObject model = Yerlestir(yapilar, y.ad, y.model, new Vector3(y.x, taban, y.z), y.yon, y.varyant, true);
            if (model == null) continue;
            dolu++;
            YapiCarpismasi(model);
            KatmanVer(model, EngelKatmani);
            Statik(model);
            IsikEkle(model, y.model);
        }
        foreach (var k in Katlar)
        {
            GameObject model = Yerlestir(yapilar.Find(k.yapi), k.ad, k.model, Vector3.zero, 0, "", true);
            if (model == null) continue;
            YapiCarpismasi(model);
            KatmanVer(model, EngelKatmani);
            Statik(model);
        }
        foreach (var e in EkParcalar)
        {
            Transform yapi = yapilar.Find(e.yapi);
            GameObject model = Yerlestir(yapi, e.ad, e.model, e.yer, 0, "", false);
            if (model == null) continue;
            yapi.Find(e.ad).localRotation = Quaternion.Euler(e.aci);
            KutuCarpisma(model, e.model);
            if (e.etkilesim)
            {
                // Hareket eder: statik değil. Kanat NavMesh'e pişmez (Etkilesim katmanı); kapalıyken yolu oyan engel
                // kanatla birlikte döner, böylece zombi kapalı kapıdan geçemez, açılınca geçer.
                KatmanVer(yapi.Find(e.ad).gameObject, EtkilesimKatmani);
                Bounds b = YerelSinir(model.transform);
                var engel = model.AddComponent<UnityEngine.AI.NavMeshObstacle>();
                engel.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
                engel.center = b.center;
                engel.size = b.size + new Vector3(0.1f, 0, 0.1f);
                engel.carving = true;
                engel.carveOnlyStationary = false;
                continue;
            }
            KatmanVer(model, EngelKatmani);
            Statik(model);
        }

        Transform esyalar = Grup("Esyalar", sehir);
        foreach (var e in Esyalar)
            EsyaKur(esyalar, e.ad, e.model, new Vector3(e.x, e.y, e.z), new Vector3(0, e.yon, 0), e.ayar);
        foreach (var e in EgikEsyalar)
            EsyaKur(esyalar, e.ad, e.model, e.yer, e.aci, e.ayar);

        // Marketin vitrin açıklığı (carsi_sozlesme.md: market yereli 3,10; 0,50; 4,54, dönme 0). Kırılan camı
        // (ST_Vitrin_Cam) oynanış bu boş objenin yerine ve yönüne koyar.
        Transform market = yapilar.Find("Market/ST_Market");
        if (market != null)
        {
            Transform isaret = Grup("Isaret_Vitrin_Cam", sehir);
            isaret.SetPositionAndRotation(market.TransformPoint(new Vector3(3.10f, 0.50f, 4.54f)), market.rotation);
        }

        DuvarEsyalariniKur(esyalar);
        int panel = SiniriKur(Grup("Sinir", sehir), yapilar);
        int ilan = IlanlariKur(Grup("Ilanlar", sehir));

        EditorSceneManager.MarkSceneDirty(sehir.gameObject.scene);
        AssetDatabase.SaveAssets();
        IsimayiTazele();

        var rapor = new StringBuilder();
        rapor.AppendLine($"Şehir yerleştirildi: {Yapilar.Length} yapı yerinden {dolu} tanesinde model var; sınır teli {panel} panel; ilan {ilan}/{Ilanlar.Length}. Sahneyi kaydet (Ctrl+S).");
        if (geciciParcalar.Count > 0)
            rapor.AppendLine("Geçici parça kullanıldı (model bekleniyor): " + string.Join(", ", geciciParcalar.Select(p => $"{p.Key} x{p.Value}")));
        Debug.Log(rapor.ToString());
        // Modeli gelmeyen yapı ve eşya atlanır (gri kutu konmaz); model gelince menü yeniden çalıştırılır.
        if (eksikModeller.Count > 0)
            Debug.LogWarning("[Şehir] Modeli olmayan yerler atlandı (yalnız adlı boş obje var): " +
                string.Join("; ", eksikModeller.Select(p => $"{p.Key} ({string.Join(", ", p.Value)})")));
        Denetle();
    }

    static void EsyaKur(Transform ust, string ad, string modelAdi, Vector3 yer, Vector3 aci, string ayar)
    {
        bool isik = ayar == "isik";
        GameObject model = Yerlestir(ust, ad, modelAdi, yer, 0, "", isik);
        ust.Find(ad).localRotation = Quaternion.Euler(aci);
        if (model == null) return;
        KutuCarpisma(model, modelAdi);
        AlcakEngel(model);
        KatmanVer(model, EngelKatmani);
        Statik(model);
        if (isik) IsikEkle(model, modelAdi);
    }

    // NavMesh 0,75 m'ye kadar olan engelin üstünü yürünür sayar, oyuncu ise en çok 0,35 m'ye basar. Aradaki eşya (devrik bank,
    // çöp poşeti) NavMesh'ten oyulur: zombi üstünden kaymaz, yanından dolaşır.
    static void AlcakEngel(GameObject model)
    {
        var kutu = model.GetComponent<BoxCollider>();
        Physics.SyncTransforms();
        float boy = kutu.bounds.size.y;
        if (boy < 0.28f || boy > 0.9f) return;
        var engel = model.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        engel.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
        engel.center = kutu.center;
        engel.size = kutu.size + Vector3.one * 0.1f;
        engel.carving = true;
        engel.carveOnlyStationary = true;
    }

    // Tabela gibi duvara asılanlar: ışınla bulunan duvar noktasına, yüzü duvardan dışarı bakacak şekilde konur.
    static void DuvarEsyalariniKur(Transform ust)
    {
        Physics.SyncTransforms();
        foreach (var e in DuvarEsyalari)
        {
            bool isik = e.ayar == "isik";
            GameObject model = Yerlestir(ust, e.ad, e.model, new Vector3(e.x, e.y, e.z), e.yon, "", isik);
            if (model == null) continue;
            Transform yer = ust.Find(e.ad);
            if (!Physics.Raycast(yer.position, -yer.forward, out RaycastHit carpma, 4f, 1 << EngelKatmani) || Mathf.Abs(carpma.normal.y) > 0.3f)
            {
                Debug.LogWarning($"[Şehir] Duvar eşyası atlandı (ışın duvar bulamadı): {e.ad}");
                Object.DestroyImmediate(yer.gameObject);
                continue;
            }
            Vector3 normal = new Vector3(carpma.normal.x, 0, carpma.normal.z).normalized;
            yer.SetPositionAndRotation(carpma.point, Quaternion.LookRotation(normal));
            KatmanVer(model, EngelKatmani); // yukarıda asılı: çarpışma gerekmez
            Statik(model);
            if (isik) IsikEkle(model, e.model);
        }
    }

    // ---------------- Harita sınırı ----------------

    // Her hattı, modeli yerinde olan yapıların dışında kalan aralıklara böler ve aralıkları panelle doldurur.
    static int SiniriKur(Transform ust, Transform yapilar)
    {
        // Yapıların dünyadaki dikdörtgenleri (dönüşler 90'ın katı: çizim sınırı tam ayak izidir)
        var dolu = new List<Rect>();
        foreach (Transform y in yapilar)
        {
            var cizici = y.GetComponentsInChildren<Renderer>();
            if (cizici.Length == 0) continue;
            Bounds b = cizici[0].bounds;
            foreach (var c in cizici) b.Encapsulate(c.bounds);
            if (y.childCount > 0 && SinirGovdeleri.TryGetValue(y.GetChild(0).name, out Rect g))
            {
                Vector3 k1 = y.TransformPoint(new Vector3(g.xMin, 0, g.yMin)), k2 = y.TransformPoint(new Vector3(g.xMax, 0, g.yMax));
                b.SetMinMax(Vector3.Min(k1, k2), Vector3.Max(k1, k2));
            }
            dolu.Add(Rect.MinMaxRect(b.min.x, b.min.z, b.max.x, b.max.z));
        }

        int sayi = 0;
        foreach (var h in SinirHatlari)
        {
            bool xBoyunca = Mathf.Approximately(h.z1, h.z2);
            float sabit = xBoyunca ? h.z1 : h.x1;
            float bas = Mathf.Min(xBoyunca ? h.x1 : h.z1, xBoyunca ? h.x2 : h.z2);
            float son = Mathf.Max(xBoyunca ? h.x1 : h.z1, xBoyunca ? h.x2 : h.z2);

            // Hattın yapıların içinde kalan kısımları
            var kapali = new List<(float a, float b)>();
            foreach (Rect r in dolu)
            {
                bool keser = xBoyunca ? sabit > r.yMin && sabit < r.yMax : sabit > r.xMin && sabit < r.xMax;
                if (keser) kapali.Add(xBoyunca ? (r.xMin, r.xMax) : (r.yMin, r.yMax));
            }
            kapali.Sort((p, q) => p.a.CompareTo(q.a));

            Transform grup = Grup(h.ad, ust);
            float imlec = bas;
            int i = 0;
            kapali.Add((son, son)); // son aralığı da doldurmak için bekçi
            foreach (var k in kapali)
            {
                float bitis = Mathf.Min(k.a, son);
                if (bitis - imlec > 0.3f)
                {
                    // Çizim sınırı saçağı da sayar, duvar daha içeridedir: aralığın ortasından iki yana ışın atıp
                    // gerçek duvarı bul, teli duvara kadar uzat (yoksa saçağın altından geçilir).
                    Physics.SyncTransforms();
                    Vector3 ileri = xBoyunca ? Vector3.right : Vector3.forward;
                    float ortasi = (imlec + bitis) / 2, a = imlec, b = bitis;
                    Vector3 cikis = xBoyunca ? new Vector3(ortasi, 0.5f, sabit) : new Vector3(sabit, 0.5f, ortasi);
                    if (Physics.Raycast(cikis, -ileri, out RaycastHit c1, ortasi - imlec + Sacak, 1 << EngelKatmani) && Vector3.Dot(c1.point, ileri) < imlec)
                        a = Vector3.Dot(c1.point, ileri) - 0.1f;
                    if (Physics.Raycast(cikis, ileri, out RaycastHit c2, bitis - ortasi + Sacak, 1 << EngelKatmani) && Vector3.Dot(c2.point, ileri) > bitis)
                        b = Vector3.Dot(c2.point, ileri) + 0.1f;

                    // Paneller ölçeklenmez: aralık 3 m'nin katı değilse paneller birbirinin üstüne biner (boşluk kalmaz).
                    float boy = b - a;
                    int adet = Mathf.Max(1, Mathf.CeilToInt((boy - 0.01f) / PanelBoyu));
                    for (int n = 0; n < adet; n++)
                    {
                        float orta = adet == 1 ? (a + b) / 2 : a + PanelBoyu / 2 + n * (boy - PanelBoyu) / (adet - 1);
                        float kayma = (i % 2 == 0 ? 0.012f : -0.012f); // üst üste binen yüzler titremesin
                        Vector3 yer = xBoyunca ? new Vector3(orta, -0.05f, sabit + kayma) : new Vector3(sabit + kayma, -0.05f, orta);
                        EsyaKur(grup, $"Tel_{i}", SinirModeli, yer, new Vector3(0, xBoyunca ? 0 : 90, 0), "");
                        i++; sayi++;
                    }
                }
                imlec = Mathf.Max(imlec, k.b);
                if (imlec >= son) break;
            }
        }
        return sayi;
    }

    // ---------------- İlanlar ----------------

    static int IlanlariKur(Transform ust)
    {
        IlanDokulari();
        float y = IlanBoyu / 2;
        var yapici = new MeshYapici();
        yapici.Dik(new Vector3(-y, -y, 0), new Vector3(y, y, 0), Vector3.forward);
        Mesh mesh = MeshKaydet("Ilan_Kare", yapici.Bitir());

        Physics.SyncTransforms();
        int sayi = 0;
        foreach (var n in Ilanlar)
        {
            Vector3 yer = new Vector3(n.x, n.y, n.z);
            Quaternion yon = Quaternion.Euler(0, n.yon, 0);
            if (n.isin)
            {
                if (!Physics.Raycast(yer, yon * Vector3.back, out RaycastHit carpma, 4f, 1 << EngelKatmani) || Mathf.Abs(carpma.normal.y) > 0.3f)
                {
                    Debug.LogWarning($"[Şehir] İlan atlandı (ışın duvar bulamadı): {n.ad}");
                    continue;
                }
                Vector3 normal = new Vector3(carpma.normal.x, 0, carpma.normal.z).normalized;
                yer = carpma.point + normal * 0.02f;
                yon = Quaternion.LookRotation(normal);
            }
            Material m = MateryalBul("M_Ilan_" + n.tur);
            if (m == null) continue;
            var go = MeshObjesi(n.ad, ust, mesh, m);
            go.transform.SetPositionAndRotation(yer, yon * Quaternion.Euler(0, 0, n.egim));
            var cizici = go.GetComponent<MeshRenderer>();
            cizici.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Statik(go);
            sayi++;
        }
        return sayi;
    }

    // Üç ilan dokusu (64x64): yoksa ya da içeriği değiştiyse yazılır. DokuKurali Point filtreyle içe alır.
    static void IlanDokulari()
    {
        bool yazildi = false;
        foreach (var (ad, pikseller) in new[] { ("T_Ilan_Kayip", IlanCiz.Kayip()), ("T_Ilan_Not", IlanCiz.Not()), ("T_Ilan_Karantina", IlanCiz.Karantina()) })
        {
            var doku = new Texture2D(IlanCiz.Boy, IlanCiz.Boy, TextureFormat.RGB24, false);
            doku.SetPixels32(pikseller);
            byte[] png = doku.EncodeToPNG();
            Object.DestroyImmediate(doku);
            if (!AssetDatabase.IsValidFolder(GeciciKlasor)) AssetDatabase.CreateFolder(ModelKlasoru, "Gecici");
            string yol = $"{GeciciKlasor}/{ad}.png";
            if (File.Exists(yol) && File.ReadAllBytes(yol).SequenceEqual(png)) continue;
            File.WriteAllBytes(yol, png);
            yazildi = true;
        }
        if (yazildi) AssetDatabase.Refresh();
    }

    // Kodla çizilen kağıt dokuları. Koordinat: x soldan, y yukarıdan (0..63). Harfler 5x7 piksel.
    static class IlanCiz
    {
        public const int Boy = 64;
        static Color32[] p;
        static System.Random rastgele;

        static readonly Dictionary<char, string> Harfler = new Dictionary<char, string>
        {
            ['A'] = ".###.#...##...#######...##...##...#",
            ['B'] = "####.#...##...#####.#...##...#####.",
            ['E'] = "######....#....####.#....#....#####",
            ['G'] = ".###.#...##....#.####...##...#.###.",
            ['I'] = ".###...#....#....#....#....#...###.",
            ['K'] = "#...##..#.#.#..##...#.#..#..#.#...#",
            ['L'] = "#....#....#....#....#....#....#####",
            ['M'] = "#...###.###.#.##.#.##...##...##...#",
            ['N'] = "#...###..##.#.##..###...##...##...#",
            ['P'] = "####.#...##...#####.#....#....#....",
            ['R'] = "####.#...##...#####.#.#..#..#.#...#",
            ['T'] = "#####..#....#....#....#....#....#..",
            ['Y'] = "#...##...#.#.#...#....#....#....#..",
            ['Z'] = "#####....#...#...#...#...#....#####",
        };

        static void Baslat(int tohum, Color kagit, float kir)
        {
            p = new Color32[Boy * Boy];
            rastgele = new System.Random(tohum);
            for (int y = 0; y < Boy; y++)
                for (int x = 0; x < Boy; x++)
                {
                    float g = 1f + ((float)rastgele.NextDouble() - 0.5f) * kir;
                    // Kenarlar kirli ve koyu, köşeler daha da
                    int kenar = Mathf.Min(Mathf.Min(x, Boy - 1 - x), Mathf.Min(y, Boy - 1 - y));
                    if (kenar < 3) g *= 0.72f + 0.09f * kenar;
                    Nokta(x, y, kagit * g);
                }
        }

        static void Nokta(int x, int y, Color c)
        {
            if (x < 0 || y < 0 || x >= Boy || y >= Boy) return;
            c.a = 1;
            p[(Boy - 1 - y) * Boy + x] = c;
        }

        static void Kutu(int x, int y, int en, int boy, Color c)
        {
            for (int j = y; j < y + boy; j++)
                for (int i = x; i < x + en; i++) Nokta(i, j, c);
        }

        static void Yaz(string metin, int x, int y, int kat, Color c)
        {
            foreach (char harf in metin)
            {
                char h = harf == 'İ' ? 'I' : harf;
                if (Harfler.TryGetValue(h, out string g))
                    for (int j = 0; j < 7; j++)
                        for (int i = 0; i < 5; i++)
                            if (g[j * 5 + i] == '#') Kutu(x + i * kat, y + j * kat, kat, kat, c);
                if (harf == 'İ') Kutu(x + 2 * kat, y - 2 * kat, kat, kat, c);
                x += 6 * kat;
            }
        }

        // Leke: kağıdın bir yerini koyultan düzensiz benek
        static void Leke(int mx, int my, int r, float koyu)
        {
            for (int y = my - r; y <= my + r; y++)
                for (int x = mx - r; x <= mx + r; x++)
                {
                    if (x < 0 || y < 0 || x >= Boy || y >= Boy) continue;
                    float d = Mathf.Sqrt((x - mx) * (x - mx) + (y - my) * (y - my)) / r;
                    if (d > 1 || rastgele.NextDouble() < d * 0.6) continue;
                    Color32 e = p[(Boy - 1 - y) * Boy + x];
                    Nokta(x, y, Color.Lerp((Color)e, (Color)e * koyu, 1 - d));
                }
        }

        public static Color32[] Kayip()
        {
            Baslat(11, new Color(0.78f, 0.74f, 0.63f), 0.12f);
            Yaz("KAYIP", 4, 4, 2, new Color(0.42f, 0.07f, 0.05f));
            // Fotoğraf: gri zemin, koyu baş ve omuz silueti
            Kutu(18, 21, 28, 24, new Color(0.2f, 0.2f, 0.2f));
            Kutu(19, 22, 26, 22, new Color(0.5f, 0.5f, 0.48f));
            for (int y = 24; y < 44; y++)
                for (int x = 20; x < 44; x++)
                {
                    float bas = (x - 32) * (x - 32) + (y - 30) * (y - 30);
                    float omuz = (x - 32) * (x - 32) / 100f + (y - 45) * (y - 45) / 49f;
                    if (bas <= 26 || (omuz <= 1 && y >= 37)) Nokta(x, y, new Color(0.13f, 0.12f, 0.12f));
                }
            // Yazı satırları (okunmayacak kadar küçük: kesik çizgiler) ve alttaki koparmalık şeritler
            Color murekkep = new Color(0.2f, 0.19f, 0.18f);
            for (int s = 0; s < 3; s++)
                for (int x = 8; x < 56; x++)
                    if ((x + s * 3) % 7 != 0 && !(s == 2 && x > 40)) Nokta(x, 48 + s * 3, murekkep);
            for (int x = 6; x < 60; x += 6)
                if (x != 24 && x != 42) Kutu(x, 58, 1, 6, murekkep); // iki şerit koparılmış
            Kutu(24, 58, 6, 6, new Color(0.3f, 0.28f, 0.25f));
            Kutu(42, 58, 6, 6, new Color(0.3f, 0.28f, 0.25f));
            Leke(50, 14, 7, 0.75f);
            Leke(10, 50, 5, 0.8f);
            return p;
        }

        public static Color32[] Not()
        {
            Baslat(23, new Color(0.82f, 0.78f, 0.6f), 0.1f);
            // Çizgili defter kağıdı, köşelerde bant
            for (int y = 16; y < 62; y += 12) Kutu(3, y, 58, 1, new Color(0.55f, 0.62f, 0.7f));
            Kutu(0, 0, 9, 4, new Color(0.62f, 0.56f, 0.38f));
            Kutu(55, 0, 9, 4, new Color(0.62f, 0.56f, 0.38f));
            Color kalem = new Color(0.1f, 0.11f, 0.2f);
            Yaz("ANNE", 5, 7, 1, kalem);
            Yaz("TEYZEMLERE", 3, 19, 1, kalem);
            Yaz("GİTTİK", 6, 31, 1, kalem);
            Yaz("BEKLEME", 9, 43, 1, kalem);
            Kutu(9, 52, 30, 1, kalem); // altı çizili
            Leke(46, 50, 8, 0.78f);
            return p;
        }

        public static Color32[] Karantina()
        {
            Baslat(37, new Color(0.74f, 0.6f, 0.1f), 0.14f);
            Color siyah = new Color(0.08f, 0.08f, 0.07f), sari = new Color(0.8f, 0.66f, 0.12f);
            Kutu(0, 0, 64, 2, siyah); Kutu(0, 62, 64, 2, siyah); Kutu(0, 0, 2, 64, siyah); Kutu(62, 0, 2, 64, siyah);
            Kutu(2, 2, 60, 13, siyah);
            Yaz("KARANTİNA", 6, 6, 1, sari);
            // Uyarı üçgeni ve ünlem
            for (int y = 19; y < 45; y++)
            {
                int yari = (y - 19) / 2 + 1;
                Kutu(32 - yari, y, yari * 2, 1, siyah);
            }
            Kutu(31, 27, 2, 10, sari);
            Kutu(31, 39, 2, 2, sari);
            Yaz("GİRİLMEZ", 9, 51, 1, siyah);
            Leke(14, 30, 8, 0.7f);
            Leke(52, 42, 6, 0.72f);
            return p;
        }
    }

    // ---------------- Kurulum ----------------

    static void ZeminiKur(Transform zemin)
    {
        // Yol olmayan yerler: 20 m'lik karolar (ışıklar karo başına seçildiği için tek dev parça değil), y = -0,05.
        Mesh karo = MeshKaydet("Zemin_Karo", Dikdortgen(-10, -10, 10, 10, -0.05f, 0, 0));
        Material toprak = ZeminMateryali();
        for (int i = 0; i < 8; i++)
            for (int k = 0; k < 8; k++)
            {
                var go = MeshObjesi($"Karo_{i}_{k}", zemin, karo, toprak);
                go.transform.localPosition = new Vector3(-70 + 20 * i, 0, -70 + 20 * k);
            }
        var kutu = zemin.gameObject.AddComponent<BoxCollider>();
        kutu.center = new Vector3(0, -0.55f, 0);
        kutu.size = new Vector3(160, 1, 160);

        // Hastane önü asfaltı, y = 0 (yollarla aynı)
        Material asfalt = MateryalBul("M_Yol_Asfalt");
        foreach (var a in Asfaltlar)
        {
            Vector2 merkez = new Vector2((a.x1 + a.x2) / 2, (a.z1 + a.z2) / 2);
            float en = a.x2 - a.x1, boy = a.z2 - a.z1;
            Mesh m = MeshKaydet(a.ad, Dikdortgen(-en / 2, -boy / 2, en / 2, boy / 2, 0, merkez.x, merkez.y));
            var go = MeshObjesi(a.ad, zemin, m, asfalt);
            go.transform.localPosition = new Vector3(merkez.x, 0, merkez.y);
            var c = go.AddComponent<BoxCollider>();
            c.center = new Vector3(0, -0.05f, 0);
            c.size = new Vector3(en, 0.1f, boy);
            denetimParcalari.Add((go.transform, "Asfalt", en, boy));
        }
        MeydaniKur(zemin);
        KatmanVer(zemin.gameObject, ZeminKatmani);
        Statik(zemin.gameObject);
    }

    // Meydanın taş zemini (SAHNE.md: x -8..26, z -34..24): kaldırımla aynı yükseklikte (0,15) tek döşeme.
    // T_Kaldirim'in alt 48 pikseli (3 sıra taş, 1,5 m) z boyunca sıra sıra döşenir; ortadaki bordür bandı kullanılmaz.
    static readonly Rect Meydan = Rect.MinMaxRect(-8, -34, 26, 24);
    static void MeydaniKur(Transform zemin)
    {
        const float h = 0.15f, sira = 1.5f, vUst = 48f / 128f;
        float yx = Meydan.width / 2, yz = Meydan.height / 2;
        Vector2 merkez = Meydan.center;
        var m = new MeshYapici();
        for (float z = -yz; z < yz - 0.001f; z += sira)
        {
            float z2 = Mathf.Min(z + sira, yz), z1 = z;
            m.Ust(-yx, z1, yx, z2, h, (x, zz) => new Vector2((x + merkez.x) / 4, (zz - z1) / sira * vUst));
        }
        m.Yan(new Vector3(-yx, 0, yz), new Vector3(yx, h, yz), Vector3.forward, 0.46f);
        m.Yan(new Vector3(-yx, 0, -yz), new Vector3(yx, h, -yz), Vector3.back, 0.46f);
        m.Yan(new Vector3(yx, 0, -yz), new Vector3(yx, h, yz), Vector3.right, 0.46f);
        m.Yan(new Vector3(-yx, 0, -yz), new Vector3(-yx, h, yz), Vector3.left, 0.46f);
        var go = MeshObjesi("Meydan_Zemin", zemin, MeshKaydet("Meydan_Zemin", m.Bitir()), MateryalBul("M_Kaldirim"));
        go.transform.localPosition = new Vector3(merkez.x, 0, merkez.y);
        var c = go.AddComponent<BoxCollider>();
        c.center = new Vector3(0, h / 2, 0);
        c.size = new Vector3(Meydan.width, h, Meydan.height);
    }

    static void YollariKur(Transform yollar)
    {
        foreach (var y in Yollar)
        {
            Transform yol = Grup(y.ad, yollar, new Vector3(y.x, 0, y.z), y.yon);
            // Boy 4'ün katı değilse parçalar boyuna biraz uzatılır ya da kısaltılır (en çok %5).
            int adet = Mathf.RoundToInt(y.boy / 4f);
            float olcek = y.boy / (4f * adet);
            for (int i = 0; i < adet; i++)
            {
                GameObject p = Parca(yol, "ST_Yol_Duz", "Yol_" + i, new Vector3(0, 0, -y.boy / 2 + (i + 0.5f) * 4f * olcek), 0, new Vector3(1, 1, olcek));
                ZeminKutusu(p, new Vector3(8, 0.1f, 4), -0.05f);
                denetimParcalari.Add((p.transform, "ST_Yol_Duz", 8, 4));
            }
        }
        foreach (var k in Kavsaklar)
        {
            GameObject p = Parca(yollar, "ST_Yol_Kavsak", k.ad, new Vector3(k.x, 0, k.z), 0, Vector3.one);
            ZeminKutusu(p, new Vector3(8, 0.1f, 8), -0.05f);
            denetimParcalari.Add((p.transform, "ST_Yol_Kavsak", 8, 8));
        }
        KatmanVer(yollar.gameObject, ZeminKatmani);
        Statik(yollar.gameObject);
    }

    static void KaldirimlariKur(Transform kaldirimlar)
    {
        foreach (var s in Kaldirimlar)
        {
            Transform serit = Grup(s.ad, kaldirimlar);
            bool xBoyunca = s.bordur == Kuzey || s.bordur == Guney;
            float bas = xBoyunca ? s.x1 : s.z1, son = xBoyunca ? s.x2 : s.z2;
            float sabit = xBoyunca ? (s.z1 + s.z2) / 2 : (s.x1 + s.x2) / 2;
            float boy = son - bas;
            int adet = Mathf.RoundToInt(boy / 4f);
            float olcek = boy / (4f * adet);
            for (int i = 0; i < adet; i++)
            {
                float orta = bas + (i + 0.5f) * 4f * olcek;
                Vector3 yer = xBoyunca ? new Vector3(orta, 0, sabit) : new Vector3(sabit, 0, orta);
                // ST_Kaldirim: boyu yerel x, bordürü yerel +z. Dönüş = bordürün baktığı yön.
                GameObject p = Parca(serit, "ST_Kaldirim", $"Kal_{i}", yer, s.bordur, new Vector3(olcek, 1, 1));
                ZeminKutusu(p, new Vector3(4, 0.15f, 2), 0.075f);
                denetimParcalari.Add((p.transform, "ST_Kaldirim", 4, 2));
            }
        }
        Transform koseler = Grup("Koseler", kaldirimlar);
        foreach (var k in Koseler)
        {
            GameObject p = Parca(koseler, "ST_Kaldirim_Kose", k.ad, new Vector3(k.x, 0, k.z), k.yon, Vector3.one);
            ZeminKutusu(p, new Vector3(2, 0.15f, 2), 0.075f);
            denetimParcalari.Add((p.transform, "ST_Kaldirim_Kose", 2, 2));
        }
        KatmanVer(kaldirimlar.gameObject, ZeminKatmani);
        Statik(kaldirimlar.gameObject);
    }

    // Adlandırılmış boş objeyi koyar, model varsa altına yerleştirir. Model yoksa null döner ve eksik listesine yazar.
    static GameObject Yerlestir(Transform ust, string ad, string modelAdi, Vector3 konum, float yon, string varyant, bool isikAcik)
    {
        Transform yer = Grup(ad, ust, konum, yon);
        GameObject kaynak = VarlikBul<GameObject>(modelAdi, ModelKlasoru);
        if (kaynak == null)
        {
            if (!eksikModeller.TryGetValue(modelAdi, out var liste)) eksikModeller[modelAdi] = liste = new List<string>();
            liste.Add(ad);
            return null;
        }
        var model = (GameObject)PrefabUtility.InstantiatePrefab(kaynak, yer);
        model.name = modelAdi;
        MateryalleriBagla(model.transform, varyant, isikAcik);
        return model;
    }

    // Yol ve kaldırım parçası: model varsa onu, yoksa aynı ölçüde geçici parçayı koyar.
    static GameObject Parca(Transform ust, string modelAdi, string ad, Vector3 konum, float yon, Vector3 olcek)
    {
        GameObject kaynak = VarlikBul<GameObject>(modelAdi, ModelKlasoru);
        GameObject p;
        if (kaynak != null)
        {
            p = (GameObject)PrefabUtility.InstantiatePrefab(kaynak, ust);
            MateryalleriBagla(p.transform, "", false);
        }
        else
        {
            p = MeshObjesi(ad, ust, GeciciMesh(modelAdi), GeciciMateryal(modelAdi));
            geciciParcalar[modelAdi] = geciciParcalar.TryGetValue(modelAdi, out int n) ? n + 1 : 1;
        }
        p.name = ad;
        p.transform.localPosition = konum;
        p.transform.localRotation = Quaternion.Euler(0, yon, 0);
        p.transform.localScale = olcek;
        return p;
    }

    static Transform Grup(string ad, Transform ust) => Grup(ad, ust, Vector3.zero, 0);

    static Transform Grup(string ad, Transform ust, Vector3 konum, float yon)
    {
        Transform t = new GameObject(ad).transform;
        t.SetParent(ust, false);
        t.SetLocalPositionAndRotation(konum, Quaternion.Euler(0, yon, 0));
        return t;
    }

    static GameObject MeshObjesi(string ad, Transform ust, Mesh mesh, Material mat)
    {
        var go = new GameObject(ad);
        go.transform.SetParent(ust, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static void ZeminKutusu(GameObject p, Vector3 boyut, float merkezY)
    {
        var c = p.AddComponent<BoxCollider>();
        c.center = new Vector3(0, merkezY, 0);
        c.size = boyut;
    }

    static void KutuCarpisma(GameObject model, string modelAdi)
    {
        Bounds b = OzelKutular.TryGetValue(modelAdi, out Bounds ozel) ? ozel : YerelSinir(model.transform);
        var c = model.AddComponent<BoxCollider>();
        c.center = b.center;
        c.size = b.size;
    }

    // Modelin bütün parçalarını kendi yerel ekseninde kaplayan kutu
    static Bounds YerelSinir(Transform kok)
    {
        bool ilk = true;
        Bounds sinir = new Bounds();
        foreach (MeshFilter mf in kok.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = kok.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 kose = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = m.MultiplyPoint3x4(kose);
                if (ilk) { sinir = new Bounds(p, Vector3.zero); ilk = false; }
                else sinir.Encapsulate(p);
            }
        }
        return sinir;
    }

    static void IsikEkle(GameObject model, string modelAdi)
    {
        if (ModelIsiklari.TryGetValue(modelAdi, out IsikTanimi t))
            IsikKur(model.transform, "Isik", t);
        if (CokluIsiklar.TryGetValue(modelAdi, out var liste))
            foreach (var c in liste)
                IsikKur(model.transform, c.ad, new IsikTanimi { yer = c.yer, tur = LightType.Point, renk = c.renk, siddet = c.siddet, menzil = c.menzil });
    }

    static void IsikKur(Transform ust, string ad, IsikTanimi t)
    {
        var go = new GameObject(ad);
        go.transform.SetParent(ust, false);
        go.transform.SetLocalPositionAndRotation(t.yer, Quaternion.Euler(t.aci));
        var isik = go.AddComponent<Light>();
        isik.type = t.tur;
        isik.color = t.renk;
        isik.intensity = t.siddet;
        isik.range = t.menzil;
        if (t.tur == LightType.Spot) { isik.spotAngle = t.koni; isik.innerSpotAngle = t.koni * 0.45f; }
        isik.shadows = LightShadows.None;
        isik.lightmapBakeType = LightmapBakeType.Realtime;
        if (!string.IsNullOrEmpty(t.titreme))
        {
            var titreme = go.AddComponent<IsikTitreme>();
            titreme.kip = t.titreme == "ates" ? IsikTitreme.Kip.Ates : IsikTitreme.Kip.Neon;
            titreme.yuzeyler = ust.GetComponentsInChildren<Renderer>(); // ışıyan yüzey ışıkla birlikte kısılır
        }
    }

    static void KatmanVer(GameObject kok, int katman)
    {
        foreach (Transform t in kok.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = katman;
    }

    static void Statik(GameObject kok)
    {
        foreach (Transform t in kok.GetComponentsInChildren<Transform>(true))
            if (t.GetComponent<Light>() == null)
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
    }

    // ---------------- Dosyalar ----------------

    public static void ModelleriKopyala()
    {
        string kaynak = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Blender/Export"));
        if (!Directory.Exists(kaynak)) return;

        var bekleyen = new SortedSet<string>();
        foreach (string dosya in Directory.GetFiles(kaynak, "*.*", SearchOption.AllDirectories))
        {
            string uzanti = Path.GetExtension(dosya).ToLowerInvariant();
            if (uzanti != ".fbx" && uzanti != ".png") continue;

            string hedef = Path.Combine(ModelKlasoru, Path.GetRelativePath(kaynak, dosya));
            if (File.Exists(hedef) && File.GetLastWriteTimeUtc(hedef) >= File.GetLastWriteTimeUtc(dosya)) continue;

            // Blender sohbeti dosyayı yazarken yarım model alınmasın: teslim işareti bekleyen model, sözleşmesinde
            // "TESLİM" yazana kadar kopyalanmaz.
            string ad = Path.GetFileNameWithoutExtension(dosya);
            // Doku (T_Hastane_Cephe) modelinin (ST_Hastane) işaretini bekler: eski modele yeni doku giymesin.
            string model = uzanti == ".png" && ad.StartsWith("T_") ? "S" + ad : ad;
            if (TeslimBekler(model) && !TeslimEdildi(model)) { bekleyen.Add(ad); continue; }

            Directory.CreateDirectory(Path.GetDirectoryName(hedef));
            File.Copy(dosya, hedef, true);
        }
        if (bekleyen.Count > 0)
            Debug.LogWarning("[Şehir] Export'ta duruyor ama sözleşmesinde TESLİM işareti yok, alınmadı: " + string.Join(", ", bekleyen));
        AssetDatabase.Refresh();
        KarakterKurali.Denetleyiciler(); // karakterlerin Animator denetleyicisi (Oynanışı Kur bağlar)
    }

    // 2026-12-22'den sonra gelen modeller (3. aşama, Veronica mankeni, küçültülen kollar). Kırık sürümleri de sayılır.
    static readonly string[] TeslimBekleyenler =
    {
        "ST_Apartman_A", "ST_Apartman_B", "ST_Market", "ST_Eczane", "ST_Benzinlik", "ST_SaatKulesi", "ST_Otobus",
        "ST_Barikat_Askeri", "ST_Varil", "ST_TrafikIsigi", "ST_PostaKutusu", "ST_Tabela", "ST_Stant",
        "ST_Yikinti_A", "ST_Yikinti_B", "ST_Manken_Veronica", "ST_Kollar_FP",
        // 24 Aralık (kat_sozlesme.md)
        "ST_Hastane", "ST_Hastane_Kat1", "ST_Hastane_Kat2", "ST_KapiCift_Sol", "ST_KapiCift_Sag", "ST_Kilit", "ST_Fener",
        "ST_Ev_IkiKat", "ST_Zombi",
    };
    static readonly string[] Sozlesmeler = { "carsi_sozlesme.md", "karakter_sozlesme.md", "kat_sozlesme.md", "hastane_sozlesme.md" };

    static bool TeslimBekler(string model) => TeslimBekleyenler.Any(t => model == t || model.StartsWith(t + "_"));

    // Sözleşmede "TESLİM" yazan satırda ya da o satırın bölüm başlığında modelin adı geçiyorsa teslim edilmiştir.
    static bool TeslimEdildi(string model)
    {
        string kok = TeslimBekleyenler.Where(t => model == t || model.StartsWith(t + "_")).OrderByDescending(t => t.Length).First();
        var adGeciyor = new System.Text.RegularExpressions.Regex(kok + "(?![A-Za-z0-9_])");
        string notlar = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Belgeler/Notlar"));
        foreach (string dosya in Sozlesmeler)
        {
            string yol = Path.Combine(notlar, dosya);
            if (!File.Exists(yol)) continue;
            string baslik = "";
            foreach (string satir in File.ReadAllLines(yol))
            {
                if (satir.StartsWith("#")) baslik = satir;
                if (satir.Contains("TESLİM") && (adGeciyor.IsMatch(satir) || adGeciyor.IsMatch(baslik))) return true;
            }
        }
        return false;
    }

    // ---------------- Materyaller ----------------

    // FBX'teki M_ adlarını projedeki aynı adlı materyallere çevirir. Varyant B ise "_A_" yerine "_B_" kullanılır.
    // Işık kapalıysa ışıyan materyalin sönük ikizi kullanılır (kırık lamba, park etmiş araba).
    static void MateryalleriBagla(Transform model, string varyant, bool isikAcik)
    {
        foreach (Renderer cizici in model.GetComponentsInChildren<Renderer>())
        {
            Renderer kaynak = PrefabUtility.GetCorrespondingObjectFromSource(cizici);
            Material[] liste = (Material[])(kaynak != null ? kaynak : cizici).sharedMaterials.Clone();
            for (int i = 0; i < liste.Length; i++)
            {
                if (liste[i] == null) continue;
                string ad = liste[i].name;
                if (varyant != "") ad = ad.Replace("_A_", "_" + varyant + "_");
                Material bulunan = MateryalBul(ad);
                if (bulunan == null) continue;
                if (!isikAcik && Isiyan(bulunan.name)) bulunan = SonukIkiz(bulunan);
                liste[i] = bulunan;
            }
            cizici.sharedMaterials = liste;
            PrefabUtility.RecordPrefabInstancePropertyModifications(cizici);
        }
    }

    // M_Ad materyalini bulur; yoksa T_Ad dokusuyla mat bir materyal oluşturur. Işıyansa ışımasını her seferinde ayarlar.
    static Material MateryalBul(string ad)
    {
        Material m = VarlikBul<Material>(ad, MateryalKlasoru);
        if (m == null)
        {
            Texture2D doku = DokuBul(ad);
            if (doku == null && ad != HacMateryali) return null;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            if (doku != null) m.SetTexture("_BaseMap", doku);
            Directory.CreateDirectory(MateryalKlasoru);
            AssetDatabase.CreateAsset(m, $"{MateryalKlasoru}/{ad}.mat");
        }
        if (m.shader.name == "Universal Render Pipeline/Lit") Mat(m);
        if (ad == "M_TelOrgu" || ad == "M_Isaret_Erzak") AlfaKes(m);
        if (Isiyan(ad)) IsimaAyarla(m, ad);
        EditorUtility.SetDirty(m);
        return m;
    }

    // PS1 görünümü: parlama ve yansıma yok
    static void Mat(Material m)
    {
        m.SetFloat("_Smoothness", 0);
        m.SetFloat("_SpecularHighlights", 0);
        m.SetFloat("_EnvironmentReflections", 0);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
    }

    // Tel örgü: dokunun alfasıyla kesilir, iki yüzü de çizilir (cevre_kiti_sozlesme.md 4. bölüm)
    static void AlfaKes(Material m)
    {
        m.SetFloat("_AlphaClip", 1);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", 0);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
    }

    static void IsimaAyarla(Material m, string ad)
    {
        if (ad == HacMateryali || ad == KadranMateryali)
        {
            // Kırmızı haç ve kule kadranı sisin içinden haritanın çoğu yerinden seçilir: sisten az etkilenen,
            // ışıktan bağımsız gölgelendirici. Kadran haçtan sönük (yer işareti, ama hedef haç).
            Texture doku = m.GetTexture("_BaseMap");
            m.shader = Shader.Find("Oyun/Isiyan Sis Az");
            if (doku != null) m.SetTexture("_BaseMap", doku);
            m.SetColor("_BaseColor", doku != null ? Color.white : new Color(0.9f, 0.08f, 0.06f));
            m.SetFloat("_Siddet", ad == HacMateryali ? 3f : 1.6f);
            m.SetFloat("_SisDirenci", ad == HacMateryali ? 0.8f : 0.7f);
            return;
        }
        Color renk = IsimaRenkleri.TryGetValue(ad, out Color r) ? r : Color.white * 2f;
        m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap"));
        m.SetColor("_EmissionColor", renk);
        m.EnableKeyword("_EMISSION");
        // URP materyali yeniden içe alırken _EMISSION'ı bu bayrağa göre açar ya da kapatır (BaseShaderGUI.SetMaterialKeywords)
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }

    // DENENDİ (Unity 6000.3, URP 17.3): URP, materyali yeniden içe alırken _EMISSION'ı globalIlluminationFlags'e göre
    // yeniden hesaplar; bayrak None ise kapatır. Kayıttan sonra bayrağı ve anahtarı bir kez daha yazıp sağlama alırız.
    static void IsimayiTazele()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { MateryalKlasoru }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m == null || m.name.EndsWith("_Sonuk") || !Isiyan(m.name) || !m.HasProperty("_EmissionColor")) continue;
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
        }
        AssetDatabase.SaveAssets();
    }

    static Material SonukIkiz(Material m)
    {
        string ad = m.name + "_Sonuk";
        Material s = VarlikBul<Material>(ad, MateryalKlasoru);
        if (s == null)
        {
            s = new Material(m) { name = ad };
            AssetDatabase.CreateAsset(s, $"{MateryalKlasoru}/{ad}.mat");
        }
        else
        {
            s.shader = m.shader;
            s.CopyPropertiesFromMaterial(m);
        }
        s.shaderKeywords = m.shaderKeywords;
        s.DisableKeyword("_EMISSION");
        s.SetColor("_EmissionColor", Color.black);
        s.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        if (s.HasProperty("_Siddet")) s.SetFloat("_Siddet", 0.4f);
        EditorUtility.SetDirty(s);
        return s;
    }

    // T_Ad dokusu; yoksa son ek atılarak (M_Araba_Far -> T_Araba, M_SokakLambasi_Isik -> T_SokakLambasi)
    static Texture2D DokuBul(string ad)
    {
        string dokuAdi = "T_" + ad.Substring(ad.IndexOf('_') + 1);
        Texture2D doku = VarlikBul<Texture2D>(dokuAdi, ModelKlasoru);
        if (doku == null && dokuAdi.LastIndexOf('_') > 1)
            doku = VarlikBul<Texture2D>(dokuAdi.Substring(0, dokuAdi.LastIndexOf('_')), ModelKlasoru);
        return doku;
    }

    // Yol olmayan yerlerin zemini. T_Zemin_Toprak gelene kadar asfalt dokusu toprak rengine boyanır.
    static Material ZeminMateryali()
    {
        const string ad = "M_Zemin_Toprak";
        Material m = VarlikBul<Material>(ad, MateryalKlasoru);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Directory.CreateDirectory(MateryalKlasoru);
            AssetDatabase.CreateAsset(m, $"{MateryalKlasoru}/{ad}.mat");
        }
        Texture2D toprak = VarlikBul<Texture2D>("T_Zemin_Toprak", ModelKlasoru);
        m.SetTexture("_BaseMap", toprak != null ? toprak : VarlikBul<Texture2D>("T_Yol_Asfalt", ModelKlasoru));
        m.SetColor("_BaseColor", toprak != null ? Color.white : new Color(0.62f, 0.52f, 0.4f));
        Mat(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material GeciciMateryal(string model)
    {
        switch (model)
        {
            case "ST_Yol_Duz": return MateryalBul("M_Yol_Duz");
            case "ST_Yol_Kavsak": return MateryalBul("M_Yol_Asfalt");
            default: return MateryalBul("M_Kaldirim");
        }
    }

    // ---------------- Geçici ve üretilen meshler ----------------

    static Mesh GeciciMesh(string model)
    {
        switch (model)
        {
            case "ST_Yol_Duz":
            {
                // 8x4. Doku iki yarıda aynalanır: orta çizgi ortada, ızgaralar iki bordürün dibinde.
                var m = new MeshYapici();
                m.Ust(-4, -2, 0, 2, 0, (x, z) => new Vector2(-x / 4, (z + 2) / 4));
                m.Ust(0, -2, 4, 2, 0, (x, z) => new Vector2(x / 4, (z + 2) / 4));
                return MeshKaydet("Gecici_Yol_Duz", m.Bitir());
            }
            case "ST_Yol_Kavsak":
                return MeshKaydet("Gecici_Yol_Kavsak", Dikdortgen(-4, -4, 4, 4, 0, 0, 0));
            case "ST_Kaldirim":
                return MeshKaydet("Gecici_Kaldirim", KaldirimKutusu(2, 1));
            default:
                return MeshKaydet("Gecici_Kaldirim_Kose", KaldirimKutusu(1, 1));
        }
    }

    // Yarı boyları (yx, yz) verilen 0,15 m yüksek kaldırım; T_Kaldirim'in alt yarısı, bordür bandı +z kenarında.
    static Mesh KaldirimKutusu(float yx, float yz)
    {
        const float h = 0.15f;
        var m = new MeshYapici();
        m.Ust(-yx, -yz, yx, yz, h, (x, z) => new Vector2((x + 2) / 4, (z + 1) / 4));
        m.Yan(new Vector3(-yx, 0, yz), new Vector3(yx, h, yz), Vector3.forward, 0.46f);
        m.Yan(new Vector3(-yx, 0, -yz), new Vector3(yx, h, -yz), Vector3.back, 0.46f);
        m.Yan(new Vector3(yx, 0, -yz), new Vector3(yx, h, yz), Vector3.right, 0.46f);
        m.Yan(new Vector3(-yx, 0, -yz), new Vector3(-yx, h, yz), Vector3.left, 0.46f);
        return m.Bitir();
    }

    // Düz dikdörtgen, dünya ölçüsünde doku (4 m'de bir tekrar = 32 px/m). ox, oz: dokunun dünyadaki kayması.
    static Mesh Dikdortgen(float x1, float z1, float x2, float z2, float y, float ox, float oz)
    {
        var m = new MeshYapici();
        m.Ust(x1, z1, x2, z2, y, (x, z) => new Vector2((x + ox) / 4, (z + oz) / 4));
        return m.Bitir();
    }

    // Var olan mesh varlığını yerinde günceller (sahnedeki başvurular kopmaz), yoksa oluşturur.
    static Mesh MeshKaydet(string ad, Mesh yeni)
    {
        string yol = $"{GeciciKlasor}/{ad}.asset";
        Mesh var = AssetDatabase.LoadAssetAtPath<Mesh>(yol);
        if (var == null)
        {
            if (!AssetDatabase.IsValidFolder(GeciciKlasor)) AssetDatabase.CreateFolder(ModelKlasoru, "Gecici");
            yeni.name = ad;
            AssetDatabase.CreateAsset(yeni, yol);
            return yeni;
        }
        var.Clear();
        var.SetVertices(yeni.vertices);
        var.SetUVs(0, yeni.uv);
        var.SetTriangles(yeni.triangles, 0);
        var.RecalculateNormals();
        var.RecalculateBounds();
        EditorUtility.SetDirty(var);
        return var;
    }

    class MeshYapici
    {
        readonly List<Vector3> k = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> u = new List<int>();

        // Yukarı bakan dikdörtgen
        public void Ust(float x1, float z1, float x2, float z2, float y, System.Func<float, float, Vector2> dokuYeri)
        {
            Dortgen(new Vector3(x1, y, z1), new Vector3(x1, y, z2), new Vector3(x2, y, z2), new Vector3(x2, y, z1), Vector3.up,
                    dokuYeri(x1, z1), dokuYeri(x1, z2), dokuYeri(x2, z2), dokuYeri(x2, z1));
        }

        // Dikey yüz: a alt köşe, b karşı üst köşe, normal dışa
        public void Yan(Vector3 a, Vector3 b, Vector3 normal, float v)
        {
            Vector3 c1 = a, c2 = new Vector3(a.x, b.y, a.z), c3 = b, c4 = new Vector3(b.x, a.y, b.z);
            float uz = (b - a).magnitude / 4;
            Dortgen(c1, c2, c3, c4, normal, new Vector2(0, v - 0.04f), new Vector2(0, v), new Vector2(uz, v), new Vector2(uz, v - 0.04f));
        }

        // Dik duran, +z'ye bakan dikdörtgen (a: alt köşe, b: karşı üst köşe); dokunun tamamı, bakana göre düz okunur
        public void Dik(Vector3 a, Vector3 b, Vector3 normal)
        {
            Dortgen(a, new Vector3(a.x, b.y, a.z), b, new Vector3(b.x, a.y, b.z), normal,
                    new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, 0));
        }

        void Dortgen(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int i = k.Count;
            k.AddRange(new[] { a, b, c, d });
            uv.AddRange(new[] { ua, ub, uc, ud });
            // Unity'de ön yüz: cross(b - a, c - a) bakana döner. Ters ise sırayı çevir.
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) >= 0) u.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            else u.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        public Mesh Bitir()
        {
            var m = new Mesh();
            m.SetVertices(k);
            m.SetUVs(0, uv);
            m.SetTriangles(u, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    // Klasörde adı birebir eşleşen varlığı bulur.
    static T VarlikBul<T>(string ad, string klasor) where T : Object
    {
        if (string.IsNullOrEmpty(ad) || !AssetDatabase.IsValidFolder(klasor)) return null;
        foreach (string guid in AssetDatabase.FindAssets(ad, new[] { klasor }))
        {
            string yol = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(yol) != ad) continue;
            T varlik = AssetDatabase.LoadAssetAtPath<T>(yol);
            if (varlik != null) return varlik;
        }
        return null;
    }

    // ---------------- Denetim ----------------

    // Her parçanın zemindeki dikdörtgeni alınır: ikili çakışma, alan toplamı, beklenen alanın dışına taşma,
    // boyuna ölçek sınırı ve köşe parçalarının bordürünün yola bakması denetlenir.
    public static void Denetle()
    {
        var parcalar = denetimParcalari.Select(p => (p.t.name, p.model, r: Ayakizi(p.t, p.en, p.boy), p.t)).ToList();
        var rapor = new StringBuilder("[Denetim] Yol, kaldırım ve hastane önü\n");
        bool temiz = true;

        int cakisma = 0;
        for (int i = 0; i < parcalar.Count; i++)
            for (int j = i + 1; j < parcalar.Count; j++)
            {
                Rect a = parcalar[i].r, b = parcalar[j].r;
                float ox = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                float oz = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                if (ox > 0.001f && oz > 0.001f)
                {
                    if (cakisma < 10) rapor.AppendLine($"  ÇAKIŞMA: {Yol(parcalar[i].t)} / {Yol(parcalar[j].t)} ({ox:0.###} x {oz:0.###} m)");
                    cakisma++;
                }
            }

        double toplam = parcalar.Sum(p => (double)p.r.width * p.r.height);
        double beklenen = BirlesimAlani(BeklenenAlan);
        double tasan = BirlesimAlani(BeklenenAlan.Concat(parcalar.Select(p => p.r)).ToArray()) - beklenen;
        double ortulen = BirlesimAlani(parcalar.Select(p => p.r).ToArray());

        int olcekHatasi = 0;
        foreach (var p in parcalar)
        {
            Vector3 s = p.t.localScale;
            bool boyuna = p.model == "ST_Kaldirim" ? Mathf.Abs(s.x - 1) <= 0.05f && Mathf.Approximately(s.z, 1)
                        : p.model == "ST_Yol_Duz" ? Mathf.Abs(s.z - 1) <= 0.05f && Mathf.Approximately(s.x, 1)
                        : s == Vector3.one;
            if (!boyuna) { olcekHatasi++; rapor.AppendLine($"  ÖLÇEK: {Yol(p.t)} {s}"); }
        }
        float enBuyukOlcek = parcalar.Max(p => Mathf.Abs((p.model == "ST_Kaldirim" ? p.t.localScale.x : p.t.localScale.z) - 1));

        // Köşe parçası: iki bordür kenarının 0,5 m ötesi yol ya da kavşak olmalı
        var yolDikdortgenleri = parcalar.Where(p => p.model == "ST_Yol_Duz" || p.model == "ST_Yol_Kavsak").Select(p => p.r).ToList();
        int koseHatasi = 0;
        foreach (var p in parcalar.Where(p => p.model == "ST_Kaldirim_Kose"))
        {
            Vector3 merkez = p.t.position;
            foreach (Vector3 yon in new[] { p.t.right, p.t.forward })
            {
                Vector3 nokta = merkez + yon * 1.5f;
                if (!yolDikdortgenleri.Any(r => r.Contains(new Vector2(nokta.x, nokta.z)))) { koseHatasi++; rapor.AppendLine($"  KÖŞE: {p.name} bordürü yola bakmıyor ({yon})"); }
            }
        }
        // Düz kaldırım: parçanın ortasından bordür yönünde 1,5 m ötesi yol mu?
        var yolaBakmayan = parcalar.Where(p => p.model == "ST_Kaldirim")
            .Where(p => { Vector3 n = p.t.position + p.t.forward * 1.5f; return !yolDikdortgenleri.Any(r => r.Contains(new Vector2(n.x, n.z))); })
            .Select(p => Yol(p.t)).ToList();

        // Gerçek modelin çizilen sınırı, tablodaki ayak iziyle aynı mı? (2 cm tolerans)
        int sinirHatasi = 0;
        foreach (var p in parcalar)
        {
            var cizici = p.t.GetComponentsInChildren<Renderer>();
            if (cizici.Length == 0) continue;
            Bounds b = cizici[0].bounds;
            foreach (var c in cizici) b.Encapsulate(c.bounds);
            Rect r = p.r;
            if (Mathf.Abs(b.min.x - r.xMin) > 0.02f || Mathf.Abs(b.max.x - r.xMax) > 0.02f || Mathf.Abs(b.min.z - r.yMin) > 0.02f || Mathf.Abs(b.max.z - r.yMax) > 0.02f)
            {
                if (sinirHatasi < 5) rapor.AppendLine($"  SINIR: {Yol(p.t)} çizilen x {b.min.x:0.###}..{b.max.x:0.###} z {b.min.z:0.###}..{b.max.z:0.###}, beklenen x {r.xMin:0.###}..{r.xMax:0.###} z {r.yMin:0.###}..{r.yMax:0.###}");
                sinirHatasi++;
            }
        }
        rapor.AppendLine($"  Çizilen sınır ile ayak izi farkı (2 cm üstü): {sinirHatasi} parça");
        rapor.Append(ModelOlcumu());

        temiz = cakisma == 0 && olcekHatasi == 0 && koseHatasi == 0 && sinirHatasi == 0 && System.Math.Abs(toplam - beklenen) < 0.01 && tasan < 0.01;
        rapor.AppendLine($"  Parça: {parcalar.Count(p => p.model == "ST_Yol_Duz")} düz yol, {parcalar.Count(p => p.model == "ST_Yol_Kavsak")} kavşak, " +
                         $"{parcalar.Count(p => p.model == "ST_Kaldirim")} kaldırım, {parcalar.Count(p => p.model == "ST_Kaldirim_Kose")} köşe, {parcalar.Count(p => p.model == "Asfalt")} asfalt; toplam {parcalar.Count}");
        rapor.AppendLine($"  İkili çakışma: {cakisma} ({parcalar.Count * (parcalar.Count - 1) / 2} çift denendi)");
        rapor.AppendLine($"  Alanların toplamı: {toplam:0.###} m²; beklenen alan (birleşim): {beklenen:0.###} m²; fark: {toplam - beklenen:0.###} m²");
        rapor.AppendLine($"  Parçaların birleşimi: {ortulen:0.###} m²; beklenen alanın dışına taşan: {tasan:0.###} m²");
        rapor.AppendLine($"  Boyuna ölçek: en büyük sapma %{enBuyukOlcek * 100:0.##} (sınır %5); sınırı aşan: {olcekHatasi}");
        rapor.AppendLine($"  Köşe parçası bordür denetimi: {parcalar.Count(p => p.model == "ST_Kaldirim_Kose") * 2} kenar, hatalı {koseHatasi}");
        rapor.AppendLine($"  Bordürü yola bakmayan düz kaldırım: {yolaBakmayan.Count} {(yolaBakmayan.Count > 0 ? "(" + string.Join(", ", yolaBakmayan) + ")" : "")}");
        rapor.AppendLine(temiz ? "  SONUÇ: TEMİZ (çakışma yok, boşluk yok)" : "  SONUÇ: HATA VAR");
        if (temiz) Debug.Log(rapor.ToString()); else Debug.LogError(rapor.ToString());
    }

    // Yol kiti modellerinin kendi ölçüsü ve dikey yüzlerinin (bordür) yönü: hangi yöne bakan dikey yüz ne kadar alan kaplıyor
    static string ModelOlcumu()
    {
        var sb = new StringBuilder();
        foreach (string ad in new[] { "ST_Yol_Duz", "ST_Yol_Kavsak", "ST_Kaldirim", "ST_Kaldirim_Kose" })
        {
            GameObject kaynak = VarlikBul<GameObject>(ad, ModelKlasoru);
            if (kaynak == null) { sb.AppendLine($"  Model {ad}: yok (geçici parça)"); continue; }
            Bounds b = YerelSinir(kaynak.transform);
            var yonler = new SortedDictionary<string, float>();
            int ucgen = 0;
            foreach (MeshFilter mf in kaynak.GetComponentsInChildren<MeshFilter>())
            {
                Mesh m = mf.sharedMesh;
                Vector3[] v = m.vertices;
                int[] t = m.triangles;
                ucgen += t.Length / 3;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = mf.transform.TransformPoint(v[t[i]]), c1 = mf.transform.TransformPoint(v[t[i + 1]]), c2 = mf.transform.TransformPoint(v[t[i + 2]]);
                    Vector3 n = Vector3.Cross(c1 - a, c2 - a);
                    float alan = n.magnitude / 2;
                    if (alan < 1e-5f) continue;
                    n.Normalize();
                    string yon = n.y > 0.7f ? "+y" : n.y < -0.7f ? "-y" : Mathf.Abs(n.x) > Mathf.Abs(n.z) ? (n.x > 0 ? "+x" : "-x") : (n.z > 0 ? "+z" : "-z");
                    yonler[yon] = (yonler.TryGetValue(yon, out float o) ? o : 0) + alan;
                }
            }
            sb.AppendLine($"  Model {ad}: x {b.min.x:0.###}..{b.max.x:0.###}, y {b.min.y:0.###}..{b.max.y:0.###}, z {b.min.z:0.###}..{b.max.z:0.###}, {ucgen} üçgen; " +
                          "yüz alanı yöne göre: " + string.Join(", ", yonler.Select(p => $"{p.Key} {p.Value:0.###}")));
        }
        return sb.ToString();
    }

    static Rect Ayakizi(Transform t, float en, float boy)
    {
        Vector3 s = t.lossyScale;
        float w = en * s.x, l = boy * s.z;
        int ceyrek = Mathf.RoundToInt(t.eulerAngles.y / 90f) % 4;
        if (ceyrek % 2 == 1) (w, l) = (l, w);
        Vector3 p = t.position;
        return Rect.MinMaxRect(p.x - w / 2, p.z - l / 2, p.x + w / 2, p.z + l / 2);
    }

    // Dikdörtgenlerin birleşiminin alanı (kenar koordinatlarıyla ızgaraya bölüp her hücreyi sayar)
    static double BirlesimAlani(Rect[] liste)
    {
        double Yuvarla(float v) => System.Math.Round(v, 3);
        var xs = liste.SelectMany(r => new[] { Yuvarla(r.xMin), Yuvarla(r.xMax) }).Distinct().OrderBy(v => v).ToArray();
        var zs = liste.SelectMany(r => new[] { Yuvarla(r.yMin), Yuvarla(r.yMax) }).Distinct().OrderBy(v => v).ToArray();
        double alan = 0;
        for (int i = 0; i + 1 < xs.Length; i++)
        {
            double cx = (xs[i] + xs[i + 1]) / 2;
            var sutun = liste.Where(r => Yuvarla(r.xMin) <= cx && cx <= Yuvarla(r.xMax)).ToArray();
            if (sutun.Length == 0) continue;
            for (int j = 0; j + 1 < zs.Length; j++)
            {
                double cz = (zs[j] + zs[j + 1]) / 2;
                if (sutun.Any(r => Yuvarla(r.yMin) <= cz && cz <= Yuvarla(r.yMax)))
                    alan += (xs[i + 1] - xs[i]) * (zs[j + 1] - zs[j]);
            }
        }
        return alan;
    }

    static string Yol(Transform t) => t.parent != null ? t.parent.name + "/" + t.name : t.name;
}
