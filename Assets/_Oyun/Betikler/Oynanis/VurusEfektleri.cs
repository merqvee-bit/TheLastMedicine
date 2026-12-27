using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Vuruş hissinin ortak işleri: isabet kareleri, kovan, kırık havuzu, sarsıntı ve donma. Sesleri Sesler çalar.
/// Oyun prefabında durur; sayılar VurusAyarlari dosyasından okunur.
[DefaultExecutionOrder(-50)]
public class VurusEfektleri : MonoBehaviour
{
    public enum Yuzey { Et, Toz, Metal, Tahta, Cam, Barikat }

    [SerializeField] VurusAyarlari ayarlar;
    [SerializeField, Tooltip("Kare parçacıklar için ışıksız malzeme")] Material parcacikMalzemesi;
    [SerializeField, Tooltip("Vurulan parçanın kısa beyaz parlaması")] Material beyazMalzeme;

    public static VurusEfektleri Ornek { get; private set; }
    public VurusAyarlari Ayarlar => ayarlar;
    public Material Beyaz => beyazMalzeme;
    /// Aynı anda sahnedeki kırık sayısı (test ve sınır için).
    public int CanliKirik => canliKiriklar.Count;
    /// Oyun başından beri saçılan kırık sayısı (test için).
    public int ToplamKirik { get; private set; }
    public static bool SarsintiAcik
    {
        get => PlayerPrefs.GetInt("sarsinti", 1) == 1 && VurusAyarlari.Aktif.sarsinti;
        set => PlayerPrefs.SetInt("sarsinti", value ? 1 : 0);
    }

    ParticleSystem kareler, kovanlar;
    OyuncuKamera kamera;

    class Kirik { public GameObject obje; public Rigidbody govde; public MeshFilter mf; public MeshRenderer mr; public BoxCollider kutu; public float bitis; public Vector3 olcek; }
    readonly List<Kirik> bosKiriklar = new List<Kirik>();
    readonly List<Kirik> canliKiriklar = new List<Kirik>();
    Transform kirikKoku;

    void Awake()
    {
        Ornek = this;
        if (ayarlar == null) ayarlar = VurusAyarlari.Aktif;
        kareler = ParcacikKur("Isabet_Kareleri", 1.4f, 400);
        kovanlar = ParcacikKur("Kovanlar", 1.6f, 40);

        kirikKoku = new GameObject("Kiriklar").transform;
        kirikKoku.SetParent(transform, false);
        for (int i = 0; i < ayarlar.azamiKirik; i++) bosKiriklar.Add(KirikYap(i));
    }

    void Start()
    {
        kamera = FindAnyObjectByType<OyuncuKamera>();
        GameObject o = GameObject.FindWithTag("Player");
        Can can = o != null ? o.GetComponent<Can>() : null;
        if (can != null) can.HasarAldi += (m, yon) => { if (!Yakalama.Suruyor) Sars(ayarlar.hasarSarsintisi); };
    }

    void OnDestroy() { if (Ornek == this) Ornek = null; }

    void Update()
    {
        // Ömrü biten kırıklar küçülüp havuza döner
        for (int i = canliKiriklar.Count - 1; i >= 0; i--)
        {
            Kirik k = canliKiriklar[i];
            float kalan = k.bitis - Time.time;
            if (kalan < 0.3f) k.obje.transform.localScale = k.olcek * Mathf.Max(0, kalan / 0.3f);
            if (kalan <= 0) KirikBirak(i);
        }
    }

    // ---------------- Sarsıntı ve donma ----------------

    public void Sars(float guc)
    {
        if (SarsintiAcik && kamera != null) kamera.Sars(guc);
    }

    /// Kısa donma (hit-stop). Yalnız oyun akarken; en çok 0,05 sn.
    /// Üst üste gelen donmalar (kopma + ölüm) birleşir; toplam yine en çok 0,05 sn.
    public void Don(float sure)
    {
        if (sure <= 0) return;
        if (donuyor) { donmaBitis = Mathf.Max(donmaBitis, Mathf.Min(donmaBaslangic + 0.05f, Time.realtimeSinceStartup + sure)); return; }
        if (!OyunYoneticisi.OyunAkiyor || Time.timeScale != 1f) return;
        donmaBaslangic = Time.realtimeSinceStartup;
        donmaBitis = donmaBaslangic + Mathf.Min(sure, 0.05f);
        StartCoroutine(Donma());
    }

    bool donuyor;
    float donmaBaslangic, donmaBitis;

    IEnumerator Donma()
    {
        donuyor = true;
        Time.timeScale = 0f;
        while (Time.realtimeSinceStartup < donmaBitis) yield return null;
        donuyor = false;
        // Bu arada oyun duraklatıldıysa ya da bittiyse dokunma.
        if (OyunYoneticisi.OyunAkiyor && Time.timeScale == 0f) Time.timeScale = 1f;
    }

    // ---------------- İsabet, kopma, kovan ----------------

    public void Isabet(Vector3 nokta, Vector3 normal, Vector3 yon, Yuzey yuzey)
    {
        int adet; Color renk; float hiz;
        switch (yuzey)
        {
            case Yuzey.Et: adet = ayarlar.kanParcacigi; renk = ayarlar.kanRengi; hiz = 1.6f; break;
            case Yuzey.Metal: adet = ayarlar.kivilcimParcacigi; renk = ayarlar.kivilcimRengi; hiz = 3.5f; break;
            default: adet = ayarlar.tozParcacigi; renk = ayarlar.tozRengi; hiz = 1.2f; break;
        }
        Kareler(nokta, (normal * 0.7f - yon * 0.3f).normalized, adet, renk, hiz, yuzey == Yuzey.Metal ? 0.25f : 0.6f);
        if (yuzey == Yuzey.Toz) Kareler(nokta, normal, 3, new Color(0.25f, 0.24f, 0.22f), 0.6f, 0.4f); // ufak koyu talaş
        SesAyarlari s = Sesler.Ayar;
        Sesler.Cal(yuzey == Yuzey.Et ? s.isabetEt : yuzey == Yuzey.Metal ? s.isabetMetal : yuzey == Yuzey.Tahta ? s.isabetTahta
                 : yuzey == Yuzey.Cam ? s.isabetCam : yuzey == Yuzey.Barikat ? s.barikatVurus : s.isabetBeton, nokta);
    }

    public void Kopma(Vector3 nokta, Vector3 yon, bool hissettir)
    {
        Kareler(nokta, (yon + Vector3.up).normalized, ayarlar.kopmaParcacigi, ayarlar.kanRengi, 2.2f, 0.7f);
        StartCoroutine(Sizinti(nokta, yon));
        if (!hissettir) return;
        Sesler.Cal(Sesler.Ayar.kopma, nokta);
        Sars(ayarlar.kopmaSarsintisi);
        Don(ayarlar.kopmaDonmasi);
    }

    // Kopma yerinden kısa süre daha kan damlar.
    IEnumerator Sizinti(Vector3 nokta, Vector3 yon)
    {
        for (int i = 0; i < 4; i++)
        {
            yield return new WaitForSeconds(0.08f);
            Kareler(nokta, Vector3.up, 3, ayarlar.kanRengi, 0.8f, 0.6f);
        }
    }

    public void Olum() => Don(ayarlar.olumDonmasi);

    public void Kovan(Vector3 nokta, Vector3 sag, Vector3 yukari)
    {
        var p = new ParticleSystem.EmitParams
        {
            position = nokta,
            velocity = sag * ayarlar.kovanHizi + yukari * 1.4f + Random.insideUnitSphere * 0.3f,
            startColor = new Color(0.85f, 0.65f, 0.25f),
            startSize = 0.022f,
            startLifetime = 0.9f,
        };
        kovanlar.Emit(p, 1);
    }

    void Kareler(Vector3 nokta, Vector3 yon, int adet, Color renk, float hiz, float omur)
    {
        var p = new ParticleSystem.EmitParams { startColor = renk };
        for (int i = 0; i < adet; i++)
        {
            p.position = nokta + Random.insideUnitSphere * 0.03f;
            p.velocity = (yon + Random.insideUnitSphere * 0.8f) * hiz * Random.Range(0.5f, 1.2f);
            p.startSize = Random.Range(0.025f, 0.06f);
            p.startLifetime = omur * Random.Range(0.6f, 1.2f);
            kareler.Emit(p, 1);
        }
    }

    ParticleSystem ParcacikKur(string ad, float yercekimi, int azami)
    {
        GameObject o = new GameObject(ad);
        o.transform.SetParent(transform, false);
        ParticleSystem ps = o.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var ana = ps.main;
        ana.playOnAwake = false;
        ana.loop = false;
        ana.simulationSpace = ParticleSystemSimulationSpace.World;
        ana.gravityModifier = yercekimi;
        ana.maxParticles = azami;
        var yayim = ps.emission;
        yayim.enabled = false;
        var sekil = ps.shape;
        sekil.enabled = false;
        var cizici = o.GetComponent<ParticleSystemRenderer>();
        cizici.sharedMaterial = parcacikMalzemesi;
        cizici.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        cizici.receiveShadows = false;
        ps.Play();
        return ps;
    }

    // ---------------- Kırık havuzu ----------------

    Kirik KirikYap(int i)
    {
        var k = new Kirik { obje = new GameObject("Kirik_" + i) };
        k.obje.transform.SetParent(kirikKoku, false);
        k.obje.layer = Katman.Mermi; // oyuncuyu, zombiyi ve görüşü etkilemez
        k.mf = k.obje.AddComponent<MeshFilter>();
        k.mr = k.obje.AddComponent<MeshRenderer>();
        k.mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        k.kutu = k.obje.AddComponent<BoxCollider>();
        k.govde = k.obje.AddComponent<Rigidbody>();
        k.govde.excludeLayers = (1 << Katman.Oyuncu) | (1 << Katman.Dusman) | (1 << Katman.Mermi);
        k.govde.mass = 1f;
        k.obje.SetActive(false);
        return k;
    }

    /// Bir kırığı havuzdan alıp verilen yerde saçar. Havuz doluysa en eski kırık kullanılır.
    public void KirikFirlat(Mesh mesh, Material[] malzemeler, Vector3 konum, Quaternion donus, Vector3 olcek, Vector3 hiz)
    {
        if (mesh == null) return;
        Kirik k;
        if (bosKiriklar.Count > 0) { k = bosKiriklar[bosKiriklar.Count - 1]; bosKiriklar.RemoveAt(bosKiriklar.Count - 1); }
        else { k = canliKiriklar[0]; canliKiriklar.RemoveAt(0); }

        k.mf.sharedMesh = mesh;
        k.mr.sharedMaterials = malzemeler;
        k.kutu.center = mesh.bounds.center;
        k.kutu.size = Vector3.Max(mesh.bounds.size, Vector3.one * 0.02f);
        k.olcek = olcek;
        k.obje.transform.SetPositionAndRotation(konum, donus);
        k.obje.transform.localScale = olcek;
        k.obje.SetActive(true);
        k.govde.linearVelocity = hiz;
        k.govde.angularVelocity = Random.insideUnitSphere * 10f;
        k.bitis = Time.time + ayarlar.kirikOmru;
        canliKiriklar.Add(k);
        ToplamKirik++;
    }

    void KirikBirak(int i)
    {
        Kirik k = canliKiriklar[i];
        canliKiriklar.RemoveAt(i);
        k.obje.SetActive(false);
        bosKiriklar.Add(k);
    }
}

/// 2. aşamanın gerçek sesleri gelene kadar kodla üretilen kısa sesler.
public static class GeciciSes
{
    const int Hz = 22050;

    public static AudioClip Atis() => Uret("Gecici_Atis", 0.22f, 1, (t, g) =>
        g * Mathf.Exp(-t * 28f) * 0.9f + Mathf.Sin(t * 2 * Mathf.PI * 85f) * Mathf.Exp(-t * 18f) * 0.6f, 0.55f);

    public static AudioClip Isabet() => Uret("Gecici_Isabet", 0.12f, 2, (t, g) =>
        Mathf.Sin(t * 2 * Mathf.PI * (150f - 400f * t)) * Mathf.Exp(-t * 30f) * 0.8f + g * Mathf.Exp(-t * 60f) * 0.4f, 0.3f);

    public static AudioClip Duvar() => Uret("Gecici_Duvar", 0.08f, 3, (t, g) => g * Mathf.Exp(-t * 70f), 0.85f);

    public static AudioClip Kopma() => Uret("Gecici_Kopma", 0.3f, 4, (t, g) =>
        g * Mathf.Exp(-t * 12f) * (0.6f + 0.4f * Mathf.Sin(t * 2 * Mathf.PI * 30f)) + Mathf.Sin(t * 2 * Mathf.PI * 70f) * Mathf.Exp(-t * 15f) * 0.5f, 0.2f);

    // dalga(t, gurultu); suzme: 0 = koyu (alçak geçiren), 1 = parlak
    static AudioClip Uret(string ad, float sure, int tohum, System.Func<float, float, float> dalga, float suzme)
    {
        int n = Mathf.CeilToInt(sure * Hz);
        float[] veri = new float[n];
        var r = new System.Random(tohum);
        float sss = 0;
        for (int i = 0; i < n; i++)
        {
            float gurultu = (float)(r.NextDouble() * 2 - 1);
            sss += (gurultu - sss) * suzme;
            veri[i] = Mathf.Clamp(dalga(i / (float)Hz, sss), -1f, 1f);
        }
        AudioClip klip = AudioClip.Create(ad, n, 1, Hz, false);
        klip.SetData(veri, 0);
        return klip;
    }
}
