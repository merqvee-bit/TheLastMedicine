using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;

/// Web bütçesi (SAHNE.md): aynı anda en fazla 16 canlı zombi çalışır; kare hızı düşük kalırsa 12.
/// Oyuncuya en yakın canlılar açık kalır, uzaktakiler uyur (kapanır), oyuncu yaklaşınca uyanır.
/// Hastanenin üst katlarındakiler oyuncu o kata ilk çıkınca, dönüş zombileri ilaç alınınca uyanır (Zombi.Uyanma).
/// Ana menüde (oyun başlamadan) hepsi uyur; "Başla" ile en yakınlar uyanır.
/// Ara sıra havuzdan yeni bir zombi gelir: oyuncunun görmediği bir yerden, ona doğru yürüyerek (FikirAyarlari.yeniZombi).
public class ZombiSiniri : MonoBehaviour
{
    [SerializeField] int azamiCanli = 16;
    [SerializeField, Tooltip("Kare hızı düşük kalırsa sınır buna iner; oyun yeniden başlayana kadar geri çıkmaz")] int dusukCanli = 12;
    [SerializeField, Tooltip("5 sn'lik ortalama bunun altındaysa düşük sayılır (kare/sn)")] float dusukKareHizi = 28f;
    [SerializeField, Tooltip("Bundan uzaktaki zombiler uyur (m). Sis 75 m'de kapanıyor.")] float uyanmaMesafesi = 70f;

    [SerializeField, Tooltip("Sonradan gelecek zombiler; kapalı dururlar (\"Oynanışı Kur\" koyar)")] Zombi[] yedekler = new Zombi[0];

    readonly List<Zombi> canlilar = new List<Zombi>();
    List<Zombi> zombiler;
    Transform oyuncu;
    float sonraki;
    bool bekliyordu, kesintiydi;
    bool kat1Uyandi, kat2Uyandi;

    /// Şu an açık olan canlı zombi sayısı
    public int AcikCanli { get; private set; }
    public int Sinir { get; private set; }
    /// Havuzdan şimdiye kadar gelen zombi sayısı
    public int GelenZombi { get; private set; }

    void Start()
    {
        zombiler = GetComponentsInChildren<Zombi>(true).ToList();
        GameObject o = GameObject.FindWithTag("Player");
        if (o != null) oyuncu = o.transform;
        Sinir = azamiCanli;
        YakalayanlariSec();
        DayaniklilariSec();
        Guncelle();
    }

    // Her tipten "yakalayanOrani" kadarı (en az biri) rastgele yakalayan olur: her oyunda başka zombiler.
    void YakalayanlariSec()
    {
        foreach (var tip in zombiler.GroupBy(z => z.Tip))
        {
            int adet = Mathf.Max(1, Mathf.RoundToInt(tip.Count() * FikirAyarlari.Aktif.yakalayanOrani));
            foreach (Zombi z in tip.OrderBy(_ => Random.value).Take(adet)) z.Yakalayan = true;
        }
    }

    // İlk karşılaşılan zombi (Zombi_1) dayanıklı olmaz: oyuncu önce normalini öğrensin.
    void DayaniklilariSec()
    {
        FikirAyarlari f = FikirAyarlari.Aktif;
        if (!f.dayanikliZombi) return;
        foreach (var tip in zombiler.GroupBy(z => z.Tip))
            foreach (Zombi z in tip.Where(z => z.name != "Zombi_1").OrderBy(_ => Random.value).Take(Mathf.RoundToInt(tip.Count() * f.dayanikliOrani)))
                z.DayanikliYap();
    }

    /// Sonradan oyuna giren zombiyi sınıra katar.
    public void Ekle(Zombi z)
    {
        zombiler.Add(z);
        Guncelle();
    }

    // ---- Ara sıra yeni zombi ----

    float yeniZamani;

    void YeniZombiyeBak()
    {
        FikirAyarlari f = FikirAyarlari.Aktif;
        if (!f.yeniZombi || GelenZombi >= yedekler.Length || !OyunYoneticisi.OyunAkiyor || oyuncu == null || kesintiydi) return;
        if (yeniZamani == 0) yeniZamani = Time.time + Random.Range(f.yeniZombiAraligi.x, f.yeniZombiAraligi.y);
        if (Time.time < yeniZamani) return;
        if (!GizliYerBul(out Vector3 yer)) { yeniZamani = Time.time + 2f; return; }
        yeniZamani = Time.time + Random.Range(f.yeniZombiAraligi.x, f.yeniZombiAraligi.y);
        Zombi z = yedekler[GelenZombi++];
        z.Getir(yer, oyuncu.position);
        z.Yakalayan = Random.value < f.yakalayanOrani;
        if (f.dayanikliZombi && Random.value < f.dayanikliOrani) z.DayanikliYap();
        Ekle(z);
    }

    // Oyuncuyla aynı bölümde (sokak ya da hastanenin aynı katı), yürünür, yolu açık ve oyuncunun görmediği bir nokta.
    // Önce duvar arkası aranır; yoksa oyuncunun arkası da olur. Oyuncu bir evin içindeyken gelmez.
    bool GizliYerBul(out Vector3 yer)
    {
        yer = Vector3.zero;
        Vector3 o = oyuncu.position;
        int bolge = Kat.Bolge(o);
        Camera k = Camera.main;
        if (bolge > 2 || k == null) return false;
        Vector2 uzaklik = FikirAyarlari.Aktif.yeniZombiUzakligi;
        if (bolge >= 0) uzaklik.x = 8f;
        var yol = new NavMeshPath();
        for (int i = 0; i < 24; i++)
        {
            float a = Random.Range(0f, 360f);
            Vector3 aday = o + Quaternion.Euler(0, a, 0) * Vector3.forward * Random.Range(uzaklik.x, uzaklik.y);
            if (!NavMesh.SamplePosition(aday, out NavMeshHit n, 1.5f, NavMesh.AllAreas)) continue;
            if (Mathf.Abs(n.position.y - o.y) > 1.6f || Kat.Bolge(n.position) != bolge || Vector3.Distance(n.position, o) < uzaklik.x) continue;
            bool arkada = Vector3.Angle(k.transform.forward, n.position - k.transform.position) > 100f;
            if (!DuvarArkasi(k.transform.position, n.position) && !(i >= 12 && arkada)) continue;
            if (!NavMesh.CalculatePath(n.position, o, NavMesh.AllAreas, yol) || yol.status != NavMeshPathStatus.PathComplete) continue;
            yer = n.position;
            return true;
        }
        return false;
    }

    static bool DuvarArkasi(Vector3 goz, Vector3 yer) =>
        Physics.Linecast(goz, yer + Vector3.up * 1.7f, Katman.GorusKesen, QueryTriggerInteraction.Ignore)
        && Physics.Linecast(goz, yer + Vector3.up * 0.9f, Katman.GorusKesen, QueryTriggerInteraction.Ignore);

    float olculenSure;
    int olculenKare;

    void KareHiziniOlc()
    {
        // Yükleme ve sekme değişimi gibi tek uzun kareler sayılmaz.
        if (Sinir <= dusukCanli || !OyunYoneticisi.OyunAkiyor || Time.unscaledDeltaTime > 0.25f) return;
        olculenSure += Time.unscaledDeltaTime;
        olculenKare++;
        if (olculenSure < 5f) return;
        if (olculenKare / olculenSure < dusukKareHizi) Sinir = dusukCanli;
        olculenSure = 0;
        olculenKare = 0;
    }

    void Update()
    {
        KareHiziniOlc();
        // Oyun başladığı ve ilaç kesintisi bittiği an beklemeden uyandır.
        bool kesinti = OyunYoneticisi.Ornek != null && OyunYoneticisi.Ornek.KesintiSuruyor;
        if (Bekliyor != bekliyordu || kesinti != kesintiydi) sonraki = 0;
        kesintiydi = kesinti;
        YeniZombiyeBak();
        if (Time.time < sonraki) return;
        sonraki = Time.time + 0.5f;
        Guncelle();
    }

    static bool Bekliyor => OyunYoneticisi.Ornek != null && (OyunYoneticisi.Ornek.Durum == OyunYoneticisi.Hal.Baslamadi || OyunYoneticisi.Ornek.Durum == OyunYoneticisi.Hal.Acilis || OyunYoneticisi.Ornek.AcilistaDurdu && OyunYoneticisi.Ornek.Durum == OyunYoneticisi.Hal.Duraklatildi);

    public void Guncelle()
    {
        if (oyuncu == null) return;
        Vector3 o = oyuncu.position;
        bool bekliyor = bekliyordu = Bekliyor;

        canlilar.Clear();
        foreach (Zombi z in zombiler)
            if (z != null && !z.Olu) canlilar.Add(z);
        canlilar.Sort((a, b) => Uzaklik(a, o).CompareTo(Uzaklik(b, o)));

        int kat = bekliyor ? Kat.Disari : Kat.Bul(o);
        kat1Uyandi |= kat >= 1;
        kat2Uyandi |= kat >= 2;

        AcikCanli = 0;
        for (int i = 0; i < canlilar.Count; i++)
        {
            bool acik = !bekliyor && AcikCanli < Sinir && Uyandi(canlilar[i])
                        && Vector3.Distance(canlilar[i].transform.position, o) < uyanmaMesafesi;
            if (canlilar[i].gameObject.activeSelf != acik) canlilar[i].gameObject.SetActive(acik);
            if (acik) AcikCanli++;
        }
    }

    bool Uyandi(Zombi z)
    {
        switch (z.UyanmaKosulu)
        {
            case Zombi.Uyanma.Kat1: return kat1Uyandi;
            case Zombi.Uyanma.Kat2: return kat2Uyandi;
            case Zombi.Uyanma.IlacAlininca: return OyunYoneticisi.Ornek != null && OyunYoneticisi.Ornek.IlacAlindi && !OyunYoneticisi.Ornek.KesintiSuruyor;
            default: return true;
        }
    }

    // Başka kattaki zombi yürüyerek uzaktır: 1 m yükseklik farkı 3 m sayılır.
    static float Uzaklik(Zombi z, Vector3 o)
    {
        Vector3 f = z.transform.position - o;
        f.y *= 3f;
        // Dönüş zombileri üst katlardan kalanlara sırasını kaptırmasın.
        return f.sqrMagnitude * (z.UyanmaKosulu == Zombi.Uyanma.IlacAlininca ? 0.1f : 1f);
    }
}
