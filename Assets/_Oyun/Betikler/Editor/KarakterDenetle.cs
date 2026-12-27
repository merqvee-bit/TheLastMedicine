using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// "Oyun > Karakterleri Denetle": Modeller klasöründeki Veronica ve zombi modellerini sözleşmeye göre denetler
/// (SAHNE.md "Karakter ölçü sözleşmesi", Belgeler/Notlar/karakter_sozlesme.md). Hiçbir şeyi değiştirmez; yalnız okur.
/// Öğrencinin modeli (ST_Veronica, ST_Zombi) varsa onu, yoksa deneme mankenini (ST_Manken_...) denetler.
/// Her satır GEÇTİ / KALDI / BİLGİ ile başlar; sonuç Console'a ve bir pencereye yazılır.
public static class KarakterDenetle
{
    const string ModelKlasoru = "Assets/_Oyun/Modeller";
    const string PrefabKlasoru = "Assets/_Oyun/Prefablar";
    const float EklemToleransi = 0.03f;

    static readonly string[] Parcalar =
    {
        "Kafa", "Govde", "Kalca", "Kol_Ust_L", "Kol_Ust_R", "Kol_Alt_L", "Kol_Alt_R",
        "Bacak_Ust_L", "Bacak_Ust_R", "Bacak_Alt_L", "Bacak_Alt_R",
    };
    static readonly string[] Kemikler =
    {
        "K_Kalca", "K_Govde", "K_Kafa", "K_Kol_Ust_L", "K_Kol_Ust_R", "K_Kol_Alt_L", "K_Kol_Alt_R", "K_El_L", "K_El_R",
        "K_Bacak_Ust_L", "K_Bacak_Ust_R", "K_Bacak_Alt_L", "K_Bacak_Alt_R", "K_Ayak_L", "K_Ayak_R",
    };

    class Olcu
    {
        public string asil, manken, prefab;
        public float boy, boyPayi, enCokEn, enCokDerinlik;
        public int enCokUcgen;
        public string[] klipler, dongululer;
        public bool kirikGerekli;
        // Eklem yükseklikleri ve sağ taraf için x (sol eksi işaretlisi)
        public (string kemik, float x, float y)[] eklemler;
    }

    static readonly Olcu Veronica = new Olcu
    {
        asil = "ST_Veronica", manken = "ST_Manken_Veronica", prefab = "Oyuncu",
        boy = 1.70f, boyPayi = 0.03f, enCokEn = 0.52f, enCokDerinlik = 0.40f, enCokUcgen = 1200,
        klipler = new[] { "Bekleme", "Yurume", "Kosma" }, dongululer = new[] { "Bekleme", "Yurume", "Kosma" },
        eklemler = new[]
        {
            ("K_Kalca", 0f, 0.90f), ("K_Govde", 0f, 1.00f), ("K_Kafa", 0f, 1.45f), ("K_Kol_Ust_R", 0.18f, 1.38f), ("K_Kol_Alt_R", 0.22f, 1.12f),
            ("K_El_R", 0.23f, 0.87f), ("K_Bacak_Ust_R", 0.09f, 0.87f), ("K_Bacak_Alt_R", 0.09f, 0.48f), ("K_Ayak_R", 0.09f, 0.08f),
        },
    };

    static readonly Olcu Zombi = new Olcu
    {
        asil = "ST_Zombi", manken = "ST_Manken_Zombi", prefab = "Zombi",
        boy = 1.75f, boyPayi = 0.05f, enCokEn = 0.60f, enCokDerinlik = 0.40f, enCokUcgen = 1200,
        klipler = new[] { "Bekleme", "Yurume", "Saldiri", "Sersem" }, dongululer = new[] { "Bekleme", "Yurume", "Sersem" },
        kirikGerekli = true,
        eklemler = new[]
        {
            ("K_Kalca", 0f, 0.93f), ("K_Govde", 0f, 1.03f), ("K_Kafa", 0f, 1.49f), ("K_Kol_Ust_R", 0.21f, 1.42f), ("K_Kol_Alt_R", 0.26f, 1.15f),
            ("K_El_R", 0.27f, 0.90f), ("K_Bacak_Ust_R", 0.10f, 0.90f), ("K_Bacak_Alt_R", 0.10f, 0.50f), ("K_Ayak_R", 0.10f, 0.08f),
        },
    };

    [MenuItem("Oyun/Karakterleri Denetle")]
    public static void Calistir()
    {
        string rapor = Rapor(out int gecen, out int kalan);
        Debug.Log(rapor);
        if (!Application.isBatchMode)
            EditorUtility.DisplayDialog("Karakterleri Denetle", $"{gecen} GEÇTİ, {kalan} KALDI.\n\nAyrıntı Console penceresinde (tek satıra tıkla, altta tamamı görünür).", "Tamam");
    }

    /// Denetimi yapar, raporu döndürür (test ve komut satırı için).
    public static string Rapor(out int gecen, out int kalan)
    {
        var satirlar = new List<string>();
        gecen = kalan = 0;
        foreach (Olcu o in new[] { Veronica, Zombi }) Denetle(o, satirlar, ref gecen, ref kalan);
        var sb = new StringBuilder();
        sb.AppendLine($"[Karakter denetimi] {gecen} GEÇTİ, {kalan} KALDI");
        foreach (string s in satirlar) sb.AppendLine(s);
        return sb.ToString();
    }

    static void Denetle(Olcu o, List<string> satirlar, ref int gecen, ref int kalan)
    {
        int g = 0, k = 0;
        void Sonuc(bool tamam, string ad, string ayrinti = "")
        {
            if (tamam) g++; else k++;
            satirlar.Add($"{(tamam ? "GEÇTİ" : "KALDI")}  {ad}{(ayrinti.Length > 0 ? "   [" + ayrinti + "]" : "")}");
        }

        string ad = Var(o.asil) ? o.asil : o.manken;
        string yol = $"{ModelKlasoru}/{ad}.fbx";
        satirlar.Add($"---- {o.prefab}: {ad}{(ad == o.manken ? "  (deneme mankeni; " + o.asil + ".fbx gelince o denetlenir)" : "")} ----");
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
        Sonuc(model != null, $"{yol} var");
        if (model == null) { gecen += g; kalan += k; return; }

        // İçe aktarma
        var ice = AssetImporter.GetAtPath(yol) as ModelImporter;
        Sonuc(ice != null && ice.animationType == ModelImporterAnimationType.Generic, "Rig Generic", ice != null ? ice.animationType.ToString() : "");
        Sonuc(model.GetComponent<Animator>() != null, "Kökte Animator var");

        // Parçalar ve kemikler (ADLA)
        Transform kok = model.transform;
        var eksikParca = Parcalar.Where(p => Bul(kok, p) == null || Bul(kok, p).GetComponent<Renderer>() == null).ToList();
        Sonuc(eksikParca.Count == 0, "11 parça adıyla var ve çiziliyor", eksikParca.Count > 0 ? "eksik: " + string.Join(", ", eksikParca) : "");
        var eksikKemik = Kemikler.Where(p => Bul(kok, p) == null).ToList();
        Sonuc(eksikKemik.Count == 0, "15 kemik adıyla var", eksikKemik.Count > 0 ? "eksik: " + string.Join(", ", eksikKemik) : "");

        // Ölçüler (dinlenme pozu, model kökü 0,0,0'da)
        int olcuOncesi = k;
        Renderer[] ciziciler = model.GetComponentsInChildren<Renderer>(true);
        if (ciziciler.Length > 0)
        {
            Bounds b = Sinir(ciziciler[0], kok);
            foreach (Renderer r in ciziciler) b.Encapsulate(Sinir(r, kok));
            Sonuc(Mathf.Abs(b.size.y - o.boy) <= o.boyPayi, $"Boy {o.boy:0.00} (±{o.boyPayi:0.00})", b.size.y.ToString("0.000"));
            Sonuc(b.size.x <= o.enCokEn + 0.005f, $"En en çok {o.enCokEn:0.00}", b.size.x.ToString("0.000"));
            Sonuc(b.size.z <= o.enCokDerinlik + 0.005f, $"Derinlik en çok {o.enCokDerinlik:0.00}", b.size.z.ToString("0.000"));
            Sonuc(Mathf.Abs(b.min.y) <= 0.02f, "Taban y = 0 (pivot ayak tabanında)", b.min.y.ToString("0.000"));
            Sonuc(Mathf.Abs(b.center.x) <= 0.03f, "Model x'te ortalı", b.center.x.ToString("0.000"));
        }
        var kayan = new List<string>();
        foreach (var (kemik, x, y) in o.eklemler)
        {
            Transform t = Bul(kok, kemik);
            if (t == null) continue;
            Vector3 p = t.position - kok.position;
            if (Mathf.Abs(p.y - y) > EklemToleransi || Mathf.Abs(p.x - x) > EklemToleransi) kayan.Add($"{kemik} ({p.x:0.00}; {p.y:0.00}), beklenen ({x:0.00}; {y:0.00})");
        }
        Sonuc(kayan.Count == 0, "Eklem yerleri sözleşmede (±3 cm)", string.Join(" | ", kayan));
        if (k > olcuOncesi)
            satirlar.Add("BİLGİ  Ölçüler FBX'teki varsayılan pozdan okunur. Model Blender'da poz verilmişken (kollar açık, gövde eğik) dışa aktarıldıysa en ve eklem ölçüsü tutmaz: iskeleti dinlenme pozuna alıp yeniden dışa aktar. Ölçü tutmasa da oyun çalışır; kamera, kapı ve el yuvası kayabilir.");
        Transform solKol = Bul(kok, "K_Kol_Ust_L"), sagKol = Bul(kok, "K_Kol_Ust_R");
        if (solKol != null && sagKol != null)
            Sonuc(solKol.position.x < kok.position.x && sagKol.position.x > kok.position.x, "_L eksi x'te, _R artı x'te", $"L {solKol.position.x:0.00}, R {sagKol.position.x:0.00}");

        // Üçgen, materyal, doku
        int ucgen = 0;
        foreach (Renderer r in ciziciler)
        {
            Mesh m = MeshBul(r);
            if (m == null) continue;
            for (int i = 0; i < m.subMeshCount; i++) ucgen += (int)m.GetIndexCount(i) / 3;
        }
        Sonuc(ucgen > 0 && ucgen <= o.enCokUcgen, $"Üçgen sayısı en çok {o.enCokUcgen}", ucgen.ToString());
        bool materyalTamam = ciziciler.Length > 0 && ciziciler.All(r => r.sharedMaterials.Length > 0 && r.sharedMaterials.All(m => m != null));
        Sonuc(materyalTamam, "Her parçada materyal var");

        // Klipler
        var klipler = AssetDatabase.LoadAllAssetsAtPath(yol).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        var eksikKlip = o.klipler.Where(c => !klipler.ContainsKey(c)).ToList();
        Sonuc(eksikKlip.Count == 0, "Klipler: " + string.Join(", ", o.klipler), eksikKlip.Count > 0 ? "eksik: " + string.Join(", ", eksikKlip) + "; dosyadaki: " + string.Join(", ", klipler.Keys) : "");
        var dongusuz = o.dongululer.Where(c => klipler.ContainsKey(c) && !klipler[c].isLooping).ToList();
        Sonuc(dongusuz.Count == 0, "Döngülü klipler döngüde (Loop Time)", string.Join(", ", dongusuz));

        // Kırık sürüm (yalnız zombi)
        if (o.kirikGerekli)
        {
            GameObject kirik = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelKlasoru}/{ad}_Kirik.fbx");
            Sonuc(kirik != null, $"{ad}_Kirik.fbx var (Cell Fracture kırıkları)");
            if (kirik != null)
            {
                var kiriksiz = Parcalar.Where(p => Bul(kirik.transform, p) == null || Bul(kirik.transform, p).GetComponentsInChildren<MeshFilter>(true).Length == 0).ToList();
                Sonuc(kiriksiz.Count == 0, "Her parçanın kırıkları var", kiriksiz.Count > 0 ? "kırıksız: " + string.Join(", ", kiriksiz) : "");
                int toplam = Parcalar.Sum(p => Bul(kirik.transform, p) != null ? Bul(kirik.transform, p).GetComponentsInChildren<MeshFilter>(true).Length : 0);
                satirlar.Add($"BİLGİ  Toplam kırık {toplam} (ölümde yalnız son vurulan parça kırıklarına ayrılır; havuz VurusAyarlari.azamiKirik)");
            }
        }

        // Oyunda kullanılıyor mu
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabKlasoru}/{o.prefab}.prefab");
        bool kullaniliyor = prefab != null && Bul(prefab.transform, ad) != null;
        Sonuc(kullaniliyor, $"{o.prefab}.prefab bu modeli kullanıyor", kullaniliyor ? "" : "\"Oyun > Oynanışı Kur\" çalıştır");
        if (kullaniliyor)
        {
            Animator anim = Bul(prefab.transform, ad).GetComponent<Animator>();
            Sonuc(anim != null && anim.runtimeAnimatorController != null, "Prefabda Animator denetleyicisi bağlı", anim != null && anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "");
            if (o == Veronica)
            {
                var govde = prefab.GetComponentInChildren<VeronicaGovde>(true);
                Sonuc(govde != null && govde.El != null, "Sağ kol ve el kemiği bağlı (kol bakış yönüne kalkar, tabanca ele gelir)");
            }
            else Sonuc(prefab.GetComponentsInChildren<ZombiParca>(true).Length == 11, "Prefabda 11 vurulabilir parça", prefab.GetComponentsInChildren<ZombiParca>(true).Length.ToString());
        }
        gecen += g; kalan += k;
    }

    static Mesh MeshBul(Renderer r)
        => r is SkinnedMeshRenderer s ? s.sharedMesh : (r.GetComponent<MeshFilter>() != null ? r.GetComponent<MeshFilter>().sharedMesh : null);

    // Parçanın model köküne göre sınırı (mesh köşelerinden; prefab varlığında Renderer.bounds'a güvenilmez)
    static Bounds Sinir(Renderer r, Transform kok)
    {
        Mesh m = MeshBul(r);
        Matrix4x4 d = kok.worldToLocalMatrix * r.transform.localToWorldMatrix;
        if (m == null) return new Bounds(d.GetColumn(3), Vector3.zero);
        Bounds b = new Bounds(d.MultiplyPoint3x4(m.bounds.center), Vector3.zero);
        for (int i = 0; i < 8; i++)
        {
            Vector3 kose = m.bounds.center + Vector3.Scale(m.bounds.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
            b.Encapsulate(d.MultiplyPoint3x4(kose));
        }
        return b;
    }

    static bool Var(string ad) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelKlasoru}/{ad}.fbx") != null;

    static Transform Bul(Transform kok, string ad)
    {
        foreach (Transform t in kok.GetComponentsInChildren<Transform>(true))
            if (t.name == ad) return t;
        return null;
    }
}
