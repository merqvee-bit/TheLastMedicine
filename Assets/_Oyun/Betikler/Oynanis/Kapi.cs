using Unity.AI.Navigation;
using UnityEngine;

/// E ile açılıp kapanan kapı. Kanat, menteşe tarafındaki pivotunun çevresinde döner.
/// Bu bileşen Oynanis altındadır; kanat Sehir altındaki modelin bir parçası da olabilir.
public class Kapi : MonoBehaviour, IEtkilesim
{
    [SerializeField, Tooltip("Dönen kapı kanadı (pivotu menteşede)")] Transform kanat;
    [SerializeField] float acikAci = -100f;
    [SerializeField] float donmeHizi = 240f;
    [SerializeField] bool acik;
    [SerializeField, Tooltip("Zombilerin eşikten geçtiği NavMesh bağlantısı: yalnız kapı açıkken çalışır (boş kalabilir)")] NavMeshLink gecit;

    [SerializeField, Tooltip("Girilen evlerin gıcırtılı kapısı")] bool eskiKapi;
    [SerializeField, Tooltip("İlk kullanıma kadar kapı bu kadar aralık durur (derece, açılma yönünde; 0 = kapalı). Aralıktan geçilmez, E tam açar.")] float aralikAci;

    Quaternion kapaliDonus;
    float durus; // kanadın gittiği açı

    public bool Acik => acik;
    public bool EskiKapi => eskiKapi;
    public string Ipucu => acik ? "Kapıyı kapat" : "Kapıyı aç";

    void Awake()
    {
        if (gecit != null) gecit.activated = acik;
        if (kanat == null) return;
        kapaliDonus = kanat.localRotation;
        durus = acik ? acikAci : Mathf.Sign(acikAci) * aralikAci;
        kanat.localRotation = kapaliDonus * Quaternion.Euler(0, durus, 0);
        // Kapının dibinde duran oyuncunun gözü etkileşim kutusunun İÇİNDEDİR ve ışın içinden çıktığı kutuyu görmez,
        // kanada çarpar: kanat da kapı sayılmazsa E çalışmaz.
        kanat.gameObject.AddComponent<KapiKanadi>().Kapi = this;
    }

    void Update()
    {
        if (kanat == null) return;
        Quaternion hedef = kapaliDonus * Quaternion.Euler(0, durus, 0);
        kanat.localRotation = Quaternion.RotateTowards(kanat.localRotation, hedef, donmeHizi * Time.deltaTime);
    }

    public void Kullan(Etkilesimci kullanan)
    {
        acik = !acik;
        durus = acik ? acikAci : 0f;
        if (gecit != null) gecit.activated = acik;
        Sesler.Cal(acik ? eskiKapi ? Sesler.Ayar.evKapi : Sesler.Ayar.kapiAc : Sesler.Ayar.kapiKapa, transform.position, 15f);
    }
}
