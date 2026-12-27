using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// Menü: Oyun > Oynanışı Kur
/// Sahnedeki "Oynanis" kökünü silip yeniden kurar: oyuncu, zombiler, barikatlar, sandıklar, ilaç,
/// kazanma alanı, kapı, arayüz (ana menü, kontroller, duraklatma, bitiş), oyun yöneticisi ve NavMesh. "Sehir" köküne dokunmaz.
/// Önce "Oyun > Şehri Yerleştir" çalıştırılmalı (çarpışmalar ve modeller ondan gelir).
///
/// Prefablar (Assets/_Oyun/Prefablar) yalnız yoksa kurulur; varsa Inspector'daki ayarlarıyla kullanılır.
/// Bir prefab geçici parçayla kurulduysa ve sonra gerçek modeli (ST_Zombi, ST_Tabanca...) Modeller'e
/// geldiyse o prefab yeniden kurulur. Bir prefabı varsayılanlara döndürmek için silip menüyü çalıştır.
/// Ev ya da hastane modeli henüz yoksa geçici duvarlarla yerine bir kabuk kurulur.
///
/// Çok katlı hastane (Belgeler/Notlar/kat_sozlesme.md): her şey modeldeki "Isaret_..." boş objelerinden yerleşir. Isaret_Ilac ve
/// Isaret_KapiCift_1 yoksa eski tek katlı hastane düzeni kurulur (depo barikatı, 4 zombi, ilaç depoda).
public static class OynanisKur
{
    const string PrefabKlasoru = "Assets/_Oyun/Prefablar";
    const string MalzemeKlasoru = "Assets/_Oyun/Prefablar/Malzeme";
    const string ModelKlasoru = "Assets/_Oyun/Modeller";
    const string NavMeshYolu = "Assets/_Oyun/Prefablar/NavMesh_Sehir.asset";

    // Öğrencinin ve Blender sohbetlerinin modelleri (adıyla aranır)
    const string ModelVeronica = "ST_Veronica";
    const string ModelMankenVeronica = "ST_Manken_Veronica"; // deneme mankeni: ST_Veronica gelene kadar
    const string ArayuzKlasoru = "Assets/_Oyun/Arayuz"; // logo, şerit, onay simgesi, Trajan (kullanıcının Figma tasarımı)
    const string ModelZombi = "ST_Zombi";
    const string ModelTabanca = "ST_Tabanca";
    const string ModelBarikat = "ST_Barikat_Tahta";
    const string ModelSandik = "ST_Sandik";
    const string ModelVitrin = "ST_Vitrin_Cam";
    const string ModelEv = "ST_Ev_Veronica";
    const string ModelHastane = "ST_Hastane";
    const string ModelKapiCift = "ST_KapiCift";   // _Sol ve _Sag
    const string ModelKapiDar = "ST_KapiCift_Dar"; // _Sol ve _Sag
    const string ModelEvGirilir = "ST_Ev_Girilir"; // _1.._3; kapı kanadı ST_Kapi_EvGirilir
    const string ModelKilit = "ST_Kilit";
    const string ModelFener = "ST_Fener";
    const string DokuZombi = "T_Zombi_";          // T_Zombi_1..5: aynı modelin kıyafetleri

    // ---- SAHNE.md, "1. aşama yerleşimi" (gerçek modelde "Isaret_..." adlı boş obje varsa o kullanılır) ----
    static readonly Vector3 Baslangic = new Vector3(-60, 0.05f, -52.5f);
    static readonly Vector3 EvKapisi = new Vector3(-60, 0, -46.1f);
    static readonly Vector3 HastaneKapisi = new Vector3(45, 0, 46.75f);
    static readonly Vector3 DepoKapisi = new Vector3(58.5f, 0, 59.5f);
    static readonly Vector3 IlacYeri = new Vector3(59.5f, 1.1f, 68.3f);

    static readonly Vector3[] SandikYerleri =
    {
        new Vector3(-26, 0, -45), new Vector3(15, 0, -45),   // Ev Sokağı güney kaldırımı (girilen 1. evin kapısı x -29,9: önü boş kalsın)
        new Vector3(40, 0, -10), new Vector3(50, 0, 15),     // Hastane Caddesi
    };

    static readonly Vector3[] ZombiYerleri =
    {
        // Ev Sokağı (3)
        new Vector3(-36, 0, -39), new Vector3(-8, 0, -41), new Vector3(24, 0, -38),
        // Hastane Caddesi (6)
        new Vector3(45, 0, -28), new Vector3(43, 0, -16), new Vector3(47, 0, -4),
        new Vector3(44, 0, 8), new Vector3(46, 0, 18), new Vector3(43, 0, 26),
        // Hastane önü (3)
        new Vector3(38, 0, 40), new Vector3(48, 0, 42), new Vector3(51, 0, 37),
    };

    // 8 dakikalık oyunun yoğunluğu (dalga2_sozlesme.md, F): öbür sokaklar ve meydan
    static readonly Vector3[] EkZombiYerleri =
    {
        // Çarşı Sokağı (3)
        new Vector3(-25, 0, -22), new Vector3(-24, 0, -2), new Vector3(-26, 0, 16),
        // Meydan (3)
        new Vector3(2, 0, -20), new Vector3(20, 0, 2), new Vector3(0, 0, 14),
        // Üst Sokak (2)
        new Vector3(-10, 0, 30), new Vector3(18, 0, 30),
    };

    // Hastane içi (4): geçici hastanede lobi, lobi, koridor, oda. Gerçek modelde Isaret_Zombi_1..4.
    static readonly Vector3[] HastaneZombileri =
    {
        new Vector3(40, 0, 52), new Vector3(51, 0, 50), new Vector3(33, 0, 58.4f), new Vector3(49.5f, 0, 64),
    };

    // ---- Gerçek modeller gelince: Belgeler/Notlar/ev_veronica_sozlesme.md ve hastane_sozlesme.md ----
    // Ev yereli (ST_Ev_Veronica'nın ekseni)
    static readonly Vector3 EvBaslangic = new Vector3(2.40f, 0.12f, -1.90f);       // bakış +z
    static readonly Vector3 EvKapiOrtasi = new Vector3(2.00f, 0.12f, 2.47f);
    static readonly Vector3 EvKazanmaMerkezi = new Vector3(0f, 1.62f, -1.20f);
    static readonly Vector3 EvKazanmaBoyutu = new Vector3(7.80f, 3.00f, 6.20f);
    const float EvKapiAcisi = -90f;                                               // içeri açılır
    // Hastane yereli (ST_Hastane'nin ekseni; sahnede Y 180 döner)
    static readonly Vector3 HstBarikatAna = new Vector3(0f, 0.1f, 11.1f);
    static readonly Vector3 HstBarikatDepo = new Vector3(-11f, 0.1f, 0.5f);
    static readonly Vector3 HstIlacDolabi = new Vector3(-12f, 0.1f, -10.455f);
    static readonly Vector3 HstIkinciDolap = new Vector3(-8f, 0.1f, -10.455f);
    static readonly Vector3 HstIlac = new Vector3(-12.2f, 1.075f, -10.435f);
    static readonly Vector3[] HstSandiklar = { new Vector3(1.5f, 0.1f, 5.4f), new Vector3(-16f, 0.1f, -4f) };
    static readonly Vector3[] HstZombiler =
    {
        new Vector3(4f, 0.1f, 8f), new Vector3(-14f, 0.1f, 1.7f), new Vector3(12f, 0.1f, -5f), new Vector3(-14.5f, 0.1f, -4f),
    };
    static readonly Vector3 HstFener = new Vector3(0.6f, 1.25f, 6.35f); // eski hastanede lobi bankosunun üstü
    // ST_Tabanca'da "Namlu" boş objesi yoksa namlu ucu (tabanca yereli)
    static readonly Vector3 TabancaNamluUcu = new Vector3(0f, 0.086f, 0.176f);
    const string ModelKollar = "ST_Kollar_FP";
    const string ModelManken = "ST_Manken_Zombi";
    const string VurusAyarYolu = "Assets/_Oyun/Prefablar/VurusAyarlari.asset";
    const string SesAyarYolu = "Assets/_Oyun/Prefablar/SesAyarlari.asset";
    const string SesKlasoru = "Assets/_Oyun/Sesler";
    // SAHNE.md, parçalı karakter sözleşmesi: 11 parça
    static readonly string[] ParcaAdlari =
    {
        "Kafa", "Govde", "Kalca", "Kol_Ust_L", "Kol_Ust_R", "Kol_Alt_L", "Kol_Alt_R",
        "Bacak_Ust_L", "Bacak_Ust_R", "Bacak_Alt_L", "Bacak_Alt_R",
    };
    const string ModelIlac = "ST_Ilac";
    const string ModelIlacDolabi = "ST_IlacDolabi";
    const string DunyaMateryalKlasoru = "Assets/_Oyun/Materyaller";
    const string ModelMalzemeKlasoru = "Assets/_Oyun/Prefablar/Malzeme/Model";

    static readonly Color KemikRengi = new Color(0.86f, 0.84f, 0.78f);
    static readonly Color SicakRenk = new Color(0.95f, 0.75f, 0.4f);
    // Menülerin sol kenarı (1920x1080 tuvalde px)
    const float MenuSol = 87f;
    // Ana menü kamerası, ev kapısına göre: x = evin sağı (doğu), y = yukarı, z = evin önü (sokak)
    static readonly Vector3 MenuKameraYeri = new Vector3(9f, 1.2f, 11.5f);
    static readonly Vector3 MenuKameraHedefi = new Vector3(4.5f, 2.2f, 0.4f);

    [MenuItem("Oyun/Oynanışı Kur")]
    public static void Calistir()
    {
        if (!KatmanlarHazir()) return;

        GameObject eski = GameObject.Find("/Oynanis");
        if (eski != null) Object.DestroyImmediate(eski);

        Directory.CreateDirectory(MalzemeKlasoru);
        Directory.CreateDirectory(ModelMalzemeKlasoru);
        AssetDatabase.Refresh();

        Transform kok = new GameObject("Oynanis").transform;
        Transform gecici = Bos("Gecici", kok, Vector3.zero);
        Physics.SyncTransforms();

        // Dünya henüz yoksa ya da modeller gelmediyse geçici zemin ve kabuklar
        if (!ZeminVar()) GeciciZemin(gecici);
        Transform ev = SahneModeli(ModelEv);
        Transform hastane = SahneModeli(ModelHastane);
        bool gercekEv = ev != null;
        bool gercekHastane = hastane != null;
        if (!gercekEv) GeciciEv(gecici);
        if (!gercekHastane) GeciciHastane(gecici);
        Physics.SyncTransforms();

        // Prefablar
        GameObject mermiKutusu = Prefab("MermiKutusu", null, MermiKutusuKur);
        VurusAyarlariHazirla();
        SesAyarlariHazirla();
        FikirAyarlari fikir = FikirAyarlariHazirla();
        GameObject oyuncuPrefab = Prefab("Oyuncu", new[] { ModelVeronica, ModelTabanca, ModelKollar }, OyuncuKur,
            p => p.GetComponentInChildren<FPKollar>(true) is FPKollar fk && fk.GetComponent<KlipOynatici>() != null && p.GetComponent<Fener>() != null && p.GetComponent<Yakalama>() != null
                 && (VeronicaModeli() == null || (Bul(p.transform, VeronicaModeli().name) != null && p.GetComponentInChildren<VeronicaGovde>(true) != null)));
        MermiPrefabi(); // eskiyse yenilenir (Oyuncu prefabı aynı dosyayı kullanır)
        Texture2D[] kiyafetler = KiyafetDokulari();
        GameObject zombiPrefab = Prefab("Zombi", new[] { ModelZombi, ModelManken, ModelManken + "_Kirik" }, ZombiKur,
            p => Bul(p.transform, ZombiModelAdi()) != null && (p.GetComponentInChildren<ZombiParca>(true) != null || Bul(p.transform, "Parcasiz") != null)
                 && p.GetComponent<Zombi>().KurulumSurumu == ZombiSurumu && !p.GetComponent<NavMeshAgent>().enabled && DenetleyiciBagli(p) && p.GetComponent<ZombiKiyafet>() != null && p.GetComponent<ZombiKiyafet>().Adet == kiyafetler.Length);
        GameObject barikatPrefab = Prefab("Barikat", new[] { ModelBarikat, ModelBarikat + "_Kirik" }, () => KirilabilirKur("Barikat", ModelBarikat, new Vector3(2.6f, 2.2f, 0.2f), new Vector3Int(4, 3, 1), 60f, null, Kirilabilir.Tur.Barikat));
        GameObject sandikPrefab = Prefab("Sandik", new[] { ModelSandik, ModelSandik + "_Kirik" }, () => KirilabilirKur("Sandik", ModelSandik, new Vector3(0.8f, 0.6f, 0.6f), new Vector3Int(2, 2, 2), 20f, mermiKutusu, Kirilabilir.Tur.Sandik),
            p => p.GetComponent<Kirilabilir>().Turu == Kirilabilir.Tur.Sandik);
        GameObject vitrinPrefab = Prefab("VitrinCam", new[] { ModelVitrin, ModelVitrin + "_Kirik" }, VitrinKur,
            p => p.GetComponent<Kirilabilir>().Turu == Kirilabilir.Tur.Cam);
        GameObject kilitPrefab = Prefab("Kilit", new[] { ModelKilit, ModelKilit + "_Kirik" }, KilitKur);
        GameObject fenerPrefab = Prefab("Fener", new[] { ModelFener }, FenerKur);
        GameObject ilacPrefab = Prefab("Ilac", new[] { ModelIlac }, IlacKur);
        GameObject oyunPrefab = Prefab("Oyun", null, OyunKur, p => p.GetComponent<VurusEfektleri>() != null && p.GetComponentInChildren<OyunMenusu>(true) != null && Bul(p.transform, "Nefes_Dolum") != null
                 && p.GetComponent<Sesler>() != null && p.GetComponent<OyunMuzigi>() != null && p.GetComponent<Telsiz>() != null && p.GetComponentInChildren<Pusula>(true) != null && Bul(p.transform, "E_Bas") is Transform eb && eb.GetComponent<Image>().type == Image.Type.Sliced
                 && p.GetComponentsInChildren<Text>(true).Any(t => t.name == "Tuslar" && t.GetComponent<EgilmeMetni>() != null && t.text.Contains("\n" + EgilmeMetni.Yer + "\n")) == fikir.egilme
                 && Bul(p.transform, "Ev_Simgesi") != null && Bul(p.transform, "Final_Katmani") != null && Bul(p.transform, "Kat") != null && p.GetComponent<AcilisSahnesi>() != null && p.GetComponent<KotuSon>() != null && p.GetComponent<VeronicaSesi>() != null
                 && Bul(p.transform, "Gorev_Tarif") is Transform gt && ((RectTransform)gt).sizeDelta.x < 690f);

        // Oyuncu: işaret > ev sözleşmesi > SAHNE.md
        Transform isaret = Isaret("Isaret_Baslangic");
        Vector3 baslangic = isaret != null ? isaret.position : gercekEv ? ev.TransformPoint(EvBaslangic) + Vector3.up * 0.03f : Baslangic;
        float baslangicYonu = isaret != null ? isaret.eulerAngles.y : gercekEv ? ev.eulerAngles.y : 0;
        Koy(oyuncuPrefab, kok, baslangic, baslangicYonu);

        // Evin kapısı ve kazanma alanı. SehirYerlestir kapıyı evin grubuna "Kapi" adıyla koyar (pivot menteşede).
        if (!gercekEv) KapiKur(kok, gecici.Find("Ev/Kapi_Kanadi"), EvKapisi, 0, -100f);
        else
        {
            Transform kanat = Bul(ev.parent != null ? ev.parent : ev, "Kapi");
            if (kanat != null) KapiKur(kok, kanat, ev.TransformPoint(EvKapiOrtasi), ev.eulerAngles.y, EvKapiAcisi);
            else Debug.LogWarning("Oynanışı Kur: Ev_Veronica içinde 'Kapi' adlı kanat yok; ev kapısız (açık) kaldı.");
        }
        KazanmaAlaniKur(kok, ev);
        List<Transform> evIsaretleri = fikir.girilenEvler ? GirilenEvleriKur(kok, mermiKutusu) : new List<Transform>();

        // Kırılabilirler: işaret > hastane sözleşmesi > SAHNE.md
        Transform kirilabilirler = Bos("Kirilabilirler", kok, Vector3.zero);
        Vector3 anaKapi = gercekHastane ? hastane.TransformPoint(HstBarikatAna) : HastaneKapisi;
        Vector3 depoKapi = gercekHastane ? hastane.TransformPoint(HstBarikatDepo) : DepoKapisi;
        float hYon = gercekHastane ? hastane.eulerAngles.y : 0;
        bool katli = gercekHastane && Isaret("Isaret_Ilac") != null && Isaret("Isaret_KapiCift_1") != null;
        Koy(barikatPrefab, kirilabilirler, Yer("Isaret_HastaneKapisi", anaKapi), YerYonu("Isaret_HastaneKapisi", hYon)).name = "Barikat_Hastane";
        if (!katli) Koy(barikatPrefab, kirilabilirler, Yer("Isaret_DepoKapisi", depoKapi), YerYonu("Isaret_DepoKapisi", hYon)).name = "Barikat_Depo";
        // Market vitrini: dünya "Sehir/Isaret_Vitrin_Cam" koyduysa cam oraya takılır (Belgeler/Notlar/dunya_devir.md); yoksa atlanır.
        Transform vitrin = Isaret("Isaret_Vitrin_Cam");
        if (vitrin != null && ModelVarligi(ModelVitrin) != null)
            Koy(vitrinPrefab, kirilabilirler, vitrin.position, vitrin.eulerAngles.y).name = "Vitrin_Cam";
        else if (vitrin != null) Debug.LogWarning("Oynanışı Kur: Isaret_Vitrin_Cam var ama " + ModelVitrin + " modeli yok; vitrin camı konmadı.");
        List<Vector3> sandiklar = new List<Vector3>(SandikYerleri);
        if (gercekHastane) foreach (Vector3 s in HstSandiklar) sandiklar.Add(hastane.TransformPoint(s));
        foreach (Transform s in Isaretler("Isaret_Sandik_K")) sandiklar.Add(s.position);
        for (int i = 0; i < sandiklar.Count; i++)
            Koy(sandikPrefab, kirilabilirler, YereOturt(sandiklar[i]), Random.Range(-20f, 20f)).name = "Sandik_" + (i + 1);

        // İki kanatlı kapılar: ilaçla aynı katta, ona en yakın olanı (ilaç odasının girişi) kilitlidir.
        if (katli) KapilariKur(kok, kirilabilirler, kilitPrefab, Isaret("Isaret_Ilac").position);

        // El feneri: lobideki bankonun üstünde
        Vector3 fenerYeri = Yer("Isaret_Fener", gercekHastane ? hastane.TransformPoint(HstFener) : new Vector3(45, 1.15f, 51.5f));
        if (Physics.Raycast(fenerYeri + Vector3.up * 0.4f, Vector3.down, out RaycastHit banko, 1f, Katman.GorusKesen, QueryTriggerInteraction.Ignore))
            fenerYeri = banko.point + Vector3.up * 0.04f; // pivot tutma yerinde: gövde yüzeyin üstünde yatar
        Koy(fenerPrefab, kok, fenerYeri, YerYonu("Isaret_Fener", hYon + 60f)).name = "Fener";

        // İlaç (gerçek hastanede ilaç dolabının rafında)
        Vector3 ilacYeri = IlacYeri;
        if (gercekHastane)
        {
            ilacYeri = hastane.TransformPoint(HstIlac);
            Transform esya = Bos("Hastane_Esya", kok, Vector3.zero);
            DolapKoy(esya, "Ilac_Dolabi", Yer("Isaret_IlacDolabi", hastane.TransformPoint(HstIlacDolabi)), YerYonu("Isaret_IlacDolabi", hYon));
            DolapKoy(esya, "Ilac_Dolabi_Bos", hastane.TransformPoint(HstIkinciDolap), hYon);
        }
        Koy(ilacPrefab, kok, Yer("Isaret_Ilac", ilacYeri), YerYonu("Isaret_Ilac", hYon)).name = "Ilac";

        // Zombiler
        Transform zombiler = Bos("Zombiler", kok, Vector3.zero);
        ZombiSiniri sinir = zombiler.gameObject.AddComponent<ZombiSiniri>();
        var yerler = new List<(Vector3 yer, Zombi.Uyanma uyanma)>();
        foreach (Vector3 y in ZombiYerleri) yerler.Add((y, Zombi.Uyanma.Yakinlik));
        if (katli)
        {
            foreach (Transform t in Isaretler("Isaret_Zombi_K0_")) yerler.Add((t.position, Zombi.Uyanma.Yakinlik));
            foreach (Transform t in Isaretler("Isaret_Zombi_K1_")) yerler.Add((t.position, Zombi.Uyanma.Kat1));
            foreach (Transform t in Isaretler("Isaret_Zombi_K2_")) yerler.Add((t.position, Zombi.Uyanma.Kat2));
            foreach (Transform t in Isaretler("Isaret_Zombi_Donus_")) yerler.Add((t.position, Zombi.Uyanma.IlacAlininca));
        }
        else
            for (int i = 0; i < HastaneZombileri.Length; i++)
                yerler.Add((Yer("Isaret_Zombi_" + (i + 1), gercekHastane ? hastane.TransformPoint(HstZombiler[i]) : HastaneZombileri[i]), Zombi.Uyanma.Yakinlik));
        // Yeniler sona eklenir: öncekilerin sırası, tipi ve kıyafeti değişmesin.
        foreach (Vector3 y in EkZombiYerleri) yerler.Add((y, Zombi.Uyanma.Yakinlik));
        foreach (Transform t in evIsaretleri.Where(t => t.name.StartsWith("Isaret_Zombi_"))) yerler.Add((t.position, Zombi.Uyanma.Yakinlik));
        Dictionary<char, GameObject> tipler = fikir.zombiTipleri ? TipPrefablari(zombiPrefab) : null;
        Random.InitState(7);
        int[] kiyafet = KiyafetSec(yerler.Select(y => y.yer).ToList(), Mathf.Max(1, kiyafetler.Length));
        for (int i = 0; i < yerler.Count; i++)
        {
            GameObject z = Koy(tipler == null ? zombiPrefab : tipler[TipSirasi[i % TipSirasi.Length]], zombiler, yerler[i].yer, Random.Range(0, 360f));
            z.name = "Zombi_" + (i + 1);
            Ayarla(z.GetComponent<Zombi>(), ("uyanma", (int)yerler[i].uyanma));
            Ayarla(z.GetComponent<ZombiKiyafet>(), ("kiyafet", kiyafet[i]));
        }

        // Havuz: sonradan gelecek zombiler (dalga3_sozlesme.md, A). Kapalı dururlar, ZombiSiniri görünmeyen bir yere koyup açar.
        if (fikir.yeniZombi)
        {
            Transform havuz = Bos("Yedek_Zombiler", kok, Vector3.zero);
            var yedekler = new List<Object>();
            for (int i = 0; i < YedekSirasi.Length; i++)
            {
                GameObject z = Koy(tipler == null ? zombiPrefab : tipler[YedekSirasi[i]], havuz, new Vector3(0, -50, 0), 0);
                z.name = "Zombi_Yedek_" + (i + 1);
                Ayarla(z.GetComponent<ZombiKiyafet>(), ("kiyafet", (i * 2 + 1) % Mathf.Max(1, kiyafetler.Length)));
                z.SetActive(false);
                yedekler.Add(z.GetComponent<Zombi>());
            }
            DiziYaz(sinir, "yedekler", yedekler);
        }
        if (fikir.izleyenZombi) IzleyenKur(kok, zombiPrefab, Yer("Isaret_HastaneKapisi", anaKapi));
        if (fikir.hastalar) HastalariKur(kok);

        // Oyun yöneticisi ve arayüz; ana menünün kadrajı evin ve lambanın yerinden hesaplanır
        GameObject oyunObje = Koy(oyunPrefab, kok, Vector3.zero, 0);
        MenuKameraYerlestir(oyunObje.GetComponent<MenuKamera>(), ev);
        Vector3 evKapisi = gercekEv ? ev.TransformPoint(EvKapiOrtasi) : EvKapisi;
        Ayarla(oyunObje.GetComponent<AcilisSahnesi>(), ("evKapisi", evKapisi));
        Ayarla(oyunObje.GetComponentInChildren<Pusula>(true), ("hastaneKapisi", Yer("Isaret_HastaneKapisi", anaKapi)),
            ("evKapisi", evKapisi));
        FinalKur(kok, oyunObje.GetComponent<FinalSahnesi>());
        // Kötü son: Veronica sokaktan evin kapısına yürür
        Vector3 kapiOnu = gercekEv ? Quaternion.Euler(0, ev.eulerAngles.y, 0) * Vector3.forward : Vector3.forward;
        Vector3 yolun = Vector3.Cross(Vector3.up, kapiOnu);
        Ayarla(oyunObje.GetComponent<KotuSon>(), ("evKapisi", evKapisi), ("sokakBasi", SokakYeri(evKapisi + kapiOnu * 9f + yolun * 1.5f)), ("sokakSonu", SokakYeri(evKapisi + kapiOnu * 5.6f + yolun * 0.6f)));
        KonumlariYaz(oyunObje.GetComponentInChildren<Pusula>(true), "girilenEvler", kok.GetComponentsInChildren<Kapi>().Where(k => k.EskiKapi).Select(k => k.transform.position));
        if (katli) Ayarla(oyunObje.GetComponent<OyunYoneticisi>(), ("gorevIlac", GorevKatli),
            ("gorevZemin", GorevBas + "Merdiveni bul, yukarı çık."), ("gorevKat1", GorevBas + "Bir kat daha yukarı çık."), ("gorevKat2", GorevBas + "Kilitli ilaç odasını bul, kilidi kır."));
        if (katli)
        {
            YazilariYaz(oyunObje.GetComponent<OyunYoneticisi>(), "gorevCikis", GorevBas + "Merdivenle 2. kata çık.", GorevBas + "Koğuşlardan geç, öbür merdivenle 2. kata çık.", GorevBas + "Kilitli ilaç odasını bul, kilidi kır.");
            YazilariYaz(oyunObje.GetComponent<OyunYoneticisi>(), "gorevDonus", GorevDonusBas + "Hastaneden çık.", GorevDonusBas + "Koğuşlardan geç, öbür merdivenle zemin kata in.", GorevDonusBas + "Merdivenle aşağı in.");
        }

        // NavMesh: zemin ve engeller; kırılabilirler NavMeshObstacle ile oyulur, kırılınca açılır.
        NavMeshPisir(kok);
        foreach (Transform z in zombiler)
            if (NavMesh.SamplePosition(z.position, out NavMeshHit yer, 4f, NavMesh.AllAreas))
            {
                // Bir eşyanın içine düşen nokta çatısına oturabilir: orada zombi kımıldayamaz.
                if (Mathf.Abs(yer.position.y - z.position.y) > 0.6f)
                    Debug.LogWarning($"Oynanışı Kur: {z.name} yerden {yer.position.y - z.position.y:0.0} m yüksekte NavMesh'e oturdu ({yer.position}); bir eşyanın üstünde olabilir, yerini değiştir.");
                z.position = yer.position;
            }
            else Debug.LogWarning($"Oynanışı Kur: {z.name} yakınında NavMesh yok ({z.position}).");

        if (katli) HastaneYoluKur(kok, hastane, oyunObje.GetComponentInChildren<Pusula>(true));

        if (fikir.bandaj) BandajlariKoy(kok, evIsaretleri.Where(t => t.name == "Isaret_Ganimet_1").Select(t => t.position).ToList());

        if (fikir.bolMermi && fikir.yolKutulari && katli)
            YolKutulariKoy(kok, mermiKutusu, gercekEv ? ev.TransformPoint(EvKapiOrtasi) : EvKapisi, Yer("Isaret_HastaneKapisi", anaKapi),
                kok.GetComponentsInChildren<KapiCift>().First(k => k.Kilit != null).transform);

        EditorSceneManager.MarkSceneDirty(kok.gameObject.scene);
        Debug.Log($"Oynanış kuruldu: {yerler.Count} zombi, {sandiklar.Count} sandık, {(katli ? 1 : 2)} barikat, {kiyafetler.Length} zombi kıyafeti. " +
                  $"Ev: {(gercekEv ? "model" : "geçici")}, hastane: {(katli ? "çok katlı" : gercekHastane ? "eski (tek kat)" : "geçici")}. Sahneyi kaydet (Ctrl+S).");
    }

    // "Şehri Yerleştir" Animator denetleyicisini silip yeniden yazar; aynı oturumda prefabdaki başvuru boşa düşebilir.
    static bool DenetleyiciBagli(GameObject prefab)
    {
        Animator a = prefab.GetComponentInChildren<Animator>(true);
        return a == null || a.runtimeAnimatorController != null;
    }

    // Ortamın üst kat göz ışığı yalnız Dusman ve Etkilesim katmanını aydınlatır (kat_sozlesme.md): kapının ve kilidin
    // GÖRÜNEN meshleri Etkilesim'e geçer, çarpışmaları kendi katmanında kalır.
    static void GozIsigiAlsin(GameObject kok)
    {
        foreach (Renderer r in kok.GetComponentsInChildren<Renderer>(true))
            if (r.GetComponent<Collider>() == null) r.gameObject.layer = Katman.Etkilesim;
    }

    // ================= Sahne parçaları =================

    const string GorevBas = "Hastanenin 2. katındaki son ilacı bul.\n";
    const string GorevDonusBas = "İlacı aldın! Süre bitmeden eve dön.\n";
    const string GorevKatli = GorevBas + "Ev Sokağı'ndan doğuya, Hastane Caddesi'nden kuzeye.";

    // İşaretin olduğu yere iki kanat; ilaca en yakın kapıya bir de kilit. Kanatlar Engel katmanındadır (mermi ve görüş keser)
    // ama NavMesh'e girmez: zombi kilitsiz kapıdan geçer. Kilitliyken geçişi kilidin NavMeshObstacle'ı kapatır.
    static void KapilariKur(Transform kok, Transform kirilabilirler, GameObject kilitPrefab, Vector3 ilac)
    {
        Transform kapilar = Bos("Kapilar", kok, Vector3.zero);
        List<Transform> isaretler = Isaretler("Isaret_KapiCift_");
        Transform kilitli = isaretler.OrderBy(t => Mathf.Abs(t.position.y - ilac.y) > 2.5f).ThenBy(t => (t.position - ilac).sqrMagnitude).First(); // önce aynı kat
        if (Mathf.Abs(kilitli.position.y - ilac.y) > 2.5f)
            Debug.LogWarning($"Oynanışı Kur: ilaca en yakın kapı ({kilitli.name}) ilaçla aynı katta değil.");
        foreach (Transform isaret in isaretler.Concat(Isaretler("Isaret_KapiDar_")))
        {
            bool dar = isaret.name.StartsWith("Isaret_KapiDar_");
            float yari = dar ? 0.8f : 1.2f;
            string kanatModeli = dar ? ModelKapiDar : ModelKapiCift;
            float yon = isaret.eulerAngles.y;
            // Kilit kapının +z yüzündedir: kilitli kapının +z'si ilacın TERSİNE, oyuncunun geldiği yana bakmalı.
            if (isaret == kilitli && Vector3.Dot(Quaternion.Euler(0, yon, 0) * Vector3.forward, ilac - isaret.position) > 0) yon += 180f;
            Transform kapi = Bos(isaret.name.Replace("Isaret_", ""), kapilar, isaret.position);
            kapi.rotation = Quaternion.Euler(0, yon, 0);
            Transform sol = KanatKur(kapi, kanatModeli, "_Sol", -yari), sag = KanatKur(kapi, kanatModeli, "_Sag", yari);
            KatmanVer(kapi.gameObject, Katman.Engel);
            GozIsigiAlsin(kapi.gameObject);
            NavMeshModifier haric = kapi.gameObject.AddComponent<NavMeshModifier>();
            haric.ignoreFromBuild = true;
            Kirilabilir kilit = null;
            if (isaret == kilitli)
            {
                GameObject k = Koy(kilitPrefab, kirilabilirler, kapi.TransformPoint(new Vector3(0, 1f, 0)), yon);
                k.name = "Kilit";
                GozIsigiAlsin(k);
                kilit = k.GetComponent<Kirilabilir>();
            }
            Ayarla(kapi.gameObject.AddComponent<KapiCift>(), ("sol", sol), ("sag", sag), ("kilit", kilit), ("yariGenislik", yari));
        }
    }

    // Kanat: pivot menteşede (x = ±1,2; dar kapıda ±0,8), açıklığın ortasına doğru uzanır.
    static Transform KanatKur(Transform kapi, string modelAdi, string yan, float x)
    {
        float orta = -x / 2f, en = Mathf.Abs(x) - 0.01f;
        Transform mentese = Bos("Mentese" + yan, kapi, kapi.TransformPoint(new Vector3(x, 0, 0)));
        GameObject model = ModelVarligi(modelAdi + yan);
        if (model != null) ModelMateryalleri(ModelTak(model, mentese));
        else
        {
            Transform g = Kutu("Gecici_Kanat", mentese, mentese.TransformPoint(new Vector3(orta, 1.1f, 0)), new Vector3(en, 2.18f, 0.06f),
                Malzeme("M_Gecici_KapiCift", new Color(0.55f, 0.62f, 0.6f)), 0, false).transform;
            g.localRotation = Quaternion.identity;
        }
        BoxCollider kutu = mentese.gameObject.AddComponent<BoxCollider>();
        kutu.center = new Vector3(orta, 1.1f, 0);
        kutu.size = new Vector3(en, 2.18f, 0.08f);
        return mentese;
    }

    // Yan yana iki zombi aynı kıyafeti giymesin: her zombiye, aynısını giyen en yakın zombinin en uzakta kaldığı kıyafet verilir.
    static int[] KiyafetSec(List<Vector3> yerler, int adet)
    {
        int[] secim = new int[yerler.Count];
        for (int i = 0; i < yerler.Count; i++)
        {
            float enIyi = -1;
            for (int d = 0; d < adet; d++)
            {
                int k = (i + d) % adet;
                float enYakin = float.MaxValue;
                for (int j = 0; j < i; j++)
                    if (secim[j] == k) enYakin = Mathf.Min(enYakin, (yerler[j] - yerler[i]).sqrMagnitude);
                if (enYakin <= enIyi) continue;
                enIyi = enYakin;
                secim[i] = k;
            }
        }
        return secim;
    }

    static Texture2D[] KiyafetDokulari(ZombiTipi tip = null)
    {
        string onek = tip != null && tip.harf == 'S' ? DokuZombi + "Eski_" : DokuZombi; // eski zombinin yüzeyi ayrı açılmış
        var liste = new List<Texture2D>();
        for (int i = 1; i <= 5; i++)
        {
            Texture2D d = Doku(onek + i);
            if (d != null) liste.Add(d);
        }
        return liste.ToArray();
    }

    // Kapının etkileşim alanı kanadı iki yandan sarar; ışın kanattan önce bu alana çarpar.
    static Kapi KapiKur(Transform kok, Transform kanat, Vector3 yer, float yon, float acikAci)
    {
        Transform kapi = Bos("Kapi_Ev", kok, yer);
        kapi.rotation = Quaternion.Euler(0, yon, 0);
        kapi.gameObject.layer = Katman.Etkilesim;
        BoxCollider alan = kapi.gameObject.AddComponent<BoxCollider>();
        alan.isTrigger = true;
        alan.center = new Vector3(0, 1.1f, 0);
        alan.size = new Vector3(1.4f, 2.2f, 1.2f);
        // Kapı aralığı dar (1,19 m; NavMesh 0,5 m yarıçapla pişer) ve açık kanat yanını oyar: pişmiş NavMesh eşikten geçmez.
        // Bu bağlantı verandayı odaya bağlar; yalnız kapı açıkken çalışır (Kapi açıp kapatır). Kanadın uzağında, aralığın batı yarısında durur.
        NavMeshLink gecit = kapi.gameObject.AddComponent<NavMeshLink>();
        gecit.startPoint = new Vector3(-0.25f, 0, 1.0f);
        gecit.endPoint = new Vector3(-0.25f, 0, -1.0f);
        gecit.width = 0.4f;
        gecit.bidirectional = true;
        gecit.activated = false;
        Kapi k = kapi.gameObject.AddComponent<Kapi>();
        Ayarla(k, ("kanat", kanat), ("acikAci", acikAci), ("gecit", gecit));
        return k;
    }

    // Girilen evler (dalga2_sozlesme.md, D): Sehir altındaki her ST_Ev_Girilir_N'in kapısı ve mermisi. Bandaj ve zombi
    // işaretleri geri döner (bandajı BandajlariKoy, zombiyi ortak liste koyar). Model yoksa hiçbir şey olmaz.
    // Kapı kanadı ST_Kapi_EvGirilir: pivot menteşede, menteşe hangi yandaysa kanat açıklığa oturur; dış yüzü +z, içeri açılır.
    static List<Transform> GirilenEvleriKur(Transform kok, GameObject mermiKutusu)
    {
        var isaretler = new List<Transform>();
        List<Transform> evler = Isaretler(ModelEvGirilir + "_").Where(t => Bul(t, "Isaret_EvKapi") != null && !Isaretler(ModelEvGirilir + "_").Any(u => u != t && t.IsChildOf(u))).ToList();
        if (evler.Count == 0) return isaretler;
        Transform ust = Bos("Girilen_Evler", kok, Vector3.zero);
        foreach (Transform ev in evler)
        {
            Transform kapi = Bul(ev, "Isaret_EvKapi");
            Transform kanat = Bos("Kanat_" + ev.name, ust, kapi.position);
            kanat.rotation = Quaternion.Euler(0, kapi.eulerAngles.y, 0);
            GameObject model = ModelVarligi("ST_Kapi_EvGirilir");
            if (model != null)
            {
                Transform m = ModelTak(model, kanat);
                ModelMateryalleri(m);
                // Kapı evle aynı renkte (A, B, C) olsun: evin kendi "_Detay" materyali
                Material detay = ev.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).FirstOrDefault(x => x != null && x.name.StartsWith("M_EvKapali_") && x.name.EndsWith("_Detay"));
                if (detay != null) foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) r.sharedMaterial = detay;
            }
            else Kutu("Gecici_Kanat", kanat, kanat.TransformPoint(new Vector3(0.6f, 1.1f, 0)), new Vector3(1.18f, 2.18f, 0.06f),
                Malzeme("M_Gecici_KapiCift", new Color(0.55f, 0.62f, 0.6f)), 0, false).transform.localRotation = Quaternion.identity;
            Bounds sinir = YerelSinir(kanat);
            BoxCollider kutu = kanat.gameObject.AddComponent<BoxCollider>();
            kutu.center = sinir.center;
            kutu.size = new Vector3(sinir.size.x, sinir.size.y, 0.08f);
            kanat.position = kapi.TransformPoint(new Vector3(-sinir.center.x, 0, 0)); // kanat açıklığı ortalar
            KatmanVer(kanat.gameObject, Katman.Engel);
            GozIsigiAlsin(kanat.gameObject);
            Kapi k = KapiKur(ust, kanat, kapi.position, kapi.eulerAngles.y, sinir.center.x > 0 ? 90f : -90f);
            k.name = "Kapi_" + ev.name;
            Ayarla(k, ("eskiKapi", true), ("aralikAci", FikirAyarlariHazirla().evKapiAraligi));

            Transform mermi = Bul(ev, "Isaret_Ganimet_2");
            if (mermi != null)
            {
                // Eşyanın üstünde durur, E ile alınır: alanı küçük ki duvarın dışından ya da yanından geçerken alınmasın.
                GameObject kutuObje = Koy(mermiKutusu, ust, mermi.position, 30f);
                kutuObje.name = "Mermi_" + ev.name;
                kutuObje.GetComponent<BoxCollider>().size = new Vector3(0.5f, 0.5f, 0.5f);
                kutuObje.GetComponent<BoxCollider>().center = new Vector3(0, 0.2f, 0);
            }
            isaretler.AddRange(ev.GetComponentsInChildren<Transform>().Where(t => t.name == "Isaret_Ganimet_1" || t.name.StartsWith("Isaret_Zombi_")));
        }
        return isaretler;
    }

    // Sandalyede oturan zombi ve dönüşte yakalayan (kapalı) zombi. Sandalye hastane modelinin içindedir.
    // Model yoksa yerine kutu konur; işaret yoksa hiçbir şey konmaz.
    static void IzleyenKur(Transform kok, GameObject zombiPrefab, Vector3 cikis)
    {
        Transform isaret = Isaret("Isaret_IzleyenZombi");
        if (isaret == null) { Debug.LogWarning("Oynanışı Kur: Isaret_IzleyenZombi yok; izleyen zombi konmadı."); return; }
        Transform o = Bos("Izleyen_Zombi", kok, isaret.position);
        o.rotation = Quaternion.Euler(0, isaret.eulerAngles.y, 0);
        Transform govde = Bos("Govde", o, o.position);
        Transform kafa = DuranModel("ST_Zombi_Oturan", "Otur", "Irkil", govde, new Vector3(0, 0.65f, 0), new Vector3(0.45f, 1.3f, 0.45f), out KlipOynatici klip);
        BoxCollider kutu = o.gameObject.AddComponent<BoxCollider>();
        kutu.center = new Vector3(0, 0.68f, 0.08f);
        kutu.size = new Vector3(0.5f, 1.3f, 0.55f);

        GameObject y = Koy(zombiPrefab, kok, new Vector3(0, -50, 0), 0);
        y.name = "Zombi_Donus_Yakalayan";
        Ayarla(y.GetComponent<ZombiKiyafet>(), ("kiyafet", 0)); // T_Zombi_1: oturanla aynı pijama
        y.SetActive(false);
        Ayarla(o.gameObject.AddComponent<IzleyenZombi>(), ("govde", govde.gameObject), ("kafa", kafa), ("klip", klip), ("yakalayan", y.GetComponent<Zombi>()), ("cikis", cikis));
        KatmanVer(o.gameObject, Katman.Dusman);
    }

    // Hasta modelinin pivotu döşeğin üst yüzündedir. İşaret yatağın tabanındaysa (kat döşemesi yerelde 0,1 ve 4,1 m) döşeğe çıkarılır.
    static void HastalariKur(Transform kok)
    {
        List<Transform> isaretler = Isaretler("Isaret_Hasta_");
        if (isaretler.Count == 0) { Debug.LogWarning("Oynanışı Kur: Isaret_Hasta_1.. yok; hasta konmadı."); return; }
        Transform ust = Bos("Hastalar", kok, Vector3.zero);
        for (int i = 0; i < isaretler.Count; i++)
        {
            Transform o = Bos("Hasta_" + (i + 1), ust, isaretler[i].position + Vector3.up * (Mathf.Repeat(isaretler[i].position.y, 4f) < 0.4f ? 0.66f : 0f));
            o.rotation = Quaternion.Euler(0, isaretler[i].eulerAngles.y, 0);
            DuranModel("ST_Hasta_" + (i % 3 + 1), "Nefes", "Kipirda", o, new Vector3(0, 0.12f, 0), new Vector3(0.5f, 0.24f, 1.7f), out KlipOynatici klip);
            GozIsigiAlsin(o.gameObject);
            // Mermi içinden geçmesin; can yoktur, kan ve vuruş işareti çıkmaz.
            BoxCollider kutu = o.gameObject.AddComponent<BoxCollider>();
            kutu.center = new Vector3(0, 0.12f, 0);
            kutu.size = new Vector3(0.5f, 0.24f, 1.7f);
            o.gameObject.layer = Katman.Engel;
            o.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            AudioSource ses = o.gameObject.AddComponent<AudioSource>();
            ses.playOnAwake = false;
            ses.spatialBlend = 1;
            ses.rolloffMode = AudioRolloffMode.Linear;
            ses.maxDistance = 9f;
            Ayarla(o.gameObject.AddComponent<Hasta>(), ("klip", klip), ("ses", ses), ("sira", i));
        }
    }

    // ================= Hastanede yol (efe_notlari_sozlesme.md, C) =================

    // Merdiven kapılarını pusulaya yazar ve kapıların yanına ışıyan ok koyar: 2 zemin, 3 ve 4 birinci kat (varış, çıkış), 5 ikinci kat.
    static void HastaneYoluKur(Transform kok, Transform hastane, Pusula pusula)
    {
        Transform[] kapilar = new[] { 2, 3, 4, 5 }.Select(i => Isaret("Isaret_KapiCift_" + i)).ToArray();
        if (kapilar.Any(k => k == null)) { Debug.LogWarning("Oynanışı Kur: merdiven kapılarının işareti eksik; hastane yolu kurulmadı."); return; }
        Transform ust = Bos("Merdiven_Oklari", kok, Vector3.zero);
        KonumlariYaz(pusula, "merdivenKapilari", kapilar.Select(k => k.position));
        Ayarla(pusula, ("merdivenKose1", hastane.TransformPoint(new Vector3(-3.5f, 0, -10.7f))), ("merdivenKose2", hastane.TransformPoint(new Vector3(3.5f, 0, 0.2f))), ("oklar", ust.gameObject));
        Vector3 bosluk = hastane.TransformPoint(new Vector3(0, 0, -5f));
        Mesh mesh = OkMeshi();
        Material malzeme = OkMalzemesi();
        for (int i = 0; i < kapilar.Length; i++)
        {
            bool yukari = i == 0 || i == 2;
            Vector3 disari = kapilar[i].forward;
            if (Vector3.Dot(disari, kapilar[i].position - bosluk) < 0) disari = -disari; // merdivenin tersi: koridor
            Vector3 yan = Vector3.Cross(Vector3.up, disari);
            foreach (int taraf in new[] { -1, 1 })
            {
                Vector3 bas = kapilar[i].position + yan * (taraf * 1.6f) + Vector3.up * 1.75f + disari * 1.2f;
                // Zeminde sağda "2. KAT" tabelası var; 1. katta iki kapının arası dar, oklar dışta kalır.
                float yerelX = hastane.InverseTransformPoint(bas).x, kapiX = hastane.InverseTransformPoint(kapilar[i].position).x;
                if (i == 0 ? yerelX < 0 : i < 3 && Mathf.Abs(yerelX) < Mathf.Abs(kapiX)) continue;
                if (!Physics.Raycast(bas, -disari, out RaycastHit duvar, 1.8f, Katman.GorusKesen, QueryTriggerInteraction.Ignore)) { Debug.Log($"[Yol] {kapilar[i].name} {taraf}: duvar yok"); continue; }
                Transform ok = new GameObject($"Ok_{i + 2}_{(yukari ? "Yukari" : "Asagi")}", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                ok.SetParent(ust, false);
                ok.SetPositionAndRotation(duvar.point, Quaternion.LookRotation(disari));
                ok.localScale = new Vector3(1, yukari ? 1 : -1, 1);
                ok.GetComponent<MeshFilter>().sharedMesh = mesh;
                ok.GetComponent<MeshRenderer>().sharedMaterial = malzeme;
                ok.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                Debug.Log($"[Yol] {ok.name} {duvar.point:F2}, duvar {duvar.collider.name}, {duvar.distance:0.00} m");
            }
        }
    }

    // Duvardan taşan üçgen kutu: iki yüzü 45 derece döner, koridorun iki ucundan da okunur.
    static Mesh OkMeshi()
    {
        const string yol = PrefabKlasoru + "/ST_Merdiven_Ok.asset";
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(yol);
        if (m != null) return m;
        const float g = 0.26f, d = 0.26f, h = 0.2f; // yarı genişlik, derinlik, yarı boy
        Vector3 solAlt = new Vector3(-g, -h, 0), solUst = new Vector3(-g, h, 0), onAlt = new Vector3(0, -h, d), onUst = new Vector3(0, h, d), sagAlt = new Vector3(g, -h, 0), sagUst = new Vector3(g, h, 0);
        m = new Mesh { name = "ST_Merdiven_Ok" };
        m.vertices = new[] { solAlt, solUst, onUst, onAlt, onAlt, onUst, sagUst, sagAlt, solAlt, onAlt, sagAlt, solUst, onUst, sagUst };
        Vector2 a = Vector2.zero, b = Vector2.up, c = Vector2.one, e = Vector2.right, bos = new Vector2(0.02f, 0.02f);
        m.uv = new[] { a, b, c, e, a, b, c, e, bos, bos, bos, bos, bos, bos };
        m.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6, 8, 10, 9, 11, 12, 13 };
        m.RecalculateNormals();
        m.RecalculateBounds();
        AssetDatabase.CreateAsset(m, yol);
        return m;
    }

    // Işıksız malzeme: karanlık katta da aynı parlaklıkta görünür, sahneye ışık eklemez.
    static Material OkMalzemesi()
    {
        Material m = Malzeme("M_Merdiven_Ok", Color.white, default, true);
        const string yol = PrefabKlasoru + "/Malzeme/T_Merdiven_Ok.asset";
        Texture2D doku = AssetDatabase.LoadAssetAtPath<Texture2D>(yol);
        if (doku == null)
        {
            const int n = 32;
            doku = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            Color zemin = new Color(0.05f, 0.04f, 0.035f), cerceve = new Color(0.4f, 0.17f, 0.05f), kor = new Color(1f, 0.36f, 0.04f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float orta = Mathf.Abs(x - 15.5f);
                    bool uc = y >= 15 && y <= 26 && orta <= 27 - y, govde = y >= 5 && y < 15 && orta <= 3.5f;
                    doku.SetPixel(x, y, uc || govde ? kor : x == 1 || y == 1 || x == n - 2 || y == n - 2 ? cerceve : zemin);
                }
            doku.Apply();
            AssetDatabase.CreateAsset(doku, yol);
        }
        m.SetTexture("_BaseMap", doku);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ================= Final sahnesi (final_sozlesme.md) =================

    static readonly Vector3 SuruYeri = new Vector3(0, 0, -600); // şehrin çok dışında: şehir hem görünmez hem çizilmez
    const float GozOtururken = 1.15f, GozAyakta = 1.58f;

    // Anne yatağında (ST_Anne; gelmediyse ST_Hasta_1), kamera sandalyede; sürü ve koştuğu yol kapalı bir nesnede.
    static void FinalKur(Transform kok, FinalSahnesi final)
    {
        Transform ust = Bos("Final", kok, Vector3.zero);
        Transform sandalye = SahneEsyasi("Ev_Sandalye"), yatak = SahneEsyasi("Ev_Yatak_Anne");
        Vector3 s = sandalye != null ? sandalye.position : new Vector3(-61.15f, 0.12f, -53.7f);
        Vector3 y = yatak != null ? yatak.position : new Vector3(-62.2f, 0.12f, -54.31f);
        float dosek = y.y + 0.52f; // ST_Yatak'ın çarşaf üstü (karakter sohbetinin ölçüsü)

        string model = ModelVarligi("ST_Anne") != null ? "ST_Anne" : "ST_Hasta_1";
        Transform anne = Bos("Anne", ust, new Vector3(y.x, dosek, y.z));
        anne.rotation = Quaternion.Euler(0, yatak != null ? yatak.eulerAngles.y : 0, 0);
        Transform bas = DuranModel(model, "Nefes", "Kipirda", anne, new Vector3(0, 0.12f, 0), new Vector3(0.5f, 0.24f, 1.7f), out _);
        foreach (Animator a in anne.GetComponentsInChildren<Animator>()) a.cullingMode = AnimatorCullingMode.AlwaysAnimate; // kamera telsize dönünce duruşu bozulmasın

        Vector3 yan = s - y;
        yan = new Vector3(yan.x, 0, 0).normalized; // yataktan sandalyeye
        Ayarla(final, ("anne", anne.gameObject), ("anneBasi", bas), ("bakisYeri", new Vector3(y.x, dosek + 0.2f, y.z - 0.7f)),
            ("oturan", s + Vector3.up * GozOtururken), ("ayakta", s + yan * 0.55f + Vector3.forward * 0.75f + Vector3.up * GozAyakta), ("suru", SuruKur(ust)), ("telsizEsyasi", TelsizKoy(anne, SahneEsyasi("Ev_Komodin"), s)));
        Debug.Log($"[Final] {model}, döşek y {dosek:0.00}, sandalye {s:F2}, yatak {y:F2}, baş {(bas != null ? bas.position.ToString("F2") : "yok")}");
    }

    // Annenin telsizi: komodinin sandalyeye en yakın boş yerinde. ST_Telsiz modeli gelirse o, yoksa küçük parçalardan.
    static Transform TelsizKoy(Transform ust, Transform komodin, Vector3 sandalye)
    {
        if (komodin == null) return null;
        // Üstündeki lambaya ve ilaçlara değmesin: yalnız düz ve boş yer sayılır.
        var gecici = new List<MeshCollider>();
        foreach (MeshFilter mf in komodin.GetComponentsInChildren<MeshFilter>())
        {
            MeshCollider c = mf.gameObject.AddComponent<MeshCollider>();
            c.sharedMesh = mf.sharedMesh;
            gecici.Add(c);
        }
        Physics.SyncTransforms();
        Vector3? yer = null;
        for (int x = -7; x <= 7; x++)
            for (int z = -7; z <= 7; z++)
            {
                Vector3 p = komodin.position + new Vector3(x * 0.03f, 1.6f, z * 0.03f);
                float enAlt = 99f, enUst = -99f;
                for (int a = -2; a <= 2; a++)
                    for (int b = -2; b <= 2; b++)
                    {
                        float y = -9f;
                        foreach (MeshCollider c in gecici)
                            if (c.Raycast(new Ray(p + new Vector3(a * 0.025f, 0, b * 0.025f), Vector3.down), out RaycastHit h, 1.5f)) y = Mathf.Max(y, h.point.y);
                        enAlt = Mathf.Min(enAlt, y);
                        enUst = Mathf.Max(enUst, y);
                    }
                if (enUst - enAlt > 0.004f || enAlt < komodin.position.y + 0.3f) continue;
                p.y = enUst;
                if (yer == null || Vector3.Distance(p, sandalye) < Vector3.Distance(yer.Value, sandalye)) yer = p;
            }
        foreach (MeshCollider c in gecici) Object.DestroyImmediate(c);
        if (yer == null) { Debug.LogWarning("[Final] komodinde telsize boş yer yok"); return null; }

        Transform t = Bos("Telsiz", ust, yer.Value);
        t.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(sandalye - yer.Value, Vector3.up)) * Quaternion.Euler(0, 12f, 0); // yüzü sandalyeye
        GameObject model = ModelVarligi("ST_Telsiz");
        if (model != null) ModelMateryalleri(ModelTak(model, t));
        else
        {
            Material govde = Malzeme("M_Telsiz_Govde", new Color(0.16f, 0.18f, 0.13f)), siyah = Malzeme("M_Telsiz_Siyah", new Color(0.05f, 0.05f, 0.05f));
            Material isik = Malzeme("M_Telsiz_Isik", new Color(1f, 0.25f, 0.1f), new Color(3f, 0.5f, 0.15f));
            void Parca(string ad, Vector3 p, Vector3 b, Material m) => Kutu(ad, t, t.TransformPoint(p), b, m, 0, false).transform.localRotation = Quaternion.identity;
            Parca("Govde", new Vector3(0, 0.075f, 0), new Vector3(0.066f, 0.15f, 0.036f), govde);
            Parca("Anten", new Vector3(0.022f, 0.205f, 0), new Vector3(0.011f, 0.11f, 0.011f), siyah);
            Parca("Dugme", new Vector3(-0.016f, 0.157f, 0), new Vector3(0.016f, 0.014f, 0.016f), siyah);
            for (int i = 0; i < 4; i++) Parca("Izgara", new Vector3(0, 0.028f + i * 0.012f, 0.018f), new Vector3(0.044f, 0.005f, 0.003f), siyah);
            Parca("Ekran", new Vector3(0, 0.098f, 0.018f), new Vector3(0.044f, 0.024f, 0.003f), siyah);
            Parca("Isik", new Vector3(-0.02f, 0.13f, 0.018f), new Vector3(0.009f, 0.009f, 0.005f), isik);
        }
        return t;
    }

    static Vector3 SokakYeri(Vector3 p)
        => Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit c, 4f, Katman.GorusKesen, QueryTriggerInteraction.Ignore) ? c.point : p;

    static Transform SahneEsyasi(string ad)
    {
        GameObject sehir = GameObject.Find("/Sehir");
        return sehir != null ? Bul(sehir.transform, ad) : null;
    }

    // Sürü ay ışığını arkasına alır. Yerel +z: sürünün geldiği yön.
    static Suru SuruKur(Transform ust)
    {
        Transform o = Bos("Suru", ust, SuruYeri);
        Light ay = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (ay != null) o.rotation = Quaternion.Euler(0, ay.transform.eulerAngles.y + 180f, 0);
        Suru suru = o.gameObject.AddComponent<Suru>();

        var tipler = new List<Suru.Tip>();
        foreach (string ad in new[] { ModelZombi }.Concat(ZombiTipleri.Select(t => ModelZombi + "_" + t.ad)))
        {
            GameObject model = ModelVarligi(ad);
            List<AnimationClip> klipler = AssetDatabase.LoadAllAssetsAtPath($"{ModelKlasoru}/{ad}.fbx").OfType<AnimationClip>().ToList();
            if (model == null || klipler.All(k => k.name != "Yurume")) continue;
            Transform ornek = ModelTak(model, Bos("Gecici_Ornek", ust, Vector3.zero));
            ModelMateryalleri(ornek);
            tipler.Add(SuruPisir.Pisir(ornek.gameObject, klipler, tipler.Count % 2 == 0, KiyafetDokulari(ZombiTipleri.FirstOrDefault(t => ModelZombi + "_" + t.ad == ad))));
            Object.DestroyImmediate(ornek.parent.gameObject);
        }
        suru.tipler = tipler.ToArray();

        // Boş arazi ve şehirden gelen yol. Kenarı sisin arkasında kalır.
        Transform zemin = Bos("Zemin", o, o.position);
        Transform karo = SahneEsyasi("Karo_0_0");
        for (int x = -4; karo != null && x <= 4; x++)
            for (int z = -1; z <= 4; z++)
            {
                Transform k = new GameObject($"Karo_{x}_{z}", typeof(MeshFilter), typeof(MeshRenderer)).transform;
                k.SetParent(zemin, false);
                k.localPosition = new Vector3(x * 20, 0, z * 20);
                k.GetComponent<MeshFilter>().sharedMesh = karo.GetComponent<MeshFilter>().sharedMesh;
                k.GetComponent<MeshRenderer>().sharedMaterial = karo.GetComponent<MeshRenderer>().sharedMaterial;
            }
        for (int i = -1; i < 18; i++) Dekor("ST_Yol_Duz", zemin, new Vector3(0, 0, i * 4f), 0);
        foreach (Vector2 a in new[] { new Vector2(-9.5f, 20), new Vector2(11f, 28), new Vector2(-15f, 36), new Vector2(17f, 17), new Vector2(7.5f, 45) })
            Dekor("ST_KuruAgac", zemin, new Vector3(a.x, 0, a.y), a.y * 37f);
        foreach (Renderer r in zemin.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        o.gameObject.SetActive(false);
        return suru;
    }

    static void Dekor(string ad, Transform ust, Vector3 yer, float yon)
    {
        GameObject model = ModelVarligi(ad);
        if (model == null) return;
        Transform yuva = Bos(ad, ust, Vector3.zero);
        yuva.localPosition = yer;
        yuva.localRotation = Quaternion.Euler(0, yon, 0);
        ModelMateryalleri(ModelTak(model, yuva));
    }

    // Modeli yuvaya takar, iki klibini KlipOynatici'ye verir; baş kemiğini döner. Model yoksa verilen kutu konur (kafa: null).
    static Transform DuranModel(string ad, string dongu, string ara, Transform yuva, Vector3 kutuYeri, Vector3 kutuBoyu, out KlipOynatici klip)
    {
        klip = yuva.gameObject.AddComponent<KlipOynatici>();
        GameObject model = ModelVarligi(ad);
        if (model == null)
        {
            Debug.LogWarning($"Oynanışı Kur: {ad} modeli yok; yerine kutu kondu.");
            Kutu("Gecici_" + ad, yuva, yuva.TransformPoint(kutuYeri), kutuBoyu, Malzeme("M_Gecici_Duran", new Color(0.5f, 0.45f, 0.42f)), 0, false).transform.localRotation = Quaternion.identity;
            return null;
        }
        Transform m = ModelTak(model, yuva);
        ModelMateryalleri(m);
        Animator a = m.GetComponentInChildren<Animator>();
        if (a != null) a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        KlipleriBagla(klip, a, ad, dongu, ara);
        return Bul(m, "K_Kafa");
    }

    static bool KlipVar(string model) => AssetDatabase.LoadAllAssetsAtPath($"{ModelKlasoru}/{model}.fbx").OfType<AnimationClip>().Any(k => !k.name.StartsWith("__"));

    static void KlipleriBagla(KlipOynatici klip, Animator a, string model, string dongu, string ara)
    {
        List<AnimationClip> klipler = AssetDatabase.LoadAllAssetsAtPath($"{ModelKlasoru}/{model}.fbx").OfType<AnimationClip>().Where(k => !k.name.StartsWith("__")).OrderBy(k => k.name).ToList();
        Ayarla(klip, ("animator", a), ("dongu", klipler.FirstOrDefault(k => k.name == dongu)), ("ara", klipler.FirstOrDefault(k => k.name == ara)));
        DiziYaz(klip, "klipler", klipler.Cast<Object>().ToList());
    }

    static void KazanmaAlaniKur(Transform kok, Transform ev)
    {
        // Gerçek evde sözleşmedeki oda kutusu (kapı eşiğinin 0,45 m içinden başlar), geçici evde evin tamamı.
        Vector3 merkez = ev != null ? ev.TransformPoint(EvKazanmaMerkezi) : new Vector3(-60, 1.5f, -51);
        Transform alan = Bos("Kazanma_Alani", kok, merkez);
        if (ev != null) alan.rotation = ev.rotation;
        alan.gameObject.layer = 2; // Ignore Raycast: nişan ve görüş ışınları geçsin
        BoxCollider kutu = alan.gameObject.AddComponent<BoxCollider>();
        kutu.isTrigger = true;
        kutu.size = ev != null ? EvKazanmaBoyutu : new Vector3(9.4f, 3f, 9.4f);
        alan.gameObject.AddComponent<KazanmaAlani>();
    }

    // ST_IlacDolabi: cam kapısı açık; MeshCollider (kutu olsaydı içindeki ilaca giden ışını keserdi).
    static void DolapKoy(Transform ust, string ad, Vector3 yer, float yon)
    {
        GameObject model = ModelVarligi(ModelIlacDolabi);
        if (model == null) return;
        Transform yuva = Bos(ad, ust, yer);
        yuva.rotation = Quaternion.Euler(0, yon, 0);
        Transform d = ModelTak(model, yuva);
        foreach (MeshFilter mf in d.GetComponentsInChildren<MeshFilter>())
            mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        KatmanVer(yuva.gameObject, Katman.Engel);
        GameObjectUtility.SetStaticEditorFlags(yuva.gameObject, StaticEditorFlags.BatchingStatic);
    }

    static void NavMeshPisir(Transform kok)
    {
        NavMeshSurface yuzey = kok.gameObject.AddComponent<NavMeshSurface>();
        yuzey.collectObjects = CollectObjects.All;
        yuzey.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        yuzey.layerMask = LayerMask.GetMask("Default", "Zemin", "Engel");
        yuzey.BuildNavMesh();
        if (yuzey.navMeshData == null)
        {
            Debug.LogError("Oynanışı Kur: NavMesh pişirilemedi (zemin bulunamadı).");
            return;
        }
        AssetDatabase.DeleteAsset(NavMeshYolu);
        AssetDatabase.CreateAsset(yuzey.navMeshData, NavMeshYolu);
        EditorUtility.SetDirty(yuzey);
    }

    // ================= Geçici dünya (modeller gelene kadar) =================

    static bool ZeminVar()
    {
        // Başlangıçta, yolda ve hastane önünde aşağı ışın: zemin çarpışması var mı?
        Vector3[] noktalar = { new Vector3(-60, 1.5f, -52), new Vector3(-40, 1.5f, -40), new Vector3(45, 1.5f, 40) };
        foreach (Vector3 n in noktalar)
            if (!Physics.Raycast(n, Vector3.down, 3f, Katman.GorusKesen, QueryTriggerInteraction.Ignore)) return false;
        return true;
    }

    static void GeciciZemin(Transform ust)
    {
        Kutu("Zemin", ust, new Vector3(0, -0.1f, 0), new Vector3(170, 0.2f, 170), Malzeme("M_Gecici_Zemin", new Color(0.2f, 0.2f, 0.21f)), Katman.Zemin);
    }

    static void GeciciEv(Transform ust)
    {
        Transform ev = Bos("Ev", ust, Vector3.zero);
        Material duvar = Malzeme("M_Gecici_Ev", new Color(0.55f, 0.5f, 0.44f));
        Material zemin = Malzeme("M_Gecici_Ev_Zemin", new Color(0.35f, 0.26f, 0.18f));
        float x0 = -65, x1 = -55, z0 = -56, z1 = -46, h = 3f, t = 0.2f;

        Kutu("Zemin", ev, new Vector3(-60, 0.025f, -51), new Vector3(10, 0.05f, 10), zemin, Katman.Zemin);
        DuvarX(ev, "Duvar_On", z1 - t / 2, x0, x1, t, h, duvar, (-60f, 1.2f, 2.2f));
        DuvarX(ev, "Duvar_Arka", z0 + t / 2, x0, x1, t, h, duvar);
        DuvarZ(ev, "Duvar_Bati", x0 + t / 2, z0, z1, t, h, duvar);
        DuvarZ(ev, "Duvar_Dogu", x1 - t / 2, z0, z1, t, h, duvar);
        Kutu("Cati", ev, new Vector3(-60, h + 0.1f, -51), new Vector3(10.4f, 0.2f, 10.4f), duvar, Katman.Engel);

        // İki yatak ve bir sandalye (annenin yatağı ve Veronica'nınki)
        Material yatak = Malzeme("M_Gecici_Yatak", new Color(0.45f, 0.42f, 0.5f));
        Kutu("Yatak_Anne", ev, new Vector3(-63.5f, 0.3f, -53.5f), new Vector3(1.1f, 0.6f, 2.1f), yatak, Katman.Engel);
        Kutu("Yatak_Veronica", ev, new Vector3(-56.5f, 0.3f, -53.5f), new Vector3(1f, 0.6f, 2f), yatak, Katman.Engel);
        Kutu("Sandalye", ev, new Vector3(-62f, 0.25f, -52f), new Vector3(0.45f, 0.5f, 0.45f), zemin, Katman.Engel);

        // Kapı kanadı: pivot menteşede (kapı boşluğunun batı kenarı)
        Transform kanat = Bos("Kapi_Kanadi", ev, new Vector3(-60.6f, 0, z1 - t / 2));
        Kutu("Kanat", kanat, kanat.position + new Vector3(0.6f, 1.1f, 0), new Vector3(1.18f, 2.18f, 0.06f), Malzeme("M_Gecici_Kapi", new Color(0.35f, 0.22f, 0.12f)), Katman.Engel);

        // İçerisi sıcak ve güvenli: tek kısa menzilli sarı ışık (gölgesiz, Web bütçesi)
        Isik("Isik_Oda", ev, new Vector3(-60, 2.6f, -51.5f), new Color(1f, 0.72f, 0.42f), 2.5f, 8f);
    }

    static void GeciciHastane(Transform ust)
    {
        Transform h = Bos("Hastane", ust, Vector3.zero);
        Material duvar = Malzeme("M_Gecici_Hastane", new Color(0.62f, 0.64f, 0.6f));
        Material zemin = Malzeme("M_Gecici_Hastane_Zemin", new Color(0.4f, 0.43f, 0.4f));
        const float x0 = 27, x1 = 63, z0 = 47, z1 = 69, y = 3.2f, t = 0.25f;

        Kutu("Zemin", h, new Vector3(45, 0.025f, 58), new Vector3(36, 0.05f, 22), zemin, Katman.Zemin);
        Kutu("Cati", h, new Vector3(45, y + 0.125f, 58), new Vector3(36, 0.25f, 22), duvar, Katman.Engel);

        // Dış duvarlar; ana kapı 2,4 m geniş (üçüncü şahıs kamera sığsın)
        DuvarX(h, "Dis_Guney", z0 + t / 2, x0, x1, t, y, duvar, (45f, 2.4f, 2.6f));
        DuvarX(h, "Dis_Kuzey", z1 - t / 2, x0, x1, t, y, duvar);
        DuvarZ(h, "Dis_Bati", x0 + t / 2, z0, z1, t, y, duvar);
        DuvarZ(h, "Dis_Dogu", x1 - t / 2, z0, z1, t, y, duvar);

        // Lobi ile 2,4 m'lik koridor arası; koridordan üç oda ve ilaç deposu
        DuvarX(h, "Lobi_Koridor", 57.125f, x0 + t, x1 - t, t, y, duvar, (45f, 2.4f, 2.6f));
        DuvarX(h, "Koridor_Odalar", 59.775f, x0 + t, x1 - t, t, y, duvar,
            (31.5f, 1.2f, 2.2f), (40.5f, 1.2f, 2.2f), (49.5f, 1.2f, 2.2f), (58.5f, 2.4f, 2.6f));
        foreach (float x in new[] { 36f, 45f, 54f })
            DuvarZ(h, "Oda_Arasi_" + x, x, 59.9f, z1 - t, t, y, duvar);

        // Lobide kayıt masası ve sedyeler: siper
        Material esya = Malzeme("M_Gecici_Esya", new Color(0.38f, 0.36f, 0.33f));
        Kutu("Kayit_Masasi", h, new Vector3(45, 0.55f, 51.5f), new Vector3(4f, 1.1f, 0.9f), esya, Katman.Engel);
        Kutu("Sedye_1", h, new Vector3(33, 0.45f, 50), new Vector3(0.8f, 0.9f, 2f), esya, Katman.Engel);
        Kutu("Sedye_2", h, new Vector3(57, 0.45f, 53), new Vector3(2f, 0.9f, 0.8f), esya, Katman.Engel);
        Kutu("Ilac_Dolabi", h, new Vector3(59.5f, 0.55f, 68.4f), new Vector3(2.5f, 1.1f, 0.5f), esya, Katman.Engel);

        // Floresan: soğuk, kısa menzilli, gölgesiz
        Color floresan = new Color(0.75f, 0.9f, 0.85f);
        Isik("Isik_Lobi", h, new Vector3(45, 2.9f, 52), floresan, 1.6f, 11f);
        Isik("Isik_Koridor", h, new Vector3(40, 2.9f, 58.4f), floresan, 1.2f, 9f);
        Isik("Isik_Depo", h, new Vector3(58.5f, 2.9f, 64), floresan, 1.4f, 8f);
    }

    // z sabit, x0..x1 boyunca duvar. kapilar: (merkez x, genişlik, yükseklik)
    static void DuvarX(Transform ust, string ad, float z, float x0, float x1, float t, float h, Material m, params (float merkez, float genislik, float yukseklik)[] kapilar)
    {
        float bas = x0;
        int i = 0;
        foreach (var k in kapilar)
        {
            float a = k.merkez - k.genislik / 2, b = k.merkez + k.genislik / 2;
            Kutu($"{ad}_{i++}", ust, new Vector3((bas + a) / 2, h / 2, z), new Vector3(a - bas, h, t), m, Katman.Engel);
            Kutu($"{ad}_Ust_{i}", ust, new Vector3(k.merkez, (k.yukseklik + h) / 2, z), new Vector3(k.genislik, h - k.yukseklik, t), m, Katman.Engel);
            bas = b;
        }
        Kutu($"{ad}_{i}", ust, new Vector3((bas + x1) / 2, h / 2, z), new Vector3(x1 - bas, h, t), m, Katman.Engel);
    }

    // x sabit, z0..z1 boyunca kapısız duvar
    static void DuvarZ(Transform ust, string ad, float x, float z0, float z1, float t, float h, Material m)
    {
        Kutu(ad, ust, new Vector3(x, h / 2, (z0 + z1) / 2), new Vector3(t, h, z1 - z0), m, Katman.Engel);
    }

    // ================= Prefablar =================

    // guncel: var olan prefab bugünkü yapıda mı (ör. yeni bir bileşen taşıyor mu); değilse yeniden kurulur.
    static GameObject Prefab(string ad, string[] gercekModeller, System.Func<GameObject> kur, System.Func<GameObject, bool> guncel = null)
    {
        string yol = $"{PrefabKlasoru}/{ad}.prefab";
        GameObject var = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
        bool yenile = var == null || (guncel != null && !guncel(var));
        if (!yenile && gercekModeller != null)
            foreach (string model in gercekModeller)
                if (ModelVarligi(model) != null && Bul(var.transform, "Gecici_" + model) != null) yenile = true;
        if (!yenile) return var;

        GameObject obje = kur();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(obje, yol);
        Object.DestroyImmediate(obje);
        return prefab;
    }

    static GameObject OyuncuKur()
    {
        GameObject o = new GameObject("Oyuncu");
        o.tag = "Player";
        CharacterController cc = o.AddComponent<CharacterController>();
        cc.height = 1.7f;
        cc.radius = 0.3f;
        cc.center = new Vector3(0, 0.85f, 0);
        cc.stepOffset = 0.35f;
        cc.slopeLimit = 50f;
        cc.skinWidth = 0.03f;
        cc.excludeLayers = 1 << Katman.Mermi; // zombi kırıkları ve mermiler oyuncuyu itmez

        Transform kafa = Bos("Kafa", o.transform, new Vector3(0, 1.58f, 0));
        // Tabanca birinci şahısta kolların yuvasında durur; üçüncü şahısta SilahYeri'ne (gövdenin eli) geçer.
        Transform silahYeri = Bos("SilahYeri", kafa, kafa.position + new Vector3(0.23f, -0.06f, 0.62f));
        FPKollar kollar = FPKollarKur(kafa, out Transform yuva);
        Transform namlu = TabancaKur(yuva);
        Transform tabancaKoku = yuva.GetChild(yuva.childCount - 1);

        Light isik = new GameObject("Namlu_Isigi").AddComponent<Light>();
        isik.transform.SetParent(namlu, false);
        isik.type = LightType.Point;
        isik.range = 7f;
        isik.intensity = 4f;
        isik.color = new Color(1f, 0.72f, 0.38f);
        isik.shadows = LightShadows.None;
        ParticleSystem parcacik = NamluParcaciklari(namlu);

        Transform govde = Bos("Govde", o.transform, Vector3.zero);
        GameObject veronica = VeronicaModeli();
        Transform veronicaGovdesi = null;
        if (veronica != null)
        {
            veronicaGovdesi = ModelTak(veronica, govde);
            ModelMateryalleri(veronicaGovdesi);
        }
        else InsanKur(govde, false);

        Oyuncu oyuncu = o.AddComponent<Oyuncu>();
        Can can = o.AddComponent<Can>();
        Ayarla(can, ("azamiCan", 100f));
        OyuncuKamera kamera = o.AddComponent<OyuncuKamera>();
        Tabanca tabanca = o.AddComponent<Tabanca>();
        Itme itme = o.AddComponent<Itme>();
        Etkilesimci etkilesimci = o.AddComponent<Etkilesimci>();
        Ayarla(o.AddComponent<Fener>(), ("isik", FenerIsigi(kafa)));

        Ayarla(oyuncu, ("kafa", kafa));
        Ayarla(kamera, ("oyuncu", oyuncu), ("govde", govde), ("silahYeri", silahYeri), ("tabancaKoku", tabancaKoku), ("fpKollar", kollar));
        Ayarla(kollar, ("oyuncu", oyuncu), ("tabanca", tabanca), ("tabancaYuvasi", yuva));
        Ayarla(tabanca, ("oyuncu", oyuncu), ("kameraKontrol", kamera), ("mermiPrefab", MermiPrefabi().GetComponent<Mermi>()),
            ("namlu", namlu), ("namluIsigi", isik), ("namluParcaciklari", parcacik));
        Ayarla(itme, ("oyuncu", oyuncu), ("kameraKontrol", kamera));
        Ayarla(etkilesimci, ("oyuncu", oyuncu), ("kameraKontrol", kamera));
        Ayarla(o.AddComponent<Yakalama>(), ("oyuncu", oyuncu), ("kameraKontrol", kamera));
        if (veronicaGovdesi != null) VeronicaGovdeKur(govde, veronicaGovdesi, oyuncu, kamera, silahYeri);

        KatmanVer(o, Katman.Oyuncu);
        KatmanVer(kollar.gameObject, Katman.FP);
        return o;
    }

    // El fenerinin ışığı: Kafa'nın çocuğu, gölgesiz (Web bütçesi). Kendi kollarımızı aydınlatmaz.
    static Light FenerIsigi(Transform kafa)
    {
        Light l = new GameObject("Fener_Isigi").AddComponent<Light>();
        l.transform.SetParent(kafa, false);
        l.transform.localPosition = new Vector3(-0.18f, -0.15f, -0.9f); // geride durur: dibindeki duvar bembeyaz patlamasın
        l.type = LightType.Spot;
        l.color = new Color(1f, 0.93f, 0.78f);
        l.intensity = 45f;
        l.range = 18f;
        l.spotAngle = 58f;
        l.innerSpotAngle = 22f;
        l.shadows = LightShadows.None;
        l.cullingMask = ~(1 << Katman.FP | 1 << Katman.Oyuncu);
        l.enabled = false;
        return l;
    }

    // Öğrencinin modeli varsa o, yoksa deneme mankeni; ikisi de yoksa null (geçici kutu gövde kurulur).
    static GameObject VeronicaModeli()
    {
        GameObject asil = ModelVarligi(ModelVeronica);
        return asil != null ? asil : ModelVarligi(ModelMankenVeronica);
    }

    // Veronica modeli: kendi Animator denetleyicisi ve sağ kolu bakış yönüne kaldıran bileşen. Kemikler ADLA bulunur.
    static void VeronicaGovdeKur(Transform govde, Transform model, Oyuncu oyuncu, OyuncuKamera kamera, Transform silahYeri)
    {
        Animator anim = model.GetComponent<Animator>();
        if (anim != null)
        {
            anim.runtimeAnimatorController = VeronicaDenetleyicisi(model.name);
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate; // birinci şahısta gövde yalnız gölge düşürür: gölge de yürüsün
        }
        else Debug.LogWarning($"Oynanışı Kur: {model.name} içinde Animator yok; Veronica animasyonsuz kalır (Karakterleri Denetle'ye bak).");
        Transform el = Bul(model, "K_El_R");
        if (el == null) Debug.LogWarning($"Oynanışı Kur: {model.name} içinde K_El_R kemiği yok; kol kalkmaz, tabanca eski yerinde durur.");
        VeronicaGovde g = govde.gameObject.AddComponent<VeronicaGovde>();
        Ayarla(g, ("oyuncu", oyuncu), ("kameraKontrol", kamera), ("animator", anim), ("omuz", Bul(model, "K_Kol_Ust_R")),
            ("dirsek", Bul(model, "K_Kol_Alt_R")), ("el", el), ("silahYeri", silahYeri));
    }

    // Prefablar/Veronica_Animator.controller: Bekleme / Yurume / Kosma, tek parametre Hiz (m/sn). Oyuncu prefabı kurulurken yeniden yazılır.
    // Zombininki gibi Modeller/'de durmaz: "Şehri Yerleştir" oradakileri silip kurar ve klip hızları farklıdır (SAHNE.md).
    static RuntimeAnimatorController VeronicaDenetleyicisi(string modelAdi)
    {
        var klipler = AssetDatabase.LoadAllAssetsAtPath($"{ModelKlasoru}/{modelAdi}.fbx").OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).GroupBy(c => c.name).ToDictionary(g => g.Key, g => g.First());
        AnimationClip Klip(string k) => klipler.TryGetValue(k, out AnimationClip c) ? c : null;
        if (Klip("Bekleme") == null || Klip("Yurume") == null)
            Debug.LogWarning($"Oynanışı Kur: {modelAdi} içinde Bekleme ya da Yurume klibi yok (dosyadaki: {string.Join(", ", klipler.Keys)}).");

        string yol = $"{PrefabKlasoru}/Veronica_Animator.controller";
        AssetDatabase.DeleteAsset(yol);
        AnimatorController ac = AnimatorController.CreateAnimatorControllerAtPath(yol);
        ac.AddParameter("Hiz", AnimatorControllerParameterType.Float);
        AnimatorStateMachine sm = ac.layers[0].stateMachine;
        AnimatorState bekleme = sm.AddState("Bekleme", new Vector3(300, 0));
        bekleme.motion = Klip("Bekleme");
        sm.defaultState = bekleme;
        // Klipler yerinde yürür, ilerlemeyi kod yapar. Oynatma hızı, yürüme 3,2 ve koşma 5,8 m/sn'de ayak az kaysın diye seçildi.
        AnimatorState yurume = sm.AddState("Yurume", new Vector3(300, 120));
        yurume.motion = Klip("Yurume");
        yurume.speed = 1.4f;
        AnimatorState kosma = sm.AddState("Kosma", new Vector3(300, 240));
        kosma.motion = Klip("Kosma") != null ? Klip("Kosma") : Klip("Yurume");
        kosma.speed = Klip("Kosma") != null ? 1.1f : 2f;

        const float yurumeEsigi = 0.3f, kosmaEsigi = 4.4f; // yürüme 3,2 m/sn ile koşma 5,8 m/sn arası
        Gecis(bekleme, yurume, AnimatorConditionMode.Greater, yurumeEsigi);
        Gecis(yurume, bekleme, AnimatorConditionMode.Less, yurumeEsigi);
        Gecis(yurume, kosma, AnimatorConditionMode.Greater, kosmaEsigi);
        Gecis(kosma, yurume, AnimatorConditionMode.Less, kosmaEsigi);
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        return ac;
    }

    static void Gecis(AnimatorState nereden, AnimatorState nereye, AnimatorConditionMode kosul, float esik)
    {
        AnimatorStateTransition t = nereden.AddTransition(nereye);
        t.hasExitTime = false;
        t.duration = 0.15f;
        t.AddCondition(kosul, esik, "Hiz");
    }

    // Birinci şahıs kolları: ST_Kollar_FP (Tabanca_Yuvasi boş objesiyle) ya da geçici kutu kollar. Kafa'ya göre durur.
    static FPKollar FPKollarKur(Transform kafa, out Transform yuva)
    {
        Transform kok = Bos("FP_Kollar", kafa, kafa.position);
        // FBX, içe aktarma kuralından (HastaKurali) önce alındıysa klipleri gelmemiştir: bir kez yeniden alınır.
        if (ModelVarligi(ModelKollar) != null && !KlipVar(ModelKollar)) AssetDatabase.ImportAsset($"{ModelKlasoru}/{ModelKollar}.fbx", ImportAssetOptions.ForceUpdate);
        GameObject model = ModelVarligi(ModelKollar);
        KlipOynatici klip = null;
        Vector3 yuvaYeri = new Vector3(0.17f, -0.17f, 0.40f); // sağ el, kabza
        if (model != null)
        {
            Transform m = ModelTak(model, kok);
            ModelMateryalleri(m);
            yuva = Bul(m, "Tabanca_Yuvasi");
            Animator a = m.GetComponentInChildren<Animator>();
            if (a != null)
            {
                a.applyRootMotion = false;
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                klip = kok.gameObject.AddComponent<KlipOynatici>();
                KlipleriBagla(klip, a, ModelKollar, "Dur", "");
                foreach (SkinnedMeshRenderer s in m.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
            }
            if (yuva == null) yuva = Bos("Tabanca_Yuvasi", kok, kok.TransformPoint(yuvaYeri));
        }
        else
        {
            Transform g = Bos("Gecici_" + ModelKollar, kok, kok.position);
            Material kol = Malzeme("M_Gecici_Veronica_Giysi", new Color(0.5f, 0.14f, 0.12f));
            Material ten = Malzeme("M_Gecici_Veronica_Ten", new Color(0.82f, 0.66f, 0.56f));
            // Sağ kol tabancayı tutar, sol kol alttan destekler
            Kemik("Kol_R", g, new Vector3(0.27f, -0.45f, 0.10f), new Vector3(0.18f, -0.21f, 0.35f), 0.075f, kol);
            Kutu("El_R", g, g.TransformPoint(new Vector3(0.17f, -0.19f, 0.39f)), new Vector3(0.065f, 0.085f, 0.1f), ten, 0, false);
            Kemik("Kol_L", g, new Vector3(-0.12f, -0.48f, 0.14f), new Vector3(0.12f, -0.23f, 0.37f), 0.07f, kol);
            Kutu("El_L", g, g.TransformPoint(new Vector3(0.14f, -0.21f, 0.40f)), new Vector3(0.06f, 0.07f, 0.1f), ten, 0, false);
            yuva = Bos("Tabanca_Yuvasi", kok, kok.TransformPoint(yuvaYeri));
        }
        foreach (Renderer r in kok.GetComponentsInChildren<Renderer>(true)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        FPKollar kollar = kok.gameObject.AddComponent<FPKollar>();
        Ayarla(kollar, ("klip", klip));
        return kollar;
    }

    // İki nokta arasında uzanan kutu (ön kol)
    static void Kemik(string ad, Transform ust, Vector3 a, Vector3 b, float kalinlik, Material m)
    {
        Vector3 wa = ust.TransformPoint(a), wb = ust.TransformPoint(b);
        Transform k = Kutu(ad, ust, (wa + wb) / 2, new Vector3(kalinlik, kalinlik, Vector3.Distance(wa, wb)), m, 0, false).transform;
        k.rotation = Quaternion.LookRotation(wb - wa, ust.up);
    }

    // Tabanca modeli (ST_Tabanca ya da geçici). Namlu ucunu döner.
    static Transform TabancaKur(Transform silahYeri)
    {
        GameObject model = ModelVarligi(ModelTabanca);
        if (model != null)
        {
            Transform t = ModelTak(model, silahYeri);
            ModelMateryalleri(t);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Transform namlu = Bul(t, "Namlu");
            if (namlu != null) return namlu;
            // Namlu adlı boş obje yoksa hastane sözleşmesindeki namlu ucu
            return Bos("Namlu", t, t.TransformPoint(TabancaNamluUcu));
        }

        Transform g = Bos("Gecici_" + ModelTabanca, silahYeri, silahYeri.position);
        Material m = Malzeme("M_Gecici_Tabanca", new Color(0.13f, 0.13f, 0.14f));
        Kutu("Govde", g, g.TransformPoint(new Vector3(0, 0, 0.04f)), new Vector3(0.045f, 0.06f, 0.2f), m, 0, false);
        Transform kabza = Kutu("Kabza", g, g.TransformPoint(new Vector3(0, -0.07f, -0.03f)), new Vector3(0.04f, 0.12f, 0.055f), m, 0, false).transform;
        kabza.localRotation = Quaternion.Euler(-15, 0, 0);
        return Bos("Namlu", g, g.TransformPoint(new Vector3(0, 0.01f, 0.15f)));
    }

    static ParticleSystem NamluParcaciklari(Transform namlu)
    {
        GameObject obje = new GameObject("Namlu_Atesi");
        obje.transform.SetParent(namlu, false);
        ParticleSystem ps = obje.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var ana = ps.main;
        ana.playOnAwake = false;
        ana.loop = false;
        ana.duration = 0.05f;
        ana.startLifetime = 0.07f;
        ana.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
        ana.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.035f);
        ana.startColor = new Color(1f, 0.75f, 0.35f);
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        var yayim = ps.emission;
        yayim.rateOverTime = 0;
        yayim.SetBursts(new[] { new ParticleSystem.Burst(0, 8) });
        var sekil = ps.shape;
        sekil.shapeType = ParticleSystemShapeType.Cone;
        sekil.angle = 18f;
        sekil.radius = 0.01f;
        ParticleSystemRenderer r = obje.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Malzeme("M_NamluAtesi", new Color(1f, 0.8f, 0.45f), default, true);
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    static GameObject MermiPrefabi() => Prefab("Mermi", null, MermiKur, p => p.GetComponent<SphereCollider>().radius < 0.2f);

    static GameObject MermiKur()
    {
        GameObject o = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        o.name = "Mermi";
        o.transform.localScale = Vector3.one * 0.05f;
        // Çarpışması görünüşünden ince (yarıçap 5 mm): kola nişan alınca yanından geçtiği gövdeye sürtünüp orada patlamasın.
        o.GetComponent<SphereCollider>().radius = 0.1f;
        Material m = Malzeme("M_Mermi", new Color(1f, 0.85f, 0.5f), default, true);
        o.GetComponent<Renderer>().sharedMaterial = m;
        o.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Rigidbody rb = o.AddComponent<Rigidbody>();
        rb.mass = 0.02f;
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.excludeLayers = (1 << Katman.Oyuncu) | (1 << Katman.Mermi) | (1 << Katman.Etkilesim) | (1 << 2);
        TrailRenderer iz = o.AddComponent<TrailRenderer>();
        iz.time = 0.05f;
        iz.startWidth = 0.025f;
        iz.endWidth = 0f;
        iz.sharedMaterial = m;
        iz.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        o.AddComponent<Mermi>();
        KatmanVer(o, Katman.Mermi);
        return o;
    }

    // ---- Fikir F1: zombi tipleri. Dayanıklılık kafa dışındaki parçaların canını çarpar; kafa her tipte tek mermidir. ----
    // Gövdeye mermi: normal 4, Erkek 5, Uzun 6, Kısa 2.
    class ZombiTipi { public char harf; public string ad; public float can, dayaniklilik, dolasma, kovalama, menzil, hazirlik, hasar, isirmaAni; }
    static readonly ZombiTipi[] ZombiTipleri =
    {
        new ZombiTipi { harf = 'E', ad = "Erkek", can = 72, dayaniklilik = 1.2f, dolasma = 0.9f, kovalama = 3.0f, menzil = 1.5f, hazirlik = 0.8f, hasar = 15, isirmaAni = 0.40f },
        new ZombiTipi { harf = 'U', ad = "Uzun",  can = 96, dayaniklilik = 1.6f, dolasma = 0.7f, kovalama = 2.3f, menzil = 2.0f, hazirlik = 1.1f, hasar = 20, isirmaAni = 0.75f },
        new ZombiTipi { harf = 'K', ad = "Kisa",  can = 32, dayaniklilik = 1f,   dolasma = 1.2f, kovalama = 4.0f, menzil = 1.3f, hazirlik = 0.6f, hasar = 10, isirmaAni = 0.22f },
        // Eski görünümlü zombi: sayıları ve sesleri Normal ile aynı, yalnız kendi dokusunu (T_Zombi_Eski_1..5) giyer.
        new ZombiTipi { harf = 'S', ad = "Eski", can = 60, dayaniklilik = 1f, dolasma = 0.9f, kovalama = 3.0f, menzil = 1.5f, hazirlik = 0.8f, hasar = 15, isirmaAni = 0f },
    };
    const string TipSirasi = "NEKSUNNUENSKNN"; // 14 zombide 6 normal, 2 Erkek, 2 Uzun, 2 Kısa, 2 eski; oyuncunun ilk gördüğü normaldir

    const string YedekSirasi = "NENSUKNE"; // havuz: toplam en çok 8 yeni zombi

    static FikirAyarlari FikirAyarlariHazirla()
    {
        const string yol = PrefabKlasoru + "/Resources/FikirAyarlari.asset";
        FikirAyarlari f = AssetDatabase.LoadAssetAtPath<FikirAyarlari>(yol);
        if (f != null)
        {
            // Fikirler denenirken anahtarlar kapalı yazılmış olabilir: onaylanan varsayılanlar dosyaya BİR kez yazılır.
            if (f.surum >= FikirAyarlari.GuncelSurum) return f;
            if (f.surum == 4)
            {
                // Sürüm 5: yalnız ev simgesinin mesafesi değişti; elle yapılmış öbür ayarlar kalır.
                if (Mathf.Approximately(f.evSimgesiMesafesi, 45f)) f.evSimgesiMesafesi = 70f;
                f.surum = FikirAyarlari.GuncelSurum;
                EditorUtility.SetDirty(f);
                AssetDatabase.SaveAssetIfDirty(f);
                return f;
            }
            FikirAyarlari yeni = ScriptableObject.CreateInstance<FikirAyarlari>();
            yeni.surum = FikirAyarlari.GuncelSurum;
            yeni.name = f.name;
            EditorUtility.CopySerialized(yeni, f);
            Object.DestroyImmediate(yeni);
            AssetDatabase.SaveAssetIfDirty(f);
            return f;
        }
        Directory.CreateDirectory(PrefabKlasoru + "/Resources");
        AssetDatabase.Refresh();
        f = ScriptableObject.CreateInstance<FikirAyarlari>();
        f.surum = FikirAyarlari.GuncelSurum;
        AssetDatabase.CreateAsset(f, yol);
        AssetDatabase.SaveAssets();
        return f;
    }

    // Harf -> prefab. Modeli olmayan tipin yerine normal zombi konur.
    static Dictionary<char, GameObject> TipPrefablari(GameObject normal)
    {
        var sonuc = new Dictionary<char, GameObject> { ['N'] = normal };
        foreach (ZombiTipi tip in ZombiTipleri)
        {
            string model = ModelZombi + "_" + tip.ad;
            if (ModelVarligi(model) == null)
            {
                Debug.LogWarning($"Oynanışı Kur: {model} modeli yok; yerine normal zombi kondu.");
                sonuc[tip.harf] = normal;
                continue;
            }
            ZombiTipKurali.Denetleyici(model);
            sonuc[tip.harf] = Prefab("Zombi_" + tip.ad, null, () => ZombiKur(model, tip),
                p => p.GetComponentInChildren<ZombiParca>(true) != null && DenetleyiciBagli(p) && p.GetComponent<ZombiKiyafet>().Adet == KiyafetDokulari(tip).Length
                     && p.GetComponent<Zombi>().KurulumSurumu == ZombiSurumu && Mathf.Approximately(p.GetComponent<Zombi>().Dayaniklilik, tip.dayaniklilik));
        }
        return sonuc;
    }

    static void TipUygula(GameObject o, ZombiTipi tip)
    {
        Ayarla(o.GetComponent<Can>(), ("azamiCan", tip.can));
        Zombi z = o.GetComponent<Zombi>();
        Ayarla(z, ("dayaniklilik", tip.dayaniklilik), ("dolasmaHizi", tip.dolasma), ("kovalamaHizi", tip.kovalama), ("saldiriMesafesi", tip.menzil),
            ("hazirlikSuresi", tip.hazirlik), ("hasar", tip.hasar), ("isirmaAni", tip.isirmaAni), ("tip", tip.ad));
        SesTak(z, "ozelYakala", $"S_Zombi_{tip.ad}_Yakala");
        SesTak(z, "ozelBogusma", $"S_Zombi_{tip.ad}_Bogusma");
        SesTak(z, "ozelInleme", $"S_Zombi_{tip.ad}_Inleme");
        SesTak(z, "ozelFarkEtme", $"S_Zombi_{tip.ad}_FarkEtme");
        SesTak(z, "ozelAzgin", $"S_Zombi_{tip.ad}_Azgin");
        SesTak(z, "ozelInlemeDuvar", $"S_Zombi_{tip.ad}_Inleme_Duvar");
        SesTak(z, "ozelFarkEtmeDuvar", $"S_Zombi_{tip.ad}_FarkEtme_Duvar");
        SesTak(z, "ozelAzginDuvar", $"S_Zombi_{tip.ad}_Azgin_Duvar");
        SesTak(z, "ozelSaldiri", $"S_Zombi_{tip.ad}_Saldiri");
    }

    // Bileşendeki ses grubuna Sesler/ klasöründen adı "onek" ya da "onek_1, _2..." olan klipleri takar.
    static void SesTak(Component bilesen, string alan, string onek)
    {
        Dictionary<string, AudioClip> hepsi = SesKlipleri();
        var klipler = new List<AudioClip>();
        foreach (string ek in new[] { "", "_1", "_2", "_3" })
            if (hepsi.TryGetValue(onek + ek, out AudioClip k)) klipler.Add(k);
        var so = new SerializedObject(bilesen);
        SerializedProperty dizi = so.FindProperty(alan + ".klipler");
        dizi.arraySize = klipler.Count;
        for (int i = 0; i < klipler.Count; i++) dizi.GetArrayElementAtIndex(i).objectReferenceValue = klipler[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Fikir F4: işaret (Isaret_Bandaj_1, _2...) varsa onlar; yoksa eczanenin önüne iki, hastanenin 1. katına bir.
    // Girilen evlerin ganimeti (evdekiler) bunlara eklenir.
    static void BandajlariKoy(Transform kok, List<Vector3> evdekiler)
    {
        GameObject prefab = Prefab("Bandaj", null, BandajKur);
        List<Vector3> yerler = Isaretler("Isaret_Bandaj_").Select(t => t.position).ToList();
        if (yerler.Count == 0)
        {
            yerler.Add(new Vector3(-20.6f, 0.15f, 2.5f));
            yerler.Add(new Vector3(-20.6f, 0.15f, 7f));
            Transform kat1 = Isaret("Isaret_Zombi_K1_1");
            if (kat1 != null) yerler.Add(kat1.position + new Vector3(0.8f, 0, 0.8f));
        }
        Transform ust = Bos("Bandajlar", kok, Vector3.zero);
        for (int i = 0; i < evdekiler.Count; i++) Koy(prefab, ust, evdekiler[i], 25f * i).name = "Bandaj_Ev_" + (i + 1); // eşyanın üstünde, işaretin yerinde
        for (int i = 0; i < yerler.Count; i++)
        {
            if (!NavMesh.SamplePosition(yerler[i], out NavMeshHit yer, 2f, NavMesh.AllAreas))
            {
                Debug.LogWarning($"Oynanışı Kur: bandaj {i + 1} yakınında yürünür yer yok ({yerler[i]}), konmadı.");
                continue;
            }
            // NavMesh yüzeyi zeminden birkaç cm yukarıda olabilir: gerçek zemine indir.
            Vector3 nokta = Physics.Raycast(yer.position + Vector3.up * 0.5f, Vector3.down, out RaycastHit zemin, 1.5f, Katman.GorusKesen, QueryTriggerInteraction.Ignore) ? zemin.point : yer.position;
            Koy(prefab, ust, nokta, 25f * i).name = "Bandaj_" + (i + 1);
        }
    }

    // Yolun üstünde açıkta duran 6 mermi kutusu. Yerler elle yazılmaz: evden hastaneye ve ilaca giden NavMesh yolundan alınır,
    // böylece hem oyuncunun önüne çıkar hem ulaşılır oldukları kesindir.
    static readonly Rect Meydan = Rect.MinMaxRect(-8, -34, 26, 24); // x, z (SAHNE.md)

    static void YolKutulariKoy(Transform kok, GameObject prefab, Vector3 evKapisi, Vector3 hastaneKapisi, Transform kilitliKapi)
    {
        // Barikat ve kilit NavMesh'i oyar: yol barikatın önünde biter, arkasında yeniden başlar ve kilitli kapının önünde biter.
        List<Vector3> sokak = YolNoktalari(evKapisi, hastaneKapisi - Vector3.forward * 1.6f),
            icerisi = YolNoktalari(hastaneKapisi + Vector3.forward * 1.6f, kilitliKapi.position + kilitliKapi.forward * 1.3f);
        if (sokak.Count < 20 || icerisi.Count < 20)
        {
            Debug.LogWarning($"Oynanışı Kur: mermi kutuları için yol bulunamadı (sokak {sokak.Count}, hastane {icerisi.Count} nokta), konmadı.");
            return;
        }
        // Noktalar yarım metre arayla dizili
        int kat1 = icerisi.FindIndex(p => p.y > hastaneKapisi.y + 3.8f), kat2 = icerisi.FindIndex(p => p.y > hastaneKapisi.y + 7.8f);
        List<Vector3> meydan = sokak.Where(p => Meydan.Contains(new Vector2(p.x, p.z))).ToList();
        Vector3 yan = Vector3.Cross(Vector3.up, (sokak[sokak.Count - 1] - sokak[sokak.Count - 9]).normalized);
        var yerler = new List<(string ad, Vector3 yer)>
        {
            ("Ev_Sokagi", sokak[Mathf.Min(50, sokak.Count - 1)]),
            ("Meydan", meydan.Count > 0 ? meydan[meydan.Count / 2] : sokak[sokak.Count / 2]),
            ("Hastane_Cikisi", sokak[sokak.Count - 9] + yan * 1.6f), // kapıdan çıkınca karşıda, yolun hemen yanında
            ("Hastane_Girisi", GorunenNokta(icerisi, 6)),
            ("Kat1", icerisi[Mathf.Clamp(kat1 + 3, 0, icerisi.Count - 1)]),
            ("Kat2", GorunenNokta(icerisi, (kat2 + icerisi.Count) / 2)),
        };
        Transform ust = Bos("Yol_Mermileri", kok, Vector3.zero);
        foreach (var (ad, yer) in yerler)
        {
            Vector3 nokta = Physics.Raycast(yer + Vector3.up * 0.5f, Vector3.down, out RaycastHit zemin, 1.5f, Katman.GorusKesen, QueryTriggerInteraction.Ignore) ? zemin.point : yer;
            Koy(prefab, ust, nokta, 0).name = "Mermi_" + ad;
        }
        Debug.Log("Oynanışı Kur: yol mermileri " + string.Join(", ", ust.Cast<Transform>().Select(t => $"{t.name} {t.position:F1}")));
    }

    // Yolda "bas"tan sonra, 5 m geriden gelen oyuncunun görebildiği ilk nokta (köşenin ya da masanın arkasında kalmasın).
    static Vector3 GorunenNokta(List<Vector3> yol, int bas)
    {
        for (int i = bas; i < yol.Count; i++)
            if (!Physics.Linecast(yol[Mathf.Max(0, i - 11)] + Vector3.up * 1.6f, yol[i] + Vector3.up * 0.2f, 1 << Katman.Engel, QueryTriggerInteraction.Ignore)) return yol[i];
        return yol[Mathf.Min(bas, yol.Count - 1)];
    }

    // İki yer arasındaki yürüme yolu, yarım metre arayla. Tam yol yoksa boş.
    static List<Vector3> YolNoktalari(Vector3 bas, Vector3 son)
    {
        var noktalar = new List<Vector3>();
        var yol = new NavMeshPath();
        if (!NavMesh.SamplePosition(bas, out NavMeshHit a, 2f, NavMesh.AllAreas) || !NavMesh.SamplePosition(son, out NavMeshHit b, 2f, NavMesh.AllAreas)
            || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, yol) || yol.status != NavMeshPathStatus.PathComplete) return noktalar;
        float artan = 0;
        for (int i = 1; i < yol.corners.Length; i++)
        {
            Vector3 fark = yol.corners[i] - yol.corners[i - 1];
            float u = artan;
            for (; u < fark.magnitude; u += 0.5f)
                if (NavMesh.SamplePosition(yol.corners[i - 1] + fark.normalized * u, out NavMeshHit yer, 1f, NavMesh.AllAreas)) noktalar.Add(yer.position);
            artan = u - fark.magnitude;
        }
        return noktalar;
    }

    static GameObject BandajKur()
    {
        GameObject o = new GameObject("Bandaj");
        BoxCollider alan = o.AddComponent<BoxCollider>();
        alan.isTrigger = true;
        alan.center = new Vector3(0, 0.2f, 0);
        alan.size = new Vector3(0.7f, 0.4f, 0.7f);
        Material kutu = Malzeme("M_Bandaj", new Color(0.85f, 0.83f, 0.76f), new Color(0.22f, 0.21f, 0.18f));
        Material hac = Malzeme("M_Bandaj_Hac", new Color(0.75f, 0.1f, 0.08f), new Color(0.45f, 0.04f, 0.03f));
        Kutu("Kutu", o.transform, new Vector3(0, 0.08f, 0), new Vector3(0.32f, 0.16f, 0.22f), kutu, 0, false);
        Kutu("Hac_1", o.transform, new Vector3(0, 0.162f, 0), new Vector3(0.14f, 0.006f, 0.045f), hac, 0, false);
        Kutu("Hac_2", o.transform, new Vector3(0, 0.162f, 0), new Vector3(0.045f, 0.007f, 0.14f), hac, 0, false);
        Bandaj b = o.AddComponent<Bandaj>();
        SesTak(b, "ses", "S_Bandaj");
        KatmanVer(o, Katman.Etkilesim);
        return o;
    }

    // Zombi prefabının kurulumu değişince artırılır: eski prefab yeniden kurulur (2: yeni modeller ve Yakala klibi; 3: azgınlaşma ve duvar sesleri, 24 Aralık).
    const int ZombiSurumu = 3;

    static GameObject ZombiKur() => ZombiKur(ZombiModelAdi(), null);

    static GameObject ZombiKur(string modelAdi, ZombiTipi tip)
    {
        GameObject o = new GameObject("Zombi");
        o.tag = "Dusman";
        CapsuleCollider kapsul = o.AddComponent<CapsuleCollider>();
        kapsul.height = 1.75f;
        kapsul.radius = 0.3f;
        kapsul.center = new Vector3(0, 0.875f, 0);
        NavMeshAgent ajan = o.AddComponent<NavMeshAgent>();
        ajan.radius = 0.35f;
        ajan.height = 1.8f;
        ajan.angularSpeed = 300f;
        ajan.acceleration = 10f;
        ajan.stoppingDistance = 0.3f;
        ajan.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        // Kapalı başlar, Zombi.Start açar: sahne yüklenirken NavMesh henüz kayıtlı değilken
        // açık ajan "Failed to create agent because there is no valid NavMesh" uyarısı veriyordu.
        ajan.enabled = false;

        AudioSource ses = o.AddComponent<AudioSource>();
        ses.playOnAwake = false;
        ses.spatialBlend = 1;
        ses.maxDistance = 25f;
        ses.rolloffMode = AudioRolloffMode.Linear;

        // Parçalı gövde: öğrencinin ST_Zombi'si > deneme mankeni ST_Manken_Zombi > 11 kutulu geçici gövde
        Transform govde = Bos("Govde", o.transform, Vector3.zero);
        GameObject model = ModelVarligi(modelAdi);
        bool parcali;
        if (model != null)
        {
            Transform m = ModelTak(model, govde);
            ModelMateryalleri(m);
            if (tip != null) m.GetComponentInChildren<Animator>().runtimeAnimatorController = ZombiTipKurali.Denetleyici(modelAdi);
            Transform sablon = null;
            GameObject kirik = ModelVarligi(modelAdi + "_Kirik");
            if (kirik != null)
            {
                Transform kok = Bos("Kirik_Sablonu", o.transform, Vector3.zero);
                sablon = ModelTak(kirik, kok);
                ModelMateryalleri(sablon);
                kok.gameObject.SetActive(false);
            }
            parcali = ModelParcalari(m, sablon);
        }
        else parcali = ParcaliGovdeKur(govde);

        if (parcali)
        {
            // Mermi parçaların kutularına çarpsın: bütün gövdeyi saran kapsül kalkar.
            Object.DestroyImmediate(kapsul);
            Rigidbody rb = o.AddComponent<Rigidbody>(); // hareketli çarpışmalar için kinematik gövde
            rb.isKinematic = true;
        }
        else
        {
            Bos("Parcasiz", o.transform, Vector3.zero);
            Debug.LogWarning($"Oynanışı Kur: {modelAdi} içinde parça adları (Kafa, Govde, Kalca, Kol_Ust_L ...) bulunamadı; zombi parçalanmaz.");
        }

        Can can = o.AddComponent<Can>();
        Ayarla(can, ("azamiCan", 60f));
        Zombi z = o.AddComponent<Zombi>();
        AnimationClip yakala = AssetDatabase.LoadAllAssetsAtPath($"{ModelKlasoru}/{modelAdi}.fbx").OfType<AnimationClip>().FirstOrDefault(k => k.name == "Yakala");
        Ayarla(z, ("govde", govde), ("sesKaynagi", ses), ("yakalaKlibi", yakala), ("kurulumSurumu", ZombiSurumu));
        // Boy modelden: göz, kafa pivotunun (boyun) 13 cm üstü, 5 cm'ye yuvarlanır (normal zombide 1,60). Ajan gözden 20 cm uzundur.
        ZombiParca kafa = o.GetComponentsInChildren<ZombiParca>(true).FirstOrDefault(p => p.Ad == "Kafa");
        if (model != null && kafa != null)
        {
            float goz = Mathf.Round((kafa.transform.position.y - o.transform.position.y + 0.13f) * 20f) / 20f;
            Ayarla(z, ("gozYuksekligi", goz));
            ajan.height = goz + 0.2f;
        }
        if (tip != null) TipUygula(o, tip);
        ZombiKiyafet kiyafet = o.AddComponent<ZombiKiyafet>();
        var so = new SerializedObject(kiyafet);
        SerializedProperty liste = so.FindProperty("dokular");
        Texture2D[] dokular = KiyafetDokulari(tip);
        liste.arraySize = dokular.Length;
        for (int i = 0; i < dokular.Length; i++) liste.GetArrayElementAtIndex(i).objectReferenceValue = dokular[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        KatmanVer(o, Katman.Dusman);
        return o;
    }

    // Sesler/ ve alt klasörlerindeki bütün klipler, adıyla
    static Dictionary<string, AudioClip> SesKlipleri()
    {
        var klipler = new Dictionary<string, AudioClip>();
        if (AssetDatabase.IsValidFolder(SesKlasoru))
            foreach (string kimlik in AssetDatabase.FindAssets("t:AudioClip", new[] { SesKlasoru }))
            {
                AudioClip klip = AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(kimlik));
                if (klip != null) klipler[klip.name] = klip;
            }
        return klipler;
    }

    // Bütün vuruş sayılarının durduğu ayar dosyası; yoksa varsayılanlarla oluşturulur, varsa dokunulmaz.
    // Ses ayarları dosyası: yoksa oluşturur. Her çalışmada klipleri Sesler/ klasöründen ADLA bulup yuvalara takar;
    // seviyelere ve öteki sayılara dokunmaz. Dosyası olmayan yuva boş kalır: o ses çalmaz, oyun hata vermez.
    // Çeşitli sesler "S_Ates_1, S_Ates_2..." diye numaralanır; yeni çeşit eklemek için dosyayı koymak yeter.
    static void SesAyarlariHazirla()
    {
        SesAyarlari a = AssetDatabase.LoadAssetAtPath<SesAyarlari>(SesAyarYolu);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<SesAyarlari>();
            a.surum = SesAyarlari.GuncelSurum;
            AssetDatabase.CreateAsset(a, SesAyarYolu);
        }
        SesAyarlariYukselt(a);
        Dictionary<string, AudioClip> klipler = SesKlipleri();
        AudioClip Tek(string ad) => klipler.TryGetValue(ad, out AudioClip k) ? k : null;
        AudioClip[] Cesitler(string ad)
        {
            var liste = new List<AudioClip>();
            if (Tek(ad) != null) liste.Add(Tek(ad));
            for (int i = 1; i <= 9; i++) if (Tek($"{ad}_{i}") != null) liste.Add(Tek($"{ad}_{i}"));
            return liste.ToArray();
        }

        a.ates.klipler = Cesitler("S_Ates");
        a.bosTetik.klipler = Cesitler("S_BosTetik");
        a.sarjor.klipler = Cesitler("S_Sarjor_Tam");
        a.kovan.klipler = Cesitler("S_Kovan");
        a.isabetEt.klipler = Cesitler("S_Isabet_Et");
        a.isabetBeton.klipler = Cesitler("S_Isabet_Beton");
        a.isabetMetal.klipler = Cesitler("S_Isabet_Metal");
        a.isabetTahta.klipler = Cesitler("S_Isabet_Tahta");
        a.isabetCam.klipler = Cesitler("S_Isabet_Cam");
        a.kopma.klipler = Cesitler("S_Kopma");
        a.zombiDagilma.klipler = Cesitler("S_Zombi_Dagilma");
        a.barikatVurus.klipler = Cesitler("S_Barikat_Vurus");
        a.barikatKirilma.klipler = Cesitler("S_Barikat_Kirilma");
        a.sandikKirilma.klipler = Cesitler("S_Sandik_Kirilma");
        a.camKirilma.klipler = Cesitler("S_Cam_Kirilma");
        a.itme.klipler = Cesitler("S_Itme");
        a.hasar.klipler = Cesitler("S_Hasar");
        a.adimAsfalt.klipler = Cesitler("S_Adim_Asfalt");
        a.adimIc.klipler = Cesitler("S_Adim_Ic");
        a.adimKosu.klipler = Cesitler("S_Adim_Kosu");
        a.kapiAc.klipler = Cesitler("S_Kapi_Ac");
        a.kapiKapa.klipler = Cesitler("S_Kapi_Kapa");
        a.evKapi.klipler = Cesitler("S_EvKapi_Gicirti");
        a.zombiYakala.klipler = Cesitler("S_Zombi_Yakala");
        a.zombiBogusma.klipler = Cesitler("S_Zombi_Bogusma");
        a.zombiIsirma.klipler = Cesitler("S_Zombi_Isirma");
        a.yakalaIrkilme.klipler = Cesitler("S_Yakala_Irkilme");
        a.yakalaNefes.klipler = Cesitler("S_Yakala_Nefes");
        a.yakalaKurtulma.klipler = Cesitler("S_Yakala_Kurtulma");
        a.yakalaRahatlama.klipler = Cesitler("S_Yakala_Rahatlama");
        a.isikKesilme.klipler = Cesitler("S_Isik_Kesilme");
        a.gerilimVurus.klipler = Cesitler("S_Gerilim_Vurus");
        a.ilacAl.klipler = Cesitler("S_Ilac_Al");
        a.mermiAl.klipler = Cesitler("S_Mermi_Al");
        a.kapiCift.klipler = Cesitler("S_Kapi_Cift");
        a.kilitVurus.klipler = Cesitler("S_Kilit_Vurus");
        a.kilitKirilma.klipler = Cesitler("S_Kilit_Kirilma");
        a.fenerAl.klipler = Cesitler("S_Fener_Al");
        a.fenerTus.klipler = Cesitler("S_Fener_Tus");
        a.nefesBitkin = Tek("S_Nefes_Bitkin");
        a.nabiz = Tek("S_Nabiz");
        a.nabizKritik = Tek("S_Nabiz_Kritik");
        a.zombiInleme.klipler = Cesitler("S_Zombi_Inleme");
        a.zombiFarkEtme.klipler = Cesitler("S_Zombi_FarkEtme");
        a.zombiAzgin.klipler = Cesitler("S_Zombi_Azgin");
        a.zombiInlemeDuvar.klipler = Cesitler("S_Zombi_Inleme_Duvar");
        a.zombiFarkEtmeDuvar.klipler = Cesitler("S_Zombi_FarkEtme_Duvar");
        a.zombiAzginDuvar.klipler = Cesitler("S_Zombi_Azgin_Duvar");
        a.hastaInleme.klipler = Cesitler("S_Hasta_Inleme");
        a.jumpscare.klipler = Cesitler("S_Jumpscare");
        a.zombiHazirlik.klipler = Cesitler("S_Zombi_Hazirlik");
        a.zombiSaldiri.klipler = Cesitler("S_Zombi_Saldiri");
        a.zombiSersem.klipler = Cesitler("S_Zombi_Sersem");
        a.uiGezin.klipler = Cesitler("S_UI_Gezin");
        a.uiSec.klipler = Cesitler("S_UI_Sec");
        a.uiGeri.klipler = Cesitler("S_UI_Geri");
        a.sureUyari.klipler = Cesitler("S_Sure_Uyari");
        a.kazanma.klipler = Cesitler("S_Kazanma");
        a.kaybetme.klipler = Cesitler("S_Kaybetme");
        a.sirenUzak.klipler = Cesitler("S_Siren_Uzak");
        a.suru.klipler = Cesitler("S_Suru");
        foreach (SesAyarlari.VeronicaSatiri s in a.veronica) s.klip = Tek("S_Veronica_" + s.ad);
        a.kalpDurma = Tek("S_Kalp_Durma");
        a.telsizKotuSon = Tek("S_Telsiz_Anne_Kotu");
        a.veronicaTelsiz2 = Tek("S_Veronica_Telsiz_2");
        a.oksuruk.klipler = Cesitler("S_Anne_Oksuruk");
        a.muzikMenu = Tek("S_Muzik_Menu");
        a.muzikGerilim = Tek("S_Muzik_Gerilim_Dusuk");
        a.muzikSonDakika = Tek("S_Muzik_Gerilim_Son");
        a.telsizCizirti = Tek("S_Telsiz_Cizirti");
        for (int i = 0; i < a.acilis.Length; i++) a.acilis[i] = Tek($"S_Anne_Acilis_{i + 1}");
        // Annenin kayıtları: S_Telsiz_Anne_01 ... S_Telsiz_Anne_11 (telsiz_metni.md'deki sırayla)
        for (int i = 0; i < a.telsiz.Length; i++) a.telsiz[i].klip = Tek($"S_Telsiz_Anne_{i + 1:00}");
        EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssetIfDirty(a);
    }

    // Eski ayar dosyasındaki sayılar koddaki varsayılanı ezer. 24 Aralık'ta değişenler dosyaya BİR kez yazılır (surum);
    // sonradan Inspector'da yapılan ayara dokunulmaz.
    static void SesAyarlariYukselt(SesAyarlari a)
    {
        if (a.surum >= SesAyarlari.GuncelSurum) return;
        SesAyarlari yeni = ScriptableObject.CreateInstance<SesAyarlari>();
        if (a.surum < 2)
        {
            a.hasar.seviye = yeni.hasar.seviye;
            a.nabizSeviyesi = yeni.nabizSeviyesi;
        }
        // 4: süre 9 dakika, telsizin saatleri de
        for (int i = 0; i < a.telsiz.Length && i < yeni.telsiz.Length; i++) a.telsiz[i].kalanSure = yeni.telsiz[i].kalanSure;
        // 5: menü sesleri yarı seviyede (kullanıcının isteği)
        a.uiGezin.seviye = yeni.uiGezin.seviye;
        a.uiSec.seviye = yeni.uiSec.seviye;
        a.uiGeri.seviye = yeni.uiGeri.seviye;
        Object.DestroyImmediate(yeni);
        a.surum = SesAyarlari.GuncelSurum;
    }

    static void VurusAyarlariHazirla()
    {
        if (AssetDatabase.LoadAssetAtPath<VurusAyarlari>(VurusAyarYolu) != null) return;
        AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<VurusAyarlari>(), VurusAyarYolu);
        AssetDatabase.SaveAssets();
    }

    static string ZombiModelAdi()
    {
        if (ModelVarligi(ModelZombi) != null) return ModelZombi;
        if (ModelVarligi(ModelManken) != null) return ModelManken;
        return "Gecici_" + ModelZombi;
    }

    // Geçici zombi: SAHNE.md'deki 11 parça, her biri pivotlu bir kutu ve kendi çarpışması.
    // Pivot zinciri: Govde > Kafa, Kol_Ust > Kol_Alt; kök > Kalca, Bacak_Ust > Bacak_Alt.
    static bool ParcaliGovdeKur(Transform govde)
    {
        Transform g = Bos("Gecici_" + ModelZombi, govde, govde.position);
        Material ten = Malzeme("M_Gecici_Zombi_Ten", new Color(0.56f, 0.64f, 0.5f), new Color(0.07f, 0.09f, 0.06f));
        Material giysi = Malzeme("M_Gecici_Zombi_Giysi", new Color(0.3f, 0.26f, 0.22f), new Color(0.03f, 0.03f, 0.025f));
        Material goz = Malzeme("M_Gecici_Zombi_Goz", new Color(1f, 0.8f, 0.4f), new Color(2.4f, 1.1f, 0.25f));
        Material ic = Malzeme("M_Gecici_Zombi_Ic", new Color(0.35f, 0.04f, 0.04f), new Color(0.05f, 0f, 0f));

        Transform kalca = ParcaKutusu("Kalca", g, new Vector3(0, 0.92f, 0), new Vector3(0.32f, 0.18f, 0.2f), 0, giysi, ic);
        Transform ust = ParcaKutusu("Govde", g, new Vector3(0, 0.98f, 0), new Vector3(0.36f, 0.5f, 0.22f), 0.26f, giysi, ic);
        ust.localRotation = Quaternion.Euler(14, 0, 0); // kambur
        Transform kafa = ParcaKutusu("Kafa", ust, new Vector3(0, 0.52f, 0), new Vector3(0.21f, 0.24f, 0.23f), 0.13f, ten, ic);
        Kutu("Goz_Sol", kafa, kafa.TransformPoint(new Vector3(-0.045f, 0.16f, 0.118f)), new Vector3(0.045f, 0.03f, 0.02f), goz, 0, false);
        Kutu("Goz_Sag", kafa, kafa.TransformPoint(new Vector3(0.045f, 0.16f, 0.118f)), new Vector3(0.045f, 0.03f, 0.02f), goz, 0, false);
        kafa.GetComponent<ZombiParca>().Kur("Kafa", kafa.GetComponentsInChildren<Renderer>(), null, ic, Matrix4x4.identity); // gözler de kafayla gider

        Transform[] kollar = new Transform[2], bacaklar = new Transform[2];
        for (int i = 0; i < 2; i++)
        {
            string y = i == 0 ? "L" : "R";
            float s = i == 0 ? -1 : 1;
            kollar[i] = ParcaKutusu("Kol_Ust_" + y, ust, new Vector3(s * 0.23f, 0.48f, 0), new Vector3(0.09f, 0.3f, 0.1f), -0.15f, ten, ic);
            ParcaKutusu("Kol_Alt_" + y, kollar[i], new Vector3(0, -0.3f, 0), new Vector3(0.085f, 0.3f, 0.095f), -0.15f, ten, ic);
            bacaklar[i] = ParcaKutusu("Bacak_Ust_" + y, g, new Vector3(s * 0.09f, 0.88f, 0), new Vector3(0.13f, 0.44f, 0.14f), -0.22f, giysi, ic);
            ParcaKutusu("Bacak_Alt_" + y, bacaklar[i], new Vector3(0, -0.44f, 0), new Vector3(0.12f, 0.44f, 0.13f), -0.22f, giysi, ic);
        }
        GeciciGovde anim = g.gameObject.AddComponent<GeciciGovde>();
        Ayarla(anim, ("solKol", kollar[0]), ("sagKol", kollar[1]), ("solBacak", bacaklar[0]), ("sagBacak", bacaklar[1]), ("zombi", true));
        return true;
    }

    // Pivot noktası (ad) + altında kutu (görünüş ve çarpışma) + ZombiParca. kutuY: kutu merkezinin pivota göre yüksekliği.
    static Transform ParcaKutusu(string ad, Transform ust, Vector3 yerelPivot, Vector3 boyut, float kutuY, Material m, Material ic)
    {
        Transform pivot = Bos(ad, ust, ust.TransformPoint(yerelPivot));
        pivot.localRotation = Quaternion.identity;
        GameObject kutu = Kutu("Parca", pivot, pivot.TransformPoint(new Vector3(0, kutuY, 0)), boyut, m, 0, true);
        pivot.gameObject.AddComponent<ZombiParca>().Kur(ad, new Renderer[] { kutu.GetComponent<Renderer>() }, null, ic, Matrix4x4.identity);
        return pivot;
    }

    // Gerçek model (ST_Zombi ya da ST_Manken_Zombi): her parça adlı mesh bir ZombiParca olur.
    // Düz mesh objesinde bileşen objenin kendisinde; kemiğe bağlı (skinned) meshte kemiğin üstündedir.
    static bool ModelParcalari(Transform model, Transform sablon)
    {
        int bulunan = 0;
        foreach (string ad in ParcaAdlari)
        {
            Transform t = Bul(model, ad);
            Renderer r = t != null ? t.GetComponent<Renderer>() : null;
            if (r == null) continue;
            Transform kirik = sablon != null ? Bul(sablon, ad) : null;
            Material ic = ModelMateryali("M_Zombi_Ic");
            if (r is SkinnedMeshRenderer smr)
            {
                Transform kemik = smr.rootBone != null ? smr.rootBone : (smr.bones.Length > 0 ? smr.bones[0] : null);
                if (kemik == null || smr.sharedMesh == null) continue;
                int k = System.Array.IndexOf(smr.bones, kemik);
                Matrix4x4 ofset = k >= 0 && k < smr.sharedMesh.bindposes.Length ? smr.sharedMesh.bindposes[k] : Matrix4x4.identity;
                Transform c = Bos("Carpisma_" + ad, kemik, kemik.position);
                c.localRotation = Quaternion.identity;
                BoxCollider kutu = c.gameObject.AddComponent<BoxCollider>();
                Bounds b = MeshSiniri(smr.sharedMesh, ofset);
                kutu.center = b.center;
                kutu.size = b.size;
                kemik.gameObject.AddComponent<ZombiParca>().Kur(ad, new Renderer[] { smr }, kirik, ic, ofset);
            }
            else
            {
                MeshFilter mf = t.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                BoxCollider kutu = t.gameObject.AddComponent<BoxCollider>();
                kutu.center = mf.sharedMesh.bounds.center;
                kutu.size = mf.sharedMesh.bounds.size;
                t.gameObject.AddComponent<ZombiParca>().Kur(ad, new Renderer[] { r }, kirik, ic, Matrix4x4.identity);
            }
            bulunan++;
        }
        return bulunan >= 3;
    }

    static Bounds MeshSiniri(Mesh mesh, Matrix4x4 m)
    {
        Vector3[] v = mesh.vertices;
        Bounds b = new Bounds(m.MultiplyPoint3x4(v.Length > 0 ? v[0] : Vector3.zero), Vector3.zero);
        foreach (Vector3 p in v) b.Encapsulate(m.MultiplyPoint3x4(p));
        return b;
    }

    // Blok insan gövdesi: 1,72 m. Kol ve bacakların pivotu omuzda ve kalçada (GeciciGovde sallar).
    static void InsanKur(Transform govde, bool zombi)
    {
        string modelAdi = zombi ? ModelZombi : ModelVeronica;
        Transform g = Bos("Gecici_" + modelAdi, govde, govde.position);
        Material ten = zombi ? Malzeme("M_Gecici_Zombi_Ten", new Color(0.56f, 0.64f, 0.5f), new Color(0.07f, 0.09f, 0.06f))
                             : Malzeme("M_Gecici_Veronica_Ten", new Color(0.82f, 0.66f, 0.56f));
        Material giysi = zombi ? Malzeme("M_Gecici_Zombi_Giysi", new Color(0.3f, 0.26f, 0.22f), new Color(0.03f, 0.03f, 0.025f))
                               : Malzeme("M_Gecici_Veronica_Giysi", new Color(0.5f, 0.14f, 0.12f));
        Material pantolon = zombi ? giysi : Malzeme("M_Gecici_Veronica_Pantolon", new Color(0.16f, 0.17f, 0.22f));

        Transform ust = Bos("Ust", g, g.TransformPoint(new Vector3(0, 0.9f, 0)));
        if (zombi) ust.localRotation = Quaternion.Euler(14, 0, 0); // kambur
        Kutu("Kalca", g, g.TransformPoint(new Vector3(0, 0.92f, 0)), new Vector3(0.32f, 0.18f, 0.2f), pantolon, 0, false);
        Kutu("Govde", ust, ust.TransformPoint(new Vector3(0, 0.34f, 0)), new Vector3(0.36f, 0.5f, 0.22f), giysi, 0, false);
        Transform bas = Kutu("Bas", ust, ust.TransformPoint(new Vector3(0, 0.72f, 0.01f)), new Vector3(0.21f, 0.24f, 0.23f), ten, 0, false).transform;

        if (zombi)
        {
            // Karanlıkta ve siste seçilsin: parlayan gözler
            Material goz = Malzeme("M_Gecici_Zombi_Goz", new Color(1f, 0.8f, 0.4f), new Color(2.4f, 1.1f, 0.25f));
            Kutu("Goz_Sol", ust, bas.TransformPoint(new Vector3(-0.22f, 0.12f, 0.5f)), new Vector3(0.045f, 0.03f, 0.02f), goz, 0, false);
            Kutu("Goz_Sag", ust, bas.TransformPoint(new Vector3(0.22f, 0.12f, 0.5f)), new Vector3(0.045f, 0.03f, 0.02f), goz, 0, false);
        }
        else
        {
            Material sac = Malzeme("M_Gecici_Veronica_Sac", new Color(0.16f, 0.1f, 0.07f));
            Kutu("Sac", ust, bas.TransformPoint(new Vector3(0, 0.25f, -0.25f)), new Vector3(0.23f, 0.3f, 0.1f), sac, 0, false);
        }

        Transform solKol = Uzuv("Kol_Sol", ust, new Vector3(-0.23f, 0.56f, 0), new Vector3(0.09f, 0.6f, 0.1f), zombi ? ten : giysi);
        Transform sagKol = Uzuv("Kol_Sag", ust, new Vector3(0.23f, 0.56f, 0), new Vector3(0.09f, 0.6f, 0.1f), zombi ? ten : giysi);
        Transform solBacak = Uzuv("Bacak_Sol", g, new Vector3(-0.09f, 0.88f, 0), new Vector3(0.13f, 0.88f, 0.14f), pantolon);
        Transform sagBacak = Uzuv("Bacak_Sag", g, new Vector3(0.09f, 0.88f, 0), new Vector3(0.13f, 0.88f, 0.14f), pantolon);

        GeciciGovde anim = g.gameObject.AddComponent<GeciciGovde>();
        Ayarla(anim, ("solKol", solKol), ("sagKol", sagKol), ("solBacak", solBacak), ("sagBacak", sagBacak), ("zombi", zombi));
    }

    // Pivotu üst uçta olan uzuv (omuz, kalça); kutu aşağı sarkar.
    static Transform Uzuv(string ad, Transform ust, Vector3 yerelPivot, Vector3 boyut, Material m)
    {
        Transform pivot = Bos(ad, ust, ust.TransformPoint(yerelPivot));
        pivot.localRotation = Quaternion.identity;
        Kutu("Parca", pivot, pivot.TransformPoint(new Vector3(0, -boyut.y / 2, 0)), boyut, m, 0, false);
        return pivot;
    }

    // Kırılabilir: "Saglam" (görünüş + çarpışma) ve başta kapalı "Parcalar".
    // Gerçek çift (ST_X + ST_X_Kirik, Cell Fracture) Modeller'de varsa onlar kullanılır.
    static GameObject KirilabilirKur(string ad, string modelAdi, Vector3 boyut, Vector3Int bolme, float dayaniklilik, GameObject dusecek, Kirilabilir.Tur tur)
    {
        GameObject o = new GameObject(ad);
        Material dis = Malzeme("M_Gecici_Tahta", new Color(0.46f, 0.33f, 0.21f));
        Material ic = Malzeme("M_Gecici_Tahta_Ic", new Color(0.72f, 0.58f, 0.4f));

        Transform saglam = Bos("Saglam", o.transform, Vector3.zero);
        Transform parcalar = Bos("Parcalar", o.transform, Vector3.zero);
        GameObject saglamModel = ModelVarligi(modelAdi);
        GameObject kirikModel = ModelVarligi(modelAdi + "_Kirik");

        if (saglamModel != null)
        {
            Transform s = ModelTak(saglamModel, saglam);
            ModelMateryalleri(s);
            Bounds b = YerelSinir(s);
            BoxCollider kutu = saglam.gameObject.AddComponent<BoxCollider>();
            kutu.center = b.center;
            kutu.size = b.size;
            boyut = b.size;
            Material[] mat = s.GetComponentInChildren<Renderer>().sharedMaterials;
            if (mat.Length > 0 && mat[0] != null) dis = mat[0];
            Material icMat = ModelMateryali(modelAdi.Replace("ST_", "M_") + "_Ic");
            ic = icMat != null ? icMat : dis;
        }

        if (saglamModel != null && kirikModel != null)
        {
            Transform k = ModelTak(kirikModel, parcalar);
            ModelMateryalleri(k);
            foreach (MeshFilter mf in k.GetComponentsInChildren<MeshFilter>())
            {
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mc.convex = true;
                Rigidbody rb = mf.gameObject.AddComponent<Rigidbody>();
                rb.mass = Mathf.Clamp(mf.sharedMesh.bounds.size.x * mf.sharedMesh.bounds.size.y * mf.sharedMesh.bounds.size.z * 600f, 0.5f, 20f);
            }
            // Parçalar doğrudan "Parcalar"ın çocukları olsun (küçülme animasyonu onları gezer).
            List<Transform> liste = new List<Transform>();
            foreach (Transform p in k) liste.Add(p);
            foreach (Transform p in liste) p.SetParent(parcalar, true);
            Object.DestroyImmediate(k.gameObject);
        }
        else
        {
            // Kırık sürüm (Cell Fracture) yoksa: aynı ölçüde ızgara parçalar. Sağlam model de yoksa geçici görünüş.
            // "Gecici_..._Kirik" adı, kırık model gelince prefabın yeniden kurulmasını sağlar.
            Transform g = Bos("Gecici_" + modelAdi, saglam, Vector3.zero);
            if (saglamModel != null) g.name = "Gecici_" + modelAdi + "_Kirik";
            else if (ad == "Barikat")
            {
                for (int i = 0; i < 5; i++)
                {
                    float y = 0.25f + i * 0.43f;
                    Transform tahta = Kutu("Tahta_" + i, g, new Vector3(0, y, (i % 2 == 0 ? 0.04f : -0.04f)), new Vector3(boyut.x, 0.36f, 0.08f), dis, 0, false).transform;
                    tahta.localRotation = Quaternion.Euler(0, 0, (i % 2 == 0 ? 2.5f : -2f));
                }
                Kutu("Direk_Sol", g, new Vector3(-1.05f, 1.1f, -0.07f), new Vector3(0.12f, 2.2f, 0.06f), ic, 0, false);
                Kutu("Direk_Sag", g, new Vector3(1.05f, 1.1f, -0.07f), new Vector3(0.12f, 2.2f, 0.06f), ic, 0, false);
            }
            else
            {
                Kutu("Kasa", g, new Vector3(0, boyut.y / 2, 0), boyut * 0.98f, dis, 0, false);
                Kutu("Cita_1", g, new Vector3(0, boyut.y * 0.3f, 0), new Vector3(boyut.x * 1.01f, 0.08f, boyut.z * 1.01f), ic, 0, false);
                Kutu("Cita_2", g, new Vector3(0, boyut.y * 0.75f, 0), new Vector3(boyut.x * 1.01f, 0.08f, boyut.z * 1.01f), ic, 0, false);
            }
            if (saglamModel == null)
            {
                BoxCollider kutu = saglam.gameObject.AddComponent<BoxCollider>();
                kutu.center = new Vector3(0, boyut.y / 2, 0);
                kutu.size = boyut;
            }

            Vector3 p = new Vector3(boyut.x / bolme.x, boyut.y / bolme.y, boyut.z / bolme.z);
            for (int x = 0; x < bolme.x; x++)
            for (int y = 0; y < bolme.y; y++)
            for (int z = 0; z < bolme.z; z++)
            {
                Vector3 merkez = new Vector3(-boyut.x / 2 + (x + 0.5f) * p.x, (y + 0.5f) * p.y, -boyut.z / 2 + (z + 0.5f) * p.z);
                GameObject parca = Kutu($"Parca_{x}{y}{z}", parcalar, merkez, p * 0.97f, (x + y + z) % 2 == 0 ? dis : ic, 0, true);
                Rigidbody rb = parca.AddComponent<Rigidbody>();
                rb.mass = Mathf.Clamp(p.x * p.y * p.z * 600f, 0.5f, 20f);
            }
        }
        parcalar.gameObject.SetActive(false);

        NavMeshObstacle engel = o.AddComponent<NavMeshObstacle>();
        engel.shape = NavMeshObstacleShape.Box;
        engel.center = new Vector3(0, boyut.y / 2, 0);
        engel.size = boyut;
        engel.carving = true;
        engel.carveOnlyStationary = true;

        Kirilabilir k2 = o.AddComponent<Kirilabilir>();
        Ayarla(k2, ("dayaniklilik", dayaniklilik), ("saglam", saglam.gameObject), ("parcalar", parcalar), ("dusecek", dusecek), ("tur", (int)tur));
        KatmanVer(o, Katman.Kirilabilir);
        return o;
    }

    // Market vitrininin camı: tek mermiyle kırılır. Eşik 0,5 m yüksekte, kimse geçemez: NavMesh'i oymasına gerek yok.
    static GameObject VitrinKur()
    {
        GameObject o = KirilabilirKur("VitrinCam", ModelVitrin, new Vector3(3f, 2f, 0.05f), new Vector3Int(4, 3, 1), 20f, null, Kirilabilir.Tur.Cam);
        Object.DestroyImmediate(o.GetComponent<NavMeshObstacle>());
        return o;
    }

    // Kapı kilidi (zincir ve asma kilit): tek mermiyle ya da üç itmeyle kırılır. Pivot kapının ortasında, y 1,0.
    static GameObject KilitKur()
    {
        GameObject o = KirilabilirKur("Kilit", ModelKilit, new Vector3(0.56f, 0.4f, 0.13f), new Vector3Int(3, 2, 1), 20f, null, Kirilabilir.Tur.Kilit);
        // Vuruş kutusu modelden biraz büyük (kat_sozlesme.md); kırılana kadar kapı açıklığının tamamını NavMesh'te kapatır.
        BoxCollider kutu = o.transform.Find("Saglam").GetComponent<BoxCollider>();
        kutu.center = new Vector3(0, -0.08f, 0.11f);
        kutu.size = new Vector3(0.6f, 0.45f, 0.2f);
        NavMeshObstacle engel = o.GetComponent<NavMeshObstacle>();
        engel.center = new Vector3(0, 0.1f, 0);
        engel.size = new Vector3(2.4f, 2.2f, 0.3f);
        return o;
    }

    // Bankodaki el feneri: E ile alınır (FenerAl). Kolay seçilsin diye etkileşim kutusu modelden büyük.
    static GameObject FenerKur()
    {
        GameObject o = new GameObject("Fener");
        BoxCollider alan = o.AddComponent<BoxCollider>();
        alan.isTrigger = true;
        alan.center = new Vector3(0, 0.1f, 0);
        alan.size = new Vector3(0.5f, 0.4f, 0.5f);
        GameObject model = ModelVarligi(ModelFener);
        if (model != null) ModelMateryalleri(ModelTak(model, o.transform));
        else
        {
            Transform g = Bos("Gecici_" + ModelFener, o.transform, Vector3.zero);
            Kutu("Govde", g, Vector3.zero, new Vector3(0.05f, 0.05f, 0.19f), Malzeme("M_Gecici_Fener", new Color(0.7f, 0.12f, 0.1f)), 0, false);
            Kutu("Cam", g, new Vector3(0, 0, 0.1f), new Vector3(0.06f, 0.06f, 0.02f), Malzeme("M_Gecici_Fener_Cam", Color.white, new Color(1.5f, 1.4f, 1f)), 0, false);
        }
        o.AddComponent<FenerAl>();
        KatmanVer(o, Katman.Etkilesim);
        return o;
    }

    static GameObject MermiKutusuKur()
    {
        GameObject o = new GameObject("MermiKutusu");
        BoxCollider alan = o.AddComponent<BoxCollider>();
        alan.isTrigger = true;
        alan.center = new Vector3(0, 0.4f, 0);
        alan.size = new Vector3(0.9f, 0.8f, 0.9f);
        Material m = Malzeme("M_MermiKutusu", new Color(0.33f, 0.37f, 0.16f), new Color(0.12f, 0.1f, 0.02f));
        Material serit = Malzeme("M_MermiKutusu_Serit", new Color(0.9f, 0.75f, 0.25f), new Color(0.5f, 0.38f, 0.08f));
        Kutu("Kutu", o.transform, new Vector3(0, 0.12f, 0), new Vector3(0.34f, 0.22f, 0.22f), m, 0, false);
        Kutu("Serit", o.transform, new Vector3(0, 0.15f, 0), new Vector3(0.35f, 0.05f, 0.23f), serit, 0, false);
        o.AddComponent<MermiKutusu>();
        KatmanVer(o, Katman.Etkilesim);
        return o;
    }

    static GameObject IlacKur()
    {
        GameObject o = new GameObject("Ilac");
        BoxCollider alan = o.AddComponent<BoxCollider>();
        alan.isTrigger = true;
        alan.center = new Vector3(0, 0.12f, 0);
        alan.size = new Vector3(0.6f, 0.4f, 0.6f);
        GameObject model = ModelVarligi(ModelIlac);
        if (model != null)
        {
            ModelMateryalleri(ModelTak(model, o.transform));
            Isik("Isik", o.transform, new Vector3(0, 0.45f, 0.35f), new Color(0.75f, 1f, 0.6f), 1.2f, 2.5f);
            o.AddComponent<Ilac>();
            KatmanVer(o, Katman.Etkilesim);
            return o;
        }
        Transform g = Bos("Gecici_" + ModelIlac, o.transform, Vector3.zero);
        Material kutu = Malzeme("M_Ilac", new Color(0.9f, 0.92f, 0.88f), new Color(0.25f, 0.45f, 0.3f));
        Material hac = Malzeme("M_Ilac_Hac", new Color(0.8f, 0.1f, 0.08f), new Color(0.6f, 0.05f, 0.03f));
        Kutu("Kutu", o.transform, new Vector3(0, 0.07f, 0), new Vector3(0.2f, 0.14f, 0.12f), kutu, 0, false);
        Kutu("Hac_Dikey", o.transform, new Vector3(0, 0.07f, -0.061f), new Vector3(0.025f, 0.08f, 0.005f), hac, 0, false);
        Kutu("Hac_Yatay", o.transform, new Vector3(0, 0.07f, -0.061f), new Vector3(0.08f, 0.025f, 0.005f), hac, 0, false);
        Isik("Isik", o.transform, new Vector3(0, 0.5f, -0.3f), new Color(0.6f, 1f, 0.7f), 1.2f, 2.5f);
        o.AddComponent<Ilac>();
        KatmanVer(o, Katman.Etkilesim);
        return o;
    }

    // ================= Oyun yöneticisi ve arayüz =================

    static GameObject OyunKur()
    {
        GameObject o = new GameObject("Oyun");
        o.AddComponent<OyunYoneticisi>();
        // Sesler: kısa sesler (havuz), müzik ve telsiz. Klipler ve seviyeler SesAyarlari dosyasında.
        Ayarla(o.AddComponent<Sesler>(), ("ayarlar", AssetDatabase.LoadAssetAtPath<SesAyarlari>(SesAyarYolu)));
        o.AddComponent<OyunMuzigi>();
        o.AddComponent<Telsiz>();
        o.AddComponent<VeronicaSesi>();

        GameObject tuvalObje = new GameObject("Arayuz", typeof(RectTransform));
        tuvalObje.transform.SetParent(o.transform, false);
        tuvalObje.layer = 5; // UI
        Canvas tuval = tuvalObje.AddComponent<Canvas>();
        tuval.renderMode = RenderMode.ScreenSpaceOverlay; // PS1 küçültmesinden etkilenmez
        tuval.sortingOrder = 10;
        CanvasScaler olcek = tuvalObje.AddComponent<CanvasScaler>();
        olcek.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        olcek.referenceResolution = new Vector2(1920, 1080);
        olcek.matchWidthOrHeight = 0.5f;
        Transform t = tuvalObje.transform;

        // Hasar katmanı en altta, ekranın tamamı
        Image hasar = Resim("Hasar_Katmani", t, Tam(), new Color(0.65f, 0f, 0f, 0f));

        // ---- Oyun sırasında ----
        RectTransform oyun = Alan("Oyun_Katmani", t, Tam());
        Text sure = Yazi("Sure", oyun, "08:00", 60, TextAnchor.UpperCenter, Kose(0.5f, 1f, 0, -24, 400, 80));
        PusulaKur(oyun);
        // Bulunulan kat (yalnız hastanede)
        Text katYazi = Yazi("Kat", oyun, "", 38, TextAnchor.UpperRight, Kose(1, 1, -40, -34, 420, 50));
        katYazi.gameObject.SetActive(false);
        // Görev: ilk satır şeritte, tarifi altında
        Text gorev = SeritliYazi("Gorev", oyun, "", 24, Kose(0, 1, 40, -36, 391, 48), out _, 110f);
        gorev.name = "Gorev_Yazi";
        Text gorevTarif = Yazi("Gorev_Tarif", oyun, "", 23, TextAnchor.UpperLeft, Kose(0, 1, 48, -92, 600, 70)); // pusula 740'ta başlar; uzun tarif iki satıra bölünür

        Yazi("Can_Baslik", oyun, "CAN", 22, TextAnchor.LowerLeft, Kose(0, 0, 40, 92, 200, 30)).color = KemikRengi * 0.7f;
        Text canYazi = Yazi("Can", oyun, "100", 46, TextAnchor.LowerLeft, Kose(0, 0, 40, 34, 200, 60));
        Resim("Can_Zemin", oyun, Kose(0, 0, 140, 46, 320, 14), new Color(0, 0, 0, 0.55f));
        RectTransform canDolum = Resim("Can_Dolum", oyun, Kose(0, 0, 140, 46, 320, 14), new Color(0.72f, 0.12f, 0.1f)).rectTransform;

        // Nefes: can barının altında ince çubuk (doluyken soluk). Fener yazısı fener bulununca görünür.
        Image nefesZemin = Resim("Nefes_Zemin", oyun, Kose(0, 0, 140, 34, 320, 5), new Color(0, 0, 0, 0.2f));
        RectTransform nefesDolum = Resim("Nefes_Dolum", oyun, Kose(0, 0, 140, 34, 320, 5), KemikRengi).rectTransform;
        Text fenerYazi = Yazi("Fener", oyun, "FENER [T]", 22, TextAnchor.LowerLeft, Kose(0, 0, 140, 66, 320, 26));
        fenerYazi.gameObject.SetActive(false);

        Yazi("Mermi_Baslik", oyun, "TABANCA", 22, TextAnchor.LowerRight, Kose(1, 0, -40, 92, 300, 30)).color = KemikRengi * 0.7f;
        Text mermi = Yazi("Mermi", oyun, "12 / 36", 46, TextAnchor.LowerRight, Kose(1, 0, -40, 34, 420, 60));
        mermi.horizontalOverflow = HorizontalWrapMode.Overflow;
        mermi.verticalOverflow = VerticalWrapMode.Overflow;

        Text itmeYazi = Yazi("Itme", oyun, "İT", 22, TextAnchor.LowerCenter, Kose(0.5f, 0, 0, 52, 400, 34));
        Resim("Itme_Zemin", oyun, Kose(0.5f, 0, -100, 40, 200, 6, 0f), new Color(0, 0, 0, 0.55f));
        RectTransform itmeDolum = Resim("Itme_Dolum", oyun, Kose(0.5f, 0, -100, 40, 200, 6, 0f), KemikRengi).rectTransform;

        // Nişangah: dört kısa çizgi ve nokta, koyu kenarlı (her zeminde seçilsin)
        RectTransform nisangah = Alan("Nisangah", oyun, Kose(0.5f, 0.5f, 0, 0, 40, 40));
        foreach (Vector4 c in new[] { new Vector4(0, 11, 2, 8), new Vector4(0, -11, 2, 8), new Vector4(11, 0, 8, 2), new Vector4(-11, 0, 8, 2), new Vector4(0, 0, 3, 3) })
            Cizgi("Cizgi", nisangah, new Vector2(c.x, c.y), new Vector2(c.z, c.w), 0, KemikRengi);
        RectTransform vurus = Alan("Vurus_Isareti", oyun, Kose(0.5f, 0.5f, 0, 0, 40, 40));
        foreach (Vector2 c in new[] { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            Cizgi("Cizgi", vurus, c * 12, new Vector2(10, 2.5f), c.x * c.y > 0 ? 45 : -45, new Color(1f, 0.3f, 0.2f));
        vurus.gameObject.SetActive(false);

        Text ipucu = Yazi("Ipucu", oyun, "", 30, TextAnchor.MiddleCenter, Kose(0.5f, 0.5f, 0, -70, 800, 50));
        SeritliYazi("E_Bas", oyun, "E bas", 22, Kose(0.5f, 0.5f, 0, -70, 75, 48, 0f), out Image eBas, 30f);
        eBas.gameObject.SetActive(false);
        Text bildirim = Yazi("Bildirim", oyun, "", 32, TextAnchor.MiddleCenter, Kose(0.5f, 0.5f, 0, 130, 900, 50));
        // Telsiz cümlesinin yazısı: altta, itme göstergesinin üstünde
        Text altYazi = Yazi("Alt_Yazi", oyun, "", 30, TextAnchor.LowerCenter, Kose(0.5f, 0, 0, 110, 1500, 90));
        altYazi.color = SicakRenk;

        Text kilitIpucu = Yazi("Kilit_Ipucu", oyun, "Bakmak için ekrana tıkla", 28, TextAnchor.MiddleCenter, Kose(0.5f, 0.5f, 0, -200, 800, 44));
        kilitIpucu.color = SicakRenk;
        kilitIpucu.gameObject.SetActive(false);

        // ---- Ana menü: kutusuz; solda başlık ve satırlar, sağda sahne (ev ve lamba) ----
        RectTransform ana = Alan("Menu_Ana", t, Tam());
        Image solGecis = Resim("Sol_Gecis", ana, Tam(), new Color(0.015f, 0.02f, 0.025f, 0.92f));
        solGecis.rectTransform.anchorMax = new Vector2(0.62f, 1f); // dokusu (soldan sağa saydamlaşma) OyunMenusu'nda üretilir
        Resim("Logo", ana, Kose(0, 1, 90, -96, 388, 245), LogoRengi).sprite = ArayuzResmi("T_Arayuz_Logo"); // THE LAST MEDICINE
        Satirlar(ana, 50, ("Başla", MenuSatiri.Eylem.Basla), ("Kontroller", MenuSatiri.Eylem.Kontroller), ("Çıkış", MenuSatiri.Eylem.Cikis));
        MenuIpucu(ana, true, "Enter / tık");

        // ---- Kontroller (ana menüden ve duraklatmadan açılır, açıldığı yere döner) ----
        RectTransform kontroller = Alan("Menu_Kontroller", t, Tam());
        Resim("Karartma", kontroller, Tam(), new Color(0.02f, 0.025f, 0.03f, 0.88f));
        Yazi("Baslik", kontroller, "KONTROLLER", 72, TextAnchor.MiddleLeft, Kose(0, 0.5f, MenuSol, 350, 1100, 100));
        KontrolTablosu(kontroller, 270);
        Satirlar(kontroller, -300, ("Geri", MenuSatiri.Eylem.Geri));
        MenuIpucu(kontroller, false, "Enter / tık", "Esc: geri", -380);

        // ---- Duraklatma ----
        RectTransform duraklat = Alan("Duraklat_Katmani", t, Tam());
        Resim("Karartma", duraklat, Tam(), new Color(0.02f, 0.025f, 0.03f, 0.8f));
        Yazi("Baslik", duraklat, "DURAKLATILDI", 72, TextAnchor.MiddleLeft, Kose(0, 0.5f, MenuSol, 250, 1100, 100));
        Satirlar(duraklat, 120, ("Devam", MenuSatiri.Eylem.Devam), ("Yeniden başlat", MenuSatiri.Eylem.YenidenBaslat),
            ("Kontroller", MenuSatiri.Eylem.Kontroller), ("Ekran sarsıntısı: AÇIK", MenuSatiri.Eylem.Sarsinti), ("Ana menü", MenuSatiri.Eylem.AnaMenu));
        // Alt köşede oyunun can ve itme göstergeleri durur: ipucu satırların hemen altına konur.
        MenuIpucu(duraklat, true, "Enter / tık", "Esc: devam      R: yeniden başlat      T: sarsıntı", -215);

        // ---- Bitiş ----
        RectTransform bitis = Alan("Bitis_Katmani", t, Tam());
        Resim("Karartma", bitis, Tam(), new Color(0.02f, 0.025f, 0.03f, 0.82f));
        Text bitisBaslik = Yazi("Baslik", bitis, "", 100, TextAnchor.MiddleLeft, Kose(0, 0.5f, MenuSol, 250, 1500, 130));
        Text bitisAciklama = Yazi("Aciklama", bitis, "", 34, TextAnchor.MiddleLeft, Kose(0, 0.5f, MenuSol + 4, 145, 1500, 50));
        Text bitisDetay = Yazi("Detay", bitis, "", 28, TextAnchor.MiddleLeft, Kose(0, 0.5f, MenuSol + 4, 90, 1400, 44));
        bitisDetay.color = KemikRengi * 0.75f;
        Satirlar(bitis, -10, ("Yeniden başlat", MenuSatiri.Eylem.YenidenBaslat), ("Ana menü", MenuSatiri.Eylem.AnaMenu));
        MenuIpucu(bitis, true, "Enter / tık", "R: yeniden başlat");

        // ---- Perde: en üstte; "Başla"da ve yeniden başlatmada ekranı karartır (MenuKamera) ----
        Image perde = Resim("Perde", t, Tam(), new Color(0, 0, 0, 0));
        perde.enabled = false;

        // ---- Final: perdenin de üstünde oyunun adı ve geçme ipucu ----
        RectTransform final = Alan("Final_Katmani", t, Tam());
        Image finalLogo = Resim("Final_Logo", final, Kose(0.5f, 0.5f, 0, 0, 776, 490), LogoRengi);
        finalLogo.sprite = ArayuzResmi("T_Arayuz_Logo");
        Text finalIpucu = Yazi("Final_Ipucu", final, "E / Boşluk: geç", 24, TextAnchor.LowerRight, Kose(1, 0, -48, 36, 500, 40));
        finalIpucu.color = KemikRengi * 0.75f;
        Text acilisYazi = Yazi("Acilis_Yazi", t, "", 34, TextAnchor.LowerCenter, Kose(0.5f, 0, 0, 120, 1500, 90));
        acilisYazi.transform.SetSiblingIndex(perde.transform.GetSiblingIndex());
        // Kötü son: bulanık görüntü perdenin altında, annenin sözü (karanlıkta) üstünde
        RawImage kotuGorus = Alan("Kotu_Gorus", t, Tam()).gameObject.AddComponent<RawImage>();
        kotuGorus.raycastTarget = false;
        kotuGorus.transform.SetSiblingIndex(perde.transform.GetSiblingIndex());
        Text kotuYazi = Yazi("Kotu_Yazi", final, "", 34, TextAnchor.LowerCenter, Kose(0.5f, 0, 0, 120, 1500, 90));
        FinalSahnesi finalSahnesi = o.AddComponent<FinalSahnesi>();
        Ayarla(o.AddComponent<KotuSon>(), ("final", finalSahnesi), ("yazi", kotuYazi), ("perde", perde), ("gorus", kotuGorus));
        Ayarla(o.AddComponent<AcilisSahnesi>(), ("final", finalSahnesi), ("yazi", acilisYazi), ("perde", perde));
        Ayarla(finalSahnesi, ("perde", perde), ("katman", final.gameObject), ("logo", finalLogo), ("ipucu", finalIpucu), ("yazi", kotuYazi));

        Hud hud = tuvalObje.AddComponent<Hud>();
        Ayarla(hud, ("sureYazi", sure), ("canYazi", canYazi), ("canDolum", canDolum), ("mermiYazi", mermi), ("gorevYazi", gorev), ("gorevTarif", gorevTarif), ("eBas", eBas.rectTransform),
            ("ipucuYazi", ipucu), ("bildirimYazi", bildirim), ("altYazi", altYazi), ("itmeYazi", itmeYazi), ("itmeDolum", itmeDolum),
            ("vurusIsareti", vurus.gameObject), ("hasarKatmani", hasar),
            ("nefesDolum", nefesDolum), ("nefesZemin", nefesZemin), ("fenerYazi", fenerYazi), ("katYazi", katYazi),
            ("oyunKatmani", oyun.gameObject), ("kilitIpucu", kilitIpucu.gameObject),
            ("bitisBaslik", bitisBaslik), ("bitisAciklama", bitisAciklama), ("bitisDetay", bitisDetay));

        // Menü: klavyeyi OyunMenusu okur; fare için olay sistemi ve tuvalde ışın atıcı gerekir.
        tuvalObje.AddComponent<GraphicRaycaster>();
        GameObject olay = new GameObject("Olay_Sistemi", typeof(EventSystem), typeof(InputSystemUIInputModule));
        olay.transform.SetParent(o.transform, false);
        MenuKamera menuKamera = o.AddComponent<MenuKamera>();
        Ayarla(menuKamera, ("perde", perde));
        OyunMenusu menu = tuvalObje.AddComponent<OyunMenusu>();
        Ayarla(menu, ("anaEkran", ana.gameObject), ("kontrollerEkrani", kontroller.gameObject), ("duraklatEkrani", duraklat.gameObject),
            ("bitisEkrani", bitis.gameObject), ("solGecis", solGecis), ("kamera", menuKamera));

        foreach (Transform c in tuvalObje.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = 5;

        // Vuruş hissi: isabet kareleri, kovan, kısa sesler, kırık havuzu, sarsıntı ve donma
        VurusEfektleri ef = o.AddComponent<VurusEfektleri>();
        Material parcacik = AssetDatabase.LoadAssetAtPath<Material>($"{MalzemeKlasoru}/M_Vurus_Parcacik.mat");
        if (parcacik == null)
        {
            parcacik = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            parcacik.SetColor("_BaseColor", Color.white);
            AssetDatabase.CreateAsset(parcacik, $"{MalzemeKlasoru}/M_Vurus_Parcacik.mat");
        }
        Ayarla(ef, ("ayarlar", AssetDatabase.LoadAssetAtPath<VurusAyarlari>(VurusAyarYolu)), ("parcacikMalzemesi", parcacik),
            ("beyazMalzeme", Malzeme("M_Vurus_Beyaz", new Color(1f, 0.97f, 0.92f), default, true)));
        oyun.gameObject.SetActive(false);
        kontroller.gameObject.SetActive(false);
        duraklat.gameObject.SetActive(false);
        bitis.gameObject.SetActive(false);
        return o;
    }

    // Sürenin altındaki ince şerit: yön harfleri maskeyle kesilir, hedef işareti üstünde gezer.
    static Pusula PusulaKur(Transform oyun)
    {
        RectTransform serit = Resim("Pusula", oyun, Kose(0.5f, 1f, 0, -100, 440, 30), new Color(0, 0, 0, 0.35f)).rectTransform;
        serit.gameObject.AddComponent<RectMask2D>();
        Yerlesim orta = new Yerlesim { anchor = new Vector2(0.5f, 0.5f), pivot = new Vector2(0.5f, 0.5f), boyut = new Vector2(40, 30) };
        var harfler = new List<Text>();
        foreach (string harf in new[] { "K", "D", "G", "B" }) harfler.Add(Yazi("Yon_" + harf, serit, harf, 22, TextAnchor.MiddleCenter, orta));
        Image hedef = Resim("Hedef", serit, new Yerlesim { anchor = orta.anchor, pivot = orta.pivot, konum = new Vector2(0, -8), boyut = new Vector2(14, 12) }, SicakRenk);
        Image evSimgesi = Resim("Ev_Simgesi", serit, new Yerlesim { anchor = orta.anchor, pivot = orta.pivot, konum = new Vector2(0, 4), boyut = new Vector2(18, 18) }, new Color(0.8f, 0.85f, 0.9f));
        hedef.transform.SetAsLastSibling(); // hedef işareti ev simgesinin üstünde kalır
        Text mesafe = Yazi("Pusula_Mesafe", oyun, "", 22, TextAnchor.UpperCenter, Kose(0.5f, 1f, 0, -134, 160, 26));
        Image ok = Resim("Yukari_Ok", mesafe.transform, new Yerlesim { anchor = orta.anchor, pivot = orta.pivot, konum = new Vector2(52, 2), boyut = new Vector2(16, 16) }, SicakRenk);
        Pusula p = serit.gameObject.AddComponent<Pusula>();
        Ayarla(p, ("serit", serit), ("hedefIsareti", hedef), ("evSimgesi", evSimgesi), ("mesafeYazi", mesafe), ("yukariOk", ok));
        var so = new SerializedObject(p);
        SerializedProperty dizi = so.FindProperty("yonler");
        dizi.arraySize = harfler.Count;
        for (int i = 0; i < harfler.Count; i++) dizi.GetArrayElementAtIndex(i).objectReferenceValue = harfler[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        return p;
    }

    // Ana menünün kadrajı: kamera sokakta durur, eve ve yanan lambaya bakar; solu (başlığın yeri) karanlık kalır.
    static void MenuKameraYerlestir(MenuKamera kamera, Transform ev)
    {
        if (kamera == null) return;
        Vector3 kapi = ev != null ? ev.TransformPoint(EvKapiOrtasi) : EvKapisi;
        Vector3 ileri = ev != null ? ev.forward : Vector3.forward; // evin önü: sokak
        Vector3 sag = ev != null ? ev.right : Vector3.right;
        Vector3 konum = kapi + ileri * MenuKameraYeri.z + sag * MenuKameraYeri.x + Vector3.up * MenuKameraYeri.y;
        Vector3 hedef = kapi + ileri * MenuKameraHedefi.z + sag * MenuKameraHedefi.x + Vector3.up * MenuKameraHedefi.y;
        Ayarla(kamera, ("konum", konum), ("hedef", hedef));
    }

    // CLAUDE.md, "Kontroller" satırı
    static readonly (string tus, string ne)[] KontrolListesi =
    {
        ("W A S D", "Yürü"), ("Fare", "Bak"), ("Shift", "Koş"), (EgilmeMetni.Yer, "Eğil: yavaş ve sessiz"), ("Sol tık", "Ateş et"), ("R", "Şarjör değiştir"),
        ("Sağ tık / F", "İt: zombiyi sersemletir, kilidi zorlar"), ("E", "Kullan (kapı, ilaç, fener)"),
        ("T", "Fener aç / kapat"), ("V", "Birinci / üçüncü şahıs kamera"), ("Esc", "Duraklat"),
    };

    // Kontrol tablosu: soldaki sütun tuşlar, sağdaki işleri. ustKenar: ekran ortasına göre üst kenar.
    static void KontrolTablosu(Transform ust, float ustKenar)
    {
        string tuslar = "", isler = "";
        foreach (var k in KontrolListesi)
        {
            if (k.tus == EgilmeMetni.Yer && !FikirAyarlariHazirla().egilme) continue;
            tuslar += k.tus + "\n";
            isler += k.ne + "\n";
        }
        Vector2 sol = new Vector2(0, 0.5f), ustSol = new Vector2(0, 1);
        Text t1 = Yazi("Tuslar", ust, tuslar, 28, TextAnchor.UpperLeft, new Yerlesim { anchor = sol, pivot = ustSol, konum = new Vector2(MenuSol + 4, ustKenar), boyut = new Vector2(300, 560) });
        t1.gameObject.AddComponent<EgilmeMetni>();
        t1.color = SicakRenk;
        t1.lineSpacing = 1.3f;
        Text t2 = Yazi("Isler", ust, isler, 28, TextAnchor.UpperLeft, new Yerlesim { anchor = sol, pivot = ustSol, konum = new Vector2(MenuSol + 300, ustKenar), boyut = new Vector2(1100, 560) });
        t2.lineSpacing = 1.3f;
    }

    static readonly Color SeritRengi = new Color32(0xD9, 0xD9, 0xD9, 0xFF);
    static readonly Color LogoRengi = new Color32(0xEC, 0xEA, 0xE2, 0xFF);

    // Menü satırları: alt alta, sola yaslı (Figma: 391 x 48 şerit, 60 px arayla).
    static void Satirlar(Transform ust, float ustY, params (string metin, MenuSatiri.Eylem eylem)[] satirlar)
    {
        for (int i = 0; i < satirlar.Length; i++)
        {
            Text yazi = SeritliYazi("Satir_" + satirlar[i].eylem, ust, satirlar[i].metin, 30, Kose(0, 0.5f, MenuSol, ustY - i * 60, 391, 48), out Image serit);
            serit.raycastTarget = true; // fare şeridin üstüne gelince satır seçilir
            MenuSatiri s = serit.gameObject.AddComponent<MenuSatiri>();
            Ayarla(s, ("eylem", (int)satirlar[i].eylem), ("yazi", yazi), ("serit", serit));
        }
    }

    // Açık şerit ve üstünde siyah büyük harfli yazı; şerit yazıya göre uzar (ArayuzSeridi).
    static Text SeritliYazi(string ad, Transform ust, string metin, int boyut, Yerlesim y, out Image serit, float solma = 235f)
    {
        serit = Resim(ad, ust, y, SeritRengi);
        serit.sprite = ArayuzResmi("T_Arayuz_Serit", 235);
        serit.type = Image.Type.Sliced;
        ArayuzYazi yazi = (ArayuzYazi)Yazi("Yazi", serit.transform, metin, boyut, TextAnchor.MiddleLeft, Kose(0, 0.5f, 8, 0, 1400, y.boyut.y));
        yazi.BuyukHarf = true;
        yazi.color = Color.black;
        yazi.horizontalOverflow = HorizontalWrapMode.Overflow;
        Object.DestroyImmediate(yazi.GetComponent<Outline>()); // siyah yazıda kenar gerekmez
        Ayarla(serit.gameObject.AddComponent<ArayuzSeridi>(), ("yazi", yazi), ("enAz", y.boyut.x), ("solma", solma));
        return yazi;
    }

    // Alt ipucu: "Seçimi değiştir W/S" şeridi, onay simgesi ve kalan tuşlar. ortaY verilirse ekran ortasına göre o yükseklikte.
    static void MenuIpucu(Transform ust, bool secim, string onay, string ek = "", float ortaY = float.NaN)
    {
        bool alt = float.IsNaN(ortaY);
        float x = MenuSol;
        Yerlesim Yer(float en, float boy) => alt ? Kose(0, 0, x, 70 + (48 - boy) / 2, en, boy) : Kose(0, 0.5f, x, ortaY, en, boy);
        if (secim)
        {
            Text t = SeritliYazi("Tus_Ipucu", ust, "Seçimi değiştir  W/S", 22, Yer(220, 48), out Image serit, 110f);
            x += Mathf.Max(220, t.preferredWidth + 16f + 110f * 0.67f) + 33;
        }
        Resim("Onay", ust, Yer(48, 48), LogoRengi).sprite = ArayuzResmi("T_Arayuz_Onay");
        x += 62;
        Text o = Yazi("Tus_Onay", ust, onay + (ek == "" ? "" : "      " + ek), 22, TextAnchor.MiddleLeft, Yer(1300, 48));
        o.color = KemikRengi * 0.75f;
    }

    // sagKenar: resmin sağında genişletilmeden bırakılacak kısım (px)
    static Sprite ArayuzResmi(string ad, float sagKenar = 0)
    {
        string yol = $"{ArayuzKlasoru}/{ad}.png";
        if (AssetImporter.GetAtPath(yol) is TextureImporter i && (i.textureType != TextureImporterType.Sprite || i.mipmapEnabled || i.spriteBorder.z != sagKenar || i.textureCompression != TextureImporterCompression.Uncompressed))
        {
            i.textureType = TextureImporterType.Sprite;
            i.spriteImportMode = SpriteImportMode.Single;
            i.spriteBorder = new Vector4(0, 0, sagKenar, 0);
            i.mipmapEnabled = false;
            i.alphaIsTransparency = true;
            i.wrapMode = TextureWrapMode.Clamp;
            i.filterMode = FilterMode.Bilinear;
            i.npotScale = TextureImporterNPOTScale.None;
            i.textureCompression = TextureImporterCompression.Uncompressed;
            i.SaveAndReimport();
        }
        Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(yol);
        if (s == null) Debug.LogError($"Oynanışı Kur: {yol} yok (arayüz teslimindeki Arayuz/ klasörü kopyalanmalı).");
        return s;
    }

    // Trajan. Yedek font adı boşaltılır: eksik harf başka fontla çizilmesin (ArayuzYazi eksikleri zaten çevirir).
    static Font ArayuzFontu()
    {
        string yol = ArayuzKlasoru + "/Trajan-Regular.ttf";
        if (AssetImporter.GetAtPath(yol) is TrueTypeFontImporter i && (i.fontReferences.Length > 0 || i.fontNames.Length != 1 || !i.includeFontData))
        {
            i.includeFontData = true;
            i.fontNames = new[] { i.fontTTFName };
            i.fontReferences = new Font[0];
            i.SaveAndReimport();
        }
        Font f = AssetDatabase.LoadAssetAtPath<Font>(yol);
        if (f == null) Debug.LogError($"Oynanışı Kur: {yol} yok (arayüz teslimindeki Arayuz/ klasörü kopyalanmalı).");
        return f;
    }

    // ================= UI yardımcıları =================

    struct Yerlesim { public Vector2 anchor, pivot, konum, boyut; public bool tam; }

    static Yerlesim Tam() => new Yerlesim { tam = true };

    // anchor noktası (ax, ay), o noktaya göre konum ve boyut. pivotX boşsa anchor ile aynı.
    static Yerlesim Kose(float ax, float ay, float x, float y, float w, float h, float pivotX = -1)
        => new Yerlesim { anchor = new Vector2(ax, ay), pivot = new Vector2(pivotX < 0 ? ax : pivotX, ay), konum = new Vector2(x, y), boyut = new Vector2(w, h) };

    static RectTransform Alan(string ad, Transform ust, Yerlesim y)
    {
        RectTransform rt = new GameObject(ad, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(ust, false);
        if (y.tam)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }
        else
        {
            rt.anchorMin = rt.anchorMax = y.anchor;
            rt.pivot = y.pivot;
            rt.anchoredPosition = y.konum;
            rt.sizeDelta = y.boyut;
        }
        return rt;
    }

    static Text Yazi(string ad, Transform ust, string metin, int boyut, TextAnchor hiza, Yerlesim y)
    {
        Text t = Alan(ad, ust, y).gameObject.AddComponent<ArayuzYazi>();
        t.font = ArayuzFontu();
        t.text = metin;
        t.fontSize = boyut;
        t.alignment = hiza;
        t.color = KemikRengi;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Outline kenar = t.gameObject.AddComponent<Outline>();
        kenar.effectColor = new Color(0, 0, 0, 0.8f);
        kenar.effectDistance = new Vector2(2, -2);
        return t;
    }

    static Image Resim(string ad, Transform ust, Yerlesim y, Color renk)
    {
        Image i = Alan(ad, ust, y).gameObject.AddComponent<Image>();
        i.color = renk;
        i.raycastTarget = false;
        return i;
    }

    static void Cizgi(string ad, Transform ust, Vector2 konum, Vector2 boyut, float aci, Color renk)
    {
        RectTransform rt = Alan(ad, ust, new Yerlesim { anchor = new Vector2(0.5f, 0.5f), pivot = new Vector2(0.5f, 0.5f), konum = konum, boyut = boyut });
        rt.localRotation = Quaternion.Euler(0, 0, aci);
        Image i = rt.gameObject.AddComponent<Image>();
        i.color = renk;
        i.raycastTarget = false;
        Outline kenar = rt.gameObject.AddComponent<Outline>();
        kenar.effectColor = new Color(0, 0, 0, 0.75f);
        kenar.effectDistance = new Vector2(1.5f, -1.5f);
    }

    // ================= Genel yardımcılar =================

    static bool KatmanlarHazir()
    {
        string eksik = "";
        foreach (string ad in new[] { "Zemin", "Engel", "Oyuncu", "Dusman", "Kirilabilir", "Mermi", "Etkilesim" })
            if (LayerMask.NameToLayer(ad) < 0) eksik += ad + " ";
        bool etiket = System.Array.IndexOf(UnityEditorInternal.InternalEditorUtility.tags, "Dusman") >= 0;
        if (eksik == "" && etiket) return true;
        Debug.LogError($"Oynanışı Kur: SAHNE.md'deki katmanlar/etiket eksik ({eksik}{(etiket ? "" : "etiket Dusman")}). " +
                       "Project Settings > Tags and Layers'a ekleyin (dünya sohbetinin işi), sonra yeniden çalıştırın.");
        return false;
    }

    static Transform Bos(string ad, Transform ust, Vector3 dunyaKonumu)
    {
        Transform t = new GameObject(ad).transform;
        t.SetParent(ust, false);
        t.position = dunyaKonumu;
        return t;
    }

    static GameObject Kutu(string ad, Transform ust, Vector3 dunyaKonumu, Vector3 boyut, Material m, int katman, bool carpisma = true)
    {
        GameObject k = GameObject.CreatePrimitive(PrimitiveType.Cube);
        k.name = ad;
        k.transform.SetParent(ust, false);
        k.transform.position = dunyaKonumu;
        k.transform.localScale = boyut;
        k.GetComponent<Renderer>().sharedMaterial = m;
        if (!carpisma) Object.DestroyImmediate(k.GetComponent<Collider>());
        k.layer = katman;
        return k;
    }

    static void Isik(string ad, Transform ust, Vector3 dunyaKonumu, Color renk, float siddet, float menzil)
    {
        Light l = new GameObject(ad).AddComponent<Light>();
        l.transform.SetParent(ust, false);
        l.transform.position = dunyaKonumu;
        l.type = LightType.Point;
        l.color = renk;
        l.intensity = siddet;
        l.range = menzil;
        l.shadows = LightShadows.None;
    }

    static GameObject Koy(GameObject prefab, Transform ust, Vector3 konum, float yon)
    {
        GameObject o = (GameObject)PrefabUtility.InstantiatePrefab(prefab, ust);
        o.transform.SetPositionAndRotation(konum, Quaternion.Euler(0, yon, 0));
        return o;
    }

    // Projedeki bir modeli (FBX) yuvaya takar; prefab bağlantısı çözülür ki bileşen eklenebilsin.
    static Transform ModelTak(GameObject model, Transform yuva)
    {
        GameObject o = (GameObject)PrefabUtility.InstantiatePrefab(model, yuva);
        PrefabUtility.UnpackPrefabInstance(o, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        o.name = model.name;
        o.transform.localPosition = Vector3.zero;
        o.transform.localRotation = Quaternion.identity;
        KarakterKurali.AnimatorBagla(o.transform); // birleştirme (dünya sohbeti): karakter modeline Animator denetleyicisi
        return o.transform;
    }

    // Prefablar/Malzeme içinde yoksa oluşturur; varsa (Inspector'da değiştirilmiş olabilir) dokunmaz.
    static Material Malzeme(string ad, Color renk, Color isik = default, bool isiksiz = false)
    {
        string yol = $"{MalzemeKlasoru}/{ad}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (m != null) return m;
        m = new Material(Shader.Find(isiksiz ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", renk);
        if (!isiksiz)
        {
            m.SetFloat("_Smoothness", 0.1f);
            if (isik != default)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", isik);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
        }
        AssetDatabase.CreateAsset(m, yol);
        return m;
    }

    // Modeller klasöründe adı birebir eşleşen model (FBX)
    static GameObject ModelVarligi(string ad)
    {
        if (!AssetDatabase.IsValidFolder(ModelKlasoru)) return null;
        // Önce klasörün kendisi: Eski/ altında aynı adlı yedek olabilir.
        GameObject dogrudan = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelKlasoru}/{ad}.fbx");
        if (dogrudan != null) return dogrudan;
        foreach (string guid in AssetDatabase.FindAssets(ad + " t:GameObject", new[] { ModelKlasoru }))
        {
            string yol = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(yol) == ad) return AssetDatabase.LoadAssetAtPath<GameObject>(yol);
        }
        return null;
    }

    // Modelin materyal yuvalarını adlarıyla bağlar (Şehri Yerleştir'in kuralı): Materyaller'de M_Ad varsa o,
    // yoksa Prefablar/Malzeme/Model'de T_Ad dokusuyla mat bir materyal. "_Isik" ekli yuvalar ışır, dokusu eksiz addır.
    static void ModelMateryalleri(Transform model)
    {
        foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
        {
            Material[] liste = r.sharedMaterials;
            for (int i = 0; i < liste.Length; i++)
            {
                if (liste[i] == null) continue;
                Material m = ModelMateryali(liste[i].name);
                if (m != null) liste[i] = m;
            }
            r.sharedMaterials = liste;
        }
    }

    static Material ModelMateryali(string ad)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>($"{DunyaMateryalKlasoru}/{ad}.mat");
        if (m != null) return m;
        string yol = $"{ModelMalzemeKlasoru}/{ad}.mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (m != null) return m;
        bool isiyan = ad.EndsWith("_Isik");
        string dokuAdi = "T_" + (isiyan ? ad.Substring(0, ad.Length - 5) : ad).Substring(2);
        Texture2D doku = Doku(dokuAdi);
        if (doku == null) doku = Doku(dokuAdi + "_1"); // M_Zombi: tek T_Zombi yok, kıyafetler T_Zombi_1..5
        if (doku == null) return null;
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetTexture("_BaseMap", doku);
        m.SetFloat("_Smoothness", 0);
        m.SetFloat("_SpecularHighlights", 0);
        m.SetFloat("_EnvironmentReflections", 0);
        m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
        m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
        if (isiyan)
        {
            m.SetTexture("_EmissionMap", doku);
            m.SetColor("_EmissionColor", Color.white * 1.5f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        Directory.CreateDirectory(ModelMalzemeKlasoru);
        AssetDatabase.CreateAsset(m, yol);
        return m;
    }

    static Texture2D Doku(string ad)
    {
        if (!AssetDatabase.IsValidFolder(ModelKlasoru)) return null;
        foreach (string guid in AssetDatabase.FindAssets(ad + " t:Texture2D", new[] { ModelKlasoru }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(p) == ad) return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }
        return null;
    }

    // "Sehir" kökü altında adı verilen obje (Şehri Yerleştir'in koyduğu model ya da modelin içindeki işaret)
    static Transform SahneModeli(string ad) => Isaret(ad);

    static Transform Isaret(string ad)
    {
        GameObject sehir = GameObject.Find("/Sehir");
        return sehir != null ? Bul(sehir.transform, ad) : null;
    }

    // Adı "onek"le başlayan bütün işaretler, ada göre sıralı (Isaret_Zombi_K1_1, _2 ...)
    static List<Transform> Isaretler(string onek)
    {
        GameObject sehir = GameObject.Find("/Sehir");
        return sehir == null ? new List<Transform>()
            : sehir.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(onek)).OrderBy(t => t.name, System.StringComparer.Ordinal).ToList();
    }

    static Vector3 Yer(string isaretAdi, Vector3 varsayilan)
    {
        Transform t = Isaret(isaretAdi);
        return t != null ? t.position : varsayilan;
    }

    static float YerYonu(string isaretAdi, float varsayilan)
    {
        Transform t = Isaret(isaretAdi);
        return t != null ? t.eulerAngles.y : varsayilan;
    }

    // Noktayı altındaki yüzeye oturtur (kaldırım 0,15 m yüksekte).
    static Vector3 YereOturt(Vector3 nokta)
    {
        if (Physics.Raycast(nokta + Vector3.up * 2.5f, Vector3.down, out RaycastHit carpma, 5f, Katman.GorusKesen, QueryTriggerInteraction.Ignore))
            return carpma.point;
        return nokta;
    }

    static Transform Bul(Transform kok, string ad)
    {
        if (kok.name == ad) return kok;
        foreach (Transform c in kok)
        {
            Transform t = Bul(c, ad);
            if (t != null) return t;
        }
        return null;
    }

    static Bounds YerelSinir(Transform t)
    {
        Bounds b = new Bounds();
        bool ilk = true;
        foreach (MeshFilter mf in t.GetComponentsInChildren<MeshFilter>())
        {
            Bounds mb = mf.sharedMesh.bounds;
            foreach (Vector3 kose in new[] { mb.min, mb.max, new Vector3(mb.min.x, mb.min.y, mb.max.z), new Vector3(mb.max.x, mb.max.y, mb.min.z) })
            {
                Vector3 p = t.InverseTransformPoint(mf.transform.TransformPoint(kose));
                if (ilk) { b = new Bounds(p, Vector3.zero); ilk = false; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }

    static void KatmanVer(GameObject o, int katman)
    {
        foreach (Transform t in o.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = katman;
    }

    static void DiziYaz(Object hedef, string alan, List<Object> degerler)
    {
        var so = new SerializedObject(hedef);
        SerializedProperty dizi = so.FindProperty(alan);
        dizi.arraySize = degerler.Count;
        for (int i = 0; i < degerler.Count; i++) dizi.GetArrayElementAtIndex(i).objectReferenceValue = degerler[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void YazilariYaz(Object hedef, string alan, params string[] yazilar)
    {
        var so = new SerializedObject(hedef);
        SerializedProperty dizi = so.FindProperty(alan);
        dizi.arraySize = yazilar.Length;
        for (int i = 0; i < yazilar.Length; i++) dizi.GetArrayElementAtIndex(i).stringValue = yazilar[i];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void KonumlariYaz(Object hedef, string alan, IEnumerable<Vector3> konumlar)
    {
        var so = new SerializedObject(hedef);
        SerializedProperty dizi = so.FindProperty(alan);
        dizi.arraySize = 0;
        foreach (Vector3 k in konumlar)
        {
            dizi.arraySize++;
            dizi.GetArrayElementAtIndex(dizi.arraySize - 1).vector3Value = k;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // Özel (SerializeField) alanlara editörden değer yazar.
    static void Ayarla(Object hedef, params (string alan, object deger)[] alanlar)
    {
        SerializedObject so = new SerializedObject(hedef);
        foreach (var (alan, deger) in alanlar)
        {
            SerializedProperty p = so.FindProperty(alan);
            if (p == null)
            {
                Debug.LogError($"Oynanışı Kur: {hedef.GetType().Name} içinde '{alan}' alanı yok.");
                continue;
            }
            switch (deger)
            {
                case null: p.objectReferenceValue = null; break;
                case Object o: p.objectReferenceValue = o; break;
                case bool b: p.boolValue = b; break;
                case int i: p.intValue = i; break;
                case float f: p.floatValue = f; break;
                case Vector3 v: p.vector3Value = v; break;
                case string s: p.stringValue = s; break;
            }
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
