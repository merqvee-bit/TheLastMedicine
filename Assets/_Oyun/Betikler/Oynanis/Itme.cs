using UnityEngine;

/// Savunma: sağ tık ya da F. Öndeki yakın zombileri geri iter ve kısa süre sersemletir.
/// Aynı anda önündeki en yakın kilidi, barikatı ya da sandığı da zorlar: üç itme kırar (mermisi biten oyuncu takılmaz).
/// Kullanınca bekleme süresi başlar; HUD'daki halka dolunca yeniden kullanılır.
public class Itme : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField] OyuncuKamera kameraKontrol;

    [SerializeField, Tooltip("Ne kadar yakındaki zombiler itilir, kilit ve barikat zorlanır (m)")] float menzil = 2.6f;
    [SerializeField, Range(10, 180), Tooltip("Önde ne kadar geniş bir açı (derece)")] float aci = 140f;
    [SerializeField, Tooltip("Zombinin geri gittiği mesafe (m)")] float itmeMesafesi = 3f;
    [SerializeField] float sersemSuresi = 2f;
    [SerializeField] float hasar = 5f;
    [SerializeField] float bekleme = 4f;

    Tabanca tabanca;
    float hazirZamani;
    readonly Collider[] bulunanlar = new Collider[64]; // parçalı zombide zombi başına 11 çarpışma

    /// İtme yapıldı (gövde animasyonu dinler).
    public event System.Action Kullanildi;

    public bool Hazir => Time.time >= hazirZamani;
    /// Bekleme ne kadar doldu (0-1, 1 = hazır)
    public float Dolum => bekleme <= 0 ? 1 : 1f - Mathf.Clamp01((hazirZamani - Time.time) / bekleme);

    void Awake() => tabanca = GetComponent<Tabanca>();

    void Update()
    {
        if (!OyunYoneticisi.OyunAkiyor || Yakalama.Suruyor || Yakalama.YeniBitti) return; // yakalanınca itme tuşunu Yakalama sayar
        if (Girdi.It) It();
        // Mermisi biten oyuncu barikatın önünde ne yapacağını bilsin (kilidin ipucunu KapiCift yazar).
        if (tabanca == null || tabanca.Sarjordeki + tabanca.Yedek > 0) return;
        Kirilabilir k = OndekiKirilabilir(out _);
        if (k != null && k.Turu == Kirilabilir.Tur.Barikat) Hud.YakinIpucu("Barikatı it: sağ tık / F");
    }

    // Önündeki en yakın kırılabilir nesne (duvar arkasındaki sayılmaz)
    Kirilabilir OndekiKirilabilir(out Vector3 nokta)
    {
        Vector3 goz = oyuncu.Kafa.position;
        int adet = Physics.OverlapSphereNonAlloc(oyuncu.transform.position + Vector3.up, menzil, bulunanlar, 1 << Katman.Kirilabilir, QueryTriggerInteraction.Ignore);
        Kirilabilir enYakin = null;
        nokta = Vector3.zero;
        float enAz = float.MaxValue;
        for (int i = 0; i < adet; i++)
        {
            Kirilabilir k = bulunanlar[i].GetComponentInParent<Kirilabilir>();
            if (k == null || k.Kirildi) continue;
            Vector3 p = bulunanlar[i].bounds.ClosestPoint(goz);
            Vector3 yon = p - oyuncu.transform.position;
            yon.y = 0;
            if (yon.sqrMagnitude > 0.01f && Vector3.Angle(oyuncu.transform.forward, yon) > aci / 2) continue;
            if (Physics.Linecast(goz, p, LayerMask.GetMask("Default", "Zemin", "Engel"), QueryTriggerInteraction.Ignore)) continue;
            // Kilit kapıya yapışıktır: aynı uzaklıktaysa o seçilsin.
            float uzak = yon.magnitude - (k.Turu == Kirilabilir.Tur.Kilit ? 0.5f : 0f);
            if (uzak >= enAz) continue;
            enAz = uzak;
            enYakin = k;
            nokta = p;
        }
        return enYakin;
    }

    readonly System.Collections.Generic.HashSet<Zombi> itilenler = new System.Collections.Generic.HashSet<Zombi>();

    /// İter; itilen zombi sayısını döner. Beklemedeyse -1.
    public int It()
    {
        if (!Hazir) return -1;
        hazirZamani = Time.time + bekleme;

        Vector3 merkez = oyuncu.transform.position + Vector3.up;
        int adet = Physics.OverlapSphereNonAlloc(merkez, menzil, bulunanlar, 1 << Katman.Dusman, QueryTriggerInteraction.Ignore);
        int itilen = 0;
        itilenler.Clear();
        for (int i = 0; i < adet; i++)
        {
            // Parçalı zombinin her parçası ayrı çarpışmadır: her zombi bir kez itilir.
            Zombi zombi = bulunanlar[i].GetComponentInParent<Zombi>();
            if (zombi == null || zombi.Olu || !itilenler.Add(zombi)) continue;
            Vector3 yon = zombi.transform.position - oyuncu.transform.position;
            yon.y = 0;
            if (Vector3.Angle(oyuncu.transform.forward, yon) > aci / 2) continue;
            // Fikir F2: haberi olmayan zombi arkadan itilince daha uzun sersemler.
            bool arkadan = FikirAyarlari.Aktif.egilme && zombi.Habersiz && Vector3.Angle(zombi.transform.forward, yon) < 70f;
            zombi.Itil(yon.normalized * itmeMesafesi, arkadan ? FikirAyarlari.Aktif.arkadanSersem : sersemSuresi, hasar);
            itilen++;
        }

        // Zombi itilse de: kapının arkasındaki zombi, kilide giden itmeyi yutmasın.
        Kirilabilir kirilacak = OndekiKirilabilir(out Vector3 nokta);
        if (kirilacak != null) kirilacak.Itildi(nokta, oyuncu.transform.forward);

        Kullanildi?.Invoke();
        if (VurusEfektleri.Ornek != null) VurusEfektleri.Ornek.Sars(0.35f);
        else if (kameraKontrol != null) kameraKontrol.Sars(0.35f);
        Sesler.Cal(Sesler.Ayar.itme);
        return itilen;
    }
}
