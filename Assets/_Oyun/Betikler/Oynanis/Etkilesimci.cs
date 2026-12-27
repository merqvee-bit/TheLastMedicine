using UnityEngine;

/// Oyuncunun baktığı yakın nesneyi bulur (nişangah ışını), HUD'a ipucunu verir, E ile kullanır.
public class Etkilesimci : MonoBehaviour
{
    [SerializeField] Oyuncu oyuncu;
    [SerializeField] OyuncuKamera kameraKontrol;
    [SerializeField, Tooltip("Oyuncunun gözünden en fazla bu uzaklıktakiler (m)")] float menzil = 2.2f;

    /// Şu an bakılan nesne (yoksa null). HUD ipucu için okur.
    public IEtkilesim Hedef { get; private set; }

    /// Alınan eşyaya birinci şahısta sol el uzanır (Ilac, FenerAl, Bandaj, MermiKutusu çağırır).
    public void ElUzat()
    {
        if (kameraKontrol.BirinciSahis && kameraKontrol.Kollar != null) kameraKontrol.Kollar.EsyaAl();
    }

    void Update()
    {
        Hedef = OyunYoneticisi.OyunAkiyor && !Yakalama.Suruyor ? Bul() : null;
        if (Hedef != null && Girdi.Etkilesim) Hedef.Kullan(this);
    }

    IEtkilesim Bul()
    {
        Ray isin = kameraKontrol.Kamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
        float ileri = Mathf.Max(0, Vector3.Dot(oyuncu.Kafa.position - isin.origin, isin.direction));
        Vector3 bas = isin.origin + isin.direction * ileri;
        int maske = Katman.GorusKesen | (1 << Katman.Etkilesim);
        // Duvar arkasındaki nesne seçilmesin: önce gelen ilk şey etkileşim nesnesi olmalı.
        if (!Physics.Raycast(bas, isin.direction, out RaycastHit carpma, menzil + 0.5f, maske, QueryTriggerInteraction.Collide))
            return null;
        if (Vector3.Distance(carpma.point, oyuncu.Kafa.position) > menzil) return null;
        return carpma.collider.GetComponentInParent<IEtkilesim>();
    }
}
