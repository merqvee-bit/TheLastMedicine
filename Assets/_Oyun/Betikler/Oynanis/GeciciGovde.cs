using UnityEngine;

/// Geçici blok gövdenin kollarını ve bacaklarını yürürken sallar; zombide saldırı hazırlığında
/// kolları kaldırır. Öğrencinin modeli gelince bu bileşen kullanılmaz (animasyonu Animator yapar).
public class GeciciGovde : MonoBehaviour
{
    [SerializeField] Transform solKol, sagKol, solBacak, sagBacak;
    [SerializeField, Tooltip("Zombi: kollar önde uzanır, saldırıdan önce kalkar")] bool zombi;
    [SerializeField] float adimSikligi = 2.4f;
    [SerializeField] float adimAcisi = 32f;

    Zombi z;
    CharacterController kontrol;
    Oyuncu oyuncu;
    float faz, itmeZamani = -10f;

    void Awake()
    {
        z = GetComponentInParent<Zombi>();
        oyuncu = GetComponentInParent<Oyuncu>();
        kontrol = GetComponentInParent<CharacterController>();
        Itme itme = GetComponentInParent<Itme>();
        if (itme != null) itme.Kullanildi += () => itmeZamani = Time.time;
    }

    void Update()
    {
        float hiz = 0;
        if (z != null) hiz = z.Hiz;
        else if (kontrol != null) hiz = new Vector3(kontrol.velocity.x, 0, kontrol.velocity.z).magnitude;

        faz += hiz * adimSikligi * Time.deltaTime;
        float salinim = Mathf.Sin(faz) * Mathf.Clamp01(hiz / 2f) * adimAcisi;
        Dondur(solBacak, salinim);
        Dondur(sagBacak, -salinim);

        if (zombi)
        {
            // Kollar önde; hazırlıkta başın üstüne kalkar, sersemken sarkar.
            float kol = z != null && z.Durum == Zombi.Hal.Sersem ? -20f : -85f - 70f * (z != null ? z.Hazirlik : 0);
            Dondur(solKol, kol + salinim * 0.3f);
            Dondur(sagKol, kol - salinim * 0.3f);
        }
        else
        {
            bool itiyor = Time.time - itmeZamani < 0.3f;
            // Sağ kol tabancayı tutar, bakışla birlikte kalkıp iner.
            float egim = oyuncu != null ? Mathf.DeltaAngle(0, oyuncu.Kafa.localEulerAngles.x) : 0;
            Dondur(sagKol, -90f + egim);
            Dondur(solKol, itiyor ? -95f : -salinim);
        }
    }

    static void Dondur(Transform parca, float derece)
    {
        if (parca != null) parca.localRotation = Quaternion.Euler(derece, 0, 0);
    }
}
