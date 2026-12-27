using UnityEngine;

/// Veronica'nın el feneri. Hastanenin zemin katında bulunur (FenerAl); T ile açılıp kapanır, alınınca açık başlar.
/// Işık, bakış yönünü izlesin diye Kafa'nın çocuğudur; gölgesizdir (Web bütçesi) ve nesne başına 8 ışık sınırına dahildir.
/// Fener bulunmadan da oyun oynanabilir: 2. kat yalnız loştur.
public class Fener : MonoBehaviour
{
    [SerializeField, Tooltip("Kafa'nın altındaki gölgesiz spot")] Light isik;

    public bool Var { get; private set; }
    public bool Acik { get; private set; }
    public Light Isik => isik;

    void Awake() => Uygula();

    void Update()
    {
        // Duraklatma ekranında T sarsıntı kısayoludur: fener yalnız oyun akarken dinler.
        if (!Var || !OyunYoneticisi.OyunAkiyor || !Girdi.Fener) return;
        Acik = !Acik;
        Uygula();
        Sesler.Cal(Sesler.Ayar.fenerTus);
    }

    public void Al()
    {
        if (Var) return;
        Var = Acik = true;
        Uygula();
        Sesler.Cal(Sesler.Ayar.fenerAl);
        Hud.Bildir("Feneri aldın   [T] aç / kapat");
    }

    void Uygula()
    {
        if (isik != null) isik.enabled = Var && Acik;
    }
}
