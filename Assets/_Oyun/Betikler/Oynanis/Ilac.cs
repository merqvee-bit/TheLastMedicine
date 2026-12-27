using UnityEngine;

/// Hastanenin ilaç odasındaki son ilaç. E ile alınır; görev "eve dön"e geçer.
public class Ilac : MonoBehaviour, IEtkilesim
{
    public string Ipucu => "İlacı al";

    public void Kullan(Etkilesimci kullanan)
    {
        Sesler.Cal(Sesler.Ayar.ilacAl);
        kullanan.ElUzat();
        if (OyunYoneticisi.Ornek != null) OyunYoneticisi.Ornek.IlacAl();
        gameObject.SetActive(false);
    }
}
