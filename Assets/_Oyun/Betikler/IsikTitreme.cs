using UnityEngine;

/// Neon tabela ve varil ateşi için ışık titremesi (dünya sohbeti; yalnız "Şehri Yerleştir"in eklediği ışıklarda).
///   Neon: çoğu zaman yanar, ara sıra birkaç kez kırpışıp kısılır. Aynı nesnedeki ışıyan yüzey de ışıkla birlikte kısılır.
///   Ateş: şiddet ve menzil yumuşak dalgalanır, ışık hafifçe oynar.
/// Işığın sahnedeki şiddeti "tam" değerdir; betik onu yalnız aşağı çeker, böylece ışık bütçesi değişmez.
[RequireComponent(typeof(Light))]
public class IsikTitreme : MonoBehaviour
{
    public enum Kip { Neon, Ates }
    public Kip kip = Kip.Neon;

    [Tooltip("Işıkla birlikte kısılan ışıyan yüzeyler (neon yazı, alev). Boş olabilir.")]
    public Renderer[] yuzeyler;

    [Header("Neon")]
    [Range(0, 1)] public float sonukOran = 0.12f;          // kırpışırken şiddetin kaçta kaçı kalır
    public Vector2 yanikSure = new Vector2(1.5f, 6f);       // iki kırpışma arası (sn)
    public Vector2 kirpisma = new Vector2(0.04f, 0.16f);    // tek kırpışmanın süresi (sn)

    [Header("Ateş")]
    [Range(0, 1)] public float dalga = 0.35f;               // şiddet en çok bu oranda düşer
    public float hiz = 7f;
    public float oynama = 0.06f;                            // ışığın yerinden oynaması (m)

    static readonly int Isima = Shader.PropertyToID("_EmissionColor");

    Light isik;
    float tamSiddet, tamMenzil, tohum, sonraki, carpan = 1;
    int kalanKirpisma;
    bool sonuk;
    Vector3 yer;
    MaterialPropertyBlock blok;

    void Awake()
    {
        isik = GetComponent<Light>();
        tamSiddet = isik.intensity;
        tamMenzil = isik.range;
        yer = transform.localPosition;
        // Her ışık farklı zamanda titresin ama oyun her açılışta aynı görünsün: tohum konumdan gelir
        Vector3 p = transform.position;
        tohum = Mathf.Abs(p.x * 12.9898f + p.z * 78.233f) % 100f;
        sonraki = Time.time + Mathf.Lerp(yanikSure.x, yanikSure.y, (tohum % 1f));
        blok = new MaterialPropertyBlock();
    }

    void Update()
    {
        float onceki = carpan;
        if (kip == Kip.Neon) Neon(); else Ates();
        isik.intensity = tamSiddet * carpan;
        if (!Mathf.Approximately(onceki, carpan)) YuzeyleriAyarla();
    }

    void Neon()
    {
        if (Time.time < sonraki) return;
        if (!sonuk && kalanKirpisma == 0) kalanKirpisma = Random.Range(2, 6); // yeni kırpışma dizisi
        sonuk = !sonuk;
        carpan = sonuk ? sonukOran : 1;
        if (!sonuk) kalanKirpisma--;
        sonraki = Time.time + (sonuk || kalanKirpisma > 0
            ? Random.Range(kirpisma.x, kirpisma.y)
            : Random.Range(yanikSure.x, yanikSure.y));
    }

    void Ates()
    {
        float t = Time.time * hiz + tohum;
        float g = Mathf.PerlinNoise(t, tohum) * 0.7f + Mathf.PerlinNoise(t * 2.7f, tohum + 31f) * 0.3f;
        carpan = 1 - dalga * g;
        isik.range = tamMenzil * (0.92f + 0.08f * (1 - g));
        transform.localPosition = yer + new Vector3(
            Mathf.PerlinNoise(t * 0.8f, 7f) - 0.5f, Mathf.PerlinNoise(t * 0.8f, 19f) - 0.5f, Mathf.PerlinNoise(t * 0.8f, 43f) - 0.5f) * (2 * oynama);
    }

    // Paylaşılan materyale dokunmadan (başka neonlar etkilenmesin) yalnız bu yüzeylerin ışımasını kısar
    void YuzeyleriAyarla()
    {
        if (yuzeyler == null) return;
        foreach (Renderer r in yuzeyler)
        {
            if (r == null) continue;
            Material[] m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (m[i] == null || !m[i].HasProperty(Isima) || !m[i].IsKeywordEnabled("_EMISSION")) continue;
                r.GetPropertyBlock(blok, i);
                blok.SetColor(Isima, m[i].GetColor(Isima) * carpan);
                r.SetPropertyBlock(blok, i);
            }
        }
    }
}
