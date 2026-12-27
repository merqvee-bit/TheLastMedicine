using System;
using UnityEngine;

/// Tabanca: sol tık ateş, R şarjör. Mermi fiziksel uçar (bkz. Mermi).
/// Nişan: kameranın ortasından (nişangahtan) ışın atılır, mermi namludan o noktaya gönderilir.
/// Böylece iki kamerada da mermi nişangahın gösterdiği yere gider.
public class Tabanca : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField] OyuncuKamera kameraKontrol;

    [Header("Mermi")]
    [SerializeField] Mermi mermiPrefab;
    [SerializeField] float mermiHizi = 90f;
    [SerializeField] float hasar = 20f;
    [SerializeField, Tooltip("Aynı anda uçabilecek mermi (Web bütçesi)")] int havuzBoyu = 16;

    [Header("Şarjör")]
    [SerializeField] int sarjorKapasitesi = 12;
    [SerializeField, Tooltip("Yalnız FikirAyarlari.bolMermi kapalıyken")] int baslangicYedek = 36;
    [SerializeField] float doldurmaSuresi = 1.4f;
    [SerializeField, Tooltip("İki atış arası en kısa süre (sn)")] float atesAraligi = 0.18f;

    [Header("Nişan")]
    [SerializeField, Tooltip("Mermi buradan çıkar (silah modelinin ucu)")] Transform namlu;
    [SerializeField] float nisanMenzili = 150f;

    [Header("Namlu ateşi")]
    [SerializeField] Light namluIsigi;
    [SerializeField] ParticleSystem namluParcaciklari;
    [SerializeField] float isikSuresi = 0.05f;

    [Header("Silah sesi (zombiler duyar)")]
    [SerializeField] float sesMenzili = 30f;

    /// Ateş edilen yer ve sesin duyulduğu menzil. Zombiler dinler.
    public static event Action<Vector3, float> AtesEdildi;

    public int Sarjordeki { get; private set; }
    public int Yedek { get; private set; }
    public int Kapasite => sarjorKapasitesi;
    public bool Dolduruyor { get; private set; }
    public float DoldurmaSuresi => doldurmaSuresi;
    /// Doldurmanın ne kadarı bitti (0-1)
    public float DoldurmaOrani => Dolduruyor ? 1f - Mathf.Clamp01((doldurmaBitis - Time.time) / doldurmaSuresi) : 0f;

    Mermi[] havuz;
    int sira;
    float sonrakiAtes, doldurmaBitis, isikBitis;

    void Awake()
    {
        Sarjordeki = sarjorKapasitesi;
        FikirAyarlari f = FikirAyarlari.Aktif;
        Yedek = f.bolMermi ? f.baslangicYedek : baslangicYedek;
        if (namluIsigi != null) namluIsigi.enabled = false;

        // Mermiler oyuncuya bağlı olmasın: oyuncu yürüyünce uçan mermi kaymasın.
        Transform kok = new GameObject("Mermi_Havuzu").transform;
        havuz = new Mermi[havuzBoyu];
        for (int i = 0; i < havuzBoyu; i++)
        {
            havuz[i] = Instantiate(mermiPrefab, kok);
            havuz[i].gameObject.SetActive(false);
        }
    }

    void Update()
    {
        if (OyunYoneticisi.OyunAkiyor)
        {
            if (Girdi.Ates) AtesEt();
            if (Girdi.Doldur) Doldur();
        }

        if (Dolduruyor && Time.time >= doldurmaBitis)
        {
            int alinan = Mathf.Min(sarjorKapasitesi - Sarjordeki, Yedek);
            Sarjordeki += alinan;
            Yedek -= alinan;
            Dolduruyor = false;
        }

        if (namluIsigi != null && namluIsigi.enabled && Time.time > isikBitis) namluIsigi.enabled = false;
    }

    /// Ateş eder. Şarjör boşsa ya da dolduruyorsa false döner.
    public bool AtesEt()
    {
        if (Dolduruyor || Time.time < sonrakiAtes) return false;
        if (Sarjordeki <= 0)
        {
            Sesler.Cal(Sesler.Ayar.bosTetik);
            Doldur();
            return false;
        }

        Sarjordeki--;
        sonrakiAtes = Time.time + atesAraligi;

        Vector3 hedef = NisanNoktasi(out Vector3 nisanBasi, out Collider nisandaki);
        Vector3 cikis = namlu.position;
        // Namlu duvarın içine girdiyse mermi gözden çıkar (yoksa duvarın arkasına geçerdi).
        if (Physics.Linecast(oyuncu.Kafa.position, cikis, Katman.GorusKesen, QueryTriggerInteraction.Ignore))
            cikis = oyuncu.Kafa.position;
        // Namlu gözün yanındadır: kola nişan alınca mermi önce gövdeye çarpabilir. O zaman nişan çizgisinden çıkar,
        // mermi her zaman nişangahın üstündeki parçayı vurur.
        else if (nisandaki != null && nisandaki.gameObject.layer == Katman.Dusman
                 && Physics.SphereCast(cikis, 0.01f, hedef - cikis, out RaycastHit once, Vector3.Distance(cikis, hedef) + 0.05f, 1 << Katman.Dusman, QueryTriggerInteraction.Ignore)
                 && once.collider != nisandaki)
            cikis = nisanBasi;
        // Yakalayan zombi namludan yakındır: namlu onun içinde ya da arkasında kalır, mermi geriye uçardı.
        if (Yakalama.Suruyor) cikis = nisanBasi;

        havuz[sira].Firlat(cikis, (hedef - cikis).normalized, mermiHizi, hasar);
        sira = (sira + 1) % havuz.Length;

        if (namluIsigi != null)
        {
            namluIsigi.enabled = true;
            isikBitis = Time.time + isikSuresi;
        }
        if (namluParcaciklari != null) namluParcaciklari.Play();
        // Vuruş hissi: ses (her atışta başka bir çeşit), kameranın yumuşak geri tepmesi, küçük sarsıntı, kovan
        VurusEfektleri ef = VurusEfektleri.Ornek;
        SesAyarlari ses = Sesler.Ayar;
        Sesler.Cal(ses.ates);
        VurusAyarlari a = VurusAyarlari.Aktif;
        // Kovan sağa fırlar ve yarım saniye kadar sonra yere düşer: sesi orada, o zaman çalar.
        Vector3 kovanYeri = namlu.position + namlu.right * (a.kovanHizi * ses.kovanGecikmesi);
        kovanYeri.y = oyuncu.transform.position.y;
        Sesler.Gecikmeli(ses.kovan, kovanYeri, ses.kovanGecikmesi, 8f);
        if (kameraKontrol != null) kameraKontrol.GeriTep(a.kameraGeriTepme);
        if (ef != null)
        {
            ef.Sars(a.atesSarsintisi);
            ef.Kovan(namlu.position - namlu.forward * 0.12f + namlu.up * 0.02f, namlu.right, namlu.up);
        }
        AtesEdildi?.Invoke(oyuncu.transform.position, sesMenzili);
        return true;
    }

    public void Doldur()
    {
        if (Dolduruyor || Sarjordeki >= sarjorKapasitesi || Yedek <= 0) return;
        Dolduruyor = true;
        doldurmaBitis = Time.time + doldurmaSuresi;
        Sesler.Cal(Sesler.Ayar.sarjor);
    }

    /// Mermi kutusundan yedek mermi ekler.
    public void MermiEkle(int adet) => Yedek += adet;

    /// Nişangahın (ekranın ortasının) gösterdiği dünya noktası.
    /// bas: çizginin oyuncunun hizasındaki başı; nisandaki: üstünde durduğu çarpışma (boşluksa null).
    Vector3 NisanNoktasi(out Vector3 bas, out Collider nisandaki)
    {
        Ray isin = kameraKontrol.Kamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        // Üçüncü şahısta ışın kameradan değil oyuncunun hizasından başlar;
        // yoksa kamerayla oyuncu arasındaki bir şeye nişan alınırdı.
        float ileri = Mathf.Max(0, Vector3.Dot(oyuncu.Kafa.position - isin.origin, isin.direction));
        bas = isin.origin + isin.direction * ileri;
        if (Physics.Raycast(bas, isin.direction, out RaycastHit carpma, nisanMenzili, Katman.NisanAlinan, QueryTriggerInteraction.Ignore))
        {
            nisandaki = carpma.collider;
            return carpma.point;
        }
        nisandaki = null;
        return bas + isin.direction * nisanMenzili;
    }
}
