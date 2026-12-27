using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Birinci ve üçüncü şahıs görünüm. V ile değişir, oyun hep birinci şahısta başlar.
/// Ayrı kamera kurmaz: sahnedeki Main Camera'yı (PS1 çözünürlüğü ve renk ayarıyla) sürer.
/// Üçüncü şahısta kamera sağ omzun arkasındadır; duvara gelince öne kayar, duvarın içine girmez.
public class OyuncuKamera : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField, Tooltip("Boşsa sahnedeki MainCamera kullanılır")] Camera kamera;
    [SerializeField, Tooltip("Görünen gövdenin yuvası. Öğrencinin Veronica modeli buraya takılır.")] Transform govde;
    [SerializeField, Tooltip("Üçüncü şahısta tabancayı tutan nokta (Kafa'nın çocuğu)")] Transform silahYeri;
    [SerializeField, Tooltip("Tabanca modelinin kökü: birinci şahısta kolların yuvasına, üçüncüde silahYeri'ne geçer")] Transform tabancaKoku;
    [SerializeField, Tooltip("Birinci şahıs kolları (Kafa'nın çocuğu)")] FPKollar fpKollar;
    [SerializeField, Range(40, 100)] float gorusAcisi = 70;

    [Header("Birinci şahıs")]
    [SerializeField, Tooltip("Kolları çizen üst kameranın görüş açısı")] float fpGorusAcisi = 60f;

    [Header("Üçüncü şahıs")]
    [SerializeField] float tpUzaklik = 2.2f;
    [SerializeField, Tooltip("Kafaya göre omuz noktası (sağa, yukarı)")] Vector3 tpOmuz = new Vector3(0.4f, 0.1f, 0);
    [SerializeField, Tooltip("Geçici gövdede sağ elin yeri")] Vector3 tpSilahKonumu = new Vector3(0.23f, -0.06f, 0.62f);
    [SerializeField, Tooltip("Duvara bu kadar yaklaşınca durur (m)")] float carpismaYaricapi = 0.2f;
    [SerializeField, Tooltip("Kamera gövdeye bundan yakınsa gövde gizlenir (m)")] float govdeGizlemeMesafesi = 0.6f;

    public bool BirinciSahis { get; private set; } = true;
    public Camera Kamera => kamera;
    /// Kolları çizen üst kamera (birinci şahısta açık).
    public Camera FPKamera => fpKamera;
    public FPKollar Kollar => fpKollar;

    /// Açıkken kamerayı başka bir betik (ana menü kamerası) sürer: bu betik kameraya dokunmaz, kollar gizlenir.
    public bool DisKontrol
    {
        get => disKontrol;
        set
        {
            if (disKontrol == value) return;
            disKontrol = value;
            Gorunum(BirinciSahis);
        }
    }
    bool disKontrol;

    /// Bitiş sahneleri: kamerayı bırakır; kollar, gövde ve fener kapanır. (Üçüncü şahısta oynayan da buradan geçer.)
    public void SahneyeVer()
    {
        DisKontrol = true;
        if (!BirinciSahis) Gorunum(true);
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        foreach (Light l in GetComponentsInChildren<Light>(true)) l.enabled = false;
    }

    Renderer[] govdeCizicileri = new Renderer[0];
    float uzaklik, sarsinti, tepme;
    Camera fpKamera;

    void Awake()
    {
        if (kamera == null) kamera = Camera.main;
        if (kamera == null)
        {
            kamera = new GameObject("Kamera", typeof(Camera), typeof(AudioListener)).GetComponent<Camera>();
            kamera.tag = "MainCamera";
        }
        kamera.nearClipPlane = 0.05f;
        kamera.fieldOfView = gorusAcisi;
        FPKameraKur();
        GovdeyiYenile();
    }

    void Start() => Gorunum(true);

    /// Gövdeye yeni model takılınca çağır.
    public void GovdeyiYenile()
    {
        if (govde != null) govdeCizicileri = govde.GetComponentsInChildren<Renderer>(true);
    }

    void Update()
    {
        if (OyunYoneticisi.OyunAkiyor && !Yakalama.Suruyor && Girdi.KameraDegistir) Gorunum(!BirinciSahis);
    }

    public void Gorunum(bool birinciSahis)
    {
        BirinciSahis = birinciSahis;
        uzaklik = 0.3f; // üçüncü şahsa geçerken kamera omuzdan geriye kayar
        if (silahYeri != null) silahYeri.localPosition = tpSilahKonumu;
        // Tabanca birinci şahısta kolların elinde (üst katman), üçüncü şahısta gövdenin elinde (dünya)
        Transform yuva = birinciSahis && fpKollar != null && fpKollar.TabancaYuvasi != null ? fpKollar.TabancaYuvasi : silahYeri;
        if (tabancaKoku != null && yuva != null)
        {
            tabancaKoku.SetParent(yuva, false);
            tabancaKoku.localPosition = Vector3.zero;
            tabancaKoku.localRotation = Quaternion.identity;
            KatmanVer(tabancaKoku, birinciSahis && fpKollar != null ? Katman.FP : Katman.Oyuncu);
        }
        if (fpKollar != null) fpKollar.gameObject.SetActive(birinciSahis && !disKontrol);
        if (fpKamera != null) fpKamera.enabled = birinciSahis && !disKontrol;
        GovdeGorunur(!birinciSahis);
        LateUpdate();
    }

    /// Hasar, itme ve ateşte kısa titreme. guc: 0-1. (Ayardaki aç/kapa VurusEfektleri.Sars'tadır.)
    public void Sars(float guc) => sarsinti = Mathf.Max(sarsinti, guc);

    /// Ateşte kameranın yukarı kalkışı; yumuşakça yerine döner.
    public void GeriTep(float derece) => tepme = Mathf.Min(tepme + derece, 8f);

    // Kollar ayrı bir üst kamerada çizilir: dünyadaki duvarlar onları kesmez.
    void FPKameraKur()
    {
        if (fpKollar == null) return;
        fpKamera = new GameObject("FP_Kamera").AddComponent<Camera>();
        fpKamera.transform.SetParent(kamera.transform, false);
        fpKamera.cullingMask = 1 << Katman.FP;
        fpKamera.clearFlags = CameraClearFlags.Depth;
        fpKamera.nearClipPlane = 0.01f;
        fpKamera.farClipPlane = 5f;
        fpKamera.fieldOfView = fpGorusAcisi;
        UniversalAdditionalCameraData ust = fpKamera.GetUniversalAdditionalCameraData();
        ust.renderType = CameraRenderType.Overlay;
        ust.renderShadows = false;
        ust.renderPostProcessing = true; // renk işleme (ton, sis rengi) kollara da uygulansın: yığının sonunda bir kez yapılır
        kamera.GetUniversalAdditionalCameraData().cameraStack.Add(fpKamera);
        kamera.cullingMask &= ~(1 << Katman.FP);
    }

    static void KatmanVer(Transform t, int katman)
    {
        foreach (Transform c in t.GetComponentsInChildren<Transform>(true)) c.gameObject.layer = katman;
    }

    void LateUpdate()
    {
        if (disKontrol) return;
        Transform kafa = oyuncu.Kafa;
        Vector3 konum = kafa.position;

        if (!BirinciSahis)
        {
            // Önce kafadan omuza, sonra omuzdan geriye: ikisinde de duvara gelince dur.
            Vector3 omuz = Engelle(kafa.position, kafa.TransformPoint(tpOmuz));
            float hedef = tpUzaklik;
            if (Physics.SphereCast(omuz, carpismaYaricapi, -kafa.forward, out RaycastHit carpma, tpUzaklik, Katman.GorusKesen, QueryTriggerInteraction.Ignore))
                hedef = carpma.distance;
            // Duvara yaklaşırken hemen, uzaklaşırken yavaşça.
            uzaklik = hedef < uzaklik ? hedef : Mathf.MoveTowards(uzaklik, hedef, 4f * Time.unscaledDeltaTime);
            konum = omuz - kafa.forward * uzaklik;
            GovdeGorunur(Vector3.Distance(konum, kafa.position) > govdeGizlemeMesafesi);
        }

        Quaternion donus = kafa.rotation;
        if (tepme > 0)
        {
            donus *= Quaternion.Euler(-tepme, 0, 0);
            tepme = Mathf.MoveTowards(tepme, 0, VurusAyarlari.Aktif.kameraDonusHizi * Time.deltaTime);
        }
        if (sarsinti > 0)
        {
            donus *= Quaternion.Euler(Random.insideUnitSphere * sarsinti * 2.5f);
            sarsinti = Mathf.Max(0, sarsinti - 3f * Time.deltaTime);
        }
        kamera.transform.SetPositionAndRotation(konum, donus);
    }

    Vector3 Engelle(Vector3 bas, Vector3 son)
    {
        Vector3 yon = son - bas;
        if (Physics.SphereCast(bas, carpismaYaricapi, yon.normalized, out RaycastHit carpma, yon.magnitude, Katman.GorusKesen, QueryTriggerInteraction.Ignore))
            return bas + yon.normalized * carpma.distance;
        return son;
    }

    // Birinci şahısta gövde görünmez ama gölgesi kalır.
    void GovdeGorunur(bool gorunur)
    {
        foreach (Renderer r in govdeCizicileri)
            if (r != null) r.shadowCastingMode = gorunur ? ShadowCastingMode.On : ShadowCastingMode.ShadowsOnly;
    }
}
