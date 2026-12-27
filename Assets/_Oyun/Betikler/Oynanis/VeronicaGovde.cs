using UnityEngine;

/// Veronica'nın görünen gövdesi (ST_Veronica ya da deneme mankeni ST_Manken_Veronica).
/// - Animator'a yürüme hızını yollar (Bekleme / Yurume / Kosma; denetleyici Prefablar/Veronica_Animator).
/// - Sağ kolu bakış yönüne kaldırır: kliplerde kollar serbest sallanır, tabancayı tutan duruşu kod verir.
/// - Üçüncü şahısta tabancanın yuvasını (SilahYeri) sağ ele taşır ve nişan yönüne çevirir.
/// Kemikler ADLA bulunur (K_Kol_Ust_R, K_Kol_Alt_R, K_El_R); kemiklerin yerel eksenlerine güvenilmez,
/// yön her karede kemik konumlarından hesaplanır. Bir kemik eksikse kol kaldırılmaz, oyun bozulmaz.
public class VeronicaGovde : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField] OyuncuKamera kameraKontrol;
    [SerializeField] Animator animator;
    [SerializeField, Tooltip("Sağ omuz kemiği (K_Kol_Ust_R)")] Transform omuz;
    [SerializeField, Tooltip("Sağ dirsek kemiği (K_Kol_Alt_R)")] Transform dirsek;
    [SerializeField, Tooltip("Sağ el kemiği (K_El_R); tabanca buraya gelir")] Transform el;
    [SerializeField, Tooltip("Üçüncü şahısta tabancanın yuvası (Kafa'nın çocuğu)")] Transform silahYeri;

    [Header("Kol")]
    [SerializeField, Tooltip("Kol bakış yönüne ne kadar kalkar (0 = klipteki gibi, 1 = tam)")] float kolAgirligi = 1f;
    [SerializeField, Tooltip("Kol nişan çizgisinin bu kadar altını gösterir (derece); tabanca görüşü kapatmasın")] float kolEgimi = 6f;
    [SerializeField, Tooltip("Bilekten avuç ortasına (m): tabancanın kabzası buraya gelir")] float avucUzakligi = 0.08f;
    [SerializeField, Tooltip("Animator'a giden hızın yumuşatılması (sn)")] float hizYumusatma = 0.08f;

    public bool KolKalkik => KolVar && kolAgirligi > 0f;
    public Transform El => el;
    bool KolVar => omuz != null && dirsek != null && el != null;

    static readonly int HizParametresi = Animator.StringToHash("Hiz");
    bool hizVar;

    void Awake()
    {
        if (animator == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.nameHash == HizParametresi) hizVar = true;
    }

    void Update()
    {
        if (!hizVar || oyuncu == null) return;
        Vector3 hiz = oyuncu.Hiz;
        animator.SetFloat(HizParametresi, new Vector2(hiz.x, hiz.z).magnitude, hizYumusatma, Time.deltaTime);
    }

    // Animator kemikleri her karede klipteki yerine koyar; kol ondan sonra kaldırılır.
    void LateUpdate()
    {
        if (!KolVar || oyuncu == null || kolAgirligi <= 0f) return;
        Transform kafa = oyuncu.Kafa;
        // Omuzdan, bakılan uzak noktaya doğru; biraz aşağı eğik
        Vector3 hedef = kafa.position + Quaternion.AngleAxis(kolEgimi, kafa.right) * kafa.forward * 12f;
        Vector3 yon = (hedef - omuz.position).normalized;

        Cevir(omuz, dirsek.position - omuz.position, yon);
        Cevir(dirsek, el.position - dirsek.position, yon);

        if (silahYeri != null && kameraKontrol != null && !kameraKontrol.BirinciSahis)
            silahYeri.SetPositionAndRotation(el.position + yon * avucUzakligi, Quaternion.LookRotation(yon, kafa.up));
    }

    // Kemiği, şimdiki uzanma yönünden istenen yöne en kısa yoldan çevirir.
    void Cevir(Transform kemik, Vector3 simdikiYon, Vector3 istenenYon)
    {
        if (simdikiYon.sqrMagnitude < 1e-6f) return;
        Quaternion tam = Quaternion.FromToRotation(simdikiYon, istenenYon) * kemik.rotation;
        kemik.rotation = Quaternion.Slerp(kemik.rotation, tam, kolAgirligi);
    }
}
