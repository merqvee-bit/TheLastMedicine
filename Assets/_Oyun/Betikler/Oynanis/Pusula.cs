using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

/// Ekranın üstündeki ince pusula şeridi (dalga2_sozlesme.md, C): K, D, G, B ve hedef işareti; yol göstermez.
/// Hedef: ilaç alınmadan hastane kapısı (içerideyken ilacın kendisi), alınınca ev.
/// Hastanede (FikirAyarlari.hastaneYolu) hedef sıradaki adımdır: merdiven kapısı, ilaç, dönüşte merdiven ve çıkış. İşaret
/// duvarın arkasını değil, oraya yürünen yolun ilk dönemecini gösterir. Anahtar kapalıyken eskisi gibi ilacın kendisi.
/// Hedef görüşün dışındaysa işaret şeridin kenarında soluk durur. Hastanede ilaç üst kattaysa yanında yukarı ok çıkar.
public class Pusula : MonoBehaviour
{
    [SerializeField] RectTransform serit;
    [SerializeField, Tooltip("K, D, G, B (bu sırayla)")] Text[] yonler;
    [SerializeField] Image hedefIsareti;
    [SerializeField, Tooltip("Yakındaki, daha girilmemiş ev (dalga3_sozlesme.md, D)")] Image evSimgesi;
    [SerializeField] Text mesafeYazi;
    [SerializeField] Image yukariOk;
    [SerializeField, Tooltip("Şeridin gösterdiği açı (derece)")] float aciklik = 150f;

    [Header("Hedefler (\"Oynanışı Kur\" sahneden yazar)")]
    [SerializeField] Vector3 hastaneKapisi;
    [SerializeField] Vector3 evKapisi;
    [SerializeField] Vector3[] girilenEvler = new Vector3[0];

    [Header("Hastanenin merdiveni")]
    [SerializeField, Tooltip("Zemin, 1. kat varış, 1. kat çıkış, 2. kat (boşsa hastane yolu çalışmaz)")] Vector3[] merdivenKapilari = new Vector3[0];
    [SerializeField, Tooltip("Merdiven boşluğunun iki köşesi (dünya)")] Vector3 merdivenKose1, merdivenKose2;
    [SerializeField, Tooltip("Merdiven kapılarındaki ışıyan oklar")] GameObject oklar;

    /// Şu anki hedefin dünya konumu ve oyuncunun baktığı yöne göre açısı (artı: sağda).
    public Vector3 Hedef { get; private set; }
    public float HedefAcisi { get; private set; }
    public bool YukariGoster => yukariOk.enabled && yukariOk.transform.localScale.y > 0;
    public bool AsagiGoster => yukariOk.enabled && yukariOk.transform.localScale.y < 0;
    /// Ev simgesinin gösterdiği ev (girilenEvler sırası); yoksa -1.
    public int GosterilenEv { get; private set; } = -1;

    Oyuncu oyuncu;
    Ilac ilac;
    bool[] girildi;
    NavMeshPath yol;
    Vector3 yolYonu;
    float yolUzunlugu, sonYol = -9f;

    void Start()
    {
        serit.gameObject.SetActive(FikirAyarlari.Aktif.pusula);
        mesafeYazi.gameObject.SetActive(FikirAyarlari.Aktif.pusula);
        oyuncu = FindAnyObjectByType<Oyuncu>();
        ilac = FindAnyObjectByType<Ilac>();
        hedefIsareti.sprite = yukariOk.sprite = Simge((x, y) => Mathf.Abs(x - 7.5f) <= (16 - y) * 0.5f);
        // Çatı, gövde ve ortada kapı boşluğu
        evSimgesi.sprite = Simge((x, y) => y >= 8 ? Mathf.Abs(x - 7.5f) <= 16 - y : x >= 2 && x <= 13 && !(x >= 6 && x <= 9 && y < 5));
        if (oklar != null) oklar.SetActive(FikirAyarlari.Aktif.hastaneYolu);
        yol = new NavMeshPath();
        girildi = new bool[girilenEvler.Length];
    }

    void LateUpdate()
    {
        if (oyuncu == null || !serit.gameObject.activeSelf) return;
        Vector3 p = oyuncu.transform.position;
        float bakis = oyuncu.transform.eulerAngles.y;

        bool alindi = OyunYoneticisi.Ornek != null && OyunYoneticisi.Ornek.IlacAlindi;
        Vector4 h = OrtamYonetici.HastaneIci;
        bool hastanede = p.x >= h.x && p.x <= h.z && p.z >= h.y && p.z <= h.w;
        Hedef = alindi ? evKapisi : hastanede && ilac != null ? ilac.transform.position : hastaneKapisi;
        bool yolGoster = hastanede && (alindi || ilac != null) && merdivenKapilari.Length == 4 && FikirAyarlari.Aktif.hastaneYolu;
        if (yolGoster) Hedef = SiradakiAdim(p, alindi);

        for (int i = 0; i < yonler.Length; i++)
        {
            float a = Mathf.DeltaAngle(bakis, i * 90f);
            Yerlestir(yonler[i].rectTransform, a);
            Saydamlik(yonler[i], Mathf.InverseLerp(aciklik / 2f, aciklik / 2f - 15f, Mathf.Abs(a)));
        }

        Vector3 fark = Hedef - p;
        float mesafe = new Vector2(fark.x, fark.z).magnitude;
        if (yolGoster)
        {
            if (Time.time - sonYol > 0.25f) YoluBul(p);
            fark = yolYonu;
            mesafe = yolUzunlugu;
        }
        else sonYol = -9f;
        if (new Vector2(fark.x, fark.z).magnitude > 0.5f) HedefAcisi = Mathf.DeltaAngle(bakis, Mathf.Atan2(fark.x, fark.z) * Mathf.Rad2Deg);
        float sinir = aciklik / 2f - 5f;
        Yerlestir(hedefIsareti.rectTransform, Mathf.Clamp(HedefAcisi, -sinir, sinir));
        Saydamlik(hedefIsareti, Mathf.Abs(HedefAcisi) > sinir ? 0.45f : 1f);
        mesafeYazi.text = $"{Mathf.RoundToInt(mesafe)} m";
        float kalanBoy = alindi ? hastaneKapisi.y - p.y : ilac != null ? ilac.transform.position.y - p.y : 0f;
        bool asagi = yolGoster && alindi && kalanBoy < -2.2f;
        yukariOk.enabled = asagi || (hastanede && !alindi && kalanBoy > 2.2f);
        yukariOk.transform.localScale = new Vector3(1, asagi ? -1 : 1, 1);
        EvSimgesi(p, bakis, sinir);
    }

    // Bulunduğu kattan sıradaki kapı. Merdivenin içindeyken varılacak kapı.
    Vector3 SiradakiAdim(Vector3 p, bool alindi)
    {
        Vector3 zemin = merdivenKapilari[0], varis = merdivenKapilari[1], cikis = merdivenKapilari[2], ust = merdivenKapilari[3];
        bool merdivende = p.x > Mathf.Min(merdivenKose1.x, merdivenKose2.x) && p.x < Mathf.Max(merdivenKose1.x, merdivenKose2.x)
                       && p.z > Mathf.Min(merdivenKose1.z, merdivenKose2.z) && p.z < Mathf.Max(merdivenKose1.z, merdivenKose2.z);
        if (merdivende)
        {
            // 1. katın sahanlığı duvarla ikiye bölünür: hangi kapıya yakınsa o merdivendedir.
            float fark = p.y - varis.y;
            bool altKol = fark < -0.3f || (fark < 0.3f && (p - varis).sqrMagnitude < (p - cikis).sqrMagnitude);
            return altKol ? (alindi ? zemin : varis) : (alindi ? cikis : ust);
        }
        int kat = Kat.Bul(p);
        if (alindi) return kat == 2 ? ust : kat == 1 ? varis : hastaneKapisi;
        return kat == 0 ? zemin : kat == 1 ? cikis : ilac.transform.position;
    }

    // Yürünecek yolun oyuncudan en az 1,5 m ilerideki ilk noktası yönü verir; yol bulunmazsa kuş uçuşu.
    void YoluBul(Vector3 p)
    {
        sonYol = Time.time;
        yolYonu = Hedef - p;
        yolUzunlugu = new Vector2(yolYonu.x, yolYonu.z).magnitude;
        if (!NavMesh.SamplePosition(p, out NavMeshHit a, 1.5f, NavMesh.AllAreas) || !NavMesh.SamplePosition(Hedef, out NavMeshHit b, 2f, NavMesh.AllAreas)
            || !NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, yol) || yol.corners.Length < 2) return;
        Vector3[] k = yol.corners;
        yolUzunlugu = 0;
        for (int i = 1; i < k.Length; i++) yolUzunlugu += new Vector2(k[i].x - k[i - 1].x, k[i].z - k[i - 1].z).magnitude;
        foreach (Vector3 n in k)
        {
            Vector3 f = n - p;
            if (new Vector2(f.x, f.z).magnitude < 1.5f) continue;
            yolYonu = f;
            return;
        }
    }

    // En yakın girilmemiş ev yakındaysa şeritte küçük ev simgesi; içine girilince söner.
    void EvSimgesi(Vector3 p, float bakis, float sinir)
    {
        int bolge = Kat.Bolge(p);
        bool iceride = bolge > 10, hastanede = bolge >= 0 && bolge <= 2;
        GosterilenEv = -1;
        int enYakin = -1;
        float enAz = float.MaxValue;
        for (int i = 0; i < girilenEvler.Length; i++)
        {
            float uzak = new Vector2(girilenEvler[i].x - p.x, girilenEvler[i].z - p.z).magnitude;
            if (uzak >= enAz || (girildi[i] && !iceride)) continue;
            enAz = uzak;
            enYakin = i;
        }
        if (iceride && enYakin >= 0) girildi[enYakin] = true;
        else if (!hastanede && enAz <= FikirAyarlari.Aktif.evSimgesiMesafesi) GosterilenEv = enYakin;
        evSimgesi.enabled = GosterilenEv >= 0;
        if (GosterilenEv < 0) return;
        Vector3 fark = girilenEvler[GosterilenEv] - p;
        float a = Mathf.DeltaAngle(bakis, Mathf.Atan2(fark.x, fark.z) * Mathf.Rad2Deg);
        Yerlestir(evSimgesi.rectTransform, Mathf.Clamp(a, -sinir, sinir));
        Saydamlik(evSimgesi, Mathf.Abs(a) > sinir ? 0.45f : 1f);
        // Simge yön harfinin üstüne binmesin: altında kalan harf gizlenir.
        foreach (Text harf in yonler)
            if (Mathf.Abs(harf.rectTransform.anchoredPosition.x - evSimgesi.rectTransform.anchoredPosition.x) < 20f) Saydamlik(harf, 0f);
    }

    void Yerlestir(RectTransform t, float aci) => t.anchoredPosition = new Vector2(aci / aciklik * serit.rect.width, t.anchoredPosition.y);

    static void Saydamlik(Graphic g, float a)
    {
        Color c = g.color;
        c.a = a;
        g.color = c;
    }

    // 16x16 küçük simge (yazı tipindeki işaretler Web'de olmayabilir). y yukarı doğru artar.
    static Sprite Simge(System.Func<int, int, bool> dolu)
    {
        const int n = 16;
        var doku = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
            doku.SetPixel(x, y, dolu(x, y) ? Color.white : Color.clear);
        doku.Apply();
        return Sprite.Create(doku, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
