using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Menü: Oyun > Ortamı Kur (sıra: Şehri Yerleştir, Oynanışı Kur, Ortamı Kur)
/// "Ortam" kökünü baştan kurar; "Sehir" ve "Oynanis" köklerine dokunmaz. Tekrar çalışınca aynı sonuç çıkar.
///   - Malzemeler, küçük dokular ve meshler: Assets/_Oyun/Ortam/ (her çalışmada yeniden yazılır)
///   - Ayar dosyası: Assets/_Oyun/Ortam/OrtamAyarlari.asset (yoksa varsayılanlarla oluşur; varsa yalnız eksikleri eklenir)
///   - Yanan her sokak lambasına (adı Lamba_ ile başlayan): ışık hüzmesi, sisteki hale, ıslak asfalt yansıması, havada toz
///   - Polis, ambulans ve kırmızı haça hale; parlayan materyallere (kadran, eczane haçı, neon) hale
///   - Varil ateşine alev, kıvılcım, duman ve hale; evin pencerelerine içeriden soğuk parıltı
///   - Oyuncuyu izleyen yer sisi ve uçuşan kağıt/yaprak; ortam sesleri (Assets/_Oyun/Ortam/Sesler)
///   - Hastanenin üst katları: modeldeki Isaret_Isik_K1_* ve K2_* noktalarına ışık ve tavan levhası, ilaca parıltı,
///     ön yüze birkaç ışıklı pencere. Haçın yeri modelden okunur (kat_sozlesme.md)
/// Üst kat ışıkları dışında ışık eklemez: şehrin ışıklarının davranışını OrtamYonetici oyun sırasında değiştirir.
/// Diğer menüler: Oyun > Ortam > Görüntüleri Al, Seçenek Görüntüleri, Işık Bütçesi.
public static class OrtamKur
{
    const string SahneYolu = "Assets/_Oyun/Sahneler/Sehir.unity";
    const string Klasor = "Assets/_Oyun/Ortam";
    const string AyarYolu = Klasor + "/OrtamAyarlari.asset";
    const string SesKlasoru = Klasor + "/Sesler";
    const float Goz = 1.6f;

    [MenuItem("Oyun/Ortamı Kur")]
    public static void Calistir()
    {
        foreach (string k in new[] { Klasor, Klasor + "/Materyaller", Klasor + "/Meshler", Klasor + "/Dokular", SesKlasoru })
            Directory.CreateDirectory(k);
        AssetDatabase.Refresh();

        OrtamAyarlari ayar = AyarlariBul();
        GameObject sehir = GameObject.Find("/Sehir");
        if (sehir == null) { Debug.LogError("[Ortam] Sehir kökü yok: önce Oyun > Şehri Yerleştir."); return; }
        SesleriAl(ayar);

        // Dokular ve malzemeler
        Texture2D tozDoku = Doku("T_Ortam_Toz", TozDokusu());
        Texture2D ucusanDoku = Doku("T_Ortam_Ucusan", UcusanDokusu());
        Texture2D alevDoku = Doku("T_Ortam_Alev", AlevDokusu());
        Texture2D dumanDoku = Doku("T_Ortam_Duman", DumanDokusu());
        Material gok = Malzeme("M_Ortam_Gokyuzu", "Oyun/Ortam Gokyuzu");
        Material sisAlt = Malzeme("M_Ortam_YerSisi_Alt", "Oyun/Ortam Yer Sisi");
        Material sisUst = Malzeme("M_Ortam_YerSisi_Ust", "Oyun/Ortam Yer Sisi");
        Material huzme = Malzeme("M_Ortam_Huzme", "Oyun/Ortam Huzme");
        Material hale = Malzeme("M_Ortam_Hale", "Oyun/Ortam Hale");
        Material haleTepe = Malzeme("M_Ortam_Hale_Tepe", "Oyun/Ortam Hale");
        Material haleHac = Malzeme("M_Ortam_Hale_Hac", "Oyun/Ortam Hale");
        Material haleAtes = Malzeme("M_Ortam_Hale_Ates", "Oyun/Ortam Hale");
        Material yansima = Malzeme("M_Ortam_Yansima", "Oyun/Ortam Islak Yansima");
        Material toz = Malzeme("M_Ortam_Toz", "Oyun/Ortam Parcacik");
        Material ucusan = Malzeme("M_Ortam_Ucusan", "Oyun/Ortam Parcacik");
        Material alev = Malzeme("M_Ortam_Alev", "Oyun/Ortam Parcacik");
        Material kivilcim = Malzeme("M_Ortam_Kivilcim", "Oyun/Ortam Parcacik");
        Material duman = Malzeme("M_Ortam_Duman", "Oyun/Ortam Parcacik");
        Material pencereIc = Malzeme("M_Ortam_PencereIc", "Oyun/Ortam Parcacik");
        Material haleIlac = Malzeme("M_Ortam_Hale_Ilac", "Oyun/Ortam Hale");
        Material haleEvKapi = Malzeme("M_Ortam_Hale_EvKapi", "Oyun/Ortam Hale");
        Material evSizinti = Malzeme("M_Ortam_EvSizinti", "Oyun/Ortam Parcacik");
        haleEvKapi.SetFloat("_Sertlik", 3.6f); haleEvKapi.SetFloat("_Kademe", 0f);
        haleEvKapi.SetFloat("_YakinBas", 8f); haleEvKapi.SetFloat("_YakinBoy", 14f);   // yakında aralığın kendisi görünür, parıltı top gibi durmasın
        haleEvKapi.SetFloat("_Yonlu", 0f);   // sokağın ucundan cephe yandan görünür: parıltı kapının önünde durur, evin arkasını ev örter
        Material esyaIsima = EsyaMalzemesi("M_Ortam_Esya", 0.35f, 0.8f, 0.6f, 0.2f, 0.5f, 0.85f);
        Material ilacIsima = EsyaMalzemesi("M_Ortam_Esya_Ilac", 0.3f, 0.8f, 0f, 0.2f, 0.6f, 0.85f);
        Material sandikIsima = EsyaMalzemesi("M_Ortam_Esya_Sandik", 0.03f, 1f, 0f, 0.2f, 0.6f, 0.7f);
        Material erzakIsima = EsyaMalzemesi("M_Ortam_Erzak", 1f, 0f, 0.85f, 0.75f, 0.7f, 0.85f);
        Material haleEsya = Malzeme("M_Ortam_Hale_Esya", "Oyun/Ortam Hale");
        Material haleErzak = Malzeme("M_Ortam_Hale_Erzak", "Oyun/Ortam Hale");
        haleEsya.SetFloat("_Sertlik", 3f); haleEsya.SetFloat("_Kademe", 0f); haleEsya.SetFloat("_YakinBas", 2f); haleEsya.SetFloat("_YakinBoy", 5f); haleEsya.SetFloat("_SisDirenci", 0.9f);
        haleEsya.SetFloat("_UzakOran", 0.065f); haleEsya.SetFloat("_EnBuyuk", 1.6f); haleEsya.SetFloat("_NabizPayi", 0.8f);
        haleErzak.SetFloat("_Sertlik", 3.6f); haleErzak.SetFloat("_Kademe", 0f); haleErzak.SetFloat("_YakinBas", 9f); haleErzak.SetFloat("_YakinBoy", 14f); haleErzak.SetFloat("_SisDirenci", 0.9f);
        haleErzak.SetFloat("_EnOrani", 1.3f); haleErzak.SetFloat("_NabizPayi", 0.3f);
        Material levha = Malzeme("M_Ortam_KatLambasi", "Oyun/Isiyan Sis Az");
        Material cephePencere = Malzeme("M_Ortam_CephePencere", "Oyun/Isiyan Sis Az");
        haleIlac.SetFloat("_Sertlik", 2.2f);
        haleIlac.SetFloat("_YakinBas", 0.6f);
        levha.SetFloat("_SisDirenci", 0.35f);
        cephePencere.SetTexture("_BaseMap", Doku("T_Ortam_CephePencere", CephePencereDokusu()));
        if (new[] { gok, sisAlt, huzme, hale, yansima, toz }.Any(m => m == null)) return;
        haleTepe.SetFloat("_Sertlik", 2.5f);
        haleHac.SetFloat("_Sertlik", 2.2f);
        hale.SetFloat("_Sertlik", 2.6f);
        haleAtes.SetFloat("_Sertlik", 2.2f);
        haleHac.SetFloat("_YakinBas", 6f);
        Parcacik(toz, tozDoku, BlendMode.One, BlendMode.One, false, 0, 0, RenderQueue.Transparent, 1);
        Parcacik(ucusan, ucusanDoku, BlendMode.One, BlendMode.Zero, true, 0.5f, 1, RenderQueue.AlphaTest, 1);
        Parcacik(alev, alevDoku, BlendMode.One, BlendMode.One, false, 0, 0, RenderQueue.Transparent, 1.5f);
        Parcacik(kivilcim, tozDoku, BlendMode.One, BlendMode.One, false, 0, 0, RenderQueue.Transparent, 1.6f);
        // Duman: önceden çarpılmış saydam (koyu renk üstüne biner), ortam ışığıyla kararır
        Parcacik(duman, dumanDoku, BlendMode.One, BlendMode.OneMinusSrcAlpha, false, 0, 1, RenderQueue.Transparent - 5, 1);
        Parcacik(evSizinti, tozDoku, BlendMode.One, BlendMode.One, false, 0, 0, RenderQueue.Transparent - 20, 1);
        Parcacik(pencereIc, tozDoku, BlendMode.One, BlendMode.One, false, 0, 0, RenderQueue.Transparent, 1);

        // Parlayan yüzeylerin hale malzemeleri (ayar dosyasındaki tabloyla aynı sırada)
        var parlayanMalzemeler = new Material[ayar.parlayanHaleler.Length];
        for (int i = 0; i < parlayanMalzemeler.Length; i++)
        {
            parlayanMalzemeler[i] = Malzeme("M_Ortam_Hale_" + ayar.parlayanHaleler[i].ad, "Oyun/Ortam Hale");
            parlayanMalzemeler[i].SetFloat("_Sertlik", 3f);
            parlayanMalzemeler[i].SetFloat("_YakinBas", 3f);
            parlayanMalzemeler[i].SetFloat("_Yonlu", 1f);   // yüzeyin baktığı yönden görünür
        }

        // Lambaların yerini şehirden oku (yalnız ışığı olan, yani yanan lambalar)
        var lambaIsiklari = new List<(string ad, Light isik)>();
        Transform esyalar = sehir.transform.Find("Esyalar");
        if (esyalar != null)
            foreach (Transform c in esyalar)
                if (c.name.StartsWith("Lamba_") && c.GetComponentInChildren<Light>() is Light l) lambaIsiklari.Add((c.name, l));
        float lambaY = lambaIsiklari.Count > 0 ? lambaIsiklari.Average(x => x.isik.transform.position.y) : 4.9f;

        Mesh koni = MeshKaydet("Ortam_Huzme", KoniMeshi(lambaY - 0.05f, 0.22f, ayar.huzmeAltYaricap, 10));
        Mesh kare = MeshKaydet("Ortam_Hale", HaleMeshi());
        Mesh yansimaMesh = MeshKaydet("Ortam_Yansima", Duzlem(7f));
        Mesh izgara = MeshKaydet("Ortam_YerSisi", SisIzgarasi(80f, 2.5f, 26f, 39f));
        Mesh cam = MeshKaydet("Ortam_Cam", CamMeshi());

        // Kök baştan kurulur
        GameObject eski = GameObject.Find("/Ortam");
        if (eski != null) Object.DestroyImmediate(eski);
        var kok = new GameObject("Ortam");
        kok.SetActive(false); // bağlar kurulunca açılır (OnEnable doğru verilerle çalışsın)
        var yon = kok.AddComponent<OrtamYonetici>();
        yon.ayarlar = ayar;
        yon.gokyuzu = gok;
        yon.yerSisiKatmanlari = new[] { sisAlt, sisUst };
        yon.huzme = huzme; yon.hale = hale; yon.haleTepe = haleTepe; yon.haleHac = haleHac;
        yon.yansima = yansima; yon.toz = toz; yon.ucusan = ucusan;
        yon.haleAtes = haleAtes; yon.alev = alev; yon.kivilcim = kivilcim; yon.duman = duman; yon.pencereIc = pencereIc;
        yon.parlayanMalzemeler = parlayanMalzemeler;

        // Yer sisi: iki katman
        Transform sis = Grup("YerSisi", kok.transform, Vector3.zero);
        // Dört katman kurulur; kaçının açık olduğunu ve yüksekliklerini ayar dosyası belirler (yerSisiKatman)
        Cizici("Alt", sis, izgara, sisAlt, new Vector3(0, ayar.yerSisiYuksekligi, 0));
        Cizici("Ust", sis, izgara, sisUst, new Vector3(0, ayar.yerSisiYuksekligi * 1.8f, 0));
        Cizici("Alt_2", sis, izgara, sisAlt, Vector3.zero);
        Cizici("Ust_2", sis, izgara, sisUst, Vector3.zero);
        yon.yerSisi = sis;

        // Lambalar
        Transform lambalar = Grup("Lambalar", kok.transform, Vector3.zero);
        var kayitlar = new List<OrtamYonetici.Lamba>();
        foreach (var (ad, isik) in lambaIsiklari)
        {
            Vector3 p = isik.transform.position;
            Transform g = Grup(ad, lambalar, p);
            var kayit = new OrtamYonetici.Lamba { ad = ad };
            kayit.huzme = Cizici("Huzme", g, koni, huzme, new Vector3(0, -0.05f, 0));
            kayit.hale = Cizici("Hale", g, kare, hale, new Vector3(0, -0.15f, 0));
            kayit.yansima = Cizici("Yansima", g, yansimaMesh, yansima, new Vector3(0, 0.012f - p.y, 0));
            kayit.toz = TozKur(g, p.y, toz, ayar);
            kayitlar.Add(kayit);
        }
        yon.lambalar = kayitlar.ToArray();

        // Tepe lambaları ve haç
        Transform haleler = Grup("Haleler", kok.transform, Vector3.zero);
        yon.polis = Tepe(sehir.transform, "Esyalar/Araba_Polis", "M_ArabaPolis_Isik", haleler, kare, haleTepe);
        yon.ambulans = Tepe(sehir.transform, "Esyalar/Ambulans", "M_Ambulans_Isik", haleler, kare, haleTepe);
        // Haçın merkezi modelden okunur (eski hastanede y 16, çok katlıda y 28). Hale haçın biraz önünde.
        yon.esyaIsima = esyaIsima; yon.ilacIsima = ilacIsima; yon.haleEsya = haleEsya; yon.sandikIsima = sandikIsima; yon.erzakIsima = erzakIsima; yon.haleErzak = haleErzak;
        yon.haleIlac = haleIlac; yon.cephePencere = cephePencere; yon.haleEvKapi = haleEvKapi; yon.evSizinti = evSizinti;
        Transform hastane = sehir.transform.Find("Yapilar/Hastane");
        if (hastane != null && hastane.Find("ST_Hastane") != null)
        {
            yon.hacMerkezi = HacMerkezi(hastane);
            Cizici("Hac", Grup("Hac", haleler, yon.hacMerkezi + new Vector3(0, 0, -0.4f)), kare, haleHac, Vector3.zero);
        }
        string katRaporu = HastaneKatlariKur(yon, sehir.transform, hastane, kok.transform, cam, kare, levha, haleIlac, cephePencere, ayar);

        // Parlayan yüzeyler (kadran, eczane haçı, neon): materyal adından bulunur
        var cizirtiNoktalari = new List<Vector3> { new Vector3(45, 4.3f, 47.3f) };   // HASTANE tabelası
        var parlayanRapor = new StringBuilder();
        yon.parlayanlar = ParlayanlariKur(sehir.transform, haleler, kare, ayar, parlayanMalzemeler, cizirtiNoktalari, parlayanRapor);

        // Varil ateşleri
        var atesNoktalari = new List<Vector3>();
        yon.atesHaleleri = AtesleriKur(esyalar, kok.transform, kare, ayar, alev, kivilcim, duman, haleAtes, atesNoktalari);

        string evRaporu = GirilenEvleriKur(yon, sehir.transform, kok.transform, kare, haleEvKapi, evSizinti, ayar);
        evRaporu += ErzakYazilari(sehir.transform, ayar);
        evRaporu += ErzakIsimalari(sehir.transform, kok.transform, kare, erzakIsima, haleErzak);
        Debug.Log("[Ortam] Turuncu parıltı: " + EsyaPariltilari(kare, esyaIsima, ilacIsima, sandikIsima, haleEsya));

        // Veronica'nın odalı evi: her odanın görünen lambasına bir ışık (işaret yoksa eski tek odalı ev, bir şey kurulmaz)
        Transform vEv = sehir.transform.Find("Yapilar/Ev_Veronica");
        yon.salonIsigi = OdaIsigiKur(vEv, kok.transform, "Isaret_Isik_Ev_Salon", "Isik_Ev_Salon");
        yon.veronicaOdasiIsigi = OdaIsigiKur(vEv, kok.transform, "Isaret_Isik_Ev_Veronica", "Isik_Ev_Veronica");
        Debug.Log($"[Ortam] Veronica'nın evi: salon ışığı {(yon.salonIsigi != null ? "var" : "YOK")}, Veronica'nın odası {(yon.veronicaOdasiIsigi != null ? "var" : "YOK")}");

        // Evin pencereleri içeriden
        yon.pencereIcKok = PencereIcKur(sehir.transform, kok.transform, cam, pencereIc, out int pencereAdedi);

        // Uçuşan kağıt ve yaprak (oyuncuyu izler)
        yon.ucusanlar = UcusanKur(kok.transform, ucusan, ayar);

        // Ses yuvaları (seviye ve menzil: ses_sozlesme.md)
        Transform sesler = Grup("Sesler", kok.transform, Vector3.zero);
        yon.sesRuzgar = Ses("Ses_Ruzgar", sesler, Vector3.zero, false, 12);
        yon.sesUzak = Ses("Ses_Uzak", sesler, Vector3.zero, false, 12);
        yon.sesHastaneIc = Ses("Ses_Hastane_Ic", sesler, Vector3.zero, false, 12);
        yon.sesFloresan = Ses("Ses_Floresan", sesler, new Vector3(45, 2.9f, 56.3f), true, 10);   // hastane koridoru
        var floresanlar = new List<Vector3> { new Vector3(45, 2.9f, 56.3f) };
        for (int kat = 1; kat <= 2; kat++)
        {
            // Katta bozuk lamba varsa uğultu ondan, yoksa kattaki ilk lambadan gelir
            var k = yon.katIsiklari.Where(x => x.kat == kat).OrderByDescending(x => ayar.katIsiklari[x.satir].titreme == OrtamAyarlari.Titreme.Bozuk).FirstOrDefault();
            if (k != null) floresanlar.Add(k.isik.transform.position); else break;
        }
        yon.floresanNoktalari = floresanlar.ToArray();
        yon.sesTabela = Ses("Ses_Tabela", sesler, cizirtiNoktalari[0], true, 12);
        yon.tabelaNoktalari = cizirtiNoktalari.ToArray();
        yon.atesNoktalari = atesNoktalari.ToArray();
        yon.sesAtes = Enumerable.Range(0, Mathf.Min(2, atesNoktalari.Count))
            .Select(i => Ses("Ses_Ates_" + (i + 1), sesler, atesNoktalari[i], true, 10)).ToArray();

        kok.SetActive(true);
        EditorUtility.SetDirty(ayar);
        foreach (var m in new[] { gok, sisAlt, sisUst, huzme, hale, haleTepe, haleHac, haleAtes, yansima, toz, ucusan, alev, kivilcim, duman, pencereIc, haleIlac, haleEvKapi, evSizinti, esyaIsima, ilacIsima, sandikIsima, erzakIsima, haleEsya, haleErzak, levha, cephePencere }.Concat(parlayanMalzemeler))
            EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(kok.scene);

        int cizici = kok.GetComponentsInChildren<Renderer>(true).Length;
        int parcacik = kok.GetComponentsInChildren<ParticleSystem>(true).Length;
        Debug.Log($"[Ortam] Kuruldu: {lambaIsiklari.Count} lamba ({string.Join(", ", lambaIsiklari.Select(x => x.ad))}), {yon.atesHaleleri.Length} ateş, " +
                  $"{yon.parlayanlar.Length} parlayan hale, {pencereAdedi} iç pencere, {cizici} çizici ({parcacik} parçacık sistemi), yeni ışık {kok.GetComponentsInChildren<Light>(true).Length}. " +
                  $"Bölgeler: {string.Join(", ", ayar.bolgeler.Select(b => b.ad))}. Ayarlar: {AyarYolu}. Sahneyi kaydet (Ctrl+S).\n" +
                  $"Parlayan yüzeyler:\n{parlayanRapor}");
        Debug.Log("[Ortam] Hastane katları: " + katRaporu);
        Debug.Log("[Ortam] Girilen evler: " + evRaporu);
        IsikButcesi();
    }

    // ---------------- Ayarlar ----------------

    static OrtamAyarlari AyarlariBul()
    {
        var a = AssetDatabase.LoadAssetAtPath<OrtamAyarlari>(AyarYolu);
        if (a == null)
        {
            a = ScriptableObject.CreateInstance<OrtamAyarlari>();
            a.bolgeler = VarsayilanBolgeler();
            a.surum = OrtamAyarlari.GuncelSurum;
            AssetDatabase.CreateAsset(a, AyarYolu);
            return a;
        }
        Yukselt(a);
        return a;
    }

    /// Eski ayar dosyasını yükseltir. Elle değiştirilmiş değere dokunmaz: yalnız eski varsayılanda kalmış olanı düzeltir.
    static void Yukselt(OrtamAyarlari a)
    {
        var not = new List<string>();
        if (a.surum < 2)
        {
            // Sürekli sesler çok kısık olmalı (SAHNE.md His; seviyeler ses_sozlesme.md)
            if (Mathf.Approximately(a.ruzgarDuzeyi, 0.25f)) { a.ruzgarDuzeyi = 0.10f; not.Add("rüzgar 0,25 -> 0,10"); }
            if (Mathf.Approximately(a.floresanDuzeyi, 0.3f)) { a.floresanDuzeyi = 0.08f; not.Add("floresan 0,3 -> 0,08"); }
            if (Mathf.Approximately(a.tabelaDuzeyi, 0.3f)) { a.tabelaDuzeyi = 0.12f; not.Add("tabela 0,3 -> 0,12"); }
            if (Mathf.Approximately(a.uzakDuzeyi, 0.35f)) { a.uzakDuzeyi = 0.25f; not.Add("uzak 0,35 -> 0,25"); }
            if (!a.titreyenLambalar.Contains("Lamba_Carsi_3")) { a.titreyenLambalar = a.titreyenLambalar.Append("Lamba_Carsi_3").ToArray(); not.Add("Lamba_Carsi_3 titrer"); }
            a.surum = 2;
        }
        if (a.surum < 3)
        {
            // Zevk kararları (2026-12-22): dört seçenek B. Yalnız ilk halinde (A) duran grup değişir.
            if (Mathf.Approximately(a.huzmeGucu, 0.09f) && Mathf.Approximately(a.huzmeAltYaricap, 1.8f)) { HuzmeB(a); not.Add("hüzme B"); }
            if (Mathf.Approximately(a.yildizYogunlugu, 0.35f)) { YildizB(a); not.Add("yıldız B"); }
            if (a.yerSisiKatman == 2 && Mathf.Approximately(a.yerSisiTitrek, 0f)) { SisB(a); not.Add("yer sisi B"); }
            if (Mathf.Approximately(a.pencereIcGucu, 0f)) { PencereB(a); not.Add("ev penceresi B"); }
            // Yerdeki yansıma artık yerde yatan leke: eski güç (dar çizgi için) fazla gelir
            if (Mathf.Approximately(a.yansimaGucu, 1.4f)) { a.yansimaGucu = 0.45f; not.Add("yansıma 1,4 -> 0,45"); }
            foreach (var p in a.parlayanHaleler)
            {
                if (p.enOrani < 0.01f) p.enOrani = 1f;
                if (p.ad == "Kadran" && Mathf.Approximately(p.boyut, 2.4f) && Mathf.Approximately(p.guc, 0.45f))
                { p.boyut = 1.3f; p.guc = 0.35f; p.yuzeyde = true; not.Add("kadran halesi kadranın üstünde, küçük"); }
                if (p.ad == "Market" && Mathf.Approximately(p.boyut, 2f) && Mathf.Approximately(p.guc, 0.18f))
                { p.boyut = 1.1f; p.enOrani = 2.6f; p.guc = 0.22f; p.yuzeyde = true; not.Add("market halesi tabelanın biçiminde"); }
            }
            a.surum = 3;
        }
        if (a.surum < 4)
        {
            // Çok katlı hastane (kat_sozlesme.md): zemin katın bölgesi kat sınırına (3,6 m) kadar uzar, üst katlar kendi bölgesini alır
            foreach (var b in a.bolgeler)
                if (b.ad == "Hastane_Ici" && Mathf.Approximately(b.boyut.y, 3.4f)) { b.merkez.y = 1.75f; b.boyut.y = 3.7f; not.Add("Hastane_Ici 3,6 m'ye uzadı"); }
            a.surum = 4;
        }
        if (a.surum < 5)
        {
            // F7 onaylandı (24 Aralık, dalga2_sozlesme.md): varsayılan açık
            if (!a.ilacKesintisi) { a.ilacKesintisi = true; not.Add("F7 ışık kesintisi açık"); }
            a.surum = 5;
        }
        if (a.surum < 6) { not.Add("karanlık 2. kat ve kapıdan sızan ev ışığı (24 Aralık, dalga3_sozlesme.md)"); a.surum = 6; }
        if (a.surum < 7)
        {
            not.Add("turuncu parlayan eşyalar, belirgin girilen evler (25 Aralık, efe_notlari_sozlesme.md)");
            if (a.evKapiSiddeti == 5f) a.evKapiSiddeti = 8f;
            if (a.evSizintiGucu == 0.55f) a.evSizintiGucu = 1.1f;
            if (a.evKapiHaleGucu == 1f) a.evKapiHaleGucu = 1.6f;
            if (a.evKapiHaleBoyutu == 2f) a.evKapiHaleBoyutu = 3.4f;
            if (a.evKapiHaleSisDirenci == 0.75f) a.evKapiHaleSisDirenci = 0.9f;
            a.surum = 7;
        }
        // Eksik bölgeler adla eklenir; iç mekanlar (adı _Ici ile biten) en sonda kalır: onlar hepsinin üstüne biner
        var bolgeler = a.bolgeler.ToList();
        foreach (var b in VarsayilanBolgeler())
        {
            if (bolgeler.Any(x => x.ad == b.ad)) continue;
            int ic = bolgeler.FindIndex(x => x.ad.EndsWith("_Ici"));
            bolgeler.Insert(b.ad.EndsWith("_Ici") || ic < 0 ? bolgeler.Count : ic, b);
            not.Add("bölge " + b.ad);
        }
        a.bolgeler = bolgeler.ToArray();
        if (not.Count > 0)
        {
            EditorUtility.SetDirty(a);
            Debug.Log("[Ortam] Ayar dosyası yükseltildi: " + string.Join("; ", not));
        }
    }

    // Sokak: ayar dosyasının kendi sisi (Ev Sokağı). Bölgeler onun üstüne biner. Kimlikler: SAHNE.md, Yollar tablosu.
    static OrtamAyarlari.Bolge[] VarsayilanBolgeler() => new[]
    {
        new OrtamAyarlari.Bolge { ad = "Hastane_Caddesi", merkez = new Vector3(45, 3, -2), boyut = new Vector3(14, 10, 66), yumusaklik = 10,
            sisRengi = new Color(0.15f, 0.19f, 0.235f), sisBaslangici = 2.5f, sisBitisi = 66, ortamRengi = new Color(0.2f, 0.24f, 0.31f), yerSisiCarpani = 1.3f },
        new OrtamAyarlari.Bolge { ad = "Hastane_Onu", merkez = new Vector3(45, 3, 41.5f), boyut = new Vector3(36, 10, 11), yumusaklik = 8,
            sisRengi = new Color(0.19f, 0.18f, 0.2f), sisBaslangici = 3, sisBitisi = 62, ortamRengi = new Color(0.22f, 0.23f, 0.29f), yerSisiCarpani = 1.2f },
        // Çarşı Sokağı (x = -25, z -36..26): kapalı kepenkler, yanıp sönen neon. Sis biraz yoğun ve yeşile çalan gri: neon renkleri öne çıkar.
        new OrtamAyarlari.Bolge { ad = "Carsi_Sokagi", merkez = new Vector3(-25, 3, -5), boyut = new Vector3(14, 10, 62), yumusaklik = 8,
            sisRengi = new Color(0.16f, 0.2f, 0.215f), sisBaslangici = 2.5f, sisBitisi = 60, ortamRengi = new Color(0.2f, 0.245f, 0.3f), yerSisiCarpani = 1.15f },
        // Üst Sokak (z = 30, x -29..49): askeri barikat, varil ateşi. Dumanlı, yakın, koyu sis; ateşin yanında yer sisi az.
        new OrtamAyarlari.Bolge { ad = "Ust_Sokak", merkez = new Vector3(10, 3, 30), boyut = new Vector3(78, 10, 14), yumusaklik = 8,
            sisRengi = new Color(0.175f, 0.175f, 0.185f), sisBaslangici = 2, sisBitisi = 52, ortamRengi = new Color(0.215f, 0.22f, 0.27f), yerSisiCarpani = 0.6f },
        // Meydan (x -8..26, z -34..24): açık alan. Sis daha uzakta biter (kule ve haç okunsun), yerde sis çok.
        new OrtamAyarlari.Bolge { ad = "Meydan", merkez = new Vector3(9, 3, -5), boyut = new Vector3(30, 10, 54), yumusaklik = 10,
            sisRengi = new Color(0.18f, 0.225f, 0.27f), sisBaslangici = 4, sisBitisi = 80, ortamRengi = new Color(0.225f, 0.265f, 0.34f), yerSisiCarpani = 1.5f },
        new OrtamAyarlari.Bolge { ad = "Ev_Ici", merkez = new Vector3(-60, 1.6f, -51.1f), boyut = new Vector3(9.4f, 3.4f, 9.4f), yumusaklik = 0.6f,
            sisRengi = new Color(0.12f, 0.105f, 0.095f), sisBaslangici = 7, sisBitisi = 45, ortamRengi = new Color(0.27f, 0.235f, 0.2f), yerSisiCarpani = 0 },
        new OrtamAyarlari.Bolge { ad = "Hastane_Ici", merkez = new Vector3(45, 1.75f, 58.1f), boyut = new Vector3(35.4f, 3.7f, 21.4f), yumusaklik = 0.6f,
            sisRengi = new Color(0.1f, 0.13f, 0.12f), sisBaslangici = 1.5f, sisBitisi = 26, ortamRengi = new Color(0.16f, 0.2f, 0.19f), yerSisiCarpani = 0 },
        // Üst katlar (göz yüksekliğine göre): 3,6..7,6 ve 7,6'nın üstü. Sis duvar renginden açık: zombi önünde siluet olur.
        new OrtamAyarlari.Bolge { ad = "Hastane_Kat1_Ici", merkez = new Vector3(45, 5.6f, 58.1f), boyut = new Vector3(35.4f, 4f, 21.4f), yumusaklik = 0.8f,
            sisRengi = new Color(0.095f, 0.12f, 0.1f), sisBaslangici = 1.5f, sisBitisi = 27, ortamRengi = new Color(0.13f, 0.16f, 0.15f), yerSisiCarpani = 0 },
        new OrtamAyarlari.Bolge { ad = "Hastane_Kat2_Ici", merkez = new Vector3(45, 10.1f, 58.1f), boyut = new Vector3(35.4f, 5f, 21.4f), yumusaklik = 0.8f,
            sisRengi = new Color(0.075f, 0.1f, 0.13f), sisBaslangici = 2f, sisBitisi = 28, ortamRengi = new Color(0.1f, 0.13f, 0.165f), yerSisiCarpani = 0 },
    };

    // ---------------- Sesler ----------------

    // Ortam sesleri: ses sohbetinin ürettiği dosyalar (Ozgun_Assetler/Ses/Ortam) kendi klasörümüze alınır,
    // içe alma ayarı yazılır ve ayar dosyasının BOŞ yuvalarına bağlanır (elle bağlanmış klibe dokunulmaz).
    static void SesleriAl(OrtamAyarlari a)
    {
        string kaynak = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Ozgun_Assetler/Ses/Ortam"));
        int kopya = 0;
        if (Directory.Exists(kaynak))
            foreach (string dosya in Directory.GetFiles(kaynak).Where(d => d.EndsWith(".ogg") || d.EndsWith(".wav")))
            {
                string hedef = Path.Combine(SesKlasoru, Path.GetFileName(dosya));
                var k = new FileInfo(dosya); var h = new FileInfo(hedef);
                if (h.Exists && h.Length == k.Length && h.LastWriteTimeUtc >= k.LastWriteTimeUtc) continue;
                File.Copy(dosya, hedef, true);
                kopya++;
            }
        if (kopya > 0) AssetDatabase.Refresh();

        var klipler = new Dictionary<string, AudioClip>();
        foreach (string yol in Directory.GetFiles(SesKlasoru).Where(d => d.EndsWith(".ogg") || d.EndsWith(".wav")).Select(d => d.Replace('\\', '/')))
        {
            if (AssetImporter.GetAtPath(yol) is AudioImporter ic)
            {
                var s = ic.defaultSampleSettings;
                // Hepsi yüklenirken açılır: Web'de sıkıştırılmış döngünün ek yerinde boşluk kalmasın (ses_sozlesme.md, içe alma ayarı)
                if (s.loadType != AudioClipLoadType.DecompressOnLoad || s.compressionFormat != AudioCompressionFormat.Vorbis || !Mathf.Approximately(s.quality, 0.6f) || !s.preloadAudioData || ic.forceToMono)
                {
                    s.loadType = AudioClipLoadType.DecompressOnLoad;
                    s.compressionFormat = AudioCompressionFormat.Vorbis;
                    s.quality = 0.6f;
                    s.preloadAudioData = true;
                    ic.defaultSampleSettings = s;
                    ic.forceToMono = false;
                    ic.SaveAndReimport();
                }
            }
            var klip = AssetDatabase.LoadAssetAtPath<AudioClip>(yol);
            if (klip != null) klipler[Path.GetFileNameWithoutExtension(yol)] = klip;
        }
        AudioClip Al(string ad) => klipler.TryGetValue(ad, out AudioClip c) ? c : null;
        if (a.ruzgarSesi == null) a.ruzgarSesi = Al("S_Ruzgar");
        if (a.floresanUgultusu == null) a.floresanUgultusu = Al("S_Floresan");
        if (a.tabelaCizirtisi == null) a.tabelaCizirtisi = Al("S_Tabela_Cizirti");
        if (a.varilAtesSesi == null) a.varilAtesSesi = Al("S_Varil_Ates");
        if (a.hastaneIcSesi == null) a.hastaneIcSesi = Al("S_Hastane_Ic");
        if (a.uzakSesler == null || a.uzakSesler.Length == 0 || a.uzakSesler.All(c => c == null))
            a.uzakSesler = klipler.Where(k => k.Key.StartsWith("S_Uzak_")).OrderBy(k => k.Key).Select(k => k.Value).ToArray();
        EditorUtility.SetDirty(a);
        string Durum(string ad, Object o) => ad + (o != null ? " var" : " BOŞ");
        Debug.Log($"[Ortam] Sesler: {klipler.Count} klip ({SesKlasoru}), {kopya} dosya yenilendi. " +
                  $"{Durum("rüzgar", a.ruzgarSesi)}, {Durum("floresan", a.floresanUgultusu)}, {Durum("tabela", a.tabelaCizirtisi)}, " +
                  $"{Durum("varil ateşi", a.varilAtesSesi)}, {Durum("hastane içi", a.hastaneIcSesi)}, uzak {a.uzakSesler.Count(c => c != null)}.");
    }

    // ---------------- Kurulum parçaları ----------------

    static Transform Grup(string ad, Transform ust, Vector3 dunya)
    {
        var t = new GameObject(ad).transform;
        t.SetParent(ust, false);
        t.position = dunya;
        return t;
    }

    static Renderer Cizici(string ad, Transform ust, Mesh mesh, Material m, Vector3 yerel)
    {
        var go = new GameObject(ad);
        go.transform.SetParent(ust, false);
        go.transform.localPosition = yerel;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = m;
        Sade(r);
        return r;
    }

    // Saydam ortam çizicileri gölge vermez, almaz, ışık sondası kullanmaz
    static void Sade(Renderer r)
    {
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        r.allowOcclusionWhenDynamic = false;
    }

    static void Parcacik(Material m, Texture2D doku, BlendMode kaynak, BlendMode hedef, bool derinlik, float kes, float isiklanma, RenderQueue sira, float guc)
    {
        if (m == null) return;
        m.SetTexture("_MainTex", doku);
        m.SetFloat("_KaynakKarisim", (float)kaynak); m.SetFloat("_HedefKarisim", (float)hedef);
        m.SetFloat("_DerinlikYaz", derinlik ? 1 : 0); m.SetFloat("_Kes", kes); m.SetFloat("_Isiklanma", isiklanma);
        m.SetFloat("_Guc", guc);
        m.renderQueue = (int)sira;
    }

    static OrtamYonetici.TepeLambasi Tepe(Transform sehir, string yol, string materyal, Transform ust, Mesh kare, Material m)
    {
        Transform kaynak = sehir.Find(yol);
        Light l = kaynak != null ? kaynak.GetComponentInChildren<Light>() : null;
        if (l == null) return null;
        Renderer r = Cizici("Hale", Grup(kaynak.name, ust, l.transform.position), kare, m, Vector3.zero);
        return new OrtamYonetici.TepeLambasi { yol = yol, isikMateryali = materyal, hale = r };
    }

    // ---- Parlayan yüzeyler ----

    struct Kume { public Vector3 merkez, normal; public float alan, en, boy; }

    static bool Uyar(string ad, string kalip)
    {
        int y = kalip.IndexOf('*');
        if (y < 0) return ad == kalip;
        string bas = kalip.Substring(0, y), son = kalip.Substring(y + 1);
        return ad.Length >= bas.Length + son.Length && ad.StartsWith(bas) && ad.EndsWith(son);
    }

    /// Bir alt mesh'in üçgenlerini aynı yöne bakan ve birbirine yakın (1,5 m) kümelere ayırır: saat kulesinin dört
    /// kadranı dört küme, tabelanın iki yüzü iki küme olur. Merkez kümenin sınır kutusunun ortasıdır (dünya).
    static List<Kume> YuzeyKumeleri(MeshFilter mf, int alt)
    {
        var sonuc = new List<Kume>();
        Mesh mesh = mf.sharedMesh;
        if (mesh == null || alt >= mesh.subMeshCount) return sonuc;
        Vector3[] v = mesh.vertices;
        int[] t = mesh.GetTriangles(alt);
        int n = t.Length / 3;
        if (n == 0 || n > 1500) return sonuc;
        Matrix4x4 m = mf.transform.localToWorldMatrix;
        var kose = new Vector3[n * 3]; var orta = new Vector3[n]; var normal = new Vector3[n]; var alan = new float[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 a = m.MultiplyPoint3x4(v[t[i * 3]]), b = m.MultiplyPoint3x4(v[t[i * 3 + 1]]), c = m.MultiplyPoint3x4(v[t[i * 3 + 2]]);
            kose[i * 3] = a; kose[i * 3 + 1] = b; kose[i * 3 + 2] = c;
            Vector3 x = Vector3.Cross(b - a, c - a);
            float boy = x.magnitude;
            alan[i] = boy * 0.5f;
            normal[i] = boy > 1e-9f ? x / boy : Vector3.up;
            orta[i] = (a + b + c) / 3f;
        }
        var ata = Enumerable.Range(0, n).ToArray();
        int Kok(int i) { while (ata[i] != i) { ata[i] = ata[ata[i]]; i = ata[i]; } return i; }
        for (int i = 0; i < n; i++)
            for (int k = i + 1; k < n; k++)
                if (Vector3.Dot(normal[i], normal[k]) > 0.6f && (orta[i] - orta[k]).sqrMagnitude < 1.5f * 1.5f) ata[Kok(i)] = Kok(k);
        foreach (var grup in Enumerable.Range(0, n).GroupBy(Kok))
        {
            Vector3 nrm = Vector3.zero; float toplam = 0;
            foreach (int i in grup) { nrm += normal[i] * alan[i]; toplam += alan[i]; }
            if (toplam < 0.0004f || nrm.sqrMagnitude < 1e-10f) continue;
            nrm.Normalize();
            Vector3 sag = Mathf.Abs(nrm.y) > 0.95f ? Vector3.right : Vector3.Cross(Vector3.up, nrm).normalized;
            Vector3 yukari = Vector3.Cross(nrm, sag);
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue, d = 0; int adet = 0;
            foreach (int i in grup)
                for (int k = 0; k < 3; k++)
                {
                    Vector3 p = kose[i * 3 + k];
                    float px = Vector3.Dot(p, sag), py = Vector3.Dot(p, yukari);
                    x0 = Mathf.Min(x0, px); x1 = Mathf.Max(x1, px); y0 = Mathf.Min(y0, py); y1 = Mathf.Max(y1, py);
                    d += Vector3.Dot(p, nrm); adet++;
                }
            sonuc.Add(new Kume { merkez = sag * ((x0 + x1) / 2) + yukari * ((y0 + y1) / 2) + nrm * (d / adet), normal = nrm, alan = toplam, en = x1 - x0, boy = y1 - y0 });
        }
        return sonuc.OrderByDescending(k => k.alan).ToList();
    }

    static OrtamYonetici.ParlayanKayit[] ParlayanlariKur(Transform sehir, Transform ust, Mesh kare, OrtamAyarlari a, Material[] malzemeler,
        List<Vector3> cizirtiNoktalari, StringBuilder rapor)
    {
        var kayitlar = new List<OrtamYonetici.ParlayanKayit>();
        Transform grup = Grup("Parlayan", ust, Vector3.zero);
        var bulunan = new int[a.parlayanHaleler.Length];
        foreach (MeshFilter mf in sehir.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null || !r.enabled) continue;
            Material[] m = r.sharedMaterials;
            for (int alt = 0; alt < m.Length; alt++)
            {
                if (m[alt] == null || !m[alt].name.EndsWith("_Isik")) continue;
                int satir = System.Array.FindIndex(a.parlayanHaleler, h => Uyar(m[alt].name, h.materyal));
                if (satir < 0 || malzemeler[satir] == null) continue;
                var p = a.parlayanHaleler[satir];
                foreach (Kume k in YuzeyKumeleri(mf, alt).Take(p.enCok))
                {
                    Vector3 yer = k.merkez + k.normal * 0.3f;
                    string ad = $"{p.ad}_{bulunan[satir] + 1}";
                    var hale = Cizici("Hale", Grup(ad, grup, yer), kare, malzemeler[satir], Vector3.zero);
                    hale.transform.rotation = Quaternion.LookRotation(k.normal, Mathf.Abs(k.normal.y) > 0.95f ? Vector3.forward : Vector3.up);
                    kayitlar.Add(new OrtamYonetici.ParlayanKayit { hale = hale, satir = satir });
                    if (p.cizirdar) cizirtiNoktalari.Add(yer);
                    bulunan[satir]++;
                    rapor.AppendLine($"  {ad}: {m[alt].name} @ {Yol(mf.transform)}, yer {yer:F1}, yüzey {k.en:F2} x {k.boy:F2} m");
                }
            }
        }
        for (int i = 0; i < bulunan.Length; i++)
            if (bulunan[i] == 0) rapor.AppendLine($"  {a.parlayanHaleler[i].ad}: şehirde '{a.parlayanHaleler[i].materyal}' materyali yok (model henüz gelmemiş olabilir)");
        return kayitlar.ToArray();
    }

    // ---- Varil ateşi ----

    static OrtamYonetici.ParlayanKayit[] AtesleriKur(Transform esyalar, Transform kok, Mesh kare, OrtamAyarlari a,
        Material alev, Material kivilcim, Material duman, Material haleAtes, List<Vector3> noktalar)
    {
        var kayitlar = new List<OrtamYonetici.ParlayanKayit>();
        Transform grup = Grup("Atesler", kok, Vector3.zero);
        if (esyalar == null) return kayitlar.ToArray();
        foreach (Transform c in esyalar)
        {
            if (c.GetComponentInChildren<Light>() == null) continue;
            if (!a.atesAdlari.Any(x => !string.IsNullOrEmpty(x) && c.name.Contains(x)) && !AtesIsigiVar(c)) continue;
            // Alev varilin ağzından çıkar: nesnenin çizicilerinin üst ortası
            Vector3 tepe = c.position + Vector3.up * 0.9f;
            var ciziciler = c.GetComponentsInChildren<MeshRenderer>();
            if (ciziciler.Length > 0)
            {
                Bounds b = ciziciler[0].bounds;
                foreach (var r in ciziciler) b.Encapsulate(r.bounds);
                tepe = new Vector3(b.center.x, b.max.y - 0.06f, b.center.z);
            }
            Transform g = Grup(c.name, grup, tepe);
            AlevKur(g, alev, a);
            KivilcimKur(g, kivilcim, a);
            DumanKur(g, duman, a);
            var hale = Cizici("Hale", g, kare, haleAtes, new Vector3(0, 0.3f, 0));
            kayitlar.Add(new OrtamYonetici.ParlayanKayit { hale = hale, satir = -1 });
            noktalar.Add(tepe);
        }
        return kayitlar.ToArray();
    }

    // Dünya sohbetinin IsikTitreme betiği "Ates" kipindeyse o nesne ateştir. Betiğe derleme bağı kurulmaz (adı değişirse kırılmasın).
    static bool AtesIsigiVar(Transform t)
    {
        foreach (Light l in t.GetComponentsInChildren<Light>())
        {
            Component b = l.GetComponent("IsikTitreme");
            if (b != null && b.GetType().GetField("kip")?.GetValue(b)?.ToString() == "Ates") return true;
        }
        return false;
    }

    static ParticleSystem ParcacikSistemi(string ad, Transform ust, Material m, int adet, ParticleSystemSimulationSpace uzay, Vector2 omur, Vector2 hiz, Vector2 boyut,
        float koniAcisi, float koniYaricapi)
    {
        var go = new GameObject(ad);
        go.transform.SetParent(ust, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(omur.x, omur.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(hiz.x, hiz.y);
        main.startSize = new ParticleSystem.MinMaxCurve(boyut.x, boyut.y);
        main.maxParticles = Mathf.Max(1, adet);
        main.simulationSpace = uzay;
        var em = ps.emission;
        em.rateOverTime = adet / ((omur.x + omur.y) * 0.5f);
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = koniAcisi;
        sh.radius = koniYaricapi;
        sh.rotation = new Vector3(-90, 0, 0);   // koni yukarı bakar
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortMode = ParticleSystemSortMode.None;
        Sade(r);
        go.SetActive(adet > 0);
        return ps;
    }

    static Gradient Gecis((Color renk, float t)[] renkler, (float alfa, float t)[] alfalar)
    {
        var g = new Gradient();
        g.SetKeys(renkler.Select(x => new GradientColorKey(x.renk, x.t)).ToArray(), alfalar.Select(x => new GradientAlphaKey(x.alfa, x.t)).ToArray());
        return g;
    }

    // Alev: varilin ağzında yükselen, küçülen kare alev parçaları (PS1 usulü; 16 px dokuda dört alev biçimi)
    static void AlevKur(Transform ust, Material m, OrtamAyarlari a)
    {
        var ps = ParcacikSistemi("Alev", ust, m, a.alevAdedi, ParticleSystemSimulationSpace.Local, new Vector2(0.45f, 0.8f), new Vector2(0.5f, 1f),
            new Vector2(a.alevBoyu * 0.7f, a.alevBoyu * 1.15f), 6, 0.13f);
        var renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = Gecis(new[] { (new Color(1f, 1f, 0.8f), 0f), (new Color(1f, 0.8f, 0.5f), 0.35f), (new Color(0.75f, 0.3f, 0.2f), 1f) },
                           new[] { (0f, 0f), (1f, 0.12f), (0.9f, 0.6f), (0f, 1f) });
        var boy = ps.sizeOverLifetime;
        boy.enabled = true;
        boy.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.7f), new Keyframe(0.25f, 1f), new Keyframe(1, 0.3f)));
        var gur = ps.noise;
        gur.enabled = true; gur.strength = 0.12f; gur.frequency = 1.4f; gur.scrollSpeed = 0.8f;
        var sayfa = ps.textureSheetAnimation;
        sayfa.enabled = true;
        sayfa.mode = ParticleSystemAnimationMode.Grid;
        sayfa.numTilesX = 2; sayfa.numTilesY = 2;
        sayfa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.999f);
    }

    // Kıvılcım: rüzgarla savrulan küçük parlak kareler
    static void KivilcimKur(Transform ust, Material m, OrtamAyarlari a)
    {
        var ps = ParcacikSistemi("Kivilcim", ust, m, a.kivilcimAdedi, ParticleSystemSimulationSpace.World, new Vector2(0.8f, 1.8f), new Vector2(0.8f, 2f),
            new Vector2(0.025f, 0.05f), 18, 0.1f);
        var main = ps.main;
        main.gravityModifier = -0.03f;
        var renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = Gecis(new[] { (new Color(1f, 0.95f, 0.7f), 0f), (new Color(1f, 0.5f, 0.2f), 0.5f), (new Color(0.8f, 0.2f, 0.1f), 1f) },
                           new[] { (1f, 0f), (1f, 0.6f), (0f, 1f) });
        var hiz = ps.velocityOverLifetime;
        hiz.enabled = true;
        hiz.space = ParticleSystemSimulationSpace.World;
        hiz.x = new ParticleSystem.MinMaxCurve(a.ruzgar.x * 0.15f, a.ruzgar.x * 0.5f);
        hiz.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        hiz.z = new ParticleSystem.MinMaxCurve(a.ruzgar.z * 0.15f, a.ruzgar.z * 0.5f);
        var gur = ps.noise;
        gur.enabled = true; gur.strength = 0.5f; gur.frequency = 1f; gur.scrollSpeed = 0.6f;
    }

    // Duman: ateşin üstünde büyüyüp dağılan koyu parçalar
    static void DumanKur(Transform ust, Material m, OrtamAyarlari a)
    {
        var ps = ParcacikSistemi("Duman", ust, m, a.dumanAdedi, ParticleSystemSimulationSpace.World, new Vector2(1.8f, 2.8f), new Vector2(0.4f, 0.7f),
            new Vector2(0.28f, 0.42f), 8, 0.1f);
        ps.transform.localPosition = new Vector3(0, 0.45f, 0);
        var main = ps.main;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
        var renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = Gecis(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.25f), (0.6f, 0.6f), (0f, 1f) });
        var boy = ps.sizeOverLifetime;
        boy.enabled = true;
        boy.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.8f)));
        var hiz = ps.velocityOverLifetime;
        hiz.enabled = true;
        hiz.space = ParticleSystemSimulationSpace.World;
        hiz.x = new ParticleSystem.MinMaxCurve(a.ruzgar.x * 0.2f, a.ruzgar.x * 0.4f);
        hiz.y = new ParticleSystem.MinMaxCurve(0f, 0f);
        hiz.z = new ParticleSystem.MinMaxCurve(a.ruzgar.z * 0.2f, a.ruzgar.z * 0.4f);
    }

    // ---- Hastanenin üst katları, ilaç ışığı, cephe ----

    static Transform AltindaBul(Transform kok, string ad) =>
        kok == null ? null : kok.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ad);

    // Kırmızı haçın ortası (dünya): M_Hastane_Hac materyalli yüzeylerin sınır kutusu
    static Vector3 HacMerkezi(Transform hastane)
    {
        bool var = false; Bounds b = default;
        foreach (MeshFilter mf in hastane.GetComponentsInChildren<MeshFilter>())
        {
            Material[] m = mf.GetComponent<MeshRenderer>()?.sharedMaterials;
            if (m == null || mf.sharedMesh == null) continue;
            for (int alt = 0; alt < m.Length && alt < mf.sharedMesh.subMeshCount; alt++)
            {
                if (m[alt] == null || m[alt].name != "M_Hastane_Hac") continue;
                Vector3[] v = mf.sharedMesh.vertices;
                foreach (int i in mf.sharedMesh.GetTriangles(alt))
                {
                    Vector3 p = mf.transform.TransformPoint(v[i]);
                    if (!var) { b = new Bounds(p, Vector3.zero); var = true; } else b.Encapsulate(p);
                }
            }
        }
        return var ? b.center : new Vector3(45, 16, 49);
    }

    /// Modelin üçgenlerinde (dünya) ışının çarptığı ilk yüzey. Çarpışma kutusuna ihtiyaç duymaz.
    static bool IlkYuzey(List<Vector3> ucgenler, Vector3 o, Vector3 yon, out float d)
    {
        d = float.MaxValue;
        for (int i = 0; i + 2 < ucgenler.Count; i += 3)
            if (Isin(o, yon, ucgenler[i], ucgenler[i + 1], ucgenler[i + 2], out float x) && x < d) d = x;
        return d < float.MaxValue;
    }

    static List<Vector3> Ucgenler(Transform kok)
    {
        var u = new List<Vector3>();
        if (kok == null) return u;
        foreach (MeshFilter mf in kok.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Vector3[] v = mf.sharedMesh.vertices; Matrix4x4 m = mf.transform.localToWorldMatrix;
            foreach (int i in mf.sharedMesh.triangles) u.Add(m.MultiplyPoint3x4(v[i]));
        }
        return u;
    }

    static string HastaneKatlariKur(OrtamYonetici yon, Transform sehir, Transform hastane, Transform kok, Mesh kare1, Mesh hale, Material levhaMat, Material haleIlac, Material pencereMat, OrtamAyarlari a)
    {
        if (hastane == null) return "hastane yok";
        var rapor = new StringBuilder();
        Transform grup = Grup("HastaneKatlari", kok, Vector3.zero);
        var ucgenler = Ucgenler(hastane);
        var kayitlar = new List<OrtamYonetici.KatIsigi>();
        for (int i = 0; i < a.katIsiklari.Length; i++)
        {
            var d = a.katIsiklari[i];
            Transform isaret = AltindaBul(sehir, d.isaret);
            if (isaret == null) { rapor.Append($"{d.isaret} yok; "); continue; }
            int kat = d.isaret.Contains("Merdiven") ? 0 : d.isaret.Contains("K2") ? 2 : 1;
            // Tavan, işaretin üstündeki ilk yüzey. Işık tavanın 0,35 m altında: levhanın çevresi yanmasın, tavan da ışık alsın.
            Vector3 p = isaret.position;
            float tavan = kat == 1 ? 7.1f : 11.1f;
            Vector3 orta = new Vector3(p.x, tavan - 1.2f, p.z);
            if (kat == 0) tavan = p.y + 0.35f;   // merdiven evi: ışık işaretin kendisinde
            else if (IlkYuzey(ucgenler, orta, Vector3.up, out float yukari) && yukari < 2.5f) tavan = orta.y + yukari;
            var go = new GameObject(d.isaret.Replace("Isaret_", ""));
            go.transform.SetParent(grup, false);
            go.transform.position = new Vector3(p.x, tavan - 0.35f, p.z);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = d.renk; l.intensity = d.siddet; l.range = d.menzil; l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.enabled = false;   // oyunda OrtamYonetici, oyuncu o kata çıkınca açar
            Renderer levha = null;
            if (d.levha > 0.01f)
            {
                levha = Cizici("Levha", go.transform, kare1, levhaMat, Vector3.zero);
                levha.transform.SetPositionAndRotation(new Vector3(p.x, tavan - 0.03f, p.z), Quaternion.LookRotation(Vector3.up, Vector3.forward));
                levha.transform.localScale = new Vector3(1.2f, 0.3f, 1);
            }
            kayitlar.Add(new OrtamYonetici.KatIsigi { isik = l, levha = levha, kat = kat, satir = i });
            rapor.Append($"{go.name} {go.transform.position:F1}; ");
        }
        yon.katIsiklari = kayitlar.ToArray();

        // İlacın ışığı (yalnız çok katlı hastanede)
        Transform ilac = AltindaBul(sehir, "Isaret_Ilac");
        if (ilac != null && kayitlar.Any(k => k.kat == 2))
        {
            // Işığın kendisi oynanışın Ilac nesnesinde durur (OrtamYonetici ayarını verir); burada yalnız sisteki parıltısı kurulur
            Vector3 one = ilac.forward; one.y = 0;
            if (one.sqrMagnitude < 0.01f) one = Vector3.back;
            one.Normalize();
            if (IlkYuzey(ucgenler, ilac.position + Vector3.up * 0.3f, one, out float on) && on < 1.2f) one = -one;
            yon.ilacHalesi = Cizici("Hale", Grup("Ilac_Halesi", grup, ilac.position + one * 0.1f + Vector3.up * 0.1f), hale, haleIlac, Vector3.zero);
            rapor.Append($"ilaç halesi {yon.ilacHalesi.transform.position:F1}; ");
        }

        // Göz alışması: yalnız zombi ve etkileşim katmanları (yerini ve gücünü OrtamYonetici verir)
        yon.gozIsigi = Grup("Isik_Goz", grup, hastane.position + Vector3.up * 12f).gameObject.AddComponent<Light>();
        yon.gozIsigi.type = LightType.Point; yon.gozIsigi.shadows = LightShadows.None; yon.gozIsigi.enabled = false;
        yon.gozIsigi.range = a.gozIsikMenzili; yon.gozIsigi.intensity = a.gozIsikSiddeti;
        yon.gozIsigi.cullingMask = LayerMask.GetMask("Dusman", "Etkilesim");

        // Işıklı pencereler: hastanenin yerelinde ön yüz +z. Yeri cephenin yüzeyine oturtulur; arkası boşsa konmaz.
        var pencereler = new List<Renderer>();
        Transform cephe = Grup("CephePencereleri", grup, Vector3.zero);
        // Modelin kendi ışıklı pencereleri varsa bizimkiler konmaz
        bool modelinPenceresi = hastane.GetComponentsInChildren<Renderer>().Any(r => r.sharedMaterials.Any(m => m != null && m.name.StartsWith("M_Hastane_PencereIsik")));
        foreach (Vector2 y in modelinPenceresi ? new Vector2[0] : a.isikliPencereler)
        {
            Vector3 dis = hastane.TransformPoint(new Vector3(y.x, y.y, 14f)), iceri = -hastane.forward;
            if (!IlkYuzey(ucgenler, dis, iceri, out float d) || d > 4f) { rapor.Append($"pencere {y} konmadı (arkasında cephe yok); "); continue; }
            var r = Cizici("Pencere_" + (pencereler.Count + 1), cephe, kare1, pencereMat, Vector3.zero);
            r.transform.SetPositionAndRotation(dis + iceri * (d - 0.03f), Quaternion.LookRotation(iceri, Vector3.up));
            r.transform.localScale = new Vector3(2f, 1.6f, 1);
            pencereler.Add(r);
        }
        yon.cephePencereleri = pencereler.ToArray();
        rapor.Append($"{(modelinPenceresi ? "ışıklı pencereler modelin kendisinden" : pencereler.Count + " ışıklı pencere")}; haç {yon.hacMerkezi:F1}");
        return rapor.ToString();
    }

    /// Girilen evler (dalga2_sozlesme.md, D): modeldeki her Isaret_Isik_1 noktasına tek, gölgesiz, sönük ışık.
    /// Evin içi, iç mesh'in (Ic_Ev_1) xz kutusudur; iç mesh yoksa dış duvarların (0,5..2 m yükseklikteki köşelerin) kutusu.
    static string GirilenEvleriKur(OrtamYonetici yon, Transform sehir, Transform kok, Mesh kare, Material haleMat, Material sizintiMat, OrtamAyarlari a)
    {
        var rapor = new StringBuilder();
        Transform grup = Grup("GirilenEvler", kok, Vector3.zero);
        var kayitlar = new List<OrtamYonetici.GirilenEv>();
        foreach (Transform isaret in sehir.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Isaret_Isik_1").OrderBy(t => t.position.x).ToArray())
        {
            Transform ev = isaret;
            while (ev.parent != null && !ev.name.StartsWith("ST_Ev_Girilir")) ev = ev.parent;
            if (!ev.name.StartsWith("ST_Ev_Girilir")) { rapor.Append($"{Yol(isaret)}: üstünde ST_Ev_Girilir yok, atlandı; "); continue; }
            float taban = ev.position.y;
            Transform icMesh = ev.GetComponentsInChildren<MeshFilter>().Select(m => m.transform).FirstOrDefault(t => t.name.StartsWith("Ic_"));
            var duvar = Ucgenler(icMesh != null ? icMesh : ev).Where(p => p.y > taban + 0.5f && p.y < taban + 2f).ToArray();
            if (duvar.Length == 0) duvar = Ucgenler(ev).ToArray();
            var ic = new Vector4(duvar.Min(p => p.x), duvar.Min(p => p.z), duvar.Max(p => p.x), duvar.Max(p => p.z));
            var l = Grup("Isik_Ev_" + (kayitlar.Count + 1), grup, isaret.position).gameObject.AddComponent<Light>();
            l.type = LightType.Point; l.color = a.evIsikRengi; l.intensity = a.evIsikSiddeti; l.range = a.evIsikMenzili; l.shadows = LightShadows.None;
            l.lightmapBakeType = LightmapBakeType.Realtime;
            // Yol ve meydan zemini almaz: tek parça olan meydan zemini zaten sınırda (6 ışık + fener ve namlu). Evin tabanı Engel katmanında, alır.
            l.cullingMask = ~LayerMask.GetMask("Zemin");
            l.enabled = false;   // oyunda OrtamYonetici, oyuncu yaklaşınca açar
            var kayit = new OrtamYonetici.GirilenEv { isik = l, ic = ic };
            Transform kapi = ev.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Isaret_EvKapi");
            if (kapi != null)
            {
                int no = kayitlar.Count + 1;
                var kl = Grup("Isik_EvKapi_" + no, grup, kapi.TransformPoint(new Vector3(-0.2f, 1.75f, -1.5f))).gameObject.AddComponent<Light>();
                kl.type = LightType.Point; kl.color = a.evIsikRengi; kl.intensity = a.evKapiSiddeti; kl.range = a.evKapiMenzili; kl.shadows = LightShadows.None;
                kl.lightmapBakeType = LightmapBakeType.Realtime; kl.cullingMask = ~(LayerMask.GetMask("Zemin") | 1 << Katman.FP); kl.enabled = false;
                kayit.kapi = kl;
                Transform h = Grup("Ev_Kapi_Halesi_" + no, grup, kapi.TransformPoint(new Vector3(-0.2f, 1.3f, 1f))); h.rotation = kapi.rotation;
                kayit.hale = Cizici("Hale", h, kare, haleMat, Vector3.zero);
                kayit.sizinti = Cizici("Ev_Kapi_Sizinti_" + no, grup, MeshKaydet("Ortam_EvSizinti_" + no, SizintiMeshi(kapi)), sizintiMat, Vector3.zero);
            }
            else rapor.Append("Isaret_EvKapi YOK, kapı ışığı kurulmadı; ");
            kayitlar.Add(kayit);
            rapor.Append($"{ev.parent.name}/{ev.name} ışık {isaret.position:F1}, içi {ic:F1}; ");
        }
        yon.girilenEvler = kayitlar.ToArray();
        return $"{kayitlar.Count} ev. {rapor}";
    }

    // Ay ışığı evin önüne vurmuyorsa sprey yazı duvardan ayrılmaz: o evin yazısı ışıyan kopya materyal alır (ışık eklenmez, 8 sınırı değişmez).
    static string ErzakYazilari(Transform sehir, OrtamAyarlari a)
    {
        const string asilAd = "M_Isaret_Erzak", golgeAd = "M_Ortam_Erzak_Golge";
        var yazilar = sehir.GetComponentsInChildren<Renderer>(true).Where(r => r.sharedMaterial != null && (r.sharedMaterial.name == asilAd || r.sharedMaterial.name == golgeAd)).ToArray();
        if (yazilar.Length == 0) return "ERZAK yazısı yok; ";
        var asil = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Oyun/Materyaller/{asilAd}.mat");
        Light ay = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.type == LightType.Directional).OrderByDescending(l => l.intensity).FirstOrDefault();
        if (asil == null || ay == null) return "ERZAK: asıl materyal ya da ay ışığı bulunamadı, yazılara dokunulmadı; ";
        Material golge = Malzeme(golgeAd, asil.shader.name);
        golge.CopyPropertiesFromMaterial(asil);
        golge.SetTexture("_EmissionMap", asil.GetTexture("_BaseMap"));
        golge.SetColor("_EmissionColor", Color.white * a.erzakGolgeIsimasi);
        golge.EnableKeyword("_EMISSION");
        golge.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;   // None kalırsa URP yeniden içe alırken _EMISSION'ı kapatır
        EditorUtility.SetDirty(golge);
        int n = 0;
        foreach (var r in yazilar)
        {
            Transform ev = r.transform; while (ev.parent != null && !ev.name.StartsWith("Ev_Girilir")) ev = ev.parent;
            Transform isaret = ev.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Isaret_EvKapi");
            bool golgede = a.erzakGolgeIsimasi > 0 && isaret != null && Vector3.Dot(isaret.forward, -ay.transform.forward) < 0.05f;
            r.sharedMaterial = golgede ? golge : asil; if (golgede) n++;
        }
        return $"ERZAK yazısı {yazilar.Length}, ay gölgesinde olduğu için ışıyan {n}; ";
    }

    static Material EsyaMalzemesi(string ad, float taban, float kenar, float ortme, float dip, float yakin, float sis)
    {
        Material m = Malzeme(ad, "Oyun/Ortam Esya");
        if (m == null) return null;
        m.SetFloat("_Taban", taban); m.SetFloat("_Kenar", kenar); m.SetFloat("_Ortme", ortme);
        m.SetFloat("_NabizDip", dip); m.SetFloat("_YakinPay", yakin); m.SetFloat("_SisDirenci", sis);
        return m;
    }

    const string PariltiAdi = "Ortam_Parilti";

    // Aynı mesh'in üstüne binen ikinci çizici: altındaki malzeme değişmez, ışık eklenmez
    static Renderer PariltiEkle(MeshRenderer r, Transform ust, Material m)
    {
        Mesh mesh = r.GetComponent<MeshFilter>() is MeshFilter f ? f.sharedMesh : null;
        if (mesh == null) return null;
        Renderer p = Cizici(PariltiAdi, ust, mesh, m, Vector3.zero);
        p.sharedMaterials = Enumerable.Repeat(m, mesh.subMeshCount).ToArray();
        return p;
    }

    // Toplanabilir eşyanın prefabına yazılır: sahnedekiler de, sandıktan sonradan doğan kutu da parıltıyla gelir. Yeniden çalışınca eskisi silinir.
    static string EsyaPariltilari(Mesh kare, Material isima, Material ilacIsima, Material sandikIsima, Material hale)
    {
        var rapor = new StringBuilder();
        foreach (string ad in new[] { "MermiKutusu", "Bandaj", "Fener", "Ilac", "Sandik" })
        {
            string yol = $"Assets/_Oyun/Prefablar/{ad}.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(yol) == null) { rapor.Append(ad + " YOK; "); continue; }
            GameObject o = PrefabUtility.LoadPrefabContents(yol);
            foreach (var t in o.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith(PariltiAdi)).ToArray()) Object.DestroyImmediate(t.gameObject);
            bool sandik = ad == "Sandik";
            Transform saglam = sandik ? o.transform.Find("Saglam") : null;   // kırılınca Saglam kapanır, ipucu da onunla gider
            var ciziciler = (sandik ? saglam != null ? saglam : o.transform : o.transform).GetComponentsInChildren<MeshRenderer>(true);
            int n = 0; Bounds b = default;
            foreach (var r in ciziciler)
            {
                if (PariltiEkle(r, r.transform, sandik ? sandikIsima : ad == "Ilac" ? ilacIsima : isima) is not Renderer p) continue;
                p.gameObject.layer = r.gameObject.layer;
                if (n++ == 0) b = r.bounds; else b.Encapsulate(r.bounds);
            }
            if (!sandik && n > 0)
            {
                Renderer h = Cizici(PariltiAdi + "_Hale", o.transform, kare, hale, o.transform.InverseTransformPoint(b.center) + Vector3.up * 0.08f);
                h.gameObject.layer = o.layer;
            }
            PrefabUtility.SaveAsPrefabAsset(o, yol);
            PrefabUtility.UnloadPrefabContents(o);
            rapor.Append($"{ad} {n} mesh; ");
        }
        return rapor.ToString();
    }

    // Girilen evlerin yazısı: ışıma yazının kendi şeklinde, parıltısı duvarın önünde (sokağın ucundan cephe yandan görünür)
    static string ErzakIsimalari(Transform sehir, Transform kok, Mesh kare, Material isima, Material hale)
    {
        Transform grup = Grup("ErzakIsimalari", kok, Vector3.zero);
        int n = 0;
        foreach (var r in sehir.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.sharedMaterial != null && (r.sharedMaterial.name == "M_Isaret_Erzak" || r.sharedMaterial.name == "M_Ortam_Erzak_Golge")).ToArray())
        {
            isima.SetTexture("_BaseMap", r.sharedMaterial.GetTexture("_BaseMap"));
            Transform y = Grup("Erzak_" + ++n, grup, r.transform.position);
            y.rotation = r.transform.rotation; y.localScale = r.transform.lossyScale;
            PariltiEkle(r, y, isima);
            Transform ev = r.transform; while (ev.parent != null && !ev.name.StartsWith("Ev_Girilir")) ev = ev.parent;
            Transform isaret = ev.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Isaret_EvKapi");
            Vector3 on = isaret != null ? isaret.forward : Vector3.zero;
            Cizici("Hale", Grup("Erzak_Halesi_" + n, grup, r.bounds.center + on * 0.8f), kare, hale, Vector3.zero);
        }
        return $"turuncu ışıyan yazı {n}; ";
    }

    static Light OdaIsigiKur(Transform ev, Transform kok, string isaretAdi, string ad)
    {
        Transform isaret = ev == null ? null : ev.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == isaretAdi);
        if (isaret == null) return null;
        var l = Grup(ad, kok, isaret.position).gameObject.AddComponent<Light>();
        l.type = LightType.Point; l.shadows = LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime;
        l.cullingMask = ~LayerMask.GetMask("Zemin");
        l.enabled = false;   // rengi, gücü ve açılması OrtamYonetici'de
        return l;
    }

    // Aralık kapıdan yere düşen ışık: eşikte dar, sokağa doğru açılıp sönen şerit. Basamağa ve zemine ışınla oturur. Dünya koordinatında.
    // Menteşe işaretin +x yanındadır, kapı içeri açılır: ışık -x yanından çıkar.
    static Mesh SizintiMeshi(Transform kapi)
    {
        const int en = 8, boy = 18; const float uzunluk = 4.5f;
        Physics.SyncTransforms();
        int maske = LayerMask.GetMask("Default", "Zemin", "Engel");
        var v = new List<Vector3>(); var renk = new List<Color>(); var uv = new List<Vector2>(); var uc = new List<int>();
        for (int j = 0; j <= boy; j++)
            for (int i = 0; i <= en; i++)
            {
                float s = j / (float)boy, u = i / (float)en;
                float x = Mathf.Lerp(Mathf.Lerp(-0.62f, -1.7f, s), Mathf.Lerp(0.1f, 0.9f, s), u);
                Vector3 p = kapi.TransformPoint(new Vector3(x, 0, 0.05f + s * uzunluk));
                // Korkuluk ya da direk değil, basılan yüzey: eşikten yüksek vuruşlar atlanır
                float y = Physics.RaycastAll(p + Vector3.up * 1.2f, Vector3.down, 3f, maske, QueryTriggerInteraction.Ignore)
                    .Where(h => h.point.y < kapi.position.y + 0.05f && h.normal.y > 0.7f).Select(h => h.point.y).DefaultIfEmpty(0f).Max();
                v.Add(new Vector3(p.x, y + 0.02f, p.z));
                float g = Mathf.Pow(1f - s, 1.6f) * Mathf.SmoothStep(0, 1, Mathf.Min(u, 1f - u) * 3f);
                renk.Add(new Color(g, g, g, 1)); uv.Add(new Vector2(u, s));
                if (i == en || j == boy) continue;
                int a = j * (en + 1) + i, b = a + en + 1;
                uc.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        var m = new Mesh();
        m.SetVertices(v); m.SetUVs(0, uv); m.SetColors(renk); m.SetTriangles(uc, 0); m.RecalculateBounds();
        return m;
    }

    // 20x16: ışığı açık kalmış oda. Açık renk perde, çerçeve, yanda eşyanın karaltısı
    static Texture2D CephePencereDokusu()
    {
        var t = new Texture2D(20, 16, TextureFormat.RGBA32, false);
        var p = new Color[20 * 16];
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 20; x++)
            {
                float g = 0.62f + 0.38f * (y / 15f);                         // tavandaki lamba: üstü parlak
                if (x % 3 == 0) g *= 0.86f;                                   // perde kıvrımı
                if (x < 7 && y < 5 + x % 2) g *= 0.35f;                       // alttaki dolap karaltısı
                if (x == 0 || x == 19 || y == 0 || y == 15 || x == 10) g = 0.05f;   // çerçeve
                p[y * 20 + x] = new Color(g, g, g, 1);
            }
        t.SetPixels(p);
        t.Apply();
        return t;
    }

    // ---- Evin pencereleri içeriden ----

    /// Dış camların (M_EvVeronica_Pencere) arkasındaki iç yüzeyi bulur ve önüne toplamalı, soğuk renkli bir kare koyar:
    /// içeriden bakınca cam simsiyah değil, dışarının ay ve sis parıltısıyla görünür. Işık eklemez.
    static Transform PencereIcKur(Transform sehir, Transform kok, Mesh cam, Material m, out int adet)
    {
        adet = 0;
        Transform grup = Grup("PencereIc", kok, Vector3.zero);
        Transform ev = sehir.Find("Yapilar/Ev_Veronica");
        if (ev == null) return grup;
        // Evin bütün üçgenleri (dünya): iç yüzeyi ışınla bulmak için
        var ucgenler = new List<Vector3>();
        foreach (MeshFilter mf in ev.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            Vector3[] v = mf.sharedMesh.vertices; int[] t = mf.sharedMesh.triangles;
            Matrix4x4 l2w = mf.transform.localToWorldMatrix;
            foreach (int i in t) ucgenler.Add(l2w.MultiplyPoint3x4(v[i]));
        }
        foreach (MeshFilter mf in ev.GetComponentsInChildren<MeshFilter>())
        {
            var r = mf.GetComponent<MeshRenderer>();
            if (r == null) continue;
            Material[] mats = r.sharedMaterials;
            for (int alt = 0; alt < mats.Length; alt++)
            {
                if (mats[alt] == null || mats[alt].name != "M_EvVeronica_Pencere") continue;
                foreach (Kume k in YuzeyKumeleri(mf, alt))
                {
                    if (Mathf.Abs(k.normal.y) > 0.3f || k.en < 0.3f || k.boy < 0.3f) continue;
                    Vector3 iceri = -k.normal;
                    // Camın arkasında, odaya bakan ilk yüzey (iç duvardaki pencere)
                    float enYakin = float.MaxValue;
                    for (int i = 0; i + 2 < ucgenler.Count; i += 3)
                    {
                        Vector3 a = ucgenler[i], b = ucgenler[i + 1], c = ucgenler[i + 2];
                        Vector3 n = Vector3.Cross(b - a, c - a);
                        if (Vector3.Dot(n.normalized, iceri) < 0.5f) continue;
                        if (Isin(k.merkez + iceri * 0.02f, iceri, a, b, c, out float d) && d < enYakin) enYakin = d;
                    }
                    float derinlik = enYakin < 0.8f ? enYakin + 0.02f + 0.015f : 0.2f;
                    var go = Cizici("Cam_" + (adet + 1), grup, cam, m, Vector3.zero);
                    go.transform.SetPositionAndRotation(k.merkez + iceri * derinlik, Quaternion.LookRotation(iceri, Vector3.up));
                    go.transform.localScale = new Vector3(k.en * 0.94f, k.boy * 0.94f, 1);
                    adet++;
                }
            }
        }
        return grup;
    }

    // Işın-üçgen kesişimi (Möller-Trumbore, iki yüz)
    static bool Isin(Vector3 o, Vector3 yon, Vector3 a, Vector3 b, Vector3 c, out float d)
    {
        d = 0;
        Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(yon, e2);
        float det = Vector3.Dot(e1, p);
        if (Mathf.Abs(det) < 1e-8f) return false;
        float ters = 1f / det;
        Vector3 s = o - a;
        float u = Vector3.Dot(s, p) * ters;
        if (u < 0 || u > 1) return false;
        Vector3 q = Vector3.Cross(s, e1);
        float w = Vector3.Dot(yon, q) * ters;
        if (w < 0 || u + w > 1) return false;
        d = Vector3.Dot(e2, q) * ters;
        return d > 0;
    }

    static Renderer TozKur(Transform ust, float lambaY, Material m, OrtamAyarlari a)
    {
        var go = new GameObject("Toz");
        go.transform.SetParent(ust, false);
        go.transform.localPosition = new Vector3(0, -lambaY * 0.5f, 0);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.055f);
        main.maxParticles = Mathf.Max(1, a.tozAdedi);
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        var em = ps.emission;
        em.rateOverTime = a.tozAdedi / 5.5f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(a.huzmeAltYaricap * 1.1f, lambaY * 0.85f, a.huzmeAltYaricap * 1.1f);
        var gur = ps.noise;
        gur.enabled = true; gur.strength = 0.08f; gur.frequency = 0.4f; gur.scrollSpeed = 0.2f;
        var renk = ps.colorOverLifetime;
        renk.enabled = true;
        renk.color = Gecis(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (1f, 0.3f), (1f, 0.7f), (0f, 1f) });
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortMode = ParticleSystemSortMode.None;
        Sade(r);
        return r;
    }

    static ParticleSystem UcusanKur(Transform ust, Material m, OrtamAyarlari a)
    {
        var go = new GameObject("Ucusanlar");
        go.transform.SetParent(ust, false);
        go.transform.position = new Vector3(-58, 0, -40);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.prewarm = true; main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0f, 0.3f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.24f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2);
        main.maxParticles = Mathf.Max(1, a.ucusanAdedi);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.02f;
        var em = ps.emission;
        em.rateOverTime = a.ucusanAdedi / 9f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.position = new Vector3(0, 0.2f, 0);
        sh.scale = new Vector3(34, 2.4f, 34);
        var hiz = ps.velocityOverLifetime;
        hiz.enabled = true;
        hiz.space = ParticleSystemSimulationSpace.World;
        hiz.x = new ParticleSystem.MinMaxCurve(a.ruzgar.x * 0.6f, a.ruzgar.x * 1.4f);
        hiz.y = new ParticleSystem.MinMaxCurve(a.ruzgar.y - 0.25f, a.ruzgar.y + 0.2f);
        hiz.z = new ParticleSystem.MinMaxCurve(a.ruzgar.z * 0.6f, a.ruzgar.z * 1.4f);
        var gur = ps.noise;
        gur.enabled = true; gur.strength = a.ruzgarSertligi * 0.6f; gur.frequency = 0.5f; gur.scrollSpeed = 0.4f; gur.damping = true;
        var don = ps.rotationOverLifetime;
        don.enabled = true;
        don.z = new ParticleSystem.MinMaxCurve(-3f, 3f);
        var sayfa = ps.textureSheetAnimation;
        sayfa.enabled = true;
        sayfa.mode = ParticleSystemAnimationMode.Grid;
        sayfa.numTilesX = 2; sayfa.numTilesY = 1;
        sayfa.frameOverTime = new ParticleSystem.MinMaxCurve(0f, 0.99f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sortMode = ParticleSystemSortMode.None;
        Sade(r);
        return ps;
    }

    static AudioSource Ses(string ad, Transform ust, Vector3 dunya, bool uzaysal, float enUzak)
    {
        var go = new GameObject(ad);
        go.transform.SetParent(ust, false);
        go.transform.position = dunya;
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.loop = true;
        s.spatialBlend = uzaysal ? 1 : 0;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 1.5f;
        s.maxDistance = enUzak;
        s.dopplerLevel = 0;
        return s;
    }

    // ---------------- Varlıklar ----------------

    static Material Malzeme(string ad, string golgelendirici)
    {
        Shader s = Shader.Find(golgelendirici);
        if (s == null) { Debug.LogError($"[Ortam] Gölgelendirici bulunamadı: {golgelendirici}"); return null; }
        string yol = $"{Klasor}/Materyaller/{ad}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(yol);
        if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, yol); }
        else m.shader = s;
        return m;
    }

    // Var olan mesh dosyası aynı nesne olarak yeniden doldurulur (GUID ve sahnedeki bağlar kalır, ekranda eski şekil kalmaz)
    static Mesh MeshKaydet(string ad, Mesh yeni)
    {
        string yol = $"{Klasor}/Meshler/{ad}.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(yol);
        yeni.name = ad;
        if (m == null) { AssetDatabase.CreateAsset(yeni, yol); return yeni; }
        m.Clear();
        m.SetVertices(yeni.vertices);
        if (yeni.normals.Length > 0) m.SetNormals(yeni.normals);
        if (yeni.uv.Length > 0) m.SetUVs(0, yeni.uv);
        if (yeni.colors.Length > 0) m.SetColors(yeni.colors);
        m.SetTriangles(yeni.triangles, 0);
        m.bounds = yeni.bounds;
        m.name = ad;
        Object.DestroyImmediate(yeni);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Doku(string ad, Texture2D kaynak)
    {
        string yol = $"{Klasor}/Dokular/{ad}.png";
        byte[] yeni = kaynak.EncodeToPNG();
        Object.DestroyImmediate(kaynak);
        if (!File.Exists(yol) || !File.ReadAllBytes(yol).SequenceEqual(yeni)) File.WriteAllBytes(yol, yeni);
        AssetDatabase.ImportAsset(yol);
        var ic = (TextureImporter)AssetImporter.GetAtPath(yol);
        if (!ic.alphaIsTransparency || ic.wrapMode != TextureWrapMode.Clamp)
        {
            ic.alphaIsTransparency = true;
            ic.wrapMode = TextureWrapMode.Clamp;
            ic.SaveAndReimport();   // Point, mipmap yok, sıkıştırma yok: DokuKurali
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(yol);
    }

    static Texture2D TozDokusu()
    {
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        t.SetPixels(Enumerable.Repeat(Color.white, 4).ToArray());
        t.Apply();
        return t;
    }

    // 32x16: solda yırtık kağıt (yazı satırları), sağda kuru yaprak
    static Texture2D UcusanDokusu()
    {
        var t = new Texture2D(32, 16, TextureFormat.RGBA32, false);
        var p = new Color[32 * 16];
        var kagit = new Color(0.86f, 0.84f, 0.76f); var yazi = new Color(0.45f, 0.44f, 0.42f);
        var yaprak = new Color(0.42f, 0.27f, 0.13f); var damar = new Color(0.28f, 0.17f, 0.08f);
        for (int y = 0; y < 16; y++)
            for (int x = 0; x < 32; x++)
            {
                Color c = Color.clear;
                if (x < 16)
                {
                    bool ic = x >= 2 && x <= 13 && y >= 1 && y <= 14 && !(x > 10 && y > 11) && !(x < 4 && y < 3);
                    if (ic) c = (y % 3 == 0 && x > 3 && x < 12) ? yazi : kagit;
                }
                else
                {
                    float u = (x - 24 + 0.5f) / 6.5f, v = (y - 7.5f) / 7f;
                    if (u * u + v * v * 1.6f < 1f) c = Mathf.Abs(u) < 0.12f || (Mathf.Abs(u + v) < 0.12f && u < 0) ? damar : yaprak;
                    if (x == 24 && y < 2) c = damar;
                }
                p[y * 32 + x] = c;
            }
        t.SetPixels(p);
        t.Apply();
        return t;
    }

    // 16x16, dört kare (8x8): dört ayrı alev dili. Beyaz çekirdek, kenarı soluk; rengi parçacık verir.
    static Texture2D AlevDokusu()
    {
        var t = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        var p = new Color[16 * 16];
        // Satır başına yarı genişlik (alttan üste) ve yana kayma: her karede başka bir dil
        float[][] en = {
            new[] { 2.2f, 3.2f, 3.4f, 3.0f, 2.4f, 1.8f, 1.1f, 0.5f },
            new[] { 2.6f, 3.4f, 3.0f, 2.2f, 2.0f, 1.2f, 0.9f, 0.4f },
            new[] { 1.8f, 2.8f, 3.4f, 3.2f, 2.2f, 1.4f, 0.6f, 0.0f },
            new[] { 2.4f, 3.0f, 2.8f, 2.6f, 1.6f, 1.4f, 0.8f, 0.5f },
        };
        float[][] kayma = {
            new[] { 0f, 0f, 0.2f, 0.5f, 0.8f, 0.6f, 0.2f, -0.3f },
            new[] { 0f, -0.2f, -0.5f, -0.8f, -0.4f, 0.2f, 0.6f, 0.9f },
            new[] { 0f, 0.2f, 0f, -0.3f, -0.6f, -0.8f, -0.6f, 0f },
            new[] { 0f, 0f, 0.4f, 0.2f, -0.2f, 0.4f, 0.8f, 1.0f },
        };
        for (int k = 0; k < 4; k++)
            for (int y = 0; y < 8; y++)
                for (int x = 0; x < 8; x++)
                {
                    float d = Mathf.Abs(x + 0.5f - 4f - kayma[k][y]);
                    Color c = Color.clear;
                    if (d < en[k][y]) c = d < en[k][y] * 0.45f ? Color.white : new Color(1f, 0.82f, 0.62f, 1f);
                    p[(k / 2 * 8 + y) * 16 + k % 2 * 8 + x] = c;
                }
        t.SetPixels(p);
        t.Apply();
        return t;
    }

    // 8x8: kenarı düzensiz duman topağı
    static Texture2D DumanDokusu()
    {
        var t = new Texture2D(8, 8, TextureFormat.RGBA32, false);
        var p = new Color[64];
        for (int y = 0; y < 8; y++)
            for (int x = 0; x < 8; x++)
            {
                float u = (x - 3.5f) / 4f, v = (y - 3.5f) / 4f;
                float r = Mathf.Sqrt(u * u + v * v) + (((x * 7 + y * 13) % 5) - 2) * 0.05f;
                p[y * 8 + x] = r < 0.62f ? Color.white : r < 0.92f ? new Color(1, 1, 1, 0.5f) : Color.clear;
            }
        t.SetPixels(p);
        t.Apply();
        return t;
    }

    // İçi boş koni: tepe y = 0, taban y = -boy. uv.y tepede 1. Normaller dışa ve hafif yukarı.
    static Mesh KoniMeshi(float boy, float r0, float r1, int dilim)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
        float egim = (r1 - r0) / boy;
        for (int i = 0; i <= dilim; i++)
        {
            float a = i * Mathf.PI * 2 / dilim;
            var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var normal = (d + Vector3.up * egim).normalized;
            v.Add(d * r0); n.Add(normal); uv.Add(new Vector2(i / (float)dilim, 1));
            v.Add(d * r1 + Vector3.down * boy); n.Add(normal); uv.Add(new Vector2(i / (float)dilim, 0));
        }
        for (int i = 0; i < dilim; i++)
        {
            int b = i * 2;
            tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
        }
        var m = new Mesh();
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        return m;
    }

    // Hale: köşeleri gölgelendiricide kameraya çevrilen kare. Sınır kutusu büyük (kırpılmasın).
    static Mesh HaleMeshi()
    {
        var m = new Mesh();
        m.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) });
        m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
        m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 14);
        return m;
    }

    // İç pencere karesi: 1x1, köşe rengi yukarıda parlak, aşağıda soluk (gökyüzünden gelen ışık)
    static Mesh CamMeshi()
    {
        var m = new Mesh();
        m.SetVertices(new List<Vector3> { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) });
        m.SetUVs(0, new List<Vector2> { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) });
        var alt = new Color(0.45f, 0.45f, 0.45f, 1); var ust = Color.white;
        m.SetColors(new List<Color> { alt, alt, ust, ust });
        m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        m.RecalculateBounds();
        return m;
    }

    static Mesh Duzlem(float boy)
    {
        float h = boy / 2;
        var m = new Mesh();
        m.SetVertices(new List<Vector3> { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h) });
        m.SetNormals(Enumerable.Repeat(Vector3.up, 4).ToList());
        m.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
        m.RecalculateBounds();
        return m;
    }

    // Yer sisi ızgarası: kenara doğru köşe alfası söner (oyuncuyla gelen kenar görünmesin)
    static Mesh SisIzgarasi(float boy, float adim, float solmaBas, float solmaSon)
    {
        int n = Mathf.RoundToInt(boy / adim) + 1;
        var v = new Vector3[n * n]; var c = new Color[n * n]; var tri = new List<int>();
        for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                var p = new Vector3(-boy / 2 + x * adim, 0, -boy / 2 + z * adim);
                v[z * n + x] = p;
                float r = new Vector2(p.x, p.z).magnitude;
                c[z * n + x] = new Color(1, 1, 1, 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(solmaBas, solmaSon, r)));
            }
        for (int z = 0; z < n - 1; z++)
            for (int x = 0; x < n - 1; x++)
            {
                int i = z * n + x;
                tri.AddRange(new[] { i, i + n, i + 1, i + 1, i + n, i + n + 1 });
            }
        var m = new Mesh();
        m.vertices = v; m.colors = c; m.SetTriangles(tri, 0);
        m.RecalculateNormals();
        m.bounds = new Bounds(Vector3.zero, new Vector3(boy, 4, boy));
        return m;
    }

    // ---------------- Görüntü ----------------

    // Dosya adı, konum (x, z), bakış (derece, 0 = kuzey), aşağı bakış (derece), iç zeminin yüksekliği
    static readonly (string ad, float x, float z, float yon, float egim, float zemin)[] Bakislar =
    {
        ("ev_ici",               -59f,  -49.6f, 200,  8, 0.12f),
        ("ev_onu",               -56f,  -38.5f, 205,  2, 0f),
        ("ev_sokagi_orta",       -20f,  -38.5f,  95,  2, 0f),
        ("hastane_caddesi_basi",  45.5f,-33f,     0,  1, 0f),
        ("hastane_caddesi_orta",  44f,    8f,     4,  0, 0f),
        ("hastane_onu",           45f,   33f,     0, -4, 0f),
        ("hastane_lobi",          45f,   48.2f,   0,  2, 0.1f),
        ("ilac_deposu",           55.5f, 59.3f,  10,  6, 0.1f),
        ("hac_uzaktan",          -20f,  -40f,    34, -4, 0f),
        // 3. aşama
        ("carsi_basi",           -25f,  -33f,     0,  1, 0f),     // Ev Sokağı kavşağından Çarşı Sokağı'na
        ("carsi_orta",           -26.5f, -8f,    40,  0, 0f),     // market ve eczanenin önü
        ("ust_sokak_bati",       -22f,   30f,    90,  1, 0f),     // Üst Sokak boyunca doğuya (barikat, varil ateşi)
        ("ust_sokak_dogu",        40f,   30.5f, 270,  1, 0f),
        ("meydan_guney",           9f,  -31f,     0, -6, 0f),     // meydana güneyden: saat kulesi
        ("meydan_kuzey",          12f,   21f,   185, -6, 0f),
        ("kule_ev_sokagindan",   -30f,  -40f,    62, -8, 0f),     // kadran sisin içinden
        ("eczane_haci",          -28.5f,  7f,   120, -12, 0f),    // eczanenin yeşil haçı
        ("market_neon",          -28.5f, -8f,   105, -14, 0f),    // marketin çatısındaki neon tabela
        ("varil_atesi",            0f,   31f,    64,  3, 0f),     // Üst Sokak'ta varil ateşi (Varil_Ust_1)
        ("carsi_uzaktan",        -25f,   24f,   180, -3, 0f),     // Çarşı Sokağı'na kuzeyden: haç ve neon sisin içinden
        ("hac_meydandan",          0f,  -20f,    38, -8, 0f),     // kırmızı haç meydandan görünüyor mu
    };

    [MenuItem("Oyun/Ortam/Görüntüleri Al")]
    public static void SonraGoruntuleri() => Goruntuler("ortam2_");

    // Komut satırı: Ortam kökü yeniden kurulmadan önceki görüntüler
    public static void OnceGoruntuleri()
    {
        EditorSceneManager.OpenScene(SahneYolu);
        Goruntuler("ortam2_once_");
        IsikButcesi();
    }

    // Komut satırı: kur, kaydet, görüntü al (görüntüden sonra kaydedilmez: önizlemenin ışık değişiklikleri sahneye girmez)
    public static void KurVeGoruntu()
    {
        var sahne = EditorSceneManager.OpenScene(SahneYolu);
        Calistir();
        EditorSceneManager.SaveScene(sahne);
        AssetDatabase.SaveAssets();
        Goruntuler("ortam2_");
    }

    static string GoruntuKlasoru()
    {
        string klasor = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Belgeler/Goruntu"));
        Directory.CreateDirectory(klasor);
        return klasor;
    }

    public static void Goruntuler(string onEk)
    {
        if (EditorSceneManager.GetActiveScene().path != SahneYolu) EditorSceneManager.OpenScene(SahneYolu);
        string klasor = GoruntuKlasoru();
        var yon = Object.FindFirstObjectByType<OrtamYonetici>();
        float zaman = 3.3f;
        foreach (var b in Bakislar)
        {
            var konum = new Vector3(b.x, Goz + b.zemin, b.z);
            Hazirla(yon, konum, zaman);
            Texture2D kare = Cek(konum, b.yon, b.egim, 640, 360);
            Yaz(Path.Combine(klasor, onEk + b.ad + ".png"), new[] { kare }, null, 2);
            zaman += 1.7f;
        }
        if (yon != null) { yon.CalismaAniBitir(); yon.SabitleriUygula(); }
        Debug.Log("[Ortam] Görüntüler yazıldı: " + klasor);
    }

    // Çok katlı hastanenin cephesi ve haçı: sokaktan, göz hizasından (dünya)
    static readonly (string ad, Vector3 yer, float yon, float egim)[] CepheBakislari =
    {
        ("hastane_onu",       new Vector3(45f, Goz, 33f),    0,  -24),
        ("hastane_caddesi",   new Vector3(44f, Goz, 8f),     3,  -12),
        ("hac_ev_sokagindan", new Vector3(-20f, Goz, -40f), 34,  -10),
        ("hac_meydandan",     new Vector3(0f, Goz, -20f),   38,  -12),
        ("hac_kavsaktan",     new Vector3(45f, Goz, -38f),   0,  -10),
    };

    public static void KatGoruntuleri(string onEk)
    {
        string klasor = GoruntuKlasoru();
        var yon = Object.FindFirstObjectByType<OrtamYonetici>();
        foreach (var b in CepheBakislari)
        {
            Hazirla(yon, b.yer, 3.3f);
            Yaz(Path.Combine(klasor, onEk + b.ad + ".png"), new[] { Cek(b.yer, b.yon, b.egim, 640, 360) }, null, 2);
        }
        if (yon != null) { yon.CalismaAniBitir(); yon.SabitleriUygula(); }
        Debug.Log("[Ortam] Cephe görüntüleri yazıldı: " + klasor);
    }

    static void Hazirla(OrtamYonetici yon, Vector3 konum, float zaman)
    {
        if (yon == null) return;
        yon.Kare(konum, zaman, 0);
        foreach (var ps in yon.GetComponentsInChildren<ParticleSystem>()) ps.Simulate(6f, true, true);
        yon.Kare(konum, zaman, 0);   // iç mekana doğan yaprakları kaldırır
    }

    // ---- Seçenek görüntüleri: aynı kadraj, ayar dosyasının geçici kopyasıyla (asıl dosya değişmez) ----

    /// ZEVK kararları için: her konuda ilk hal (A) ve seçenekler (B, C) aynı kadrajdan alt alta. Varsayılan B'dir.
    /// Seçilen seçenek "Oyun > Ortam > Seçenek Uygula" menüsünden ayar dosyasına yazılır (A = ilk hal).
    [MenuItem("Oyun/Ortam/Seçenek Görüntüleri")]
    public static void SecenekGoruntuleri()
    {
        if (EditorSceneManager.GetActiveScene().path != SahneYolu) EditorSceneManager.OpenScene(SahneYolu);
        var yon = Object.FindFirstObjectByType<OrtamYonetici>();
        if (yon == null || yon.ayarlar == null) { Debug.LogError("[Ortam] Önce Oyun > Ortamı Kur."); return; }
        string klasor = GoruntuKlasoru();

        Secenek(yon, Path.Combine(klasor, "ortam2_secenek_huzme_yakin.png"), new Vector3(-58f, Goz, -42.5f), 100, -6, HuzmeA, HuzmeB, HuzmeC);
        Secenek(yon, Path.Combine(klasor, "ortam2_secenek_huzme_hastane.png"), new Vector3(45f, Goz, 33f), 0, -4, HuzmeA, HuzmeB, HuzmeC);
        Secenek(yon, Path.Combine(klasor, "ortam2_secenek_yildiz.png"), new Vector3(-20f, Goz, -40f), 34, -14, YildizA, YildizB, YildizC);
        Secenek(yon, Path.Combine(klasor, "ortam2_secenek_yersisi_cadde.png"), new Vector3(44f, Goz, 8f), 4, 8, SisA, SisB);
        Secenek(yon, Path.Combine(klasor, "ortam2_secenek_yersisi_sokak.png"), new Vector3(-20f, Goz, -38.5f), 95, 6, SisA, SisB);
        Secenek(yon, Path.Combine(klasor, "ortam2_secenek_pencere_ic.png"), new Vector3(-59f, Goz + 0.12f, -49.6f), 200, 8, PencereA, PencereB, PencereC);

        HuzmeMeshiniYenile(yon.ayarlar);
        yon.CalismaAniBitir(); yon.SabitleriUygula();
        Debug.Log("[Ortam] Seçenek görüntüleri yazıldı: " + klasor + " (ortam2_secenek_*.png; A = ilk hal, üstte; varsayılan B)");
    }

    /// Düzeltmelerin öncesi ve sonrası: aynı kadraj, dört seçenek B iken (asıl ayar dosyası değişmez).
    public static void DuzeltmeGoruntuleri(string etiket)
    {
        if (EditorSceneManager.GetActiveScene().path != SahneYolu) EditorSceneManager.OpenScene(SahneYolu);
        var yon = Object.FindFirstObjectByType<OrtamYonetici>();
        if (yon == null || yon.ayarlar == null) { Debug.LogError("[Ortam] Önce Oyun > Ortamı Kur."); return; }
        string klasor = GoruntuKlasoru();
        System.Action<OrtamAyarlari> b = a => { HuzmeB(a); YildizB(a); SisB(a); PencereB(a); };
        Secenek(yon, Path.Combine(klasor, $"ortam2_duzeltme_yansima_{etiket}.png"), new Vector3(-58f, Goz, -42.5f), 100, -6, b);
        Secenek(yon, Path.Combine(klasor, $"ortam2_duzeltme_yansima_ev_sokagi_{etiket}.png"), new Vector3(-40f, Goz, -40f), 270, -8, b);
        Secenek(yon, Path.Combine(klasor, $"ortam2_duzeltme_kadran_{etiket}.png"), new Vector3(-20f, Goz, -40f), 34, -14, b);
        Secenek(yon, Path.Combine(klasor, $"ortam2_duzeltme_kadran_kose_{etiket}.png"), new Vector3(-6f, Goz, -21f), 45, -22, b);
        Secenek(yon, Path.Combine(klasor, $"ortam2_duzeltme_market_{etiket}.png"), new Vector3(-28.5f, Goz, -8f), 105, -14, b);
        HuzmeMeshiniYenile(yon.ayarlar);
        yon.CalismaAniBitir(); yon.SabitleriUygula();
        Debug.Log($"[Ortam] Düzeltme görüntüleri yazıldı: {klasor} (ortam2_duzeltme_*_{etiket}.png)");
    }

    // B: ince, ışığı lambanın altında toplanan, yere inmeden sönen, lambanın dibinde solan hüzme; hale küçük. C: koni yok.
    public static void HuzmeB(OrtamAyarlari a)
    {
        a.huzmeGucu = 0.075f; a.huzmeAltYaricap = 1.5f; a.huzmeDikeySonme = 2.4f; a.huzmeKenarSonme = 4.5f; a.huzmeKademe = 10;
        a.huzmeDipBas = 3f; a.huzmeDipBoy = 6f; a.huzmeDipEnAz = 0.3f;
        a.haleBoyutu = 0.55f; a.haleGucu = 0.32f;
    }
    public static void HuzmeC(OrtamAyarlari a) { HuzmeA(a); a.huzmeGucu = 0f; }
    // A: ilk hal (22 Aralık'taki zevk kararından önceki değerler). Ayar betiğinin varsayılanı artık B'dir.
    public static void HuzmeA(OrtamAyarlari a)
    {
        a.huzmeGucu = 0.09f; a.huzmeAltYaricap = 1.8f; a.huzmeDikeySonme = 1.4f; a.huzmeKenarSonme = 3f; a.huzmeKademe = 6;
        a.huzmeDipBas = 0f; a.huzmeDipBoy = 0f; a.huzmeDipEnAz = 0.25f;
        a.haleBoyutu = 0.75f; a.haleGucu = 0.4f;
    }
    public static void YildizA(OrtamAyarlari a) { a.yildizYogunlugu = 0.35f; a.yildizParlakligi = 0.45f; }
    public static void SisA(OrtamAyarlari a) { a.yerSisiKatman = 2; a.yerSisiKademe = 4; a.yerSisiTitrek = 0f; }
    public static void PencereA(OrtamAyarlari a) { a.pencereIcGucu = 0f; }

    [MenuItem("Oyun/Ortam/Seçenek Uygula/Hüzme A (ilk hal)")] static void UygulaHuzmeA() => Uygula("Hüzme A", HuzmeA);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Hüzme B (ince, dipte solan)")] static void UygulaHuzmeB() => Uygula("Hüzme B", a => { HuzmeA(a); HuzmeB(a); });
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Hüzme C (koni yok)")] static void UygulaHuzmeC() => Uygula("Hüzme C", HuzmeC);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Yıldız A (ilk hal)")] static void UygulaYildizA() => Uygula("Yıldız A", YildizA);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Yıldız B (seyrek)")] static void UygulaYildizB() => Uygula("Yıldız B", YildizB);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Yıldız C (yok)")] static void UygulaYildizC() => Uygula("Yıldız C", YildizC);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Yer sisi A (ilk hal)")] static void UygulaSisA() => Uygula("Yer sisi A", SisA);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Yer sisi B (dört ince katman)")] static void UygulaSisB() => Uygula("Yer sisi B", SisB);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Pencere A (ilk hal)")] static void UygulaPencereA() => Uygula("Pencere A", PencereA);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Pencere B (hafif parıltı)")] static void UygulaPencereB() => Uygula("Pencere B", PencereB);
    [MenuItem("Oyun/Ortam/Seçenek Uygula/Pencere C (belirgin parıltı)")] static void UygulaPencereC() => Uygula("Pencere C", PencereC);

    /// Seçeneği ayar dosyasına yazar ve sahneye uygular. Sahne yeniden kurulmaz; "Ortamı Kur" gerekmez.
    public static void Uygula(string ad, System.Action<OrtamAyarlari> degisiklik)
    {
        var a = AssetDatabase.LoadAssetAtPath<OrtamAyarlari>(AyarYolu);
        if (a == null) { Debug.LogError("[Ortam] Ayar dosyası yok: önce Oyun > Ortamı Kur."); return; }
        Undo.RecordObject(a, "Ortam seçeneği: " + ad);
        degisiklik(a);
        EditorUtility.SetDirty(a);
        HuzmeMeshiniYenile(a);
        var yon = Object.FindFirstObjectByType<OrtamYonetici>();
        if (yon != null) { yon.SabitleriUygula(); EditorSceneManager.MarkSceneDirty(yon.gameObject.scene); }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Ortam] Seçenek uygulandı: {ad}. Ayarlar: {AyarYolu}. Sahneyi kaydet (Ctrl+S).");
    }
    public static void YildizB(OrtamAyarlari a) { a.yildizYogunlugu = 0.15f; a.yildizParlakligi = 0.28f; }
    public static void YildizC(OrtamAyarlari a) { YildizA(a); a.yildizYogunlugu = 0f; }
    public static void SisB(OrtamAyarlari a) { a.yerSisiKatman = 4; a.yerSisiKademe = 8; a.yerSisiTitrek = 0.9f; }
    public static void PencereB(OrtamAyarlari a) { a.pencereIcGucu = 0.2f; }
    public static void PencereC(OrtamAyarlari a) { a.pencereIcGucu = 0.35f; }

    static void Secenek(OrtamYonetici yon, string dosya, Vector3 konum, float bakis, float egim, params System.Action<OrtamAyarlari>[] secenekler)
    {
        OrtamAyarlari asil = yon.ayarlar;
        var kareler = new List<Texture2D>();
        foreach (var degisiklik in secenekler)
        {
            OrtamAyarlari kopya = Object.Instantiate(asil);
            degisiklik(kopya);
            yon.ayarlar = kopya;
            HuzmeMeshiniYenile(kopya);
            yon.SabitleriUygula();
            Hazirla(yon, konum, 3.3f);
            kareler.Add(Cek(konum, bakis, egim, 640, 360));
            yon.ayarlar = asil;
            Object.DestroyImmediate(kopya);
        }
        yon.SabitleriUygula();
        Yaz(dosya, kareler, kareler.Count > 1 ? new[] { 'A', 'B', 'C', 'D' } : null, 2);
    }

    static void HuzmeMeshiniYenile(OrtamAyarlari a)
    {
        var m = AssetDatabase.LoadAssetAtPath<Mesh>($"{Klasor}/Meshler/Ortam_Huzme.asset");
        if (m == null) return;
        MeshKaydet("Ortam_Huzme", KoniMeshi(m.bounds.size.y, 0.22f, a.huzmeAltYaricap, 10));
    }

    // Oyuncunun gözünden iç çözünürlükte tek kare
    static Texture2D Cek(Vector3 konum, float yon, float egim, int en, int boy)
    {
        var go = new GameObject("OrtamGoruntuKamerasi");
        go.transform.SetPositionAndRotation(konum, Quaternion.Euler(egim, yon, 0));
        var kamera = go.AddComponent<Camera>();
        kamera.fieldOfView = 70; // oyuncu kamerasıyla aynı (OyuncuKamera.gorusAcisi)
        kamera.nearClipPlane = 0.05f;
        kamera.farClipPlane = 200;
        kamera.clearFlags = CameraClearFlags.Skybox;
        var veri = kamera.GetUniversalAdditionalCameraData();
        veri.renderPostProcessing = true;
        veri.antialiasing = AntialiasingMode.None;

        var rt = new RenderTexture(en, boy, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Point };
        kamera.targetTexture = rt;
        var urp = UniversalRenderPipeline.asset;
        float eskiOlcek = urp.renderScale;
        urp.renderScale = 1;
        bool eskiAsenkron = ShaderUtil.allowAsyncCompilation;
        ShaderUtil.allowAsyncCompilation = false;
        kamera.Render();
        kamera.Render();
        ShaderUtil.allowAsyncCompilation = eskiAsenkron;
        urp.renderScale = eskiOlcek;

        RenderTexture.active = rt;
        var kucuk = new Texture2D(en, boy, TextureFormat.RGB24, false);
        kucuk.ReadPixels(new Rect(0, 0, en, boy), 0, 0);
        kucuk.Apply();
        RenderTexture.active = null;
        kamera.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(go);
        return kucuk;
    }

    // 5x7 harfler (üst satırdan alta, bit 4 = sol)
    static readonly Dictionary<char, int[]> Harfler = new Dictionary<char, int[]>
    {
        ['A'] = new[] { 0b01110, 0b10001, 0b10001, 0b11111, 0b10001, 0b10001, 0b10001 },
        ['B'] = new[] { 0b11110, 0b10001, 0b10001, 0b11110, 0b10001, 0b10001, 0b11110 },
        ['C'] = new[] { 0b01110, 0b10001, 0b10000, 0b10000, 0b10000, 0b10001, 0b01110 },
        ['D'] = new[] { 0b11110, 0b10001, 0b10001, 0b10001, 0b10001, 0b10001, 0b11110 },
    };

    /// Kareleri nearest büyüterek alt alta tek PNG'ye yazar; etiket verilirse her karenin sol üstüne harf basar.
    static void Yaz(string dosya, IList<Texture2D> kareler, char[] etiketler, int kat)
    {
        int en = kareler[0].width, boy = kareler[0].height, adet = kareler.Count;
        const int ara = 4;
        int E = en * kat, B = boy * kat, toplamBoy = B * adet + ara * (adet - 1);
        var b = new Color32[E * toplamBoy];
        for (int i = 0; i < b.Length; i++) b[i] = new Color32(255, 255, 255, 255);
        for (int k = 0; k < adet; k++)
        {
            Color32[] p = kareler[k].GetPixels32();
            int taban = (adet - 1 - k) * (B + ara);   // ilk kare en üstte (doku satırları alttan başlar)
            for (int y = 0; y < B; y++)
                for (int x = 0; x < E; x++)
                    b[(taban + y) * E + x] = p[(y / kat) * en + x / kat];
            if (etiketler != null && k < etiketler.Length && Harfler.TryGetValue(etiketler[k], out int[] harf))
            {
                const int olcek = 6, kenar = 10;
                for (int y = 0; y < 7 * olcek + 12; y++)
                    for (int x = 0; x < 5 * olcek + 12; x++)
                    {
                        int hx = (x - 6) / olcek, hy = (y - 6) / olcek;
                        bool dolu = x >= 6 && y >= 6 && hx < 5 && hy < 7 && (harf[hy] >> (4 - hx) & 1) == 1;
                        b[(taban + B - 1 - kenar - y) * E + kenar + x] = dolu ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
                    }
            }
            Object.DestroyImmediate(kareler[k]);
        }
        var buyuk = new Texture2D(E, toplamBoy, TextureFormat.RGB24, false);
        buyuk.SetPixels32(b);
        File.WriteAllBytes(dosya, buyuk.EncodeToPNG());
        Object.DestroyImmediate(buyuk);
    }

    // ---------------- Bütçe ----------------

    // URP Forward: bir nesneyi en çok 8 ek ışık aydınlatır. Menzil küresi nesnenin sınır kutusuna değen ışıkları sayar.
    // Işık almayan gölgelendiriciler ("IsikAlmaz" etiketi: yer sisi, hüzme, hale, yansıma, parçacık) sayılmaz:
    // bunlar URP'nin nesne başına ışık listesini okumaz, sınır onları etkilemez.
    // Not: OrtamYonetici oyunda hastanenin iç ya da dış ışıklarından görünmeyenleri kapatır (bkz. HastaneIsiklari).
    [MenuItem("Oyun/Ortam/Işık Bütçesi")]
    public static void IsikButcesi()
    {
        var hepsi = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.enabled).ToArray();
        var isiklar = hepsi.Where(l => l.type != LightType.Directional).ToArray();
        // Oyunda OrtamYonetici oyuncu hastanenin dışındayken iç ışıkları, içindeyken dış ışıkları kapatır:
        // iki hal ayrı sayılır, nesnenin aldığı ışık ikisinden büyük olanıdır.
        bool YalnizIc(Light l) => l.name == "Isik_Koridor" || l.name == "Isik_Depo";
        bool YalnizDis(Light l) => l.name == "Isik_Hac" || (l.transform.parent != null && l.transform.parent.name == "Ambulans");
        var disarida = isiklar.Where(l => !YalnizIc(l)).ToArray();
        var iceride = isiklar.Where(l => !YalnizDis(l)).ToArray();
        var rapor = new StringBuilder();
        int enCok = 0, isikAlmaz = 0, asan = 0; string enCokAd = "";
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer || r is ParticleSystemRenderer)) continue;
            Material[] mats = r.sharedMaterials.Where(m => m != null).ToArray();   // parçacık çizicinin boş iz malzemesi sayılmaz
            if (mats.Length > 0 && mats.All(IsikAlmaz)) { isikAlmaz++; continue; }
            Bounds b = r.bounds;
            var degen = disarida.Where(l => b.SqrDistance(l.transform.position) < l.range * l.range).ToArray();
            var degenIc = iceride.Where(l => b.SqrDistance(l.transform.position) < l.range * l.range).ToArray();
            if (degenIc.Length > degen.Length) degen = degenIc;
            if (degen.Length > enCok) { enCok = degen.Length; enCokAd = Yol(r.transform); }
            if (degen.Length > 8)
            {
                asan++;
                rapor.AppendLine($"  {Yol(r.transform)}: {degen.Length} ({string.Join(", ", degen.Select(l => l.name + "@" + l.transform.parent?.name))})");
            }
        }
        // Yer sisinin dizisi: oyunda yalnız oyuncunun çevresindeki ışıklar yazılır. Haritayı 5 m'lik adımlarla gezip en kalabalık yeri bul.
        int diziEnCok = 0;
        if (isiklar.Length > 0)
        {
            var alan = new Bounds(isiklar[0].transform.position, Vector3.zero);
            foreach (Light l in isiklar) alan.Encapsulate(l.transform.position);
            for (float x = alan.min.x; x <= alan.max.x + 5; x += 5)
                for (float z = alan.min.z; z <= alan.max.z + 5; z += 5)
                {
                    int yakin = isiklar.Count(l =>
                    {
                        Vector3 p = l.transform.position; float s = OrtamYonetici.IsikGorusUzakligi + l.range;
                        return (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z) <= s * s;
                    });
                    diziEnCok = Mathf.Max(diziEnCok, yakin);
                }
        }
        string sonuc = asan == 0 ? "TEMİZ: 8'i aşan nesne yok." : $"SINIR AŞILDI: {asan} nesne 8'den çok ışık alıyor:\n{rapor}";
        string mesaj = $"[Ortam] Işık bütçesi: {isiklar.Length} nokta/koni ışığı, gölgeli {hepsi.Count(l => l.shadows != LightShadows.None)} (sınır 2). " +
                       $"Nesne başına en çok {enCok} ({enCokAd}; hastanenin içi ve dışı ayrı sayıldı). Işık almayan {isikAlmaz} çizici sayılmadı. " +
                       $"Yer sisinin ışık dizisi: oyunda aynı anda en çok {diziEnCok}/{OrtamYonetici.EnCokIsik} (oyuncuya {OrtamYonetici.IsikGorusUzakligi:F0} m'den yakın olanlar).\n{sonuc}";
        if (asan == 0 && diziEnCok <= OrtamYonetici.EnCokIsik) Debug.Log(mesaj); else Debug.LogWarning(mesaj);
        foreach (string kok in new[] { "Sehir", "Oynanis", "Ortam" })
        {
            var g = GameObject.Find("/" + kok);
            if (g == null) continue;
            Debug.Log($"[Ortam] {kok}: ışık {g.GetComponentsInChildren<Light>().Length}, çizici {g.GetComponentsInChildren<Renderer>().Length}, parçacık {g.GetComponentsInChildren<ParticleSystem>().Length}");
        }
    }

    /// Oyuncuyu haritada ve hastanenin katlarında gezdirir; her yerde OrtamYonetici'nin o an AÇIK bıraktığı ışıklara oyuncunun
    /// fenerini ve namlu ışığını ekleyip nesne başına ışığı sayar. Fener her yöne bakabilir: menzil küresinin tamamı sayılır.
    [MenuItem("Oyun/Ortam/Işık Bütçesi: Oyuncuyla Gez (fener ve namlu dahil)")]
    public static void IsikButcesiGez() => Debug.Log(IsikGezisi(out _));

    public static string IsikGezisi(out int enCok)
    {
        enCok = 0;
        var yon = Object.FindFirstObjectByType<OrtamYonetici>();
        if (yon == null) return "[Ortam] Ortam kökü yok.";
        var tumu = Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(l => l.type != LightType.Directional).ToArray();
        Transform oyuncu = GameObject.FindWithTag("Player")?.transform;
        Light fener = tumu.FirstOrDefault(l => l.type == LightType.Spot && (l.name.Contains("Fener") || (oyuncu != null && l.transform.IsChildOf(oyuncu))));
        Light namlu = tumu.FirstOrDefault(l => l.name == "Namlu_Isigi");
        float fenerMenzili = fener != null ? fener.range : 18f, namluMenzili = namlu != null ? namlu.range : 7f;
        var isiklar = tumu.Where(l => l != fener && l != namlu).ToArray();

        var nesneler = new List<(string ad, Bounds b, int[] isik)>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!r.enabled || !(r is MeshRenderer || r is SkinnedMeshRenderer || r is ParticleSystemRenderer)) continue;
            Material[] m = r.sharedMaterials.Where(x => x != null).ToArray();
            if (m.Length == 0 || m.All(IsikAlmaz) || m.All(x => x.shader.name == "Oyun/Isiyan Sis Az")) continue;
            Bounds b = r.bounds;
            nesneler.Add((Yol(r.transform), b, Enumerable.Range(0, isiklar.Length).Where(i => isiklar[i].range > 0 && (isiklar[i].cullingMask & (1 << r.gameObject.layer)) != 0 && (isiklar[i] == yon.gozIsigi || b.SqrDistance(isiklar[i].transform.position) < 14f * 14f + isiklar[i].range * isiklar[i].range)).ToArray()));
        }

        var yerler = new List<(string bolum, Vector3 p)>();
        Vector4 h = OrtamYonetici.HastaneIci;
        for (float x = -72; x <= 78; x += 4) for (float z = -60; z <= 48; z += 4)
            if (x < h.x || x > h.z || z < h.y) yerler.Add(("sokak", new Vector3(x, 1.6f, z)));
        for (float x = h.x + 1; x < h.z; x += 1.5f) for (float z = h.y + 0.8f; z < h.w; z += 1.5f)
        {
            yerler.Add(("zemin kat", new Vector3(x, 1.7f, z)));
            yerler.Add(("1. kat", new Vector3(x, 5.7f, z)));
            yerler.Add(("2. kat", new Vector3(x, 9.7f, z)));
        }
        foreach (var e in yon.girilenEvler)
            for (float x = e.ic.x + 0.5f; x < e.ic.z; x += 1f) for (float z = e.ic.y + 0.5f; z < e.ic.w; z += 1f) yerler.Add(("girilen ev", new Vector3(x, 1.7f, z)));
        for (float x = -63.5f; x < -56; x += 1f) for (float z = -55f; z < -48.5f; z += 1f) yerler.Add(("Veronica'nın evi", new Vector3(x, 1.72f, z)));
        // Merdiven boşluğu: hastane yereli x -5,9..5,9; z -10,7..0,2 -> dünya x 39,1..50,9; z 57,8..68,7
        for (float y = 1.7f; y <= 9.7f; y += 0.2f) for (float x = 39.6f; x < 51; x += 2.5f) for (float z = 58.2f; z < 69; z += 2.5f)
            yerler.Add((y < 5.7f ? "merdiven 0-1" : "merdiven 1-2", new Vector3(x, y, z)));

        var sonuc = new SortedDictionary<string, (int adet, string ne)>();
        var hastaneMeshleri = new SortedDictionary<string, int>();
        int asanYer = 0; float zaman = 3;
        // Yürüyen zombi ve açılan kapı: aynı bölümde, oyuncunun 16 m çevresindeki her noktada bir gövde varmış gibi sayılır
        var gezen = new SortedDictionary<string, (int adet, string ne)>();
        int dusman = 1 << LayerMask.NameToLayer("Dusman");
        var bolumYerleri = yerler.GroupBy(y => y.bolum).ToDictionary(g => g.Key, g => g.Select(y => y.p).ToArray());
        var acik = new bool[isiklar.Length];
        foreach (var (bolum, p) in yerler)
        {
            yon.Kare(p, zaman += 0.37f, 0);
            for (int i = 0; i < isiklar.Length; i++) acik[i] = isiklar[i].enabled;
            bool asti = false;
            foreach (Vector3 q in bolumYerleri[bolum])
            {
                if ((q - p).sqrMagnitude > 256f) continue;
                var b = new Bounds(q - Vector3.up * 0.55f, new Vector3(1f, 2.1f, 1f));
                int adet = 0;
                for (int i = 0; i < isiklar.Length; i++)
                    if (acik[i] && (isiklar[i].cullingMask & dusman) != 0 && b.SqrDistance(isiklar[i].transform.position) < isiklar[i].range * isiklar[i].range) adet++;
                float d = b.SqrDistance(p);
                if (d < fenerMenzili * fenerMenzili) adet++;
                if (d < namluMenzili * namluMenzili) adet++;
                if (adet > 8) asti = true;
                if (!gezen.TryGetValue(bolum, out var e) || adet > e.adet)
                    gezen[bolum] = (adet, $"gövde {q:F0}, oyuncu {p:F0}: " + string.Join(", ", isiklar.Where((l, i) => acik[i] && (l.cullingMask & dusman) != 0 && b.SqrDistance(l.transform.position) < l.range * l.range).Select(l => l.name == "Isik" ? l.transform.parent.name : l.name)));
            }
            foreach (var n in nesneler)
            {
                int adet = 0;
                foreach (int i in n.isik)
                    if (acik[i] && n.b.SqrDistance(isiklar[i].transform.position) < isiklar[i].range * isiklar[i].range) adet++;
                float d = n.b.SqrDistance(p);
                if (d < fenerMenzili * fenerMenzili) adet++;
                if (d < namluMenzili * namluMenzili) adet++;
                if (adet > 8) asti = true;
                if (!sonuc.TryGetValue(bolum, out var e) || adet > e.adet)
                    sonuc[bolum] = (adet, $"{n.ad}, oyuncu {p:F1}: " + string.Join(", ", n.isik.Where(i => acik[i] && n.b.SqrDistance(isiklar[i].transform.position) < isiklar[i].range * isiklar[i].range).Select(i => isiklar[i].name == "Isik" ? isiklar[i].transform.parent.name : isiklar[i].name)) + ", + fener/namlu");
                if (n.ad.Contains("/ST_Hastane"))
                {
                    string kisa = bolum + " | " + n.ad.Substring(n.ad.IndexOf("/ST_Hastane") + 1);
                    if (kisa.EndsWith("Yatagi") ) continue;
                    hastaneMeshleri[kisa] = Mathf.Max(hastaneMeshleri.TryGetValue(kisa, out int o) ? o : 0, adet);
                }
            }
            if (asti) asanYer++;
        }
        yon.CalismaAniBitir(); yon.SabitleriUygula();
        enCok = Mathf.Max(sonuc.Values.Max(x => x.adet), gezen.Values.Max(x => x.adet));
        return $"[Ortam] Işık gezisi: {yerler.Count} yer, {nesneler.Count} nesne, {isiklar.Length} ışık + fener ({(fener != null ? "sahnedeki" : "varsayılan")}, menzil {fenerMenzili:F0} m) + namlu ({namluMenzili:F0} m). " +
               (enCok <= 8 ? $"TEMİZ: hiçbir yerde 8'i aşan nesne yok (en çok {enCok})." : $"SINIR AŞILDI: en çok {enCok}, {asanYer} yerde.") + "\n" +
               string.Join("\n", sonuc.Select(x => $"  {x.Key}: {x.Value.adet} ({x.Value.ne})")) +
               "\n  Yürüyen gövde: " + string.Join("; ", gezen.Select(x => $"{x.Key} {x.Value.adet} ({x.Value.ne})")) + "\n  " + GozIsigiDenetimi() + "\n  Hastane mesh'leri (bölüm | mesh: en çok ışık, fener ve namlu dahil): " +
               string.Join("; ", hastaneMeshleri.Select(x => $"{x.Key}: {x.Value}"));
    }

    /// Üst katların göz ışığı yalnız Dusman ve Etkilesim katmanını aydınlatır: hastanedeki kapıların görünen meshleri orada mı?
    static string GozIsigiDenetimi()
    {
        Vector4 h = OrtamYonetici.HastaneIci;
        var kanatlar = Object.FindObjectsByType<KapiCift>(FindObjectsSortMode.None)
            .Where(k => k.transform.position.x > h.x && k.transform.position.x < h.z && k.transform.position.z > h.y && k.transform.position.z < h.w)
            .SelectMany(k => k.GetComponentsInChildren<Renderer>()).ToArray();
        var disarida = kanatlar.Where(r => r.gameObject.layer != LayerMask.NameToLayer("Etkilesim")).ToArray();
        return $"Hastane kapıları: {kanatlar.Length} kanat, göz ışığı almayan {disarida.Length}{(disarida.Length > 0 ? " (katmanı Etkilesim olmalı): " + string.Join(", ", disarida.Select(r => Yol(r.transform))) : "")}";
    }

    /// Gölgelendiricinin alt gölgelendiricisinde "IsikAlmaz" = "True" etiketi varsa o malzeme URP'nin ışık listesini okumaz.
    public static bool IsikAlmaz(Material m)
    {
        if (m == null || m.shader == null) return false;
        // Unity etiket değerini küçük harfe çevirir ("True" -> "true")
        return string.Equals(m.GetTag("IsikAlmaz", false, ""), "true", System.StringComparison.OrdinalIgnoreCase);
    }

    static string Yol(Transform t) => t.parent == null ? t.name : Yol(t.parent) + "/" + t.name;
}
