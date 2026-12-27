using UnityEngine;

/// Sandıktan düşen, girilen evde ya da yolun üstünde duran mermi kutusu. Oyuncu üstünden geçince ya da E ile yedek mermi verir.
/// Karanlıkta görünsün diye yavaşça döner ve hafif parlar.
public class MermiKutusu : MonoBehaviour, IEtkilesim
{
    [SerializeField, Tooltip("Yalnız FikirAyarlari.bolMermi kapalıyken")] int mermi = 12;
    [SerializeField] float donmeHizi = 90f;

    /// Bu oyuncuya kaç mermi verir (F6): mermisi azken kutu dolu, çokken az.
    public int Verilecek(Tabanca t)
    {
        FikirAyarlari a = FikirAyarlari.Aktif;
        int dolu = a.bolMermi ? a.kutuMermisi : mermi;
        return a.mermiAyari && t.Sarjordeki + t.Yedek >= a.mermiEsigi ? Mathf.Min(a.azMermi, dolu) : dolu;
    }

    void Update() => transform.Rotate(0, donmeHizi * Time.deltaTime, 0);

    void OnTriggerEnter(Collider diger)
    {
        Tabanca tabanca = diger.GetComponentInChildren<Tabanca>();
        if (tabanca != null) Al(tabanca);
    }

    public string Ipucu => "Mermiyi al";
    public void Kullan(Etkilesimci kullanan)
    {
        kullanan.ElUzat(); // üstünden geçince uzanmaz
        Al(kullanan.GetComponent<Tabanca>());
    }

    void Al(Tabanca tabanca)
    {
        int adet = Verilecek(tabanca);
        tabanca.MermiEkle(adet);
        Sesler.Cal(Sesler.Ayar.mermiAl);
        Hud.Bildir($"+{adet} mermi");
        Destroy(gameObject);
    }
}
