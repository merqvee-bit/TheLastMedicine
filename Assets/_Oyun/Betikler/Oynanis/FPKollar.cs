using UnityEngine;

/// Birinci şahıs kolları (SAHNE.md: ST_Kollar_FP, "Tabanca_Yuvasi" boş objesiyle; yoksa geçici kutu kollar).
/// Yalnız birinci şahısta açıktır ve ayrı bir kamerada (üst katman) çizilir: duvarın içine girmez,
/// ama dünya ışığından etkilenir. Yürürken sallanır, ateşte geri teper, doldururken aşağı inip çıkar.
/// Eşya alma, itme ve şarjör değiştirme modelin klipleridir (Al, It, Sarjor; KlipOynatici). Klip yoksa ya da
/// FikirAyarlari'ndaki anahtarı kapalıysa kollar kıpırdamaz, şarjörde eskisi gibi aşağı inip çıkar.
public class FPKollar : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField] Tabanca tabanca;
    [SerializeField] KlipOynatici klip;
    [SerializeField, Tooltip("Tabancanın birinci şahısta oturduğu boş obje")] Transform tabancaYuvasi;

    [Header("Sallanma")]
    [SerializeField] float yurumeSallanmasi = 0.012f;
    [SerializeField] float kosmaSallanmasi = 0.03f;
    [SerializeField] float sallanmaSikligi = 1.9f;

    [Header("Şarjör değiştirme")]
    [SerializeField, Tooltip("Kollar ne kadar aşağı iner (m)")] float doldurmaInisi = 0.28f;
    [SerializeField] float doldurmaDonmesi = 35f;

    [Header("Görünürlük")]
    [SerializeField, Tooltip("Karanlıkta da seçilsin diye kol ve tabancaya eklenen en az parlaklık (0 = yalnız dünya ışığı)")]
    float enAzIsik = 0.1f;

    public Transform TabancaYuvasi => tabancaYuvasi;
    /// Ölürken kolların düşmesi (0-1, KotuSon verir)
    public float Dusus { get; set; }

    Vector3 temelKonum, geriTepme;
    Quaternion temelDonus;
    float faz, tepmeAcisi;
    bool malzemeHazir;
    Itme itme;

    /// O an oynayan hareket ("Al", "It", "Sarjor" ya da "")
    public string Hareket => klip != null ? klip.Ad : "";

    void Awake()
    {
        temelKonum = transform.localPosition;
        temelDonus = transform.localRotation;
        itme = oyuncu != null ? oyuncu.GetComponent<Itme>() : null;
    }

    /// Sol el öndeki eşyaya uzanır. Yalnız görüntüdür: oyuncu kilitlenmez, eşya hemen alınır.
    public void EsyaAl()
    {
        if (!FikirAyarlari.Aktif.kolHareketleri || klip == null || klip.Ad == "It" || (tabanca != null && tabanca.Dolduruyor)) return;
        klip.Oynat("Al");
    }

    /// İki kol öne iter.
    public void ItHareketi()
    {
        if (FikirAyarlari.Aktif.kolHareketleri && klip != null) klip.Oynat("It");
    }

    void OnEnable()
    {
        Tabanca.AtesEdildi += AtesEdildi;
        if (itme != null) itme.Kullanildi += ItHareketi;
        if (!malzemeHazir) EnAzIsikVer();
    }

    void OnDisable()
    {
        Tabanca.AtesEdildi -= AtesEdildi;
        if (itme != null) itme.Kullanildi -= ItHareketi;
    }

    void AtesEdildi(Vector3 yer, float menzil)
    {
        VurusAyarlari a = VurusAyarlari.Aktif;
        geriTepme = new Vector3(0, 0, -a.kolGeriKayma);
        tepmeAcisi = a.kolGeriDonme;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector3 hiz = oyuncu != null ? oyuncu.Hiz : Vector3.zero;
        float duzHiz = new Vector2(hiz.x, hiz.z).magnitude;
        bool kosuyor = oyuncu != null && oyuncu.Kosuyor;

        faz += duzHiz * sallanmaSikligi * dt;
        float genlik = duzHiz < 0.1f ? 0f : kosuyor ? kosmaSallanmasi : yurumeSallanmasi;
        Vector3 sallanma = new Vector3(Mathf.Sin(faz) * genlik, -Mathf.Abs(Mathf.Cos(faz)) * genlik, 0);

        // Şarjör değiştirme: yarıya kadar iner, sonra çıkar
        // (klip varsa kökü değil elleri oynatır; itme araya girerse kaldığı yerden sürer)
        bool dolduruyor = tabanca != null && tabanca.Dolduruyor;
        AnimationClip sarjor = FikirAyarlari.Aktif.sarjorHareketi && klip != null ? klip.Klip("Sarjor") : null;
        if (dolduruyor && sarjor != null && klip.Ad != "Sarjor" && klip.Ad != "It" && tabanca.DoldurmaOrani < 0.9f)
            klip.Oynat("Sarjor", tabanca.DoldurmaSuresi, bastan: tabanca.DoldurmaOrani * sarjor.length);
        float d = dolduruyor && sarjor == null ? Mathf.Sin(tabanca.DoldurmaOrani * Mathf.PI) : 0f;

        float donus = VurusAyarlari.Aktif.kolDonusHizi;
        geriTepme = Vector3.Lerp(geriTepme, Vector3.zero, donus * dt);
        tepmeAcisi = Mathf.Lerp(tepmeAcisi, 0, donus * dt);

        transform.localPosition = temelKonum + sallanma + geriTepme + Vector3.down * (doldurmaInisi * d + 0.3f * Dusus);
        transform.localRotation = temelDonus * Quaternion.Euler(-tepmeAcisi + doldurmaDonmesi * d + 50f * Dusus, 0, 0);
    }

    // Kol ve tabanca malzemelerinin kopyasına doku kadar hafif ışıma: zifiri karanlıkta kaybolmasın.
    public void EnAzIsikVer()
    {
        malzemeHazir = true;
        if (enAzIsik <= 0) return;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer) continue;
            Material[] m = r.materials; // kopyalar
            foreach (Material x in m)
            {
                if (!x.HasProperty("_EmissionColor")) continue;
                if (x.IsKeywordEnabled("_EMISSION")) continue; // zaten parlıyor
                if (x.HasProperty("_BaseMap")) x.SetTexture("_EmissionMap", x.GetTexture("_BaseMap"));
                Color taban = x.HasProperty("_BaseColor") ? x.GetColor("_BaseColor") : Color.white;
                x.SetColor("_EmissionColor", taban * enAzIsik);
                x.EnableKeyword("_EMISSION");
            }
            r.materials = m;
        }
    }
}
