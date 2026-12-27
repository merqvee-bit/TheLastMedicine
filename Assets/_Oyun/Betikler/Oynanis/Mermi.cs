using System;
using UnityEngine;

/// Fiziksel mermi: Rigidbody ile uçar (sürekli çarpışma), çarptığı anda hasar verir.
/// Tabanca bunları bir havuzda tutar; mermi çarpınca ya da ömrü bitince kapanır, yeniden kullanılır.
[RequireComponent(typeof(Rigidbody))]
public class Mermi : MonoBehaviour
{
    [SerializeField, Tooltip("Hiçbir şeye çarpmazsa kaç saniye sonra kapanır")] float omur = 2f;

    /// Mermi bir canlıya çarptı. true: hedef bu vuruşla öldü. (HUD'daki vuruş işareti dinler)
    public static event Action<bool> Vurdu;

    Rigidbody govde;
    TrailRenderer iz;
    float hasar, bitis;
    Vector3 ucusYonu;

    void Awake()
    {
        govde = GetComponent<Rigidbody>();
        iz = GetComponentInChildren<TrailRenderer>();
        GetComponent<Collider>().contactOffset = 0.001f; // değmeden çarptı sayılmasın
    }

    public void Firlat(Vector3 konum, Vector3 yon, float hiz, float hasarMiktari)
    {
        transform.SetPositionAndRotation(konum, Quaternion.LookRotation(yon));
        gameObject.SetActive(true);
        govde.linearVelocity = yon * hiz;
        govde.angularVelocity = Vector3.zero;
        if (iz != null) iz.Clear();
        hasar = hasarMiktari;
        ucusYonu = yon;
        bitis = Time.time + omur;
    }

    void Update()
    {
        if (Time.time > bitis) gameObject.SetActive(false);
    }

    void OnCollisionEnter(Collision carpma)
    {
        ContactPoint temas = carpma.GetContact(0);
        Vector3 yon = ucusYonu; // çarpışma tepkisi hızı değiştirmiş olabilir
        IHasarAlir hedef = carpma.collider.GetComponentInParent<IHasarAlir>();

        // Vuruş hissi: yüzeye göre kan, toz ya da kıvılcım ve isabet sesi (et, beton, metal, tahta, cam)
        if (VurusEfektleri.Ornek != null)
            VurusEfektleri.Ornek.Isabet(temas.point, temas.normal, yon, YuzeyBul(carpma.collider));

        if (hedef != null)
        {
            // Canı önce bul: ölen parçalı zombi hemen kapanır, sonra bulunamaz.
            Can can = hedef as Can;
            if (can == null && hedef is ZombiParca parca) can = parca.GetComponentInParent<Can>();
            hedef.HasarAl(hasar, temas.point, yon);
            if (can != null) Vurdu?.Invoke(can.Olu);
        }
        gameObject.SetActive(false);
    }

    // Materyal adında geçen kelimeye göre yüzey (M_Araba -> metal). Hiçbiri yoksa beton sayılır.
    static readonly string[] Metaller = { "Araba", "Ambulans", "Lamba", "Polis", "CopKutusu", "TelOrgu", "Tabela", "Metal", "Serum", "Dolap", "Varil", "Otobus", "PostaKutusu", "TrafikIsigi" };
    static readonly string[] Camlar = { "Cam", "Pencere" };
    static readonly string[] Tahtalar = { "Tahta", "Sandik", "Bank", "Stant", "Mobilya", "Kapi", "Agac" };

    static VurusEfektleri.Yuzey YuzeyBul(Collider c)
    {
        if (c.gameObject.layer == Katman.Dusman) return VurusEfektleri.Yuzey.Et;
        // Kırılan nesne kendi türünü söyler: barikatın ayrı vuruş sesi var.
        Kirilabilir k = c.GetComponentInParent<Kirilabilir>();
        if (k != null)
            return k.Turu == Kirilabilir.Tur.Kilit ? VurusEfektleri.Yuzey.Metal
                 : k.Turu == Kirilabilir.Tur.Cam ? VurusEfektleri.Yuzey.Cam
                 : k.Turu == Kirilabilir.Tur.Sandik ? VurusEfektleri.Yuzey.Tahta : VurusEfektleri.Yuzey.Barikat;
        Renderer r = c.GetComponent<Renderer>();
        if (r == null) r = c.GetComponentInParent<Renderer>();
        string ad = r != null && r.sharedMaterial != null ? r.sharedMaterial.name : c.name;
        foreach (string m in Metaller) if (ad.Contains(m)) return VurusEfektleri.Yuzey.Metal;
        foreach (string m in Camlar) if (ad.Contains(m)) return VurusEfektleri.Yuzey.Cam;
        foreach (string m in Tahtalar) if (ad.Contains(m)) return VurusEfektleri.Yuzey.Tahta;
        return VurusEfektleri.Yuzey.Toz;
    }
}
