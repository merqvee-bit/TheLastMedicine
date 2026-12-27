using UnityEngine;
using UnityEngine.UI;

/// Ekran arayüzü: süre, can, mermi, görev, nişangah, vuruş işareti, itme beklemesi, etkileşim ipucu,
/// hasar katmanı ve bitiş ekranının sonuç yazıları. Değerleri her karede ilgili betiklerden okur.
/// Ana menü, duraklatma ve bitiş ekranlarını açıp kapatan ve satırlarını yöneten betik OyunMenusu'dur.
/// Tuval "Screen Space - Overlay": PS1 küçültmesinden sonra çizilir, tam çözünürlükte kalır.
public class Hud : MonoBehaviour
{
    [Header("Oyun sırasında")]
    [SerializeField] Text sureYazi;
    [SerializeField] Text canYazi;
    [SerializeField] RectTransform canDolum;
    [SerializeField] Text mermiYazi;
    [SerializeField, Tooltip("Görevin ilk satırı (şeritte)")] Text gorevYazi;
    [SerializeField, Tooltip("Görevin tarifi (şeridin altında)")] Text gorevTarif;
    [SerializeField, Tooltip("\"E BAS\" şeridi: etkileşim ipucunun solunda")] RectTransform eBas;
    [SerializeField] Text ipucuYazi;
    [SerializeField] Text bildirimYazi;
    [SerializeField, Tooltip("Telsiz cümlesinin yazısı (alt yazı)")] Text altYazi;
    [SerializeField] Text itmeYazi;
    [SerializeField] RectTransform itmeDolum;
    [SerializeField, Tooltip("Mermi zombiye değince nişangahta beliren çarpı")] GameObject vurusIsareti;
    [SerializeField] Image hasarKatmani;
    [SerializeField, Tooltip("Can barının altındaki ince nefes çubuğu")] RectTransform nefesDolum;
    [SerializeField] Image nefesZemin;
    [SerializeField, Tooltip("\"FENER [T]\": fener bulununca görünür")] Text fenerYazi;

    [SerializeField, Tooltip("Sağ üstte bulunulan kat; yalnız hastanede")] Text katYazi;

    [Header("Katmanlar")]
    [SerializeField] GameObject oyunKatmani;
    [SerializeField, Tooltip("Web'de fare kilidi yokken çıkan 'Bakmak için ekrana tıkla' yazısı")] GameObject kilitIpucu;
    [SerializeField, Tooltip("Yazı bu kadar sn görünür, sonra çekilir (kilidi hiç vermeyen tarayıcıda ekranda kalmasın)")] float kilitIpucuSuresi = 5f;
    [SerializeField] Text bitisBaslik;
    [SerializeField] Text bitisAciklama;
    [SerializeField] Text bitisDetay;

    [Header("Renkler")]
    [SerializeField] Color normalRenk = new Color(0.86f, 0.84f, 0.78f);
    [SerializeField] Color uyariRenk = new Color(0.9f, 0.18f, 0.12f);
    [SerializeField] Color kazanmaRenk = new Color(0.95f, 0.75f, 0.4f);

    static Hud ornek;
    OyunYoneticisi oyun;
    Can can;
    Tabanca tabanca;
    Itme itme;
    Etkilesimci etkilesimci;
    Oyuncu oyuncu;
    Fener fener;
    Image nefesResmi;
    string yakinIpucu = "", sonGorev;
    int yakinIpucuKaresi = -10;
    int sonKat = Kat.Disari;
    float katParlakligi;
    float hasarParlakligi, vurusBitis, bildirimBitis, kilitsizSure, altYaziBitis;

#if UNITY_WEBGL && !UNITY_EDITOR
    [System.Runtime.InteropServices.DllImport("__Internal")] static extern int FareKilitliMi(); // Web/FareKilidi.jslib
    static bool FareKilitli => FareKilitliMi() != 0;
#else
    static bool FareKilitli => Cursor.lockState == CursorLockMode.Locked;
#endif

    /// Ekranın ortasında kısa bir yazı gösterir ("+12 mermi" gibi).
    public static void Bildir(string yazi)
    {
        if (ornek == null || ornek.bildirimYazi == null) return;
        ornek.bildirimYazi.text = yazi;
        ornek.bildirimBitis = Time.unscaledTime + 2f;
    }

    /// Tuş istemeyen yakın ipucu ("Kilitli. Kilidi vur."). Göstermek isteyen her karede çağırır; çağrı kesilince yazı kalkar.
    public static void YakinIpucu(string yazi)
    {
        if (ornek == null) return;
        ornek.yakinIpucu = yazi;
        ornek.yakinIpucuKaresi = Time.frameCount;
    }

    /// Telsiz cümlesini ekranın altında "sure" saniye gösterir. Oyun zamanıyla sayar: duraklatmada bekler.
    public static void AltYazi(string yazi, float sure) => AltYazi(yazi, sure, ornek != null ? ornek.kazanmaRenk : Color.white);

    /// Veronica'nın sözü: telsizle aynı yerde, kendi renginde.
    public static void VeronicaYazisi(string yazi, float sure) => AltYazi("VERONICA:  " + yazi, sure, ornek != null ? ornek.normalRenk : Color.white);

    static void AltYazi(string yazi, float sure, Color renk)
    {
        if (ornek == null || ornek.altYazi == null) return;
        ornek.altYazi.text = yazi;
        ornek.altYazi.color = renk;
        ornek.altYaziBitis = Time.time + sure;
    }

    /// Şu an ekrandaki alt yazı (yoksa boş).
    public static string AltYaziMetni => ornek != null && ornek.altYazi != null ? ornek.altYazi.text : "";

    void Awake()
    {
        ornek = this;
        if (hasarKatmani != null) hasarKatmani.sprite = KenarKarartmasi();
    }

    void OnEnable() => Mermi.Vurdu += Vurdu;
    void OnDisable() => Mermi.Vurdu -= Vurdu;

    void Start()
    {
        oyun = OyunYoneticisi.Ornek;
        GameObject o = GameObject.FindWithTag("Player");
        if (o != null)
        {
            can = o.GetComponent<Can>();
            tabanca = o.GetComponentInChildren<Tabanca>();
            itme = o.GetComponentInChildren<Itme>();
            etkilesimci = o.GetComponentInChildren<Etkilesimci>();
            oyuncu = o.GetComponent<Oyuncu>();
            fener = o.GetComponent<Fener>();
            if (can != null) can.HasarAldi += (miktar, yon) => hasarParlakligi = Mathf.Min(1f, hasarParlakligi + 0.4f + miktar / 40f);
        }
        if (bildirimYazi != null) bildirimYazi.text = "";
        if (altYazi != null) altYazi.text = "";
        if (nefesDolum != null) nefesResmi = nefesDolum.GetComponent<Image>();
    }

    void Update()
    {
        OyunYoneticisi.Hal durum = oyun != null ? oyun.Durum : OyunYoneticisi.Hal.Oynaniyor;
        bool bitti = durum == OyunYoneticisi.Hal.Kazanildi || durum == OyunYoneticisi.Hal.Kaybedildi;
        Goster(oyunKatmani, durum == OyunYoneticisi.Hal.Oynaniyor || (durum == OyunYoneticisi.Hal.Duraklatildi && !oyun.AcilistaDurdu));
        // Tarayıcı fare kilidini her zaman vermez (ör. Esc'den hemen sonra): oyuncuya ne yapacağını söyle.
        bool kilitsiz = Application.platform == RuntimePlatform.WebGLPlayer && durum == OyunYoneticisi.Hal.Oynaniyor && !FareKilitli;
        kilitsizSure = kilitsiz ? kilitsizSure + Time.unscaledDeltaTime : 0f;
        Goster(kilitIpucu, kilitsiz && kilitsizSure < kilitIpucuSuresi);

        if (oyun != null) SureVeGorev();
        if (can != null) CanGoster();
        if (tabanca != null) MermiGoster();
        if (itme != null) ItmeGoster();
        if (oyuncu != null && nefesResmi != null) NefesGoster();
        if (fenerYazi != null) FenerGoster();
        if (katYazi != null && oyuncu != null) KatGoster();
        if (bitti) BitisGoster(durum == OyunYoneticisi.Hal.Kazanildi);

        if (ipucuYazi != null) IpucuGoster();
        Goster(vurusIsareti, Time.unscaledTime < vurusBitis);
        if (bildirimYazi != null && Time.unscaledTime > bildirimBitis) bildirimYazi.text = "";
        if (altYazi != null && (Time.time > altYaziBitis || durum == OyunYoneticisi.Hal.Final || durum == OyunYoneticisi.Hal.KotuSon)) altYazi.text = "";
    }

    void SureVeGorev()
    {
        float kalan = Mathf.Max(0, oyun.KalanSure);
        int dk = Mathf.FloorToInt(kalan / 60f), sn = Mathf.FloorToInt(kalan % 60f);
        sureYazi.text = $"{dk:00}:{sn:00}";
        bool son = kalan <= oyun.SonDakika;
        sureYazi.color = son ? uyariRenk : normalRenk;
        // Son dakikada her saniye büyüyüp küçülür.
        float vurus = son ? 1f + 0.18f * Mathf.Pow(1f - kalan % 1f, 4f) : 1f;
        sureYazi.rectTransform.localScale = Vector3.one * vurus;
        if (sonGorev == oyun.Gorev) return;
        sonGorev = oyun.Gorev;
        int satir = sonGorev.IndexOf('\n');
        gorevYazi.text = satir < 0 ? sonGorev : sonGorev.Substring(0, satir);
        gorevTarif.text = satir < 0 ? "" : sonGorev.Substring(satir + 1);
    }

    // "E BAS" şeridi ve yanında ne yapılacağı, ikisi birlikte ekranı ortalar.
    void IpucuGoster()
    {
        bool etkilesim = etkilesimci != null && etkilesimci.Hedef != null;
        ipucuYazi.text = etkilesim ? etkilesimci.Hedef.Ipucu : Time.frameCount - yakinIpucuKaresi <= 1 ? yakinIpucu : "";
        Goster(eBas.gameObject, etkilesim);
        float serit = etkilesim ? eBas.sizeDelta.x + 10f : 0f;
        ipucuYazi.rectTransform.anchoredPosition = new Vector2(serit / 2, ipucuYazi.rectTransform.anchoredPosition.y);
        if (etkilesim) eBas.anchoredPosition = new Vector2(-(serit + ipucuYazi.preferredWidth) / 2, eBas.anchoredPosition.y);
    }

    void CanGoster()
    {
        float oran = can.Deger / can.Azami;
        canYazi.text = Mathf.CeilToInt(can.Deger).ToString();
        canDolum.localScale = new Vector3(oran, 1, 1);
        canYazi.color = oran <= 0.3f ? uyariRenk : normalRenk;

        // Vuruşta kırmızı kenar parlar; can azken yavaşça nabız gibi atar.
        hasarParlakligi = Mathf.MoveTowards(hasarParlakligi, 0, 1.5f * Time.deltaTime);
        bool kotuSon = oyun != null && oyun.Durum == OyunYoneticisi.Hal.KotuSon; // düşerken yalnız son vuruşun kırmızısı söner
        float nabiz = oran <= 0.3f && !kotuSon ? (0.25f + 0.15f * Mathf.Sin(Time.unscaledTime * 5f)) * (1f - oran / 0.3f + 0.3f) : 0f;
        Color c = hasarKatmani.color;
        c.a = oyun != null && oyun.Durum == OyunYoneticisi.Hal.Final ? 0f : Mathf.Clamp01(Mathf.Max(hasarParlakligi * 0.7f, nabiz));
        hasarKatmani.color = c;
    }

    void MermiGoster()
    {
        mermiYazi.text = tabanca.Dolduruyor
            ? "DOLDURULUYOR..."
            : $"{tabanca.Sarjordeki} / {tabanca.Yedek}" + (tabanca.Sarjordeki == 0 ? (tabanca.Yedek > 0 ? "\n[R] Doldur" : "\nMermi yok") : "");
        mermiYazi.color = tabanca.Sarjordeki == 0 && !tabanca.Dolduruyor ? uyariRenk : normalRenk;
    }

    void ItmeGoster()
    {
        itmeDolum.localScale = new Vector3(itme.Dolum, 1, 1);
        itmeYazi.text = itme.Hazir ? "İT  [Sağ tık / F]" : "İT";
        itmeYazi.color = itme.Hazir ? normalRenk : normalRenk * 0.6f;
    }

    // Doluyken soluk; koşarken belirir; nefes bitince toparlanana kadar kırmızı.
    void NefesGoster()
    {
        nefesDolum.localScale = new Vector3(oyuncu.Nefes, 1, 1);
        bool dolu = oyuncu.Nefes >= 0.999f;
        Color c = oyuncu.Bitkin ? uyariRenk : normalRenk;
        c.a = dolu ? 0.25f : 0.9f;
        nefesResmi.color = c;
        if (nefesZemin != null) nefesZemin.color = new Color(0, 0, 0, dolu ? 0.2f : 0.55f);
    }

    void FenerGoster()
    {
        bool var = fener != null && fener.Var;
        Goster(fenerYazi.gameObject, var);
        if (var) fenerYazi.color = fener.Acik ? kazanmaRenk : normalRenk * 0.6f;
    }

    // Kat değişince 1,5 sn sıcak renkle parlar.
    void KatGoster()
    {
        int kat = FikirAyarlari.Aktif.katGostergesi ? Kat.Bul(oyuncu.transform.position) : Kat.Disari;
        Goster(katYazi.gameObject, kat != Kat.Disari);
        if (kat != sonKat)
        {
            sonKat = kat;
            katParlakligi = 1f;
            katYazi.text = kat == 0 ? "ZEMİN KAT" : kat + ". KAT";
        }
        katParlakligi = Mathf.MoveTowards(katParlakligi, 0, Time.deltaTime / 1.5f);
        katYazi.color = Color.Lerp(normalRenk, kazanmaRenk, katParlakligi);
        katYazi.rectTransform.localScale = Vector3.one * (1f + 0.15f * katParlakligi * katParlakligi);
    }

    void BitisGoster(bool kazandi)
    {
        bitisBaslik.text = kazandi ? "EVE DÖNDÜN" : "OLMADI...";
        bitisBaslik.color = kazandi ? kazanmaRenk : uyariRenk;
        bitisAciklama.text = oyun.BitisNedeni;
        float kalan = Mathf.Max(0, oyun.KalanSure);
        bitisDetay.text = $"Kalan süre {Mathf.FloorToInt(kalan / 60):00}:{Mathf.FloorToInt(kalan % 60):00}     Düşen zombi {oyun.OldurulenZombi}";
    }

    void Vurdu(bool oldu) => vurusBitis = Time.unscaledTime + (oldu ? 0.35f : 0.12f);

    static void Goster(GameObject katman, bool goster)
    {
        if (katman != null && katman.activeSelf != goster) katman.SetActive(goster);
    }

    // Ortası saydam, kenarları koyu bir doku: hasar katmanı ekranı kapatmaz, kenarları kızarır.
    static Sprite KenarKarartmasi()
    {
        const int boyut = 64;
        Texture2D doku = new Texture2D(boyut, boyut, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < boyut; y++)
        for (int x = 0; x < boyut; x++)
        {
            Vector2 p = new Vector2(x + 0.5f, y + 0.5f) / boyut * 2f - Vector2.one;
            float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.6f, 1.35f, p.magnitude));
            doku.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        doku.Apply();
        return Sprite.Create(doku, new Rect(0, 0, boyut, boyut), new Vector2(0.5f, 0.5f));
    }
}
