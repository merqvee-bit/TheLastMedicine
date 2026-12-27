/// E ile kullanılan nesneler (ilaç, kapı). Etkilesim katmanındaki bir collider taşır.
public interface IEtkilesim
{
    /// Ekrandaki ipucu, ör. "İlacı al"
    string Ipucu { get; }
    void Kullan(Etkilesimci kullanan);
}
