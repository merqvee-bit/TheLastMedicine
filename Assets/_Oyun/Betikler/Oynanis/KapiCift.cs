using UnityEngine;

/// İki kanatlı hastane kapısı. Oyuncu ya da zombi üstüne yürüyünce İTİLEN yöne açılır (iki yöne de),
/// geçince yavaşça kapanır. Tuş istemez.
/// Kilitliyken (kilit bağlı ve kırılmamış) açılmaz ve oyuncuyu durdurur; kilit mermiyle ya da itmeyle kırılır (Kirilabilir, Tur.Kilit).
/// Kilitsiz kanat oyuncuyla çarpışmaz: kimse kapıya sıkışmaz. Kapı NavMesh'i kesmez; kesen yalnız kilidin engelidir.
/// Kök: açıklığın ortası, tabanda, yön +z. Kanatların pivotu menteşede.
public class KapiCift : MonoBehaviour
{
    [SerializeField, Tooltip("Yerel -x yanındaki menteşe")] Transform sol;
    [SerializeField, Tooltip("Yerel +x yanındaki menteşe")] Transform sag;
    [SerializeField, Tooltip("Boşsa kapı kilitsizdir")] Kirilabilir kilit;

    [SerializeField, Tooltip("Açıklığın yarısı (m); dar kapıda 0,8")] float yariGenislik = 1.2f;
    [SerializeField, Range(30, 95)] float enCokAci = 95f;
    [SerializeField, Tooltip("Bu yakınlıkta açılmaya başlar (m)")] float itmeMesafesi = 1.5f;
    [SerializeField, Tooltip("Bu yakınlıkta tam açıktır (m)")] float tamAcikMesafesi = 0.75f;
    [SerializeField, Tooltip("Açık kapı, geçen bu kadar uzaklaşınca kapanmaya başlar (m); üçüncü şahıs kamerası da geçsin diye uzun")] float birakmaMesafesi = 2.8f;
    [SerializeField] float acilmaHizi = 420f;
    [SerializeField] float kapanmaHizi = 60f;
    [SerializeField, Tooltip("Kilitliyken ipucu yazısı bu yakınlıkta çıkar (m)")] float ipucuMesafesi = 3f;

    /// Açıklık (derece). Artı: yerel +z'ye, eksi: -z'ye doğru açık.
    public float Aci { get; private set; }
    public bool Kilitli => kilit != null && !kilit.Kirildi;
    public Kirilabilir Kilit => kilit;

    Oyuncu oyuncu;
    Tabanca tabanca;
    Collider[] kanatlar;
    Quaternion solKapali, sagKapali;
    readonly Collider[] zombiParcalari = new Collider[64];
    float sonrakiBakis, zombiMesafesi, zombiYani;
    bool kanatlarSerbest;

    void Awake()
    {
        solKapali = sol.localRotation;
        sagKapali = sag.localRotation;
        kanatlar = new[] { sol.GetComponentInChildren<Collider>(), sag.GetComponentInChildren<Collider>() };
        zombiMesafesi = float.MaxValue;
        KanatlariAyarla(!Kilitli);
    }

    void Start()
    {
        oyuncu = FindAnyObjectByType<Oyuncu>();
        if (oyuncu != null) tabanca = oyuncu.GetComponent<Tabanca>();
    }

    void Update()
    {
        if (!OyunYoneticisi.OyunAkiyor || oyuncu == null) return;
        if (Kilitli)
        {
            Ipucu();
            return;
        }
        if (!kanatlarSerbest) KanatlariAyarla(true);

        float hedef = 0;
        Vector3 p = transform.InverseTransformPoint(oyuncu.transform.position);
        if (Onunde(p)) hedef = Iten(hedef, Mathf.Abs(p.z), p.z, Vector3.Dot(oyuncu.Hiz, transform.forward) * -Mathf.Sign(p.z));
        ZombiyeBak();
        if (zombiMesafesi < float.MaxValue) hedef = Iten(hedef, zombiMesafesi, zombiYani, 1f);

        bool aciliyor = Mathf.Abs(hedef) > Mathf.Abs(Aci);
        if (aciliyor && Mathf.Abs(Aci) < 1f) Sesler.Cal(Sesler.Ayar.kapiCift, transform.position + Vector3.up, 20f);
        Aci = Mathf.MoveTowards(Aci, hedef, (aciliyor ? acilmaHizi : kapanmaHizi) * Time.deltaTime);
        sol.localRotation = solKapali * Quaternion.Euler(0, -Aci, 0);
        sag.localRotation = sagKapali * Quaternion.Euler(0, Aci, 0);
    }

    bool Onunde(Vector3 yerel) => Mathf.Abs(yerel.y) < 1.2f && Mathf.Abs(yerel.x) < yariGenislik + 0.3f;

    // Bir itenin istediği açı: uzak = kapı düzlemine uzaklığı, yan = hangi yanda, yaklasma = kapıya doğru hızı (m/sn).
    float Iten(float hedef, float uzak, float yan, float yaklasma)
    {
        float aci = 0;
        bool acik = Mathf.Abs(Aci) > 5f;
        if (acik && uzak < birakmaMesafesi) aci = Mathf.Abs(Aci); // geçerken ve geçtikten hemen sonra açık kalır
        // Kapının önünden yanlamasına geçmek açmaz: üstüne yürümek ya da dibinde olmak gerekir.
        if (uzak < tamAcikMesafesi || (uzak < itmeMesafesi && yaklasma > 0.3f))
            aci = Mathf.Max(aci, enCokAci * Mathf.InverseLerp(itmeMesafesi, tamAcikMesafesi, uzak));
        if (aci <= Mathf.Abs(hedef)) return hedef;
        // İten -z yanındaysa kapı +z'ye açılır. Açılmış kapı yön değiştirmez: kapanana kadar aynı yana durur.
        float yon = Mathf.Abs(Aci) > 1f ? Mathf.Sign(Aci) : yan < 0 ? 1f : -1f;
        return aci * yon;
    }

    // Saniyede 10 kez: kapının dibindeki en yakın zombi
    void ZombiyeBak()
    {
        if (Time.time < sonrakiBakis) return;
        sonrakiBakis = Time.time + 0.1f;
        zombiMesafesi = float.MaxValue;
        float menzil = Mathf.Abs(Aci) > 5f ? 1.2f : 0.9f;
        int adet = Physics.OverlapBoxNonAlloc(transform.position + Vector3.up, new Vector3(yariGenislik, 0.9f, menzil), zombiParcalari,
            transform.rotation, 1 << Katman.Dusman, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < adet; i++)
        {
            Zombi z = zombiParcalari[i].GetComponentInParent<Zombi>();
            if (z == null || z.Olu) continue;
            float yerel = transform.InverseTransformPoint(z.transform.position).z;
            if (Mathf.Abs(yerel) >= zombiMesafesi) continue;
            zombiMesafesi = Mathf.Abs(yerel);
            zombiYani = yerel;
        }
    }

    void KanatlariAyarla(bool serbest)
    {
        kanatlarSerbest = serbest;
        foreach (Collider c in kanatlar)
            if (c != null) c.excludeLayers = serbest ? 1 << Katman.Oyuncu : 0;
    }

    void Ipucu()
    {
        Vector3 fark = transform.position - oyuncu.transform.position;
        if (Mathf.Abs(fark.y) > 1.2f) return;
        fark.y = 0;
        if (fark.magnitude > ipucuMesafesi || Vector3.Dot(oyuncu.transform.forward, fark.normalized) < 0.5f) return;
        bool mermiYok = tabanca != null && tabanca.Sarjordeki + tabanca.Yedek <= 0;
        Hud.YakinIpucu(mermiYok ? "Kilitli. Kilidi it: sağ tık / F" : "Kilitli. Kilidi vur.");
    }
}
