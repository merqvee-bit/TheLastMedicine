using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// Cell Fracture ile kırılan nesne (barikat, sandık, vitrin camı, kapı kilidi).
/// Sağlam model ve Blender'da Cell Fracture ile üretilmiş _Kirik parçaları aynı yerde durur;
/// parçalar başta kapalıdır. Dayanıklılık bitince sağlam kapanır, parçalar açılır ve
/// vuruş noktasından patlama kuvveti alır. Birkaç saniye sonra küçülüp sahneden kalkarlar.
public class Kirilabilir : MonoBehaviour, IHasarAlir
{
    [SerializeField, Tooltip("Kaç hasar alınca kırılır (tabanca: 20 / mermi)")] float dayaniklilik = 60f;
    [SerializeField, Tooltip("Sağlam model ve çarpışması")] GameObject saglam;
    [SerializeField, Tooltip("_Kirik parçalarının kökü (her parça Rigidbody + collider)")] Transform parcalar;

    [Header("Kırılma")]
    [SerializeField] float patlamaKuvveti = 3f;
    [SerializeField] float patlamaYaricapi = 1.5f;
    [SerializeField, Tooltip("Vuruş yönünde ek itme")] float vurusKuvveti = 1.5f;
    [SerializeField, Tooltip("Parçalar kaç sn sonra kalkar")] float parcaOmru = 4f;

    [Header("İçinden çıkan (sandık: mermi kutusu)")]
    [SerializeField] GameObject dusecek;

    public enum Tur { Barikat, Sandik, Cam, Kilit }

    [Header("Ses (klipler SesAyarlari dosyasında)")]
    [SerializeField, Tooltip("Hangi kırılma sesi çalar; merminin isabet sesi de buna göre seçilir (Mermi)")] Tur tur;

    public bool Kirildi { get; private set; }
    public Tur Turu => tur;
    public event System.Action KirilincaOlay;

    float azami;

    void Awake()
    {
        azami = dayaniklilik;
        if (parcalar != null) parcalar.gameObject.SetActive(false);
    }

    public void HasarAl(float miktar, Vector3 nokta, Vector3 yon)
    {
        if (Kirildi) return;
        dayaniklilik -= miktar;
        if (dayaniklilik > 0)
        {
            StartCoroutine(Titre());
            return;
        }
        Kir(nokta, yon);
    }

    /// Oyuncunun itmesi (Itme): üç itme kırar. Mermisi biten oyuncu kilitte ya da barikatta kalmasın.
    public void Itildi(Vector3 nokta, Vector3 yon)
    {
        if (Kirildi) return;
        Sesler.Cal(VurusSesi, nokta);
        HasarAl(azami / 3f + 0.01f, nokta, yon);
    }

    SesGrubu VurusSesi
    {
        get
        {
            SesAyarlari a = Sesler.Ayar;
            return tur == Tur.Kilit ? a.kilitVurus : tur == Tur.Barikat ? a.barikatVurus : tur == Tur.Cam ? a.isabetCam : a.isabetTahta;
        }
    }

    public void Kir(Vector3 nokta, Vector3 yon)
    {
        if (Kirildi) return;
        Kirildi = true;

        if (saglam != null) saglam.SetActive(false);
        // Barikat kalkınca zombiler de geçebilsin.
        foreach (NavMeshObstacle engel in GetComponentsInChildren<NavMeshObstacle>()) engel.enabled = false;

        if (parcalar != null)
        {
            parcalar.gameObject.SetActive(true);
            foreach (Rigidbody parca in parcalar.GetComponentsInChildren<Rigidbody>())
            {
                parca.AddExplosionForce(patlamaKuvveti, nokta, patlamaYaricapi, 0.3f, ForceMode.VelocityChange);
                parca.AddForce(yon * vurusKuvveti, ForceMode.VelocityChange);
            }
            StartCoroutine(ParcalariKaldir());
        }

        if (dusecek != null)
            Instantiate(dusecek, transform.position + Vector3.up * 0.1f, Quaternion.Euler(0, Random.Range(0, 360f), 0), transform.parent);

        SesAyarlari ses = Sesler.Ayar;
        Sesler.Cal(tur == Tur.Kilit ? ses.kilitKirilma : tur == Tur.Cam ? ses.camKirilma : tur == Tur.Sandik ? ses.sandikKirilma : ses.barikatKirilma, nokta);
        KirilincaOlay?.Invoke();
    }

    IEnumerator ParcalariKaldir()
    {
        yield return new WaitForSeconds(parcaOmru);
        // Küçülerek kaybolur (Web bütçesi: kırık parçalar sahnede birikmez).
        for (float t = 1; t > 0; t -= Time.deltaTime)
        {
            foreach (Transform parca in parcalar) parca.localScale = Vector3.one * t;
            yield return null;
        }
        parcalar.gameObject.SetActive(false);
    }

    IEnumerator Titre()
    {
        if (saglam == null) yield break;
        Vector3 yer = saglam.transform.localPosition;
        for (float t = 0; t < 0.12f; t += Time.deltaTime)
        {
            saglam.transform.localPosition = yer + Random.insideUnitSphere * 0.02f;
            yield return null;
        }
        saglam.transform.localPosition = yer;
    }
}
