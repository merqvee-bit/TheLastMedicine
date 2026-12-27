using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Dünya sohbetinin komut satırı araçları (Unity -batchmode -executeMethod ile):
///   DunyaAraclari.KurVeKaydet : Sehir sahnesini açar, "Şehri Yerleştir"i çalıştırır, sahneyi kaydeder.
///   DunyaAraclari.Goruntuler  : oyuncu göz yüksekliğinden (1,6 m) görüntüleri Belgeler/Goruntu içine yazar.
/// Menüden de çalışır: Oyun > Dünya > ...
public static class DunyaAraclari
{
    const string SahneYolu = "Assets/_Oyun/Sahneler/Sehir.unity";
    const float Goz = 1.6f;

    // Dosya adı, konum (x, z), bakış yönü (derece, 0 = kuzey), aşağı bakış (derece, eksi = yukarı)
    static readonly (string ad, float x, float z, float yon, float egim)[] Bakislar =
    {
        ("ev_sokagi_1",       -58,   -44.8f,  95,  2),  // Veronica'nın kapısından doğuya
        ("ev_sokagi_2",       -20,   -38.5f,  95,  2),
        ("ev_sokagi_3",        28,   -40.5f,  68,  2),  // Hastane Caddesi'ne dönüş
        ("hastane_caddesi_1",  45.5f,-33,      0,  1),
        ("hastane_caddesi_2",  44,     8,      4,  0),
        ("hastane_onu",        45,    33,      0, -4),
        ("ev_ici",            -59,   -49.6f, 200,  8),  // kapının içinden yataklara (iç taban y = 0,12)
        ("hastane_ici",       45,    48.2f,    0,  2),  // ana kapının içinden lobiye ve koridora (taban y = 0,1)
    };

    [MenuItem("Oyun/Dünya/Kur ve Kaydet")]
    public static void KurVeKaydet()
    {
        var sahne = EditorSceneManager.OpenScene(SahneYolu);
        SehirYerlestir.Calistir();
        EditorSceneManager.SaveScene(sahne);
        AssetDatabase.SaveAssets();
        Istatistik();
    }

    // Komut satırı için ikisi birden
    public static void KurVeGoruntu()
    {
        KurVeKaydet();
        Goruntuler();
    }

    [MenuItem("Oyun/Dünya/Görüntüleri Al")]
    public static void Goruntuler()
    {
        if (EditorSceneManager.GetActiveScene().path != SahneYolu) EditorSceneManager.OpenScene(SahneYolu);
        string klasor = Path.GetFullPath(Path.Combine(Application.dataPath, "../../Belgeler/Goruntu"));
        Directory.CreateDirectory(klasor);

        // Kalite karşılaştırması: aynı bakış, iki iç çözünürlük
        Cek(Path.Combine(klasor, "cozunurluk_640.png"), new Vector3(-48, Goz, -41.5f), 78, 2, 640, 360, 3);
        Cek(Path.Combine(klasor, "cozunurluk_480.png"), new Vector3(-48, Goz, -41.5f), 78, 2, 480, 270, 4);

        foreach (var b in Bakislar)
            Cek(Path.Combine(klasor, b.ad + ".png"), new Vector3(b.x, Goz + (b.ad.EndsWith("_ici") ? 0.12f : 0), b.z), b.yon, b.egim, 640, 360, 3);

        // Haç görünürlük denemesi: hastane modeli yoksa çatıya geçici bir haç koyup uzaktan bakılır (sahneye kaydedilmez).
        GameObject gecici = null;
        if (GameObject.Find("/Sehir/Yapilar/Hastane/ST_Hastane") == null) gecici = GeciciHac();
        Cek(Path.Combine(klasor, "hac_uzaktan.png"), new Vector3(-20, Goz, -40), 34, -4, 640, 360, 3);
        Cek(Path.Combine(klasor, "hac_ev_onunden.png"), new Vector3(-58, Goz, -44.8f), 50, -3, 640, 360, 3);
        if (gecici != null) Object.DestroyImmediate(gecici);
        Debug.Log("Görüntüler yazıldı: " + klasor);
    }

    static GameObject GeciciHac()
    {
        var mat = new Material(Shader.Find("Oyun/Isiyan Sis Az"));
        mat.SetColor("_BaseColor", new Color(0.9f, 0.08f, 0.06f));
        mat.SetFloat("_Siddet", 3f);
        mat.SetFloat("_SisDirenci", 0.8f);
        var kok = new GameObject("GECICI_Hac");
        foreach (var boyut in new[] { new Vector3(4, 1.3f, 0.3f), new Vector3(1.3f, 4, 0.3f) })
        {
            var k = GameObject.CreatePrimitive(PrimitiveType.Cube);
            k.transform.SetParent(kok.transform);
            k.transform.localScale = boyut;
            k.GetComponent<Renderer>().sharedMaterial = mat;
        }
        kok.transform.position = new Vector3(45, 12, 46.8f);
        return kok;
    }

    static void Cek(string dosya, Vector3 konum, float yon, float egim, int en, int boy, int kat)
    {
        var go = new GameObject("GoruntuKamerasi");
        go.transform.SetPositionAndRotation(konum, Quaternion.Euler(egim, yon, 0));
        var kamera = go.AddComponent<Camera>();
        kamera.fieldOfView = 60;
        kamera.nearClipPlane = 0.1f;
        kamera.farClipPlane = 200;
        kamera.clearFlags = CameraClearFlags.Skybox;
        var veri = kamera.GetUniversalAdditionalCameraData();
        veri.renderPostProcessing = true;
        veri.antialiasing = AntialiasingMode.None;

        var rt = new RenderTexture(en, boy, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { filterMode = FilterMode.Point };
        kamera.targetTexture = rt;
        // Doku zaten iç çözünürlükte: URP'nin ölçeği (oyunda PS1Cozunurluk ayarlar) burada 1 olmalı
        var urp = UniversalRenderPipeline.asset;
        float eskiOlcek = urp.renderScale;
        urp.renderScale = 1;
        // Gölgelendiriciler arka planda derlenirken nesne ilk karede atlanıyor: eşzamanlı derle, bir ısınma karesi çiz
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

        // Nearest büyütme: oyundaki gibi her iç piksel kat x kat kare olur
        Color32[] k = kucuk.GetPixels32();
        var b = new Color32[en * kat * boy * kat];
        for (int y = 0; y < boy * kat; y++)
            for (int x = 0; x < en * kat; x++)
                b[y * en * kat + x] = k[(y / kat) * en + x / kat];
        var buyuk = new Texture2D(en * kat, boy * kat, TextureFormat.RGB24, false);
        buyuk.SetPixels32(b);
        File.WriteAllBytes(dosya, buyuk.EncodeToPNG());

        kamera.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(kucuk);
        Object.DestroyImmediate(buyuk);
        Object.DestroyImmediate(go);
    }

    // Birleştirme: Şehri Yerleştir, ardından Oynanışı Kur (SAHNE.md'deki sıra). İki kez çalıştırıp sayar, çakışmaları denetler.
    [MenuItem("Oyun/Dünya/Hepsini Kur ve Denetle")]
    public static void HepsiniKur()
    {
        var sahne = EditorSceneManager.OpenScene(SahneYolu);
        SehirYerlestir.Calistir();
        OynanisKur.Calistir();
        OrtamKur.Calistir();
        EditorSceneManager.SaveScene(sahne);
        string ilk = Sayim();
        SehirYerlestir.Calistir();
        OynanisKur.Calistir();
        OrtamKur.Calistir();
        EditorSceneManager.SaveScene(sahne);
        AssetDatabase.SaveAssets();
        string ikinci = Sayim();
        Debug.Log($"[Birleştirme] 1. kurulum: {ilk}\n[Birleştirme] 2. kurulum: {ikinci}\n[Birleştirme] {(ilk == ikinci ? "AYNI: çoğalma yok" : "FARKLI: çoğalma var")}");
        Istatistik();
        CakismaDenetle();
        SinirTara();
    }

    // Harita sınırı denetimi: evin önünden başlayıp 0,5 m'lik ızgarada oyuncu kapsülüyle (yarıçap 0,3) yürünebilen her
    // yere yayılır. İzinli alanın dışına çıkan nokta varsa sınırda delik vardır. Kırılan barikat ve kapı geçilir sayılır.
    static readonly Rect[] IzinliAlan =
    {
        Rect.MinMaxRect(-76.6f, -50f, 76.6f, -32.5f),    // Ev Sokağı şeridi ve güney evlerin ön bahçeleri
        Rect.MinMaxRect(-76.6f, -50f, -33f, -30f),       // kuzey evlerin ön bahçeleri
        Rect.MinMaxRect(-33f, -32.5f, 55f, 36.6f),       // yol halkası ve içi
        Rect.MinMaxRect( 26.7f,  35.6f, 63.3f, 70f),     // hastane önü ve hastane
        Rect.MinMaxRect(-65.5f, -56.5f, -54.5f, -46f),   // Veronica'nın evi
        Rect.MinMaxRect( 54f,   -55f,    70f,   -50f),   // benzinlik sahası (dükkanın önü ve yanları)
        Rect.MinMaxRect( 55f,   -50f,    68f,   -30f),   // doğudaki kuzey evin ön bahçesi
        Rect.MinMaxRect(-35f,   -55.6f, -28.4f, -48f),   // girilen ev 1
        Rect.MinMaxRect(-18.2f, -32.1f, -11.6f, -24.4f), // girilen ev 2
        Rect.MinMaxRect( 31f,   -55.6f,  37.6f, -48f),   // girilen ev 3
    };
    static readonly (string ad, float x, float z)[] UlasilmasiGerekenler =
    {
        ("Çarşı Sokağı", -25, 0), ("Üst Sokak", 10, 30), ("Üst Sokak batısı", -20, 30), ("Üst Sokak doğusu", 38, 30),
        ("Meydan", 9, 5), ("Benzinlik", 62, -48), ("Hastane önü", 45, 40),
        ("Hastane lobisi", 45, 51), ("İlaç deposu", 57, 62), ("Ev içi", -58, -50),
    };

    [MenuItem("Oyun/Dünya/Sınırı Tara")]
    public static void SinirTara()
    {
        Physics.SyncTransforms();
        int maske = LayerMask.GetMask("Engel", "Default");
        const float adim = 0.5f, kenar = 84f;
        int n = Mathf.RoundToInt(2 * kenar / adim) + 1;
        Vector3 Nokta(int i, int k) => new Vector3(-kenar + i * adim, 0, -kenar + k * adim);
        bool Gecilir(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * 0.75f, p + Vector3.up * 1.5f, 0.3f, maske, QueryTriggerInteraction.Ignore);
        bool Izinli(Vector3 p) => IzinliAlan.Any(r => p.x >= r.xMin - 0.3f && p.x <= r.xMax + 0.3f && p.z >= r.yMin - 0.3f && p.z <= r.yMax + 0.3f);

        var ata = new int[n * n];
        for (int i = 0; i < ata.Length; i++) ata[i] = -1;
        int Sira(float x, float z) => Mathf.RoundToInt((x + kenar) / adim) * n + Mathf.RoundToInt((z + kenar) / adim);
        int bas = Sira(-58, -40);
        ata[bas] = bas;
        var kuyruk = new System.Collections.Generic.Queue<int>();
        kuyruk.Enqueue(bas);
        int ulasilan = 0, kacak = 0, ilkKacak = -1;
        while (kuyruk.Count > 0)
        {
            int s = kuyruk.Dequeue();
            int i = s / n, k = s % n;
            ulasilan++;
            if (!Izinli(Nokta(i, k))) { kacak++; if (ilkKacak < 0) ilkKacak = s; }
            foreach (var (di, dk) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int i2 = i + di, k2 = k + dk;
                if (i2 < 0 || k2 < 0 || i2 >= n || k2 >= n) continue;
                int s2 = i2 * n + k2;
                if (ata[s2] >= 0 || !Gecilir(Nokta(i2, k2))) continue;
                ata[s2] = s;
                kuyruk.Enqueue(s2);
            }
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"[Sınır] {ulasilan} nokta ulaşılabilir ({ulasilan * adim * adim:0} m²), izinli alanın dışına çıkan: {kacak}");
        if (ilkKacak >= 0)
        {
            // İlk kaçağın yolunu geri izle: izinli alandan çıkılan yer deliktir
            int s = ilkKacak;
            while (ata[s] != s && !Izinli(Nokta(ata[s] / n, ata[s] % n))) s = ata[s];
            Vector3 delik = Nokta(s / n, s % n), once = Nokta(ata[s] / n, ata[s] % n);
            sb.AppendLine($"  DELİK: ({once.x:0.0}; {once.z:0.0}) -> ({delik.x:0.0}; {delik.z:0.0})");
        }
        foreach (var u in UlasilmasiGerekenler)
            sb.AppendLine($"  {u.ad} ({u.x}; {u.z}): {(ata[Sira(u.x, u.z)] >= 0 ? "ulaşılıyor" : "ULAŞILAMIYOR")}");
        sb.AppendLine(kacak == 0 ? "  SONUÇ: TEMİZ (haritadan çıkış yok)" : "  SONUÇ: DELİK VAR");
        if (kacak == 0) Debug.Log(sb.ToString()); else Debug.LogError(sb.ToString());
    }

    static string Sayim()
    {
        var kokler = EditorSceneManager.GetActiveScene().GetRootGameObjects();
        string Say(string ad)
        {
            var k = kokler.Where(g => g.name == ad).ToArray();
            int obje = k.Sum(g => g.GetComponentsInChildren<Transform>(true).Length);
            int bilesen = k.Sum(g => g.GetComponentsInChildren<Component>(true).Length);
            return $"{ad} kökü {k.Length}, obje {obje}, bileşen {bilesen}";
        }
        return $"kök {kokler.Length}; {Say("Sehir")}; {Say("Oynanis")}; {Say("Ortam")}";
    }

    // Karakter FBX'leri: hiyerarşi, ölçü, yön, klipler (karakter_sozlesme.md ile karşılaştırmak için)
    [MenuItem("Oyun/Dünya/Karakterleri Denetle")]
    public static void KarakterDenetle()
    {
        SehirYerlestir.ModelleriKopyala();
        var sb = new System.Text.StringBuilder();
        foreach (string ad in new[] { "ST_Manken_Zombi", "ST_Manken_Zombi_Kirik", "ST_Kollar_FP" })
        {
            string yol = $"Assets/_Oyun/Modeller/{ad}.fbx";
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(yol);
            if (model == null) { sb.AppendLine($"{ad}: YOK"); continue; }
            var o = (GameObject)Object.Instantiate(model);
            o.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var imp = (ModelImporter)AssetImporter.GetAtPath(yol);
            var anim = o.GetComponent<Animator>();
            Bounds b = new Bounds(); bool ilk = true;
            foreach (var r in o.GetComponentsInChildren<Renderer>(true)) { if (ilk) { b = r.bounds; ilk = false; } else b.Encapsulate(r.bounds); }
            sb.AppendLine($"== {ad}: rig {imp.animationType}, Animator {(anim != null ? "var" : "yok")}, avatar {(anim != null && anim.avatar != null ? anim.avatar.isValid.ToString() : "-")}, ölçek {imp.globalScale} (dosya {imp.fileScale}), sınır min {b.min:F3} max {b.max:F3}");
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(yol).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
                sb.AppendLine($"   klip {c.name}: {c.length:F2} sn, döngü {c.isLooping}, {c.frameRate} fps");
            foreach (Transform t in o.GetComponentsInChildren<Transform>(true))
            {
                var mf = t.GetComponent<MeshFilter>();
                string mesh = mf != null && mf.sharedMesh != null ? $" mesh {mf.sharedMesh.triangles.Length / 3} üçgen, merkez {t.GetComponent<Renderer>().bounds.center:F3}" : "";
                sb.AppendLine($"   {Yol(t).Replace(o.name, ad)}  konum {t.position:F3}  dönme {t.rotation.eulerAngles:F1}  yerel {t.localEulerAngles:F1}  ölçek {t.lossyScale:F2}{mesh}");
            }
            Object.DestroyImmediate(o);
        }
        var ac = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>("Assets/_Oyun/Modeller/ST_Manken_Zombi_Animator.controller");
        if (ac != null)
            sb.AppendLine("Denetleyici: " + string.Join(", ", ac.layers[0].stateMachine.states.Select(s => $"{s.state.name}={(s.state.motion != null ? s.state.motion.name : "BOŞ")}")) +
                " | parametreler " + string.Join(", ", ac.parameters.Select(p => p.name + ":" + p.type)));
        Debug.Log("[Karakter]\n" + sb);
    }

    // Oynanışın prefabları gerçek modelleri kullanıyor mu
    public static void PrefabDenetle()
    {
        var z = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Oyun/Prefablar/Zombi.prefab");
        var anim = z.GetComponentInChildren<Animator>(true);
        var parcalar = z.GetComponentsInChildren<ZombiParca>(true);
        string Sablon(ZombiParca p) { var s = new SerializedObject(p).FindProperty("kirikSablonu").objectReferenceValue as Transform; return s != null ? s.GetComponentsInChildren<MeshFilter>(true).Length.ToString() : "YOK"; }
        Debug.Log($"[Prefab] Zombi: model {(anim != null ? anim.gameObject.name : "Animator yok")}, denetleyici {(anim != null && anim.runtimeAnimatorController != null ? anim.runtimeAnimatorController.name : "YOK")}, " +
            $"{parcalar.Length} parça: {string.Join(", ", parcalar.Select(p => $"{p.Ad}({p.GetComponent<Collider>()?.GetType().Name}, kırık {Sablon(p)})"))}");
        var o = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Oyun/Prefablar/Oyuncu.prefab");
        var fp = o.GetComponentInChildren<FPKollar>(true);
        var yuva = fp.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tabanca_Yuvasi");
        Debug.Log($"[Prefab] Oyuncu: FP kolları {string.Join(", ", fp.transform.Cast<Transform>().Select(t => t.name))}, katman {LayerMask.LayerToName(fp.gameObject.layer)}, " +
            $"yuva {(yuva != null ? $"{yuva.localPosition:F3} ({yuva.parent.name} altında), içinde {string.Join(", ", yuva.Cast<Transform>().Select(t => t.name))}" : "YOK")}");
    }

    // Oynanışın koyduklarının (kırılabilir, dolap, ilaç, mermi kutusu, zombi) şehrin çarpışmalarıyla kesişmesi
    static void CakismaDenetle()
    {
        var oyn = GameObject.Find("/Oynanis");
        var sehir = GameObject.Find("/Sehir");
        if (oyn == null || sehir == null) { Debug.LogWarning("[Çakışma] Oynanis ya da Sehir kökü yok."); return; }
        Physics.SyncTransforms();
        int zeminKatmani = LayerMask.NameToLayer("Zemin");
        int sayi = 0, kontrol = 0;
        var rapor = new System.Text.StringBuilder();
        Transform gecici = oyn.transform.Find("Gecici"); // model yokken konan geçici kabuklar
        foreach (Collider c in oyn.GetComponentsInChildren<Collider>())
        {
            if (!c.enabled || c is CharacterController) continue;
            if (gecici != null && c.transform.IsChildOf(gecici)) continue;
            if (c.gameObject.layer == 2) continue; // kazanma alanı: odanın tamamı, eşyaları bilerek kaplar
            Collider[] dokunan;
            if (c is BoxCollider b)
            {
                Vector3 merkez = b.transform.TransformPoint(b.center);
                Vector3 yari = Vector3.Scale(b.size, b.transform.lossyScale) * 0.5f * 0.95f;
                dokunan = Physics.OverlapBox(merkez, yari, b.transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            }
            else if (c is CapsuleCollider k)
            {
                Vector3 m = k.transform.TransformPoint(k.center);
                float yariBoy = Mathf.Max(0, k.height / 2 - k.radius) * 0.95f;
                dokunan = Physics.OverlapCapsule(m + Vector3.up * yariBoy, m - Vector3.up * yariBoy + Vector3.up * 0.05f, k.radius * 0.95f, ~0, QueryTriggerInteraction.Ignore);
            }
            else
            {
                Bounds bb = c.bounds;
                dokunan = Physics.OverlapBox(bb.center, bb.extents * 0.95f, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
            }
            kontrol++;
            foreach (Collider d in dokunan)
            {
                if (!d.transform.IsChildOf(sehir.transform) || d.gameObject.layer == zeminKatmani) continue;
                sayi++;
                rapor.AppendLine($"  {Yol(c.transform)}  <->  {Yol(d.transform)}");
            }
        }
        Debug.Log($"[Çakışma] {kontrol} oynanış çarpışması denendi, şehirle kesişen {sayi}:\n{rapor}");
    }

    // Kırılabilir prefablar Cell Fracture parçalarını mı kullanıyor; kırık modeller sorunsuz girdi mi
    public static void KirikDenetle()
    {
        foreach (string ad in new[] { "Barikat", "Sandik" })
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Oyun/Prefablar/{ad}.prefab");
            if (prefab == null) { Debug.LogWarning($"[Kırık] {ad}.prefab yok"); continue; }
            var govdeler = prefab.GetComponentsInChildren<Rigidbody>(true);
            var meshler = govdeler.Select(r => r.GetComponentInChildren<MeshFilter>(true)).Where(m => m != null && m.sharedMesh != null).ToArray();
            int ucgen = meshler.Sum(m => (int)m.sharedMesh.triangles.Length / 3);
            var cizgi = govdeler.Select(r => $"{r.name}({(r.GetComponent<MeshCollider>() is MeshCollider mc ? (mc.convex ? "MeshCollider convex" : "MeshCollider") : r.GetComponent<Collider>()?.GetType().Name)}, {r.GetComponentInChildren<MeshFilter>(true)?.sharedMesh?.name})");
            Debug.Log($"[Kırık] {ad}: {govdeler.Length} Rigidbody'li parça, {ucgen} üçgen: {string.Join("; ", cizgi)}");
        }
        foreach (string model in new[] { "ST_Barikat_Tahta_Kirik", "ST_Sandik_Kirik", "ST_Vitrin_Cam_Kirik" })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Oyun/Modeller/{model}.fbx");
            if (go == null) { Debug.LogWarning($"[Kırık] {model}.fbx yok"); continue; }
            var mf = go.GetComponentsInChildren<MeshFilter>(true);
            var malz = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct();
            Debug.Log($"[Kırık] {model}: {mf.Length} parça, {mf.Sum(m => m.sharedMesh.triangles.Length / 3)} üçgen, materyaller: {string.Join(", ", malz)}");
        }
    }

    static string Yol(Transform t) => t.parent == null ? t.name : Yol(t.parent) + "/" + t.name;

    // Web bütçesi için sayılar
    static void Istatistik()
    {
        var sehir = GameObject.Find("/Sehir");
        if (sehir == null) return;
        var cizimler = sehir.GetComponentsInChildren<MeshFilter>();
        int ucgen = cizimler.Where(m => m.sharedMesh != null)
            .Sum(m => Enumerable.Range(0, m.sharedMesh.subMeshCount).Sum(i => (int)m.sharedMesh.GetIndexCount(i) / 3));
        var isiklar = sehir.GetComponentsInChildren<Light>();
        int malzeme = sehir.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().Count();
        Debug.Log($"[İstatistik] Sehir: {cizimler.Length} mesh, {ucgen} üçgen, {malzeme} farklı materyal, {isiklar.Length} ışık " +
                  $"(gölgeli {isiklar.Count(l => l.shadows != LightShadows.None)}), çarpışma {sehir.GetComponentsInChildren<Collider>().Length}");
    }
}
