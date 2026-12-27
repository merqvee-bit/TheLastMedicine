using UnityEngine;

/// Kapının dönen kanadı: nişangah kanada gelince de kapı seçilir (Kapi takar).
public class KapiKanadi : MonoBehaviour, IEtkilesim
{
    public Kapi Kapi { get; set; }
    public string Ipucu => Kapi.Ipucu;
    public void Kullan(Etkilesimci kullanan) => Kapi.Kullan(kullanan);
}
