using UnityEngine;

/// Veronica'nın yürümesi, koşması, yerçekimi ve fare bakışı.
/// Sağa-sola bakış bütün gövdeyi döndürür, yukarı-aşağı bakış yalnız "Kafa"yı.
[RequireComponent(typeof(CharacterController))]
public class Oyuncu : MonoBehaviour
{
    [Header("Hareket (m/sn)")]
    [SerializeField] float yurumeHizi = 3.2f;
    [SerializeField] float kosmaHizi = 5.8f;
    [SerializeField, Tooltip("Hızlanma ve yavaşlama (m/sn²)")] float ivme = 25f;
    [SerializeField] float yercekimi = 20f;

    [Header("Nefes (koşu)")]
    [SerializeField, Tooltip("Dolu nefesle kaç sn koşulur")] float kosuSuresi = 6f;
    [SerializeField, Tooltip("Boş nefes kaç sn'de dolar")] float dinlenmeSuresi = 4f;
    [SerializeField, Range(0, 1), Tooltip("Nefes bitince bu orana dolana kadar koşulmaz")] float toparlanmaOrani = 0.3f;

    [Header("Bakış")]
    [SerializeField, Tooltip("Göz hizası. Yukarı-aşağı bakış burada döner.")] Transform kafa;
    [SerializeField, Tooltip("Derece / fare pikseli")] float fareHassasiyeti = 0.1f;
    [SerializeField, Range(30, 89)] float bakisSiniri = 80;

    [Header("Adım sesi (klipler SesAyarlari dosyasında)")]
    [SerializeField, Tooltip("Yürürken iki adım arası (sn); koşarken 1,6 kat sık")] float adimAraligi = 0.55f;

    CharacterController kontrol;
    Vector3 yatayHiz;
    float dikeyHiz, egim, adimSayaci;

    public Transform Kafa => kafa;
    public Vector3 Hiz => kontrol.velocity;
    public bool Kosuyor { get; private set; }
    /// Kalan nefes (0-1). Koşarken azalır, koşmayınca dolar.
    public float Nefes { get; private set; } = 1f;
    /// Nefesi bitti: toparlanana kadar koşamaz.
    public bool Bitkin { get; private set; }
    /// Eğiliyor (fikir F2): yavaş, alçak ve sessiz.
    public bool Egiliyor { get; private set; }
    /// Üstü kapalı yerde mi (ev, hastane): adım sesi buna göre seçilir.
    public bool Iceride => IcMekan(transform.position);

    float ayaktaBoy, ayaktaGoz;

    void Awake()
    {
        kontrol = GetComponent<CharacterController>();
        ayaktaBoy = kontrol.height;
        ayaktaGoz = kafa.localPosition.y;
    }

    void Update()
    {
        bool akiyor = OyunYoneticisi.OyunAkiyor && !Yakalama.Suruyor; // yakalanınca yürüyemez; bakışı Yakalama çevirir
        if (akiyor) Bak(Girdi.Bakis * fareHassasiyeti);

        Vector2 g = akiyor ? Vector2.ClampMagnitude(Girdi.Hareket, 1) : Vector2.zero;
        if (FikirAyarlari.Aktif.egilme) EgilmeGuncelle(akiyor, g);
        Kosuyor = Girdi.Kos && g.y > 0 && !Bitkin && !Egiliyor;
        Vector3 hedef = (transform.forward * g.y + transform.right * g.x) * (Kosuyor ? kosmaHizi : Egiliyor ? FikirAyarlari.Aktif.egikHiz : yurumeHizi);
        yatayHiz = Vector3.MoveTowards(yatayHiz, hedef, ivme * Time.deltaTime);

        // Yerdeyken hafifçe aşağı bastır ki kaldırım ve rampadan inerken kopmasın.
        dikeyHiz = kontrol.isGrounded ? -2f : dikeyHiz - yercekimi * Time.deltaTime;
        kontrol.Move((yatayHiz + Vector3.up * dikeyHiz) * Time.deltaTime);

        NefesGuncelle();
        AdimSesi();
    }

    bool ctrlEgdi;

    // Ctrl basılı tutuldukça eğer. C eğer ve doğrultur, koşmak da doğrultur. Üstünde yer yoksa eğik kalır.
    void EgilmeGuncelle(bool akiyor, Vector2 g)
    {
        if (akiyor)
        {
            bool ctrl = Girdi.EgilBasili;
            bool dogrul = Egiliyor && !ctrl && (ctrlEgdi || Girdi.Egil || (Girdi.Kos && g.y > 0 && !Bitkin));
            if (dogrul) Egiliyor = !UstuAcik();
            else if (ctrl || Girdi.Egil) Egiliyor = true;
            ctrlEgdi = ctrl || (ctrlEgdi && Egiliyor); // bırakıldığında üstü kapalıysa yer açılınca doğrulur
        }
        float boy = Mathf.MoveTowards(kontrol.height, Egiliyor ? FikirAyarlari.Aktif.egikBoy : ayaktaBoy, 3f * Time.deltaTime);
        if (Mathf.Approximately(boy, kontrol.height)) return;
        kontrol.height = boy;
        kontrol.center = new Vector3(0, boy / 2, 0);
        kafa.localPosition = new Vector3(0, ayaktaGoz - (ayaktaBoy - boy), 0);
    }

    bool UstuAcik()
    {
        float r = kontrol.radius * 0.9f;
        Vector3 alt = transform.position + Vector3.up * (kontrol.height - r);
        Vector3 ust = transform.position + Vector3.up * (ayaktaBoy - r);
        return !Physics.CheckCapsule(alt, ust, r, Katman.GorusKesen, QueryTriggerInteraction.Ignore);
    }

    // Duvara dayanıp koşma tuşuna basmak nefes harcamaz: gerçekten yol alıyor olmalı.
    void NefesGuncelle()
    {
        Vector3 h = kontrol.velocity;
        bool kosuyor = Kosuyor && new Vector2(h.x, h.z).magnitude > 0.5f;
        Nefes = Mathf.Clamp01(Nefes + (kosuyor ? -Time.deltaTime / kosuSuresi : Time.deltaTime / dinlenmeSuresi));
        if (Nefes <= 0f) Bitkin = true;
        else if (Bitkin && Nefes >= toparlanmaOrani) Bitkin = false;
    }

    /// Derece cinsinden: x sağa, y yukarı.
    public void Bak(Vector2 derece)
    {
        transform.Rotate(0, derece.x, 0);
        egim = Mathf.Clamp(egim - derece.y, -bakisSiniri, bakisSiniri);
        if (kafa != null) kafa.localRotation = Quaternion.Euler(egim, 0, 0);
    }

    /// Bakışı doğrudan ayarlar (giriş sinematiği, test). yon: kuzeyden derece, egim: aşağı bakış derecesi.
    public void BakisAyarla(float yon, float egimDerece)
    {
        transform.rotation = Quaternion.Euler(0, yon, 0);
        egim = Mathf.Clamp(egimDerece, -bakisSiniri, bakisSiniri);
        Bak(Vector2.zero);
    }

    /// Oyuncuyu bir yere taşır (başlangıç, test). yon: kuzeyden saat yönünde derece.
    public void Isinla(Vector3 konum, float yon)
    {
        kontrol.enabled = false;
        transform.SetPositionAndRotation(konum, Quaternion.Euler(0, yon, 0));
        kontrol.enabled = true;
        yatayHiz = Vector3.zero;
        egim = 0;
        Bak(Vector2.zero);
    }

    void AdimSesi()
    {
        if (!kontrol.isGrounded || yatayHiz.magnitude < 0.5f) return;
        adimSayaci -= Time.deltaTime * (Kosuyor ? 1.6f : Egiliyor ? 0.6f : 1f);
        if (adimSayaci > 0) return;
        adimSayaci = adimAraligi;
        SesAyarlari a = Sesler.Ayar;
        // Koşu ve iç mekan çeşitleri yoksa asfalt adımı çalar.
        SesGrubu grup = Kosuyor && a.adimKosu.Var ? a.adimKosu : Iceride && a.adimIc.Var ? a.adimIc : a.adimAsfalt;
        AudioSource adim = Sesler.Cal(grup);
        if (Egiliyor && adim != null) adim.volume *= 0.35f;
    }

    // Ev ve hastanenin içi: ortam sohbetinin dikdörtgenleri (x1, z1, x2, z2), yalnız okunur.
    static OrtamYonetici ortam;
    static bool IcMekan(Vector3 p)
    {
        if (ortam == null) ortam = FindAnyObjectByType<OrtamYonetici>();
        if (ortam != null) return ortam.IcMekanda(p); // girilen evler de
        foreach (Vector4 d in new[] { OrtamYonetici.EvIci, OrtamYonetici.HastaneIci })
            if (p.x >= d.x && p.x <= d.z && p.z >= d.y && p.z <= d.w) return true;
        return false;
    }
}
