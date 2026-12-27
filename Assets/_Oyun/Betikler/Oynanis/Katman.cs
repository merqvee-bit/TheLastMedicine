using UnityEngine;

/// SAHNE.md'deki katmanlara adıyla erişim. Katman numarası kodda yazılmaz.
public static class Katman
{
    public static int Zemin => LayerMask.NameToLayer("Zemin");
    public static int Engel => LayerMask.NameToLayer("Engel");
    public static int Oyuncu => LayerMask.NameToLayer("Oyuncu");
    public static int Dusman => LayerMask.NameToLayer("Dusman");
    public static int Kirilabilir => LayerMask.NameToLayer("Kirilabilir");
    public static int Mermi => LayerMask.NameToLayer("Mermi");
    public static int Etkilesim => LayerMask.NameToLayer("Etkilesim");
    /// Birinci şahıs kolları: yalnız üst kamera çizer. "FPKollar" katmanı yoksa TransparentFX kullanılır.
    public static int FP => LayerMask.NameToLayer("FPKollar") >= 0 ? LayerMask.NameToLayer("FPKollar") : 1;

    /// Görüşü ve kamerayı kesen her şey: yer, bina, eşya, kırılmamış barikat.
    public static int GorusKesen => LayerMask.GetMask("Default", "Zemin", "Engel", "Kirilabilir");

    /// Nişan ışınının çarpabileceği her şey (oyuncu, mermi ve etkileşim alanları hariç).
    public static int NisanAlinan => GorusKesen | LayerMask.GetMask("Dusman");
}
