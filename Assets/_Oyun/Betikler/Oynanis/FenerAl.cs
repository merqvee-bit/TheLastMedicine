using UnityEngine;

/// Hastanenin zemin katındaki el feneri (Isaret_Fener). E ile alınır.
public class FenerAl : MonoBehaviour, IEtkilesim
{
    public string Ipucu => "Feneri al";

    public void Kullan(Etkilesimci kullanan)
    {
        Fener fener = kullanan.GetComponent<Fener>();
        if (fener == null) return;
        fener.Al();
        kullanan.ElUzat();
        gameObject.SetActive(false);
    }
}
