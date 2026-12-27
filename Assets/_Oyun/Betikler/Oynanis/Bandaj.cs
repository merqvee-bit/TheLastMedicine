using UnityEngine;

/// Yerdeki bandaj (fikir F4). E ile kullanılır, hemen can verir. Can doluyken harcanmaz.
public class Bandaj : MonoBehaviour, IEtkilesim
{
    [SerializeField] SesGrubu ses = new SesGrubu(0.7f);

    Can can;

    void Start()
    {
        GameObject o = GameObject.FindWithTag("Player");
        if (o != null) can = o.GetComponent<Can>();
    }

    bool Dolu => can == null || can.Deger >= can.Azami;

    public string Ipucu => Dolu ? "Bandaj (canın dolu)" : "Bandajı kullan";

    public void Kullan(Etkilesimci kullanan)
    {
        if (Dolu || can.Olu) return;
        float once = can.Deger;
        can.Iyiles(FikirAyarlari.Aktif.bandajCani);
        Hud.Bildir($"+{Mathf.RoundToInt(can.Deger - once)} can");
        Sesler.Cal(ses);
        kullanan.ElUzat();
        gameObject.SetActive(false);
    }
}
