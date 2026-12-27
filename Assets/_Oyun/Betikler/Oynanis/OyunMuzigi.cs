using UnityEngine;

/// Müzik ve oyunun durumuna bağlı sesler (son dakika uyarısı, kazanma, kaybetme). Oyun prefabında durur.
/// Üç döngü kaynağı vardır; her biri hedef seviyesine yavaşça gider (geçişler yumuşak olur):
///   menü müziği: ana menüde çalar, "Başla"da söner;
///   gerilim: oyun başladıktan bir süre sonra açılır; son dakikada kısılır;
///   son dakika katmanı: kalan süre son dakikaya inince üstüne açılır.
/// Müzik duraklatmada durmaz, yarıya iner (kaynaklar AudioListener.pause'dan etkilenmez).
public class OyunMuzigi : MonoBehaviour
{
    [SerializeField, Tooltip("Menü müziği \"Başla\"da kaç sn'de söner")] float menuSonmesi = 2f;
    [SerializeField, Tooltip("Gerilim müziği kaç sn'de açılır")] float gerilimAcilmasi = 4f;
    [SerializeField, Tooltip("Son dakika katmanı kaç sn'de açılır")] float sonDakikaAcilmasi = 3f;
    [SerializeField, Tooltip("Oyun bitince müzik kaç sn'de söner")] float bitisSonmesi = 1f;

    public AudioSource Menu { get; private set; }
    public AudioSource Gerilim { get; private set; }
    public AudioSource SonDakika { get; private set; }
    /// Oyunun aktığı süre (sn); gerilim müziği bu, ayardaki gecikmeyi geçince açılır.
    public float OyunSuresi { get; set; }

    OyunYoneticisi oyun;
    OyunMenusu menu;
    bool uyariCaldi, bitisCaldi, kesintiCaldi, vurusCaldi;

    void Awake()
    {
        SesAyarlari a = Sesler.Ayar;
        Menu = Kaynak("Muzik_Menu", a.muzikMenu);
        Gerilim = Kaynak("Muzik_Gerilim", a.muzikGerilim);
        SonDakika = Kaynak("Muzik_SonDakika", a.muzikSonDakika);
    }

    void Start()
    {
        oyun = OyunYoneticisi.Ornek;
        menu = GetComponentInChildren<OyunMenusu>(true);
    }

    void Update()
    {
        if (oyun == null) return;
        SesAyarlari a = Sesler.Ayar;
        OyunYoneticisi.Hal durum = oyun.Durum;
        bool oyunda = durum == OyunYoneticisi.Hal.Oynaniyor || durum == OyunYoneticisi.Hal.Duraklatildi;
        bool bitti = durum == OyunYoneticisi.Hal.Kazanildi || durum == OyunYoneticisi.Hal.Kaybedildi;
        bool susuyor = bitti || durum == OyunYoneticisi.Hal.KotuSon;
        if (durum == OyunYoneticisi.Hal.Oynaniyor) OyunSuresi += Time.deltaTime;
        bool sonDakika = oyunda && oyun.KalanSure <= oyun.SonDakika;
        float carpan = durum == OyunYoneticisi.Hal.Duraklatildi ? a.duraklatmaCarpani : 1f;

        // Hedef seviyeler ve oraya varma süreleri
        bool menude = durum == OyunYoneticisi.Hal.Baslamadi && (menu == null || !menu.Basliyor);
        Git(Menu, menude ? a.muzikMenuSeviyesi : 0f, a.muzikMenuSeviyesi, menude ? 1f : menuSonmesi);
        // F7: ilaç alınınca ışıklar kesilir, müzik hemen susar; kesinti bitince yeniden açılır.
        bool kesinti = oyunda && oyun.KesintiSuruyor;
        if (kesinti) KesintiSesleri(a);
        bool gerilim = oyunda && !kesinti && OyunSuresi >= a.muzikGecikmesi;
        Git(Gerilim, gerilim ? (sonDakika ? a.muzikGerilimSonDakika : a.muzikGerilimSeviyesi) * carpan : 0f,
            a.muzikGerilimSeviyesi, susuyor ? bitisSonmesi : kesinti ? 0.3f : gerilimAcilmasi);
        Git(SonDakika, gerilim && sonDakika ? a.muzikSonDakikaSeviyesi * carpan : 0f,
            a.muzikSonDakikaSeviyesi, susuyor ? bitisSonmesi : kesinti ? 0.3f : sonDakikaAcilmasi);

        // Son dakika başlarken tek uyarı (son 10 saniyede saniyelik uyarı yok).
        if (durum == OyunYoneticisi.Hal.Oynaniyor && sonDakika && !uyariCaldi)
        {
            uyariCaldi = true;
            Sesler.Cal(a.sureUyari);
        }
        if (bitti && !bitisCaldi)
        {
            bitisCaldi = true;
            Sesler.Arayuz(durum == OyunYoneticisi.Hal.Kazanildi ? a.kazanma : a.kaybetme);
        }
    }

    void KesintiSesleri(SesAyarlari a)
    {
        if (!kesintiCaldi)
        {
            kesintiCaldi = true;
            Sesler.Cal(a.isikKesilme);
        }
        // Vuruş dosyanın 0,42. saniyesinde: ışık dönerken ve zombiler uyanırken vursun.
        if (!vurusCaldi && oyun.KesintiKalan <= a.gerilimVurusAni)
        {
            vurusCaldi = true;
            Sesler.Cal(a.gerilimVurus);
        }
    }

    // Kaynağın seviyesini hedefe götürür: tam seviyeyi "sure" saniyede alacak hızla. Sıfıra inen kaynak durur.
    static void Git(AudioSource s, float hedef, float tamSeviye, float sure)
    {
        if (s.clip == null) return;
        float hiz = Mathf.Max(tamSeviye, 0.01f) / Mathf.Max(sure, 0.01f);
        s.volume = Mathf.MoveTowards(s.volume, hedef, hiz * Time.unscaledDeltaTime);
        if (hedef > 0f && !s.isPlaying) s.Play();
        else if (hedef <= 0f && s.volume <= 0f && s.isPlaying) s.Stop();
    }

    AudioSource Kaynak(string ad, AudioClip klip)
    {
        AudioSource s = new GameObject(ad).AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false;
        s.loop = true;
        s.clip = klip;
        s.volume = 0f;
        s.ignoreListenerPause = true;
        return s;
    }
}
