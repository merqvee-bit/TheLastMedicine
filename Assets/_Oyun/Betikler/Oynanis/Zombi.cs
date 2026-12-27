using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// Zombi: NavMesh üzerinde dolaşır. Oyuncuyu görünce (mesafe, açı, görüş hattı), çok yakınına
/// gelince ya da silah sesini duyunca fark eder ve kovalar. Yaklaşınca kollarını kaldırır,
/// kısa bir hazırlıktan sonra vurur: oyuncu bu arada itebilir ya da kaçabilir.
/// İtilince geri savrulur ve sersemler. Parçalıdır (ZombiParca): vurulan parça kopabilir;
/// kafa koparsa ölür, kolsuz vuramaz (ısırır), bacaksız yavaşlar. Ölünce kalan parçalarına dağılır.
[RequireComponent(typeof(NavMeshAgent), typeof(Can))]
public class Zombi : MonoBehaviour
{
    public enum Hal { Dolasiyor, Arastiriyor, Kovaliyor, Hazirlaniyor, Toparlaniyor, Sersem, Olu, Yerde, Yakaliyor }

    [Header("Görme")]
    [SerializeField] float gorusMesafesi = 16f;
    [SerializeField, Range(10, 360)] float gorusAcisi = 120f;
    [SerializeField, Tooltip("Bu yakınlıkta arkasındaki oyuncuyu da fark eder (m)")] float sezmeMesafesi = 3f;
    [SerializeField, Tooltip("Oyuncuyu gözden kaçırınca kaç sn sonra son gördüğü yeri aramaya gider")] float unutmaSuresi = 6f;

    [SerializeField, Tooltip("Göz yüksekliği (m). \"Oynanışı Kur\" modelin kafasından okur.")] float gozYuksekligi = 1.6f;

    [Header("Hareket (m/sn)")]
    [SerializeField] float dolasmaHizi = 0.9f;
    [SerializeField] float kovalamaHizi = 3f;
    [SerializeField, Tooltip("Başladığı yerin çevresinde ne kadar uzağa dolaşır (m)")] float dolasmaYaricapi = 8f;

    [Header("Saldırı")]
    [SerializeField] float saldiriMesafesi = 1.5f;
    [SerializeField, Tooltip("Vurmadan önceki hazırlık: oyuncu iter ya da kaçar (sn)")] float hazirlikSuresi = 0.8f;
    [SerializeField] float hasar = 15f;
    [SerializeField, Tooltip("Vurduktan sonra yeniden kovalamadan önce (sn)")] float toparlanmaSuresi = 1f;

    [Header("Tip (fikir F1; normal zombide varsayılan)")]
    [SerializeField, Tooltip("Kafa dışındaki parçaların canının çarpanı")] float dayaniklilik = 1f;
    [SerializeField, Tooltip("Boşsa ortak zombi sesleri çalar")] SesGrubu ozelInleme = new SesGrubu(0.5f);
    [SerializeField] SesGrubu ozelFarkEtme = new SesGrubu(0.8f);
    [SerializeField] SesGrubu ozelSaldiri = new SesGrubu(0.9f);
    [SerializeField] SesGrubu ozelAzgin = new SesGrubu(0.9f);
    [SerializeField, Tooltip("Duvarın arkasından gelen boğuk halleri")] SesGrubu ozelInlemeDuvar = new SesGrubu(0.5f);
    [SerializeField] SesGrubu ozelFarkEtmeDuvar = new SesGrubu(0.8f);
    [SerializeField] SesGrubu ozelAzginDuvar = new SesGrubu(0.9f);
    [SerializeField, Tooltip("Özel saldırı sesinin içinde ısırmanın yeri (sn): ses vuruştan bu kadar önce başlar")] float isirmaAni;

    [Header("Yakalama (sayılar FikirAyarlari dosyasında)")]
    [SerializeField, Tooltip("Tipin adı; boş = normal. ZombiSiniri her tipten bir kısmını yakalayan seçer.")] string tip = "";
    [SerializeField, Tooltip("Boşsa Saldır klibi tekrarlanır")] AnimationClip yakalaKlibi;
    [SerializeField, Tooltip("Boşsa ortak ses çalar")] SesGrubu ozelYakala = new SesGrubu(0.9f);
    [SerializeField] SesGrubu ozelBogusma = new SesGrubu(0.8f);
    [SerializeField, HideInInspector] int kurulumSurumu;

    [Header("Gövde")]
    [SerializeField, Tooltip("Görünen gövdenin yuvası. Öğrencinin zombi modeli buraya takılır.")] Transform govde;
    [SerializeField, Tooltip("Öldükten kaç sn sonra sahneden kalkar")] float cesetSuresi = 12f;

    public enum Uyanma { Yakinlik, Kat1, Kat2, IlacAlininca }

    [Header("Uyanma (ZombiSiniri okur)")]
    [SerializeField, Tooltip("Yakınlık: oyuncu yaklaşınca. Kat1 / Kat2: oyuncu hastanenin o katına ilk çıktığında. İlaç: ilaç alınınca (dönüş yolu).")] Uyanma uyanma;

    [Header("Ses (zombinin ağzı; klipler SesAyarlari dosyasında)")]
    [SerializeField] AudioSource sesKaynagi;

    /// Herhangi bir zombi öldü (bitiş ekranındaki sayaç dinler).
    public static event System.Action Olduruldu;

    public Hal Durum { get; private set; }
    public Uyanma UyanmaKosulu => uyanma;
    public bool Olu => Durum == Hal.Olu;
    /// Saldırı hazırlığının geçen kısmı (0-1). Gövde kollarını buna göre kaldırır.
    public float Hazirlik => Durum == Hal.Hazirlaniyor ? 1f - Mathf.Clamp01((halBitis - Time.time) / buHazirlik) : 0f;
    public float Hiz => ajan.enabled ? ajan.velocity.magnitude : 0f;
    /// En az bir kolu (ön kol + el) duruyor mu; yoksa ısırır.
    public bool KolVar { get; private set; } = true;
    /// Bacak kaybına göre hız çarpanı (1 = sağlam).
    public float HizCarpani { get; private set; } = 1f;
    public ZombiParca[] Parcalar => parcalar;
    public float GozYuksekligi => gozYuksekligi;
    public float Dayaniklilik => dayaniklilik;
    public string Tip => tip;
    public AnimationClip YakalaKlibi => yakalaKlibi;
    public SesGrubu OzelBogusma => ozelBogusma;
    public int KurulumSurumu => kurulumSurumu;
    /// Bu zombinin vuruşu yakalamaya dönüşebilir (ZombiSiniri seçer).
    public bool Yakalayan { get; set; }
    /// Dayanıklı: gövdeye 6, kafaya 3 isabet; rengi kızıl (ZombiSiniri seçer).
    public bool Dayanikli { get; private set; }
    /// Vuruldu ama ölmedi: bir süre hızlı kovalar, çabuk vurur.
    public bool Azgin => Time.time < azginBitis;
    /// Başın ortası (yakalamada kamera buraya bakar); başı koptuysa göz yüksekliği.
    public Vector3 YuzNoktasi
    {
        get
        {
            foreach (ZombiParca p in parcalar)
                if (p.Ad == "Kafa" && !p.Koptu && kafaKutusu != null) return kafaKutusu.bounds.center;
            return transform.position + Vector3.up * gozYuksekligi;
        }
    }
    /// Oyuncuyu henüz fark etmedi.
    public bool Habersiz => Durum == Hal.Dolasiyor || Durum == Hal.Arastiriyor;

    NavMeshAgent ajan;
    Can can;
    Transform oyuncu;
    Can oyuncuCan;
    Oyuncu oyuncuHareket;
    AnimYuvasi anim;
    Vector3 baslangic, sonGorulen, itmeHizi, sendelemeHizi, sonVurusYonu = Vector3.forward;
    ZombiParca sonVurulan;
    float halBitis, sonGorulme, sonrakiBakis, sendelemeBitis, azginBitis, sonrakiBagirma, buHazirlik = 0.8f;
    Vector3? cagri;
    ZombiParca[] parcalar;
    Collider kafaKutusu;

    void Awake()
    {
        ajan = GetComponent<NavMeshAgent>();
        can = GetComponent<Can>();
        can.HasarAldi += HasarAldi;
        can.Oldu += Ol;
        baslangic = transform.position;
        anim = new AnimYuvasi(govde);
        parcalar = GetComponentsInChildren<ZombiParca>(true);
        foreach (ZombiParca p in parcalar) if (p.Ad == "Kafa") kafaKutusu = p.GetComponentInChildren<Collider>(true);
    }

    void OnEnable() => Tabanca.AtesEdildi += SesDuydu;
    void OnDisable()
    {
        Tabanca.AtesEdildi -= SesDuydu;
        KlibiDurdur();
    }

    void Start()
    {
        GameObject o = GameObject.FindWithTag("Player");
        if (o != null)
        {
            oyuncu = o.transform;
            oyuncuCan = o.GetComponent<Can>();
            oyuncuHareket = o.GetComponent<Oyuncu>();
        }
        // Ajan prefabda kapalı durur: sahne yüklenirken NavMesh henüz kayıtlı olmadığı için
        // "no valid NavMesh" uyarısı vermesin. Burada, NavMesh hazırken açılır.
        ajan.enabled = true;
        if (!ajan.isOnNavMesh && NavMesh.SamplePosition(transform.position, out NavMeshHit yer, 3f, NavMesh.AllAreas))
            ajan.Warp(yer.position);
        sonrakiInleme = Time.time + Random.Range(0f, Sesler.Ayar.inlemeAraligi.y); // hepsi aynı anda inlemesin
        if (cagri.HasValue) Arastir(cagri.Value);
        else Dolas();
    }

    void Update()
    {
        if (Olu || !OyunYoneticisi.OyunAkiyor) return;

        if ((Durum == Hal.Dolasiyor || Durum == Hal.Arastiriyor) && Time.time >= sonrakiInleme) Inle();

        if (Durum != Hal.Yakaliyor) KlibiDurdur();
        if (Durum != Hal.Sersem && Time.time >= sonrakiBakis)
        {
            sonrakiBakis = Time.time + 0.2f;
            if (OyuncuyuGoruyor())
            {
                sonGorulen = oyuncu.position;
                sonGorulme = Time.time;
                if (Durum == Hal.Dolasiyor || Durum == Hal.Arastiriyor) Kovala(true);
            }
            if (Durum == Hal.Kovaliyor) Git(oyuncu.position, KovalamaHizi);
        }

        // Vurulunca kısa sendeleme: mermi yönünde geri kayar
        if (Time.time < sendelemeBitis && Durum != Hal.Sersem && Durum != Hal.Yerde && Durum != Hal.Yakaliyor && ajan.isOnNavMesh)
            ajan.Move(sendelemeHizi * Time.deltaTime);

        switch (Durum)
        {
            case Hal.Dolasiyor:
                if (Vardi())
                {
                    if (halBitis == 0) halBitis = Time.time + Random.Range(1f, 3f);
                    else if (Time.time > halBitis) Dolas();
                }
                break;

            case Hal.Arastiriyor:
                if (Vardi())
                {
                    if (halBitis == 0) halBitis = Time.time + 2.5f; // etrafına bakınır
                    else if (Time.time > halBitis) Dolas();
                }
                break;

            case Hal.Kovaliyor:
                if (oyuncuCan == null || oyuncuCan.Olu) { Dolas(); break; }
                if (AyniKatta && DuzMesafe(oyuncu.position) <= Menzil)
                {
                    if (!Yakalama.Suruyor) Hazirlan();
                    else { Dur(); OyuncuyaDon(); } // oyuncuyu başka zombi tutuyor: sırasını bekler
                }
                else if (Time.time - sonGorulme > unutmaSuresi) Arastir(sonGorulen);
                break;

            case Hal.Hazirlaniyor:
                OyuncuyaDon();
                if (ozelSaldiri.Var && !saldiriSesi && halBitis - Time.time <= isirmaAni)
                {
                    saldiriSesi = true;
                    SesCal(ozelSaldiri);
                }
                if (Time.time >= halBitis) Vur();
                break;

            case Hal.Toparlaniyor:
                if (Time.time >= halBitis) Kovala(false);
                break;

            case Hal.Sersem:
                itmeHizi = Vector3.MoveTowards(itmeHizi, Vector3.zero, 25f * Time.deltaTime);
                if (ajan.isOnNavMesh) ajan.Move(itmeHizi * Time.deltaTime);
                if (Time.time >= halBitis)
                {
                    anim.Isaret("Sersem", false);
                    Kovala(false);
                }
                break;

            case Hal.Yerde:
                YerdeGuncelle();
                break;

            case Hal.Yakaliyor:
                YakalaGuncelle();
                break;
        }

        // Saldırı klibinin vuruşu 0,8 sn'lik hazırlığa göre ayarlı: başka süreli tipte klip o orana göre hızlanır.
        anim.Tempo(Durum == Hal.Hazirlaniyor ? 0.8f / buHazirlik : 1f);
        anim.Sayi("Hiz", Hiz);
        anim.Sayi("Hazirlik", Hazirlik);
    }

    // ---- Algı ----

    public bool OyuncuyuGoruyor()
    {
        if (oyuncu == null || oyuncuCan.Olu) return false;
        Vector3 goz = transform.position + Vector3.up * gozYuksekligi;
        // Fikir F2: eğik oyuncuyu henüz fark etmemiş zombi daha geç görür. Kovalayan zombiden eğilerek kurtulunmaz.
        bool egik = oyuncuHareket != null && oyuncuHareket.Egiliyor;
        bool gizli = egik && Habersiz;
        Vector3 hedef = oyuncu.position + Vector3.up * (egik ? 0.8f : 1.2f);
        Vector3 fark = hedef - goz;
        float mesafe = fark.magnitude;
        if (mesafe > gorusMesafesi * (gizli ? FikirAyarlari.Aktif.egikGorusCarpani : 1f)) return false;
        fark.y = 0;
        if (mesafe > (gizli ? FikirAyarlari.Aktif.egikSezme : sezmeMesafesi) && Vector3.Angle(transform.forward, fark) > gorusAcisi / 2) return false;
        return !Physics.Linecast(goz, hedef, Katman.GorusKesen, QueryTriggerInteraction.Ignore);
    }

    void SesDuydu(Vector3 yer, float menzil)
    {
        if (Olu || Durum == Hal.Sersem || !isActiveAndEnabled) return;
        // Ses katlar arasında zor geçer: 1 m yükseklik farkı 3 m sayılır.
        Vector3 fark = yer - transform.position;
        fark.y *= 3f;
        if (fark.magnitude > menzil) return;
        if (Durum == Hal.Dolasiyor || Durum == Hal.Arastiriyor) Arastir(yer);
    }

    void HasarAldi(float miktar, Vector3 yon)
    {
        if (Durum == Hal.Yakaliyor) Yakalama.Isabet(this);
        if (Olu || oyuncu == null) return;
        sonGorulen = oyuncu.position;
        sonGorulme = Time.time;
        if (Durum == Hal.Dolasiyor || Durum == Hal.Arastiriyor) Kovala(true);
    }

    // ---- Haller ----

    void Dolas()
    {
        Durum = Hal.Dolasiyor;
        halBitis = 0;
        // Rastgele nokta binanın içine düşebilir: üç deneme
        for (int i = 0; i < 3; i++)
        {
            Vector2 kayma = Random.insideUnitCircle * dolasmaYaricapi; // yalnız kendi katında
            Vector3 nokta = baslangic + new Vector3(kayma.x, 0, kayma.y);
            if (NavMesh.SamplePosition(nokta, out NavMeshHit yer, 3f, NavMesh.AllAreas) && (yer.position - transform.position).sqrMagnitude > 1f)
            {
                Git(yer.position, dolasmaHizi);
                return;
            }
        }
    }

    void Arastir(Vector3 yer)
    {
        Durum = Hal.Arastiriyor;
        halBitis = 0;
        Git(yer, kovalamaHizi * 0.8f);
    }

    void Kovala(bool yeniFarkEtti)
    {
        Durum = Hal.Kovaliyor;
        if (yeniFarkEtti) SesCal(ozelFarkEtme, Sesler.Ayar.zombiFarkEtme, ozelFarkEtmeDuvar, Sesler.Ayar.zombiFarkEtmeDuvar);
        if (oyuncu != null) Git(oyuncu.position, KovalamaHizi);
    }

    void Hazirlan()
    {
        Durum = Hal.Hazirlaniyor;
        buHazirlik = hazirlikSuresi * (Azgin ? FikirAyarlari.Aktif.azginHazirlik : 1f);
        halBitis = Time.time + buHazirlik;
        saldiriSesi = false;
        Dur();
        SesCal(Sesler.Ayar.zombiHazirlik);
        anim.Tetik("Saldir");
    }

    void Vur()
    {
        Vector3 fark = oyuncu.position - transform.position;
        fark.y = 0;
        // Oyuncu bu arada uzaklaştıysa ya da yana kaçtıysa ıska geçer. Oyuncuyu tutan zombi varken başkası vuramaz.
        bool degdi = AyniKatta && fark.magnitude <= Menzil + 0.5f && Vector3.Angle(transform.forward, fark) < 60f && !Yakalama.Suruyor;
        if (degdi && Yakalayan && KolVar && Yakalama.Dene(this)) return;
        if (!ozelSaldiri.Var) SesCal(Sesler.Ayar.zombiSaldiri);
        if (degdi)
            oyuncuCan.HasarAl(KolVar ? hasar : VurusAyarlari.Aktif.isirmaHasari, oyuncu.position + Vector3.up, fark.normalized);
        Durum = Hal.Toparlaniyor;
        halBitis = Time.time + toparlanmaSuresi;
    }

    /// İtme: zombiyi geri savurur ve sersemletir. itme: yön * mesafe
    public void Itil(Vector3 itme, float sure, float itmeHasari)
    {
        if (Olu) return;
        if (Durum == Hal.Yerde) { can.HasarAl(itmeHasari, transform.position, itme.normalized); return; }
        Durum = Hal.Sersem;
        halBitis = Time.time + sure;
        Dur();
        // Mesafeyi ~0,25 sn'de alacak hızla başlar, sürtünmeyle durur.
        itmeHizi = itme.normalized * Mathf.Sqrt(2f * 25f * itme.magnitude);
        anim.Isaret("Sersem", true);
        SesCal(Sesler.Ayar.zombiSersem);
        if (oyuncu != null)
        {
            sonGorulen = oyuncu.position;
            sonGorulme = Time.time;
        }
        can.HasarAl(itmeHasari, transform.position + Vector3.up, itme.normalized);
    }

    // ---- Yakalama (Yakalama.cs yürütür; burası yalnız zombinin duruşu, klibi ve ısırma sesi) ----

    const float YakalaBoyu = 32f / 24f;                                  // klip 1-33, 24 kare/sn
    static readonly float[] IsirmaAnlari = { 11f / 24f, 25f / 24f };     // kare 12 ve 26
    PlayableGraph klipGrafigi;
    AnimationClipPlayable klipOynatici;
    float yakalaZamani;
    Vector3 yakalaYonu;

    public void Yakala(float sesCarpani = 1f)
    {
        Durum = Hal.Yakaliyor;
        Dur();
        yakalaZamani = 0;
        yakalaYonu = transform.position - oyuncu.position;
        yakalaYonu.y = 0;
        yakalaYonu = yakalaYonu.sqrMagnitude > 0.01f ? yakalaYonu.normalized : oyuncu.forward;
        SesCal(ozelYakala.Var ? ozelYakala : Sesler.Ayar.zombiYakala, sesCarpani);
        Animator a = govde.GetComponentInChildren<Animator>();
        // Klip denetleyicinin dışında çalar: ortak denetleyiciye yeni hal eklemek gerekmez.
        if (yakalaKlibi != null && a != null) klipOynatici = AnimationPlayableUtilities.PlayClip(a, yakalaKlibi, out klipGrafigi);
        else anim.Tetik("Saldir");
    }

    void YakalaGuncelle()
    {
        // Oyuncunun önünde sabit uzaklıkta durur (NavMesh'in içinde kalır)
        Vector3 hedef = oyuncu.position + yakalaYonu * FikirAyarlari.Aktif.yakalamaUzakligi;
        hedef.y = transform.position.y;
        if (ajan.isOnNavMesh) ajan.Move(Vector3.MoveTowards(transform.position, hedef, 4f * Time.deltaTime) - transform.position);
        OyuncuyaDon();

        float once = yakalaZamani % YakalaBoyu;
        yakalaZamani += Time.deltaTime;
        float simdi = yakalaZamani % YakalaBoyu;
        if (klipGrafigi.IsValid()) klipOynatici.SetTime(simdi);
        else if (simdi < once) anim.Tetik("Saldir");
        foreach (float an in IsirmaAnlari)
            if (once < an && simdi >= an)
            {
                Sesler.Cal(Sesler.Ayar.zombiIsirma, YuzNoktasi, 12f);
                if (VurusEfektleri.Ornek != null) VurusEfektleri.Ornek.Sars(0.4f);
            }
    }

    /// Yakalama bitti: zombi geri savrulur ve sersemler (ölmüş ya da düşmüşse dokunulmaz).
    public void Birak(Vector3 itme)
    {
        KlibiDurdur();
        if (Durum == Hal.Yakaliyor) Itil(itme, 2f, 0f);
    }

    void KlibiDurdur()
    {
        if (klipGrafigi.IsValid()) klipGrafigi.Destroy();
    }

    // Üst ya da alt kattaki oyuncuya döşemenin içinden vurulmaz (merdivendeki 32 derecelik eğim serbest).
    bool AyniKatta => Mathf.Abs(oyuncu.position.y - transform.position.y) < 1.6f;

    float Menzil => KolVar ? saldiriMesafesi : VurusAyarlari.Aktif.isirmaMenzili;

    /// Bir parçaya mermi geldi (ZombiParca çağırır): toplam cana yazar, sendeletir, kopmanın sonucunu uygular.
    public void ParcaVuruldu(ZombiParca parca, float miktar, Vector3 nokta, Vector3 yon, bool koptu)
    {
        if (Olu) return;
        sonVurusYonu = yon;
        sonVurulan = parca;
        VurusAyarlari a = VurusAyarlari.Aktif;
        Vector3 duz = new Vector3(yon.x, 0, yon.z).normalized;
        sendelemeHizi = duz * (a.zombiGeriItme / Mathf.Max(0.05f, a.sendelemeSuresi));
        sendelemeBitis = Time.time + a.sendelemeSuresi;

        can.HasarAl(miktar, nokta, yon);
        if (Olu) return;
        if (koptu && parca.Ayar.olumcul) { can.HasarAl(can.Deger, nokta, yon); return; }
        if (koptu) UzuvlariSay();
        if (Durum == Hal.Yerde) return;
        // Dayanıklının kafasına gelen mermi öldürmez, sendeletir (oyuncuyu tutuyorsa bırakması Yakalama'nın işi).
        if (Dayanikli && parca.Ad == "Kafa" && Durum != Hal.Yakaliyor) Itil(duz * 0.3f, FikirAyarlari.Aktif.dayanikliSendeleme, 0f);
        Azginlas();
    }

    // Her isabet süreyi yeniden başlatır, hız üst üste binmez. Yalnız azgınlaşırken bağırır.
    void Azginlas()
    {
        FikirAyarlari f = FikirAyarlari.Aktif;
        if (!f.azginlasma) return;
        bool yeni = !Azgin;
        azginBitis = Time.time + f.azginSure;
        if (!yeni || Durum == Hal.Yakaliyor || Time.time < sonrakiBagirma) return;
        sonrakiBagirma = Time.time + 3f;
        SesCal(ozelAzgin, Sesler.Ayar.zombiAzgin, ozelAzginDuvar, Sesler.Ayar.zombiAzginDuvar);
    }

    /// Dayanıklı yapar (oyun başında ya da havuzdan gelirken, vurulmadan önce).
    public void DayanikliYap()
    {
        if (Dayanikli || Olu) return;
        Dayanikli = true;
        FikirAyarlari f = FikirAyarlari.Aktif;
        float yeni = Mathf.Max(can.Azami, f.dayanikliCan), oran = yeni / can.Azami;
        can.AzamiYap(yeni);
        GetComponent<ZombiKiyafet>().Boya(f.dayanikliRenk);
        foreach (ZombiParca p in parcalar) p.Dayaniklilastir(oran, f.dayanikliKafa);
    }

    /// Havuzdaki zombiyi oyuna koyar; verilen yere doğru yürür.
    public void Getir(Vector3 yer, Vector3 hedef)
    {
        transform.SetPositionAndRotation(yer, Quaternion.LookRotation(Vector3.ProjectOnPlane(hedef - yer, Vector3.up)));
        cagri = hedef;
        gameObject.SetActive(true);
    }

    float KovalamaHizi => kovalamaHizi * (Azgin ? FikirAyarlari.Aktif.azginHiz : 1f);

    void UzuvlariSay()
    {
        bool solKol = Saglam("Kol_Alt_L"), sagKol = Saglam("Kol_Alt_R");
        KolVar = solKol || sagKol;
        int bacak = (Saglam("Bacak_Ust_L") && Saglam("Bacak_Alt_L") ? 1 : 0) + (Saglam("Bacak_Ust_R") && Saglam("Bacak_Alt_R") ? 1 : 0);
        HizCarpani = bacak == 2 ? 1f : bacak == 1 ? VurusAyarlari.Aktif.bacaksizHiz : VurusAyarlari.Aktif.bacaksizHiz * 0.5f;
        if (ajan.isOnNavMesh && ajan.hasPath) ajan.speed = (Durum == Hal.Dolasiyor ? dolasmaHizi : KovalamaHizi) * HizCarpani;
    }

    bool Saglam(string ad)
    {
        foreach (ZombiParca p in parcalar) if (p.Ad == ad) return !p.Koptu;
        return true;
    }

    // ---- Yere düşüp kalkma (fikir F5) ----

    bool kalkti, saldiriSesi;

    int zar = -1; // kalkıp kalkmayacağı bir kez belirlenir

    // Kafası, gövdesi ya da bacağı kopan zombi kalkmaz; her zombi en çok bir kez kalkar.
    bool Kalkacak()
    {
        FikirAyarlari f = FikirAyarlari.Aktif;
        if (!f.kalkanZombi || kalkti || !isActiveAndEnabled || parcalar.Length == 0) return false;
        if (zar < 0) zar = Random.value < f.kalkmaSansi ? 1 : 0;
        if (zar == 0) return false;
        foreach (ZombiParca p in parcalar) if (p.Koptu && !p.Ad.StartsWith("Kol_")) return false;
        return true;
    }

    /// ZombiParca sorar: gövde ya da kalça dağılacağına zombi yere düşüp kalkacak mı? Evetse düşürür.
    public bool OlumYerineDus()
    {
        if (!Kalkacak()) return false;
        YereDus();
        return true;
    }

    // Yerdeyken vurulabilir: canı yeniden biterse bu kez gerçekten ölür (sayaç yalnız o zaman artar).
    void YereDus()
    {
        kalkti = true;
        can.Iyiles(can.Azami * FikirAyarlari.Aktif.kalkinceCan - can.Deger);
        Durum = Hal.Yerde;
        halBitis = Time.time + FikirAyarlari.Aktif.yerdeSuresi;
        Dur();
        anim.Isaret("Sersem", false);
        SesCal(Sesler.Ayar.zombiSersem);
    }

    void YerdeGuncelle()
    {
        const float dusme = 0.5f, kalkma = 1f;
        float kalan = halBitis - Time.time, gecen = FikirAyarlari.Aktif.yerdeSuresi - kalan;
        float k = Mathf.SmoothStep(0, 1, Mathf.Min(gecen / dusme, kalan / kalkma)); // 0 ayakta, 1 sırtüstü
        govde.localRotation = Quaternion.Euler(-85f * k, 0, 0);
        govde.localPosition = Vector3.up * (0.15f * k); // sırtı yere gömülmesin
        if (kalan > 0) return;
        sonGorulen = oyuncu.position;
        sonGorulme = Time.time;
        Kovala(true);
    }

    void Ol()
    {
        if (Kalkacak()) { YereDus(); return; }
        Durum = Hal.Olu;
        ajan.enabled = false;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        if (sesKaynagi != null) sesKaynagi.Stop();
        Sesler.Cal(Sesler.Ayar.zombiDagilma, transform.position + Vector3.up);
        anim.Isaret("Olu", true);
        Olduruldu?.Invoke();
        if (parcalar.Length > 0 && isActiveAndEnabled)
        {
            // Parçalı zombi: ceset kalmaz. Son vurulan parça kırıklarına ayrılır, kalan uzuvlar bütün düşer
            // (hepsi kırıklarına ayrılırsa iki üç ölümde kırık havuzu doluyordu).
            bool butun = VurusAyarlari.Aktif.olumdeButunUzuv;
            foreach (ZombiParca p in parcalar) if (!p.Koptu) p.Kop(p.transform.position, sonVurusYonu, false, butun && p != sonVurulan);
            if (VurusEfektleri.Ornek != null) VurusEfektleri.Ornek.Olum();
            gameObject.SetActive(false);
            return;
        }
        if (isActiveAndEnabled) StartCoroutine(Dus());
        else gameObject.SetActive(false); // uyurken ölen (görünmeyen) zombi doğrudan kalkar
    }

    IEnumerator Dus()
    {
        // Gerçek modelde Animator varsa düşmeyi animasyon yapar; geçici gövde kütük gibi devrilir.
        Quaternion bas = transform.rotation;
        Quaternion son = bas * Quaternion.Euler(-85f, 0, 0);
        for (float t = 0; t < 1; t += Time.deltaTime / 0.6f)
        {
            transform.rotation = Quaternion.Slerp(bas, son, t * t);
            yield return null;
        }
        transform.rotation = son;
        yield return new WaitForSeconds(cesetSuresi);
        gameObject.SetActive(false);
    }

    // ---- Yardımcılar ----

    void Git(Vector3 hedef, float hiz)
    {
        if (!ajan.isOnNavMesh) return;
        ajan.isStopped = false;
        ajan.speed = hiz * HizCarpani;
        ajan.SetDestination(hedef);
    }

    void Dur()
    {
        if (!ajan.isOnNavMesh) return;
        ajan.isStopped = true;
        ajan.ResetPath();
    }

    bool Vardi() => ajan.isOnNavMesh && !ajan.pathPending && ajan.remainingDistance < 0.6f;

    float DuzMesafe(Vector3 nokta)
    {
        Vector3 fark = nokta - transform.position;
        fark.y = 0;
        return fark.magnitude;
    }

    void OyuncuyaDon()
    {
        Vector3 fark = oyuncu.position - transform.position;
        fark.y = 0;
        if (fark.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(fark), 360f * Time.deltaTime);
    }

    // Boştayken arada bir inler; oyuncu uzaktaysa susar (kalabalıkta ses yığılmasın).
    float sonrakiInleme;
    void Inle()
    {
        SesAyarlari a = Sesler.Ayar;
        sonrakiInleme = Time.time + Random.Range(a.inlemeAraligi.x, a.inlemeAraligi.y);
        if (oyuncu == null) return;
        float menzil = a.inlemeMenzili;
        if (Ayrik(out bool baskaKat))
        {
            if (baskaKat) return;
            menzil = a.inlemeMenziliDuvar;
        }
        if ((oyuncu.position - transform.position).sqrMagnitude < menzil * menzil) SesCal(ozelInleme, a.zombiInleme, ozelInlemeDuvar, a.zombiInlemeDuvar);
    }

    // Oyuncuyla aralarında duvar ya da döşeme var mı (hastanenin katları, evlerin içi ve sokak ayrı bölümlerdir)
    bool Ayrik(out bool baskaKat)
    {
        baskaKat = false;
        if (oyuncu == null || !FikirAyarlari.Aktif.duvarSesi) return false;
        int o = Kat.Bolge(oyuncu.position), z = Kat.Bolge(transform.position);
        baskaKat = o != z && Kat.IkisiDeHastane(o, z);
        return o != z;
    }

    // Tipin kendi sesi varsa o, yoksa ortak ses; arada duvar varsa boğuk hali.
    void SesCal(SesGrubu ozel, SesGrubu ortak, SesGrubu ozelDuvar, SesGrubu ortakDuvar)
    {
        SesGrubu acik = ozel.Var ? ozel : ortak, boguk = ozelDuvar.Var ? ozelDuvar : ortakDuvar;
        SesCal(Ayrik(out _) && boguk.Var ? boguk : acik);
    }

    // Zombinin ağzından çalar; başka bölümdeki oyuncuya kısık ve yakından duyulur.
    void SesCal(SesGrubu grup, float carpan = 1f)
    {
        bool ayrik = Ayrik(out bool baskaKat);
        Vector2 kisma = baskaKat ? Sesler.Ayar.baskaKat : Sesler.Ayar.duvarArkasi;
        sesKaynagi.maxDistance = ayrik ? kisma.y : 25f;
        AudioSource s = Sesler.Cal(grup, sesKaynagi);
        if (s != null) s.volume *= carpan * (ayrik ? kisma.x : 1f);
    }
}
