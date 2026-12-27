using UnityEngine;
using UnityEngine.SceneManagement;

/// Oyun döngüsü: ana menü (Başlamadı), 9 dakikalık geri sayım, duraklatma, kazanma/kaybetme,
/// yeniden başlatma ve ana menüye dönüş (ikisinde de sahne baştan yüklenir).
/// Menülerin tuşlarını ve tıklarını OyunMenusu okur; burası yalnız durumu tutar.
/// Diğer betikler ondan sonra değil önce çalışsın diye en son güncellenir.
[DefaultExecutionOrder(100)]
public class OyunYoneticisi : MonoBehaviour
{
    public enum Hal { Baslamadi, Oynaniyor, Duraklatildi, Kazanildi, Kaybedildi, Final, Acilis, KotuSon }

    public static OyunYoneticisi Ornek { get; private set; }
    /// Oyuncu, zombi ve silah yalnız oyun akarken girdi okur ve çalışır.
    public static bool OyunAkiyor => Ornek == null || Ornek.Durum == Hal.Oynaniyor;

    [SerializeField, Tooltip("Toplam süre (sn). 540 = 9 dk. Telsiz cümlelerinin saatleri SesAyarlari dosyasında buna göredir.")] float toplamSure = 540f;
    [SerializeField, Tooltip("Bu kadar süre kalınca sayaç kırmızıya döner (sn)")] float sonDakika = 60f;
    [SerializeField, Tooltip("Bitiş ekranındaki satırlar ancak bu kadar sn sonra çalışır (son atış yanlışlıkla seçmesin)")] float bitisBeklemesi = 1.5f;
    [SerializeField, Tooltip("Web'de Esc fare kilidini bırakır; o zaman da duraklasın")] bool kilitGidinceDuraklat = true;
    [SerializeField] Can oyuncuCan;

    [Header("Görev yazıları")]
    [SerializeField, TextArea] string gorevIlac = "Hastaneye git, son ilacı bul.\nEv Sokağı'ndan doğuya, Hastane Caddesi'nden kuzeye.";
    [SerializeField, TextArea, Tooltip("Hastanenin içinde, bulunulan kata göre. Boşsa (tek katlı hastane) sokak tarifi kalır.")] string gorevZemin = "";
    [SerializeField, TextArea] string gorevKat1 = "", gorevKat2 = "";
    [SerializeField, TextArea, Tooltip("İlaçtan sonra hastanenin içinde (zemin, 1. ve 2. kat); boşsa gorevEv (FikirAyarlari.hastaneYolu)")] string[] gorevDonus = new string[0];
    [SerializeField, TextArea, Tooltip("hastaneYolu açıkken çıkış yazıları (zemin, 1. ve 2. kat)")] string[] gorevCikis = new string[0];
    [SerializeField, TextArea] string gorevEv = "İlacı aldın! Süre bitmeden eve, annene dön.";

    [Header("Bitiş yazıları")]
    [SerializeField, TextArea] string kazanmaYazisi = "Kapıyı arkandan kapattın. Katarina ilacını aldı.";
    [SerializeField, TextArea] string sureBittiYazisi = "Süre doldu. Telsizden artık ses gelmiyor.";
    [SerializeField, TextArea] string canBittiYazisi = "Veronica yaralarına yenik düştü. İlaç eve hiç ulaşmadı.";

    public Hal Durum { get; private set; }
    public float KalanSure { get; set; }
    public float ToplamSure => toplamSure;
    public float SonDakika => sonDakika;
    public bool IlacAlindi { get; private set; }
    /// İlaç alınınca ışıklar kesildi ve sessizlik sürüyor (F7, ortam yürütür): dönüş zombileri, müzik ve telsiz bekler.
    public bool KesintiSuruyor => ortam != null && ortam.KesintiSuruyor;
    /// Kesintinin bitmesine kalan süre (sn)
    public float KesintiKalan => kesintiBitis - Time.time;
    public string Gorev
    {
        get
        {
            int kat = oyuncuCan != null ? Kat.Bul(oyuncuCan.transform.position) : Kat.Disari;
            if (kat != Kat.Disari && FikirAyarlari.Aktif.hastaneYolu)
            {
                string[] adimlar = IlacAlindi ? gorevDonus : gorevCikis;
                if (kat < adimlar.Length) return adimlar[kat];
            }
            if (IlacAlindi) return gorevEv;
            string icerde = kat == 0 ? gorevZemin : kat == 1 ? gorevKat1 : kat == 2 ? gorevKat2 : "";
            return icerde != "" ? icerde : gorevIlac;
        }
    }
    public string BitisNedeni { get; private set; }
    public int OldurulenZombi { get; private set; }
    public bool YenidenBaslatilabilir => Time.unscaledTime - bitisZamani > bitisBeklemesi;

    // "Yeniden başlat" sahneyi baştan yükler ama ana menüyü atlar. Sahne yüklemesinden sağ çıkması için statik.
    static bool menuyuAtla;
    float bitisZamani;
    bool kilitliydi;
    OrtamYonetici ortam;
    float kesintiBitis;
    FinalSahnesi final;
    AcilisSahnesi acilis;
    KotuSon kotu;
    /// Açılış sahnesindeyken duraklatıldı: devam edilince açılışa dönülür.
    public bool AcilistaDurdu { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Sifirla() => menuyuAtla = false;

#if UNITY_WEBGL && !UNITY_EDITOR
    // Tarayıcı fare kilidini reddederse (ör. Esc'den hemen sonra) hata penceresi çıkmasın: Web/FareKilidi.jslib
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern void FareKilidiHatasiniYakala();
#endif

    void Awake()
    {
        Ornek = this;
        KalanSure = toplamSure;
        Durum = Hal.Baslamadi;
        // Ana menüde zaman akar (sis, lamba, toz canlı kalsın); süre yalnız oyun akarken azalır.
        Time.timeScale = 1;
        AudioListener.pause = false;
#if UNITY_WEBGL && !UNITY_EDITOR
        FareKilidiHatasiniYakala();
#endif
    }

    void OnEnable() => Zombi.Olduruldu += ZombiOldu;
    void OnDisable() => Zombi.Olduruldu -= ZombiOldu;

    void OnDestroy()
    {
        if (Ornek == this) Ornek = null;
    }

    void Start()
    {
        ortam = FindAnyObjectByType<OrtamYonetici>();
        final = GetComponent<FinalSahnesi>();
        acilis = GetComponent<AcilisSahnesi>();
        kotu = GetComponent<KotuSon>();
        if (oyuncuCan == null)
        {
            GameObject o = GameObject.FindWithTag("Player");
            if (o != null) oyuncuCan = o.GetComponent<Can>();
        }
        if (oyuncuCan != null) oyuncuCan.Oldu += () => Kaybet(canBittiYazisi);

        if (menuyuAtla)
        {
            menuyuAtla = false;
            DurumYap(Hal.Oynaniyor); // açılış sahnesi yalnız ana menüden
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    void Update()
    {
        if (Durum == Hal.Acilis)
        {
            if (acilis.Duraklatilabilir) DuraklatmayaBak();
            return;
        }
        if (Durum != Hal.Oynaniyor) return;

        KalanSure -= Time.deltaTime;
        if (KalanSure <= 0)
        {
            KalanSure = 0;
            Kaybet(sureBittiYazisi);
            return;
        }
        DuraklatmayaBak();
    }

    void DuraklatmayaBak()
    {
        bool kilitli = Cursor.lockState == CursorLockMode.Locked;
        // Web'de kilit verilmediyse Unity her tıkta kendisi yeniden ister; Hud "Bakmak için ekrana tıkla" yazar.
        if (Girdi.Duraklat || (kilitGidinceDuraklat && kilitliydi && !kilitli)) Duraklat();
        kilitliydi = kilitli;
    }

    /// Ana menüden: açılış sahnesi açıksa önce o oynar (zaman akar; süre, zombiler ve girdi durur).
    public void Basla()
    {
        if (acilis == null || !FikirAyarlari.Aktif.acilisSahnesi) { DurumYap(Hal.Oynaniyor); return; }
        DurumYap(Hal.Acilis);
        acilis.Basla(() => DurumYap(Hal.Oynaniyor));
    }

    public void Duraklat()
    {
        AcilistaDurdu = Durum == Hal.Acilis;
        DurumYap(Hal.Duraklatildi);
    }

    public void DevamEt() => DurumYap(AcilistaDurdu ? Hal.Acilis : Hal.Oynaniyor);

    public void IlacAl()
    {
        IlacAlindi = true;
        if (ortam != null && ortam.ayarlar != null) kesintiBitis = Time.time + ortam.ayarlar.kesintiCakma + ortam.ayarlar.kesintiSuresi;
        Hud.Bildir("İlacı aldın!");
    }

    /// Final sahnesi açıksa önce o oynar (süre, zombiler ve girdi durur, zaman akar), sonra kazanma ekranı gelir.
    public void Kazan()
    {
        if (Durum == Hal.Final) return;
        BitisNedeni = kazanmaYazisi;
        if (final == null || !FikirAyarlari.Aktif.finalSahnesi) { DurumYap(Hal.Kazanildi); return; }
        DurumYap(Hal.Final);
        final.Basla(() => DurumYap(Hal.Kazanildi));
    }

    /// Kötü son açıksa önce o oynar (final gibi), sonra kaybetme ekranı gelir.
    public void Kaybet(string neden)
    {
        if (Durum == Hal.Kazanildi || Durum == Hal.Kaybedildi || Durum == Hal.Final || Durum == Hal.Acilis || Durum == Hal.KotuSon) return;
        BitisNedeni = neden;
        bool olum = oyuncuCan != null && oyuncuCan.Olu;
        if (kotu == null || !KotuSon.Var(olum)) { DurumYap(Hal.Kaybedildi); return; }
        DurumYap(Hal.KotuSon);
        kotu.Basla(olum, () => DurumYap(Hal.Kaybedildi));
    }

    /// Sahneyi baştan yükler ve ana menüyü atlayıp doğrudan oyuna girer.
    public void YenidenBaslat() => Yukle(true);

    /// Sahneyi baştan yükler ve ana menüde bekler.
    public void AnaMenuyeDon() => Yukle(false);

    void Yukle(bool atla)
    {
        menuyuAtla = atla;
        Time.timeScale = 1;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void DurumYap(Hal yeni)
    {
        Durum = yeni;
        bool akiyor = yeni == Hal.Oynaniyor || yeni == Hal.Final || yeni == Hal.Acilis || yeni == Hal.KotuSon;
        Time.timeScale = akiyor ? 1 : 0;
        // Zamanı durdurmak sesi durdurmaz: duraklatmada oyunun sesleri ayrıca dondurulur (menü sesleri ve müzik hariç).
        AudioListener.pause = yeni == Hal.Duraklatildi;
        Cursor.lockState = akiyor ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !akiyor;
        kilitliydi = false; // kilit ancak sonraki karelerde görülürse sayılır (Web kilidi gecikmeli verir)
        if (yeni == Hal.Kazanildi || yeni == Hal.Kaybedildi) bitisZamani = Time.unscaledTime;
    }

    void ZombiOldu() => OldurulenZombi++;
}
