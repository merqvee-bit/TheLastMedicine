using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// Hastanenin girişinde sandalyede oturan zombi (dalga3_sozlesme.md, C). Kalkmaz, saldırmaz; yalnız başı oyuncuyu izler.
/// Mermi öldürmez: irkilir, bakmayı sürdürür. İlaç alınınca sandalye boş kalır; oyuncu çıkışa yaklaşınca
/// zombi (ayakta, normal bir Zombi) bir kez arkasından yakalar. Sonrası normal zombidir.
public class IzleyenZombi : MonoBehaviour, IHasarAlir
{
    [SerializeField, Tooltip("Oturan gövde; ilaç alınınca kalkar")] GameObject govde;
    [SerializeField] Transform kafa;
    [SerializeField] KlipOynatici klip;
    [SerializeField, Tooltip("Dönüşte yakalayan zombi; kapalı durur")] Zombi yakalayan;
    [SerializeField] Vector3 cikis;
    [SerializeField, Tooltip("Oyuncu çıkışa bu kadar yaklaşınca yakalar (m)")] float yakalamaYeri = 6.5f;
    [SerializeField, Tooltip("Oyuncuyu bu uzaklıktan izler (m)")] float bakmaMesafesi = 16f;

    public bool Oturuyor => govde.activeSelf;
    public bool Yakaladi { get; private set; }
    public Zombi Yakalayan => yakalayan;
    /// Başın gövdeye göre yana dönüşü (derece)
    public float BasAcisi => bas.x;

    Oyuncu oyuncu;
    ZombiSiniri sinir;
    Vector2 bas; // yana, aşağı
    Quaternion asil, yazilan;

    void Start()
    {
        oyuncu = FindAnyObjectByType<Oyuncu>();
        sinir = FindAnyObjectByType<ZombiSiniri>();
        if (!FikirAyarlari.Aktif.izleyenZombi) Kaldir();
    }

    void Kaldir()
    {
        govde.SetActive(false);
        GetComponent<Collider>().enabled = false;
    }

    public void HasarAl(float miktar, Vector3 nokta, Vector3 yon) => klip.Araya();

    void Update()
    {
        FikirAyarlari f = FikirAyarlari.Aktif;
        OyunYoneticisi oyun = OyunYoneticisi.Ornek;
        if (!f.izleyenZombi || oyuncu == null || oyun == null || !oyun.IlacAlindi) return;
        if (Oturuyor) Kaldir();
        if (Yakaladi || !f.jumpscare || !f.yakalama || !OyunYoneticisi.OyunAkiyor || oyun.KesintiSuruyor || Yakalama.Suruyor) return;
        Vector3 p = oyuncu.transform.position;
        if (Kat.Bul(p) != 0 || Duz(cikis - p).magnitude > yakalamaYeri) return;
        if (ArkasindaYer(p, out Vector3 yer)) StartCoroutine(Yakala(yer));
    }

    IEnumerator Yakala(Vector3 yer)
    {
        Yakaladi = true;
        yakalayan.Getir(yer, oyuncu.transform.position);
        sinir.Ekle(yakalayan);
        yield return null; // zombinin Start'ı çalışsın
        yield return null;
        Yakalama.Zorla(yakalayan);
    }

    // Oyuncunun arkasında (olmazsa yan arkasında), arada duvar olmayan yürünür bir yer
    bool ArkasindaYer(Vector3 p, out Vector3 yer)
    {
        foreach (float a in new[] { 180f, 145f, -145f, 110f, -110f })
        {
            Vector3 aday = p + Quaternion.Euler(0, a, 0) * oyuncu.transform.forward * 1.1f;
            if (!NavMesh.SamplePosition(aday, out NavMeshHit n, 0.4f, NavMesh.AllAreas)) continue;
            if (Duz(n.position - p).magnitude < 0.7f || Physics.Linecast(p + Vector3.up, n.position + Vector3.up, Katman.GorusKesen, QueryTriggerInteraction.Ignore)) continue;
            yer = n.position;
            return true;
        }
        yer = p;
        return false;
    }

    // Klip başa her karede sabit bir dönüş yazar; bakış onun üstüne eklenir. Klip bu karede yazmadıysa (duraklatma) üst üste binmez.
    void LateUpdate()
    {
        if (kafa == null || oyuncu == null || !Oturuyor) return;
        if (kafa.localRotation != yazilan) asil = kafa.localRotation;
        Vector2 hedef = Vector2.zero;
        Vector3 fark = oyuncu.Kafa.position - kafa.position;
        if (Kat.Bul(oyuncu.transform.position) == 0 && fark.magnitude < bakmaMesafesi)
        {
            Vector3 yerel = transform.InverseTransformDirection(fark);
            hedef.x = Mathf.Clamp(Mathf.Atan2(yerel.x, yerel.z) * Mathf.Rad2Deg, -80f, 80f);
            hedef.y = Mathf.Clamp(-Mathf.Atan2(yerel.y, new Vector2(yerel.x, yerel.z).magnitude) * Mathf.Rad2Deg, -30f, 30f);
        }
        bas = Vector2.MoveTowards(bas, hedef, 90f * Time.deltaTime);
        kafa.localRotation = asil;
        kafa.rotation = transform.rotation * Quaternion.Euler(bas.y, bas.x, 0) * Quaternion.Inverse(transform.rotation) * kafa.rotation;
        yazilan = kafa.localRotation;
    }

    static Vector3 Duz(Vector3 v) => new Vector3(v.x, 0, v.z);
}
