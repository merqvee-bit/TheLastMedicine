using System.Collections;
using UnityEngine;

/// Oyunun kısa seslerini çalan ortak yer. Oyun prefabında durur; klipler ve seviyeler SesAyarlari dosyasındadır.
/// Kaynak havuzu kullanır: her ses kendi kaynağında çalar, böylece tizliği ayrı ayarlanır (PlayOneShot bunu yapamaz).
/// Oyuncunun hasar sesini, can azken duyulan nabzı ve koşu nefesi bitince duyulan solumayı da burası yürütür.
/// Duraklatmada AudioListener.pause oyunun seslerini dondurur; arayüz sesleri ve müzik bundan etkilenmez.
[DefaultExecutionOrder(-60)]
public class Sesler : MonoBehaviour
{
    [SerializeField] SesAyarlari ayarlar;

    public static Sesler Ornek { get; private set; }
    /// Çalışan kopya: sahne her yüklendiğinde dosyadan yeniden alınır, dosyanın kendisi oyunda değişmez.
    public static SesAyarlari Ayar
    {
        get
        {
            if (Ornek != null && Ornek.ayar != null) return Ornek.ayar;
            if (yedek == null) yedek = ScriptableObject.CreateInstance<SesAyarlari>();
            return yedek;
        }
    }
    /// En son ses başlatılan kaynak ve can azken çalan nabız (otomatik test sayıyla bakar; gruba özel olanı SesGrubu.SonKaynak).
    public AudioSource SonKaynak { get; private set; }
    public AudioSource Nabiz => nabiz;
    public AudioSource NabizKritik => nabizKritik;
    public AudioSource Nefes => nefes;

    static SesAyarlari yedek;
    SesAyarlari ayar;
    AudioSource[] uzay, duz, arayuz;
    AudioSource nabiz, nabizKritik, nefes;
    Can can;
    Oyuncu oyuncu;
    bool nefesNefese;

    void Awake()
    {
        Ornek = this;
        ayar = ayarlar != null ? Instantiate(ayarlar) : ScriptableObject.CreateInstance<SesAyarlari>();
        // Gerçek sesi olmayan ateş ve isabet, kodla üretilen geçici sesle çalar (ses dosyaları gelmeden de oyun sessiz kalmasın).
        Yedekle(ayar.ates, GeciciSes.Atis);
        Yedekle(ayar.isabetEt, GeciciSes.Isabet);
        Yedekle(ayar.kopma, GeciciSes.Kopma);
        AudioClip duvar = null;
        foreach (SesGrubu g in new[] { ayar.isabetBeton, ayar.isabetMetal, ayar.isabetTahta, ayar.isabetCam, ayar.barikatVurus })
            if (!g.Var) g.klipler = new[] { duvar != null ? duvar : duvar = GeciciSes.Duvar() };

        uzay = Havuz("Ses_3B", 8, 1f, false);
        duz = Havuz("Ses_2B", 6, 0f, false);
        arayuz = Havuz("Ses_Arayuz", 3, 0f, true);
        nabiz = Dongu("Ses_Nabiz", ayar.nabiz);
        nabizKritik = Dongu("Ses_NabizKritik", ayar.nabizKritik);
        nefes = Dongu("Ses_Nefes", ayar.nefesBitkin);
    }

    AudioSource Dongu(string ad, AudioClip klip)
    {
        AudioSource s = Havuz(ad, 1, 0f, false)[0];
        s.loop = true;
        s.clip = klip;
        s.volume = 0f;
        return s;
    }

    void Start()
    {
        GameObject o = GameObject.FindWithTag("Player");
        can = o != null ? o.GetComponent<Can>() : null;
        oyuncu = o != null ? o.GetComponent<Oyuncu>() : null;
        if (can != null) can.HasarAldi += (miktar, yon) => { if (!Yakalama.Suruyor) Cal(ayar.hasar); }; // yakalamada saniyede birkaç kez hasar gelir
    }

    void OnDestroy() { if (Ornek == this) Ornek = null; }

    void Update()
    {
        // Duraklatmada olduğu gibi kalır (AudioListener.pause dondurur). Ölünce, kazanınca ve menüde söner.
        OyunYoneticisi oyun = OyunYoneticisi.Ornek;
        if (oyun != null && oyun.Durum == OyunYoneticisi.Hal.Duraklatildi) return;
        bool akiyor = OyunYoneticisi.OyunAkiyor && can != null && !can.Olu;

        // Nabız: can eşiğin altındayken duyulur, can azaldıkça yükselir; can kritikse hızlı kalp atışına geçer.
        float hedef = 0f;
        if (akiyor && can.Deger < ayar.nabizEsigi)
            hedef = Mathf.Lerp(ayar.nabizSeviyesi.y, ayar.nabizSeviyesi.x, can.Deger / ayar.nabizEsigi);
        bool kritik = nabizKritik.clip != null && akiyor && can.Deger <= ayar.nabizKritikEsigi;
        SeviyeyeGit(nabiz, kritik ? 0f : hedef, 1.5f);
        SeviyeyeGit(nabizKritik, kritik ? hedef : 0f, 1.5f);

        // Nefes nefese: koşu nefesi bitince başlar, dinlendikçe kısılır, nefes dolunca susar.
        if (oyuncu != null && oyuncu.Bitkin) nefesNefese = true;
        else if (oyuncu == null || oyuncu.Nefes >= ayar.nefesSusmaOrani) nefesNefese = false;
        SeviyeyeGit(nefes, akiyor && nefesNefese ? ayar.nefesSeviyesi * Mathf.Lerp(1f, 0.35f, oyuncu.Nefes) : 0f, 2f);
    }

    // Döngü kaynağını hedef seviyeye götürür (hiz: saniyede seviye). Sıfıra inen kaynak durur.
    static void SeviyeyeGit(AudioSource s, float hedef, float hiz)
    {
        if (s.clip == null) return;
        s.volume = Mathf.MoveTowards(s.volume, hedef, Time.unscaledDeltaTime * hiz);
        if (hedef > 0f && !s.isPlaying) s.Play();
        else if (hedef <= 0f && s.volume <= 0f && s.isPlaying) s.Stop();
    }

    // ---------------- Çalma ----------------

    /// Dünyada bir noktada (3B) çalar. uzak: sesin duyulduğu en uzak mesafe (m).
    public static AudioSource Cal(SesGrubu grup, Vector3 nokta, float uzak = 30f)
    {
        if (Ornek == null) return null;
        AudioSource s = Bos(Ornek.uzay);
        s.transform.position = nokta;
        s.maxDistance = uzak;
        return Baslat(s, grup, true);
    }

    /// Oyuncunun kendi sesi (2B): ateş, şarjör, adım, hasar.
    public static AudioSource Cal(SesGrubu grup) => Ornek == null ? null : Baslat(Bos(Ornek.duz), grup, true);

    /// Belirli bir kaynakta çalar (zombinin ağzı): ses kaynakla birlikte gezer, yeni ses eskisini keser.
    public static AudioSource Cal(SesGrubu grup, AudioSource kaynak) => kaynak == null ? null : Baslat(kaynak, grup, true);

    /// Menü ve bitiş sesleri: duraklatmada da çalar, tizliği oynamaz.
    public static AudioSource Arayuz(SesGrubu grup) => Ornek == null ? null : Baslat(Bos(Ornek.arayuz), grup, false);

    /// Bir süre sonra, verilen noktada çalar (yere düşen kovan).
    public static void Gecikmeli(SesGrubu grup, Vector3 nokta, float sure, float uzak)
    {
        if (Ornek != null && grup != null && grup.Var) Ornek.StartCoroutine(Ornek.Bekle(grup, nokta, sure, uzak));
    }

    /// Bir süre sonra oyuncunun sesi olarak (2B) çalar.
    public static void Gecikmeli(SesGrubu grup, float sure)
    {
        if (Ornek != null && grup != null && grup.Var) Ornek.StartCoroutine(Ornek.Bekle(grup, sure));
    }

    IEnumerator Bekle(SesGrubu grup, float sure)
    {
        yield return new WaitForSeconds(sure);
        Cal(grup);
    }

    IEnumerator Bekle(SesGrubu grup, Vector3 nokta, float sure, float uzak)
    {
        yield return new WaitForSeconds(sure);
        Cal(grup, nokta, uzak);
    }

    static AudioSource Baslat(AudioSource s, SesGrubu grup, bool tizlikOynar)
    {
        AudioClip klip = grup != null ? grup.Sec() : null;
        if (klip == null) return null;
        s.clip = klip;
        s.volume = grup.seviye;
        s.pitch = tizlikOynar ? Random.Range(0.95f, 1.05f) : 1f;
        s.Play();
        grup.SonKaynak = s;
        if (Ornek != null) Ornek.SonKaynak = s;
        return s;
    }

    // Boşta bir kaynak; hepsi çalıyorsa en eski başlayanı (sıradaki) kesilir.
    int sira;
    static AudioSource Bos(AudioSource[] havuz)
    {
        foreach (AudioSource s in havuz) if (!s.isPlaying) return s;
        Ornek.sira = (Ornek.sira + 1) % havuz.Length;
        return havuz[Ornek.sira];
    }

    AudioSource[] Havuz(string ad, int adet, float uzaysal, bool duraklamaz)
    {
        AudioSource[] havuz = new AudioSource[adet];
        for (int i = 0; i < adet; i++)
        {
            AudioSource s = new GameObject(ad + "_" + i).AddComponent<AudioSource>();
            s.transform.SetParent(transform, false);
            s.playOnAwake = false;
            s.spatialBlend = uzaysal;
            s.rolloffMode = AudioRolloffMode.Linear;
            s.minDistance = 1f;
            s.maxDistance = 30f;
            s.ignoreListenerPause = duraklamaz;
            havuz[i] = s;
        }
        return havuz;
    }

    static void Yedekle(SesGrubu grup, System.Func<AudioClip> uret)
    {
        if (!grup.Var) grup.klipler = new[] { uret() };
    }
}
