using UnityEngine;

/// Bir sesin çeşitleri ve seviyesi. Her çalışta rastgele bir çeşit seçilir; aynı klip arka arkaya gelmez.
[System.Serializable]
public class SesGrubu
{
    public AudioClip[] klipler = new AudioClip[0];
    [Range(0, 1)] public float seviye = 1f;

    [System.NonSerialized] int son = -1;
    /// Oyun açıldığından beri kaç kez çalındı (otomatik test sayıyla bakar; hoparlörden dinlemez).
    public int CalmaSayisi { get; private set; }
    /// Bu grubun en son çaldığı kaynak (test klibe, seviyeye ve tizliğe buradan bakar).
    public AudioSource SonKaynak { get; set; }
    public bool Var => klipler != null && klipler.Length > 0;

    public SesGrubu() { }
    public SesGrubu(float seviye) { this.seviye = seviye; }

    public AudioClip Sec()
    {
        if (!Var) return null;
        int sira = Random.Range(0, klipler.Length);
        if (klipler.Length > 1 && sira == son) sira = (sira + 1 + Random.Range(0, klipler.Length - 1)) % klipler.Length;
        son = sira;
        if (klipler[sira] != null) CalmaSayisi++;
        return klipler[sira];
    }
}

/// Oyunun bütün sesleri ve seviyeleri tek dosyada (Belgeler/Notlar/ses_sozlesme.md).
/// Dosya: Prefablar/SesAyarlari.asset. "Oynanışı Kur" yoksa oluşturur; her çalışmada klipleri Sesler/ klasöründen
/// ADLA bulup yuvalara takar (S_Ates_1..3 -> ates), seviyelere dokunmaz. Klibi olmayan ses çalmaz, hata vermez.
[CreateAssetMenu(menuName = "Oyun/Ses Ayarları", fileName = "SesAyarlari")]
public class SesAyarlari : ScriptableObject
{
    [HideInInspector, Tooltip("Dosyadaki sayıların sürümü; \"Oynanışı Kur\" eski dosyayı bir kez yükseltir")] public int surum;
    public const int GuncelSurum = 5;

    [Header("Silah")]
    public SesGrubu ates = new SesGrubu(0.9f);
    public SesGrubu bosTetik = new SesGrubu(0.5f);
    [Tooltip("1,4 sn'lik doldurmaya oturan tek dosya")] public SesGrubu sarjor = new SesGrubu(0.6f);
    [Tooltip("Kovan yere düşünce, atıştan kovanGecikmesi sn sonra")] public SesGrubu kovan = new SesGrubu(0.25f);
    public float kovanGecikmesi = 0.5f;

    [Header("İsabet (mermi)")]
    public SesGrubu isabetEt = new SesGrubu(0.7f);
    public SesGrubu isabetBeton = new SesGrubu(0.55f);
    public SesGrubu isabetMetal = new SesGrubu(0.6f);
    public SesGrubu isabetTahta = new SesGrubu(0.6f);
    public SesGrubu isabetCam = new SesGrubu(0.6f);
    public SesGrubu kopma = new SesGrubu(0.8f);
    public SesGrubu zombiDagilma = new SesGrubu(0.85f);

    [Header("Kırılan nesneler")]
    public SesGrubu barikatVurus = new SesGrubu(0.6f);
    public SesGrubu barikatKirilma = new SesGrubu(0.9f);
    public SesGrubu sandikKirilma = new SesGrubu(0.8f);
    public SesGrubu camKirilma = new SesGrubu(0.85f);

    [Header("Oyuncu")]
    public SesGrubu itme = new SesGrubu(0.7f);
    public SesGrubu hasar = new SesGrubu(0.45f);
    public SesGrubu adimAsfalt = new SesGrubu(0.35f);
    [Tooltip("Üstü kapalı yerde (ev, hastane) çalar")] public SesGrubu adimIc = new SesGrubu(0.35f);
    public SesGrubu adimKosu = new SesGrubu(0.45f);
    public SesGrubu kapiAc = new SesGrubu(0.6f);
    public SesGrubu kapiKapa = new SesGrubu(0.6f);
    [Tooltip("Hastanenin iki kanatlı kapısı açılırken")] public SesGrubu kapiCift = new SesGrubu(0.6f);
    [Tooltip("Kilit itilince (kırılmadan)")] public SesGrubu kilitVurus = new SesGrubu(0.7f);
    public SesGrubu kilitKirilma = new SesGrubu(0.8f);
    public SesGrubu fenerAl = new SesGrubu(0.6f);
    public SesGrubu fenerTus = new SesGrubu(0.45f);
    [Tooltip("Girilen evlerin eski ahşap kapısı açılırken")] public SesGrubu evKapi = new SesGrubu(0.6f);
    public SesGrubu ilacAl = new SesGrubu(0.7f);
    public SesGrubu mermiAl = new SesGrubu(0.6f);

    [Header("Nefes nefese (koşu nefesi bitince döngü)")]
    public AudioClip nefesBitkin;
    [Range(0, 1)] public float nefesSeviyesi = 0.6f;
    [Tooltip("Nefes bu orana dolunca ses kesilir; o ana kadar yavaşça kısılır")] [Range(0.3f, 1)] public float nefesSusmaOrani = 0.9f;

    [Header("Nabız (can azken döngü)")]
    public AudioClip nabiz;
    [Tooltip("Can kritikken çalan hızlı kalp atışı")] public AudioClip nabizKritik;
    [Tooltip("Can bu değere inince kritik nabza geçilir")] public float nabizKritikEsigi = 10f;
    [Tooltip("Can bunun altına inince nabız duyulur")] public float nabizEsigi = 30f;
    [Tooltip("Eşikteki ve can sıfıra yakınkenki seviye")] public Vector2 nabizSeviyesi = new Vector2(0.6f, 1f);

    [Header("Zombi")]
    public SesGrubu zombiInleme = new SesGrubu(0.5f);
    public SesGrubu zombiFarkEtme = new SesGrubu(0.8f);
    public SesGrubu zombiHazirlik = new SesGrubu(0.8f);
    public SesGrubu zombiSaldiri = new SesGrubu(0.9f);
    public SesGrubu zombiSersem = new SesGrubu(0.6f);
    [Tooltip("Vurulup ölmeyen zombi azgınlaşırken bağırır")] public SesGrubu zombiAzgin = new SesGrubu(0.9f);
    [Tooltip("Duvarın ya da döşemenin arkasından gelen boğuk hali (dosyaya işlenmiş; Web'de süzgeç çalışmaz)")] public SesGrubu zombiInlemeDuvar = new SesGrubu(0.5f);
    public SesGrubu zombiFarkEtmeDuvar = new SesGrubu(0.8f);
    public SesGrubu zombiAzginDuvar = new SesGrubu(0.9f);
    [Tooltip("Oyuncu içeride, zombi dışarıda (ya da tersi): seviye çarpanı ve duyulduğu uzaklık (m)")] public Vector2 duvarArkasi = new Vector2(0.7f, 14f);
    [Tooltip("Zombi hastanenin başka katında: seviye çarpanı ve duyulduğu uzaklık (m)")] public Vector2 baskaKat = new Vector2(0.5f, 10f);
    [Tooltip("Duvarın arkasındaki zombi oyuncu bundan uzaktaysa inlemez (m). Başka kattaki hiç inlemez.")] public float inlemeMenziliDuvar = 9f;
    [Tooltip("Hastanedeki hastaların inlemesi (1..3; seviyesi az)")] public SesGrubu hastaInleme = new SesGrubu(0.5f);
    [Tooltip("Dönüşteki yakalamanın vuruşu")] public SesGrubu jumpscare = new SesGrubu(0.85f);
    [Tooltip("Boştaki zombi bu aralıkta bir inler (sn)")] public Vector2 inlemeAraligi = new Vector2(5f, 12f);
    [Tooltip("Oyuncu bundan uzaktaysa inlemez (m)")] public float inlemeMenzili = 18f;

    [Header("Yakalama")]
    public SesGrubu zombiYakala = new SesGrubu(0.9f);
    [Tooltip("Döngü")] public SesGrubu zombiBogusma = new SesGrubu(0.8f);
    public SesGrubu zombiIsirma = new SesGrubu(0.9f);
    public SesGrubu yakalaKurtulma = new SesGrubu(0.8f);
    [Tooltip("Veronica'nın üç sesi; beğenilmezse seviyeleri 0 yapılır")] public SesGrubu yakalaIrkilme = new SesGrubu(0.8f);
    [Tooltip("Döngü")] public SesGrubu yakalaNefes = new SesGrubu(0.8f);
    public SesGrubu yakalaRahatlama = new SesGrubu(0.8f);

    [Header("İlaç alınınca ışık kesintisi (F7)")]
    public SesGrubu isikKesilme = new SesGrubu(0.8f);
    public SesGrubu gerilimVurus = new SesGrubu(0.8f);
    [Tooltip("Vuruşun dosyadaki yeri (sn)")] public float gerilimVurusAni = 0.42f;

    [Header("Arayüz")]
    public SesGrubu uiGezin = new SesGrubu(0.15f);
    public SesGrubu uiSec = new SesGrubu(0.22f);
    public SesGrubu uiGeri = new SesGrubu(0.2f);
    [Tooltip("Son dakika başlarken bir kez")] public SesGrubu sureUyari = new SesGrubu(0.6f);
    public SesGrubu kazanma = new SesGrubu(0.7f);
    public SesGrubu kaybetme = new SesGrubu(0.7f);

    [Header("Final sahnesi")]
    [Tooltip("Karanlıkta başlar, sürü yaklaştıkça yükselir")] public SesGrubu sirenUzak = new SesGrubu(0.7f);
    [Tooltip("Kalabalığın uğultusu ve ayak sesleri")] public SesGrubu suru = new SesGrubu(0.9f);

    [Header("Kötü son (dosyası yoksa: nabız yavaşlatılır, annenin sözü yalnız yazıdır, öksürük sessizdir)")]
    [Tooltip("S_Kalp_Durma: yavaşlayıp duran kalp, yaklaşık 3,4 sn")] public AudioClip kalpDurma;
    [Tooltip("S_Telsiz_Anne_Kotu: \"Veronica... neredesin kızım?\"")] public AudioClip telsizKotuSon;
    [Tooltip("S_Veronica_Telsiz_2: süre bitince, cevap gelmeyince kısık \"Anne?..\"; yoksa atlanır")] public AudioClip veronicaTelsiz2;
    [Tooltip("S_Anne_Oksuruk")] public SesGrubu oksuruk = new SesGrubu(0.6f);

    [Header("Müzik (döngü)")]
    public AudioClip muzikMenu;
    [Range(0, 1)] public float muzikMenuSeviyesi = 0.35f;
    public AudioClip muzikGerilim;
    [Range(0, 1)] public float muzikGerilimSeviyesi = 0.18f;
    [Tooltip("Son dakikada ikinci katman açılınca birincinin seviyesi")]
    [Range(0, 1)] public float muzikGerilimSonDakika = 0.1f;
    public AudioClip muzikSonDakika;
    [Range(0, 1)] public float muzikSonDakikaSeviyesi = 0.2f;
    [Tooltip("Oyun başladıktan kaç sn sonra gerilim müziği açılır")] public float muzikGecikmesi = 10f;
    [Tooltip("Duraklatma ekranında müziğin çarpanı")] [Range(0, 1)] public float duraklatmaCarpani = 0.5f;

    [System.Serializable]
    public class TelsizSatiri
    {
        [Tooltip("Kalan süre bu değere inince çalar (sn). Eksi ise süreye değil ilacın alınmasına bağlıdır.")] public float kalanSure;
        [TextArea] public string cumle;
        [Tooltip("Annenin kaydı (S_Telsiz_Anne_NN). Boşsa cümle atlanır.")] public AudioClip klip;
    }

    [Header("Telsiz (annenin cümleleri: Belgeler/Notlar/telsiz_metni.md)")]
    public TelsizSatiri[] telsiz =
    {
        new TelsizSatiri { kalanSure = 510, cumle = "Veronica... duyuyor musun? Dikkatli git kızım." },
        new TelsizSatiri { kalanSure = 440, cumle = "Ana caddeden uzak dur. Dışarıdan sesler geliyor." },
        new TelsizSatiri { kalanSure = 375, cumle = "İlaç hastanenin ikinci katında olmalı. Beyaz dolaba bak." },
        new TelsizSatiri { kalanSure = 322, cumle = "Ateşim yükseliyor ama iyiyim. Yeter ki sen dön." },
        new TelsizSatiri { kalanSure = 270, cumle = "Pencereden hastanenin kırmızı ışığını görüyorum. Oradasın, değil mi?" },
        new TelsizSatiri { kalanSure = 218, cumle = "Üşüyorum... Baban olsaydı seni tek başına göndermezdi." },
        new TelsizSatiri { kalanSure = 165, cumle = "Sesin gelmiyor artık. Yalnızca hışırtı var." },
        new TelsizSatiri { kalanSure = 105, cumle = "Veronica... gözlerim kapanıyor. Biraz uyuyacağım." },
        new TelsizSatiri { kalanSure = 68, cumle = "Kapıyı açık bıraktım. Eve gel." },
        new TelsizSatiri { kalanSure = 28, cumle = "Kızım... buradayım... hâlâ..." },
        new TelsizSatiri { kalanSure = -1, cumle = "Buldun mu? Şükürler olsun. Şimdi eve dön." },
    };
    [Range(0, 1)] public float telsizSeviyesi = 0.8f;
    [Tooltip("Cümle ekranda bu kadar sn yazı olarak durur")] public float altYaziSuresi = 4f;
    [Tooltip("Kapalı: annenin kaydı olmayan cümle bütünüyle atlanır. Açık: ses yine çalmaz ama yazısı çıkar.")] public bool kayitsizAltYazi = false;
    [Tooltip("Süreli son cümleden sonra kısa süre duyulup kesilen cızırtı (döngü)")] public AudioClip telsizCizirti;
    [Header("Açılış sahnesi (S_Anne_Acilis_1..3, telsiz efekti olmadan)")]
    [Tooltip("Boşsa yalnız yazı çıkar")] public AudioClip[] acilis = new AudioClip[3];
    [Range(0, 1)] public float acilisSeviyesi = 0.8f;
    [System.Serializable]
    public class VeronicaSatiri
    {
        [Tooltip("Dosya adı: S_Veronica_<ad>")] public string ad;
        [TextArea] public string cumle;
        [Tooltip("Boşsa yalnız yazı çıkar")] public AudioClip klip;
    }
    [Header("Veronica'nın sözleri (sırası VeronicaSesi.Soz)")]
    public VeronicaSatiri[] veronica =
    {
        new VeronicaSatiri { ad = "Acilis_1", cumle = "Ateşin düşmüyor. İlacın bitti anne." },
        new VeronicaSatiri { ad = "Acilis_2", cumle = "Çabuk dönerim. Telsiz yanında dursun." },
        new VeronicaSatiri { ad = "Cikis", cumle = "Dayan anne. Hemen döneceğim." },
        new VeronicaSatiri { ad = "Hastane", cumle = "Burası... çok sessiz." },
        new VeronicaSatiri { ad = "Karanlik", cumle = "Hiçbir şey göremiyorum." },
        new VeronicaSatiri { ad = "Mermi", cumle = "Mermim bitti!" },
        new VeronicaSatiri { ad = "Ilac", cumle = "Buldum! Dayan anne, geliyorum." },
        new VeronicaSatiri { ad = "Final", cumle = "Geldim anne. Söz vermiştim." },
        new VeronicaSatiri { ad = "Telsiz", cumle = "Anne?.. Anne, duyuyor musun? Geliyorum..." },
    };
    [Range(0, 1)] public float veronicaSeviyesi = 0.85f;
    [Tooltip("Yazı en az bu kadar sn durur")] public float veronicaYaziSuresi = 2.6f;
    [Header("Telsizin cızırtısı")]
    [Range(0, 1)] public float cizirtiSeviyesi = 0.15f;
    public float cizirtiSuresi = 3f;
}
