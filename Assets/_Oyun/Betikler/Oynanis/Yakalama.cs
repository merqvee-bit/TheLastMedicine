using UnityEngine;

/// Yakalayan zombi (dalga2_sozlesme.md, E). Oyuncu prefabında durur; aynı anda tek yakalama olur.
/// Başlangıç: yakalayan bir zombinin saldırısı önden ve yakından tutarsa (Zombi.Vur sorar). Sürerken oyuncu yürüyemez,
/// kamera zombinin yüzüne döner, can azalır, başka zombi vuramaz.
/// Kurtuluş: şarjörde mermi varsa isabet, yoksa itme tuşu; ikisi aynı sayacı doldurur. En geç "yakalamaEnCok" saniyede biter.
/// Zombi ölür, düşer ya da kapanırsa, oyuncu ölürse, oyun biterse de biter: oyuncu hiçbir durumda kilitli kalmaz.
/// Sayılar FikirAyarlari dosyasında.
public class Yakalama : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField] OyuncuKamera kameraKontrol;

    static Yakalama ornek;
    public static bool Suruyor => ornek != null && ornek.zombi != null;

    /// Bu karede bitti: kurtaran itme basışı ayrıca itme yapıp beklemeyi başlatmasın.
    public static bool YeniBitti => ornek != null && ornek.bitisKaresi == Time.frameCount;
    int bitisKaresi = -1;

    public Zombi Zombi => zombi;
    /// Kurtulmanın ne kadarı doldu (0-1)
    public float Ilerleme { get; private set; }

    Zombi zombi;
    Can can;
    Tabanca tabanca;
    float gecen, hasarSayaci, sonrakiYakalama, canSiniri;
    bool ucuncuSahisti;
    Vector3 yuz;
    AudioSource bogusma, nefes;
    float bogusmaSeviyesi;

    const float HasarAraligi = 0.25f;

    void Awake()
    {
        ornek = this;
        can = GetComponent<Can>();
        tabanca = GetComponent<Tabanca>();
        bogusma = Kaynak("Ses_Bogusma", 1f);
        nefes = Kaynak("Ses_YakalaNefes", 0f);
    }

    void OnDestroy() { if (ornek == this) ornek = null; }

    /// Zombi vuracağı anda sorar: vuruş yakalamaya dönüşsün mü? Evetse başlatır.
    public static bool Dene(Zombi z)
    {
        FikirAyarlari a = FikirAyarlari.Aktif;
        if (!a.yakalama || ornek == null || Suruyor || Time.time < ornek.sonrakiYakalama || ornek.can.Olu) return false;
        Vector3 fark = z.transform.position - ornek.transform.position;
        fark.y = 0;
        if (Vector3.Angle(ornek.transform.forward, fark) > a.yakalamaAcisi) return false;
        ornek.Basla(z);
        return true;
    }

    /// Yakalayan zombiye mermi değdi (Zombi çağırır).
    public static void Isabet(Zombi z)
    {
        if (ornek == null || ornek.zombi != z) return;
        FikirAyarlari a = FikirAyarlari.Aktif;
        ornek.Ilerleme += 1f / (z.Dayanikli ? a.kurtulmaIsabetiDayanikli : a.kurtulmaIsabeti);
    }

    /// Hastanedeki dönüş yakalaması: açıya ve bekleme süresine bakmaz, can sınırın altına inmez.
    public static bool Zorla(Zombi z)
    {
        if (!FikirAyarlari.Aktif.yakalama || ornek == null || Suruyor || ornek.can.Olu) return false;
        ornek.Basla(z, true);
        return true;
    }

    // Boş şarjörle ya da doldururken ateş edilemez: o zaman itme tuşu sayılır.
    bool AtesEdebilir => tabanca.Sarjordeki > 0 && !tabanca.Dolduruyor;

    void Basla(Zombi z, bool jumpscare = false)
    {
        zombi = z;
        canSiniri = jumpscare ? FikirAyarlari.Aktif.jumpscareCanSiniri : 0f;
        Ilerleme = gecen = hasarSayaci = 0;
        yuz = z.YuzNoktasi;
        z.Yakala(jumpscare ? 0.5f : 1f); // jumpscare sesinin içinde bağırış var
        ucuncuSahisti = !kameraKontrol.BirinciSahis;
        if (ucuncuSahisti) kameraKontrol.Gorunum(true);

        SesAyarlari s = Sesler.Ayar;
        SesGrubu dongu = z.OzelBogusma.Var ? z.OzelBogusma : s.zombiBogusma;
        bogusmaSeviyesi = dongu.seviye;
        Cal(bogusma, dongu.Sec());
        Cal(nefes, s.yakalaNefes.Sec());
        if (jumpscare) Sesler.Cal(s.jumpscare);
        Sesler.Gecikmeli(s.yakalaIrkilme, 0.1f);
    }

    void Bitir()
    {
        Zombi z = zombi;
        zombi = null;
        bitisKaresi = Time.frameCount;
        sonrakiYakalama = Time.time + FikirAyarlari.Aktif.yakalamaArasi;
        Vector3 geri = z.transform.position - transform.position;
        geri.y = 0;
        z.Birak(geri.normalized * 1.5f);
        if (ucuncuSahisti) kameraKontrol.Gorunum(false);
        if (can.Olu || !OyunYoneticisi.OyunAkiyor) return;
        Sesler.Cal(Sesler.Ayar.yakalaKurtulma);
        Sesler.Gecikmeli(Sesler.Ayar.yakalaRahatlama, 0.35f);
    }

    void Update()
    {
        SesleriGuncelle();
        if (zombi == null) return;
        OyunYoneticisi oyun = OyunYoneticisi.Ornek;
        if (oyun != null && oyun.Durum == OyunYoneticisi.Hal.Duraklatildi) return;
        FikirAyarlari a = FikirAyarlari.Aktif;

        if (Girdi.It && !AtesEdebilir && OyunYoneticisi.OyunAkiyor)
        {
            Ilerleme += 1f / a.kurtulmaItmesi;
            if (kameraKontrol.Kollar != null) kameraKontrol.Kollar.ItHareketi();
            Sesler.Cal(Sesler.Ayar.itme);
        }
        gecen += Time.deltaTime;
        if (!OyunYoneticisi.OyunAkiyor || can.Olu || !zombi.isActiveAndEnabled || zombi.Durum != Zombi.Hal.Yakaliyor
            || Ilerleme > 0.999f || gecen >= a.yakalamaEnCok)
        {
            Bitir();
            return;
        }

        Hud.YakinIpucu(AtesEdebilir ? "ATEŞ ET!" : $"KURTUL: F'ye bas  ({Mathf.CeilToInt((1f - Ilerleme) * a.kurtulmaItmesi - 0.01f)})");

        // Baş sallanır: kamera başın kendisine değil, yumuşatılmış yerine bakar.
        yuz = Vector3.Lerp(yuz, zombi.YuzNoktasi, 1f - Mathf.Exp(-3f * Time.deltaTime));
        Vector3 yon = yuz - oyuncu.Kafa.position;
        Quaternion hedef = Quaternion.LookRotation(yon);
        Quaternion simdi = Quaternion.RotateTowards(oyuncu.Kafa.rotation, hedef, 540f * Time.deltaTime);
        float egim = simdi.eulerAngles.x;
        oyuncu.BakisAyarla(simdi.eulerAngles.y, egim > 180f ? egim - 360f : egim);

        // Hasar en sonda: öldürürse sonraki karede yukarıdaki koşul bitirir.
        hasarSayaci += Time.deltaTime;
        if (hasarSayaci < HasarAraligi) return;
        hasarSayaci -= HasarAraligi;
        if (canSiniri > 0 && can.Deger - a.yakalamaHasari * HasarAraligi < canSiniri) return;
        can.HasarAl(a.yakalamaHasari * HasarAraligi, transform.position + Vector3.up, -transform.forward);
    }

    // ---- Döngü sesleri: 0,4 sn'de açılır, bitince 0,05 sn'de kısılır. Duraklatmada donar (AudioListener.pause). ----

    void SesleriGuncelle()
    {
        if (zombi != null) bogusma.transform.position = zombi.YuzNoktasi;
        Seviye(bogusma, bogusmaSeviyesi);
        Seviye(nefes, Sesler.Ayar.yakalaNefes.seviye);
    }

    void Seviye(AudioSource s, float tam)
    {
        if (!s.isPlaying) return;
        s.volume = Mathf.MoveTowards(s.volume, zombi != null ? tam : 0f, tam * Time.unscaledDeltaTime / (zombi != null ? 0.4f : 0.05f));
        if (zombi == null && s.volume <= 0f) s.Stop();
    }

    static void Cal(AudioSource s, AudioClip klip)
    {
        s.clip = klip;
        s.volume = 0f;
        if (klip != null) s.Play();
    }

    AudioSource Kaynak(string ad, float uzaysal)
    {
        AudioSource s = new GameObject(ad).AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false;
        s.loop = true;
        s.spatialBlend = uzaysal;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 1f;
        s.maxDistance = 12f;
        return s;
    }
}
