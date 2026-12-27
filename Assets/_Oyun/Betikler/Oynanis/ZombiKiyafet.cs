using System.Collections.Generic;
using UnityEngine;

/// Aynı zombi modeline 5 kıyafet dokusundan birini giydirir (T_Zombi_1..5). Hangi kıyafet olduğunu "Oynanışı Kur" seçer:
/// yan yana duran zombiler aynı kıyafeti giymez. Kopan parçalar ve kırıklar da aynı dokuyu kullanır.
/// Aynı kıyafeti giyenler tek materyali paylaşır (çizim sayısı artmasın).
public class ZombiKiyafet : MonoBehaviour
{
    [SerializeField, Tooltip("T_Zombi_1..5; boşsa model olduğu gibi kalır")] Texture2D[] dokular = new Texture2D[0];
    [SerializeField, Tooltip("0'dan başlar")] int kiyafet;

    public int Kiyafet => kiyafet;
    public int Adet => dokular.Length;
    /// Giyilen doku (yoksa null)
    public Texture2D Doku => dokular.Length > 0 ? dokular[kiyafet % dokular.Length] : null;

    static readonly Dictionary<(Material, Texture2D), Material> kopyalar = new Dictionary<(Material, Texture2D), Material>();
    bool giydi;

    void Awake() => Giy();

    /// ZombiParca da çağırır: parça, kırıklarının materyalini kıyafet giyildikten sonra okumalı.
    public void Giy()
    {
        if (giydi || Doku == null) return;
        giydi = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material[] liste = r.sharedMaterials;
            for (int i = 0; i < liste.Length; i++)
                if (liste[i] != null && !liste[i].name.EndsWith("_Ic") && !liste[i].name.EndsWith("_Isik")) liste[i] = Kopya(liste[i], Doku);
            r.sharedMaterials = liste;
        }
    }

    static readonly Dictionary<(Material, Color), Material> renkliler = new Dictionary<(Material, Color), Material>();

    /// Dayanıklı zombi: aynı doku, kızıl ton. Aynı kıyafetin kızılları da tek materyali paylaşır.
    public void Boya(Color renk)
    {
        Giy();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Material[] liste = r.sharedMaterials;
            for (int i = 0; i < liste.Length; i++)
            {
                if (liste[i] == null || !liste[i].HasProperty("_BaseColor")) continue;
                if (!renkliler.TryGetValue((liste[i], renk), out Material m) || m == null)
                {
                    m = new Material(liste[i]) { name = liste[i].name + "_Dayanikli" };
                    m.SetColor("_BaseColor", liste[i].GetColor("_BaseColor") * renk);
                    renkliler[(liste[i], renk)] = m;
                }
                liste[i] = m;
            }
            r.sharedMaterials = liste;
        }
    }

    /// Materyalin bu dokuyu giyen ortak kopyası (sürü de kullanır).
    public static Material Kopya(Material asil, Texture2D doku)
    {
        if (kopyalar.TryGetValue((asil, doku), out Material m) && m != null) return m;
        m = new Material(asil) { name = asil.name + "_" + doku.name };
        m.SetTexture("_BaseMap", doku);
        if (m.IsKeywordEnabled("_EMISSION") && m.GetTexture("_EmissionMap") != null) m.SetTexture("_EmissionMap", doku);
        return kopyalar[(asil, doku)] = m;
    }
}
