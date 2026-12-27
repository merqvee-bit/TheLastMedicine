using UnityEngine;

/// Vuruş hissi ve zombi parçalarının bütün sayıları tek dosyada (SAHNE.md, "Vuruş hissi").
/// Dosya: Prefablar/VurusAyarlari.asset. "Oynanışı Kur" yoksa oluşturur, varsa dokunmaz.
[CreateAssetMenu(menuName = "Oyun/Vuruş Ayarları", fileName = "VurusAyarlari")]
public class VurusAyarlari : ScriptableObject
{
    [Header("Ateş")]
    [Tooltip("Kameranın her atışta yukarı kalkışı (derece)")] public float kameraGeriTepme = 1.4f;
    [Tooltip("Geri tepmenin yerine dönüş hızı (derece/sn)")] public float kameraDonusHizi = 14f;
    [Tooltip("Kolların geri kayışı (m) ve yukarı dönüşü (derece)")] public float kolGeriKayma = 0.05f;
    public float kolGeriDonme = 7f;
    [Tooltip("Kolların yerine dönüş hızı (1/sn)")] public float kolDonusHizi = 12f;
    [Tooltip("Kovanın yana fırlama hızı (m/sn)")] public float kovanHizi = 1.8f;

    [Header("İsabet")]
    [Tooltip("Vurulan parçanın beyaz parlama süresi (sn)")] public float parlamaSuresi = 0.06f;
    [Tooltip("Vuruş noktasında çıkan kare sayısı")] public int kanParcacigi = 7;
    public int tozParcacigi = 5;
    public int kivilcimParcacigi = 6;
    public Color kanRengi = new Color(0.28f, 0.03f, 0.02f);
    public Color tozRengi = new Color(0.55f, 0.52f, 0.46f);
    public Color kivilcimRengi = new Color(1f, 0.8f, 0.35f);
    [Tooltip("Zombinin mermi yönünde geri itilmesi (m)")] public float zombiGeriItme = 0.3f;
    [Tooltip("Vurulan zombinin yavaşlayıp sendelediği süre (sn)")] public float sendelemeSuresi = 0.25f;

    [Header("Sarsıntı (0-1) ve donma")]
    [Tooltip("Kapalıysa hiçbir şey sarsmaz. Oyuncu duraklatma ekranında T ile de değiştirir.")] public bool sarsinti = true;
    public float atesSarsintisi = 0.08f;
    public float hasarSarsintisi = 0.35f;
    public float kopmaSarsintisi = 0.15f;
    [Tooltip("Parça koptuğunda oyunun kısa donması (sn, en çok 0,05)")] public float kopmaDonmasi = 0.03f;
    [Tooltip("Zombi öldüğünde donma (sn, en çok 0,05)")] public float olumDonmasi = 0.05f;

    [Header("Kırıklar")]
    [Tooltip("Kopan parçanın kırıkları kaç sn sonra kalkar")] public float kirikOmru = 6f;
    [Tooltip("Aynı anda en çok kırık (havuz)")] public int azamiKirik = 60;
    [Tooltip("Zombi ölünce: açıksa yalnız son vurulan parça kırıklarına ayrılır, kalan uzuvlar bütün düşer (havuz çabuk dolmaz); kapalıysa her parça kırıklarına ayrılır")]
    public bool olumdeButunUzuv = true;
    public float kirikHizi = 3.5f;
    [Tooltip("Kopma yerinden çıkan kan karesi sayısı")] public int kopmaParcacigi = 14;

    [System.Serializable]
    public struct Parca
    {
        public string ad;
        [Tooltip("Parçanın canı (hasar çarpandan sonra düşülür)")] public float can;
        [Tooltip("Bu parçaya gelen mermi hasarının çarpanı")] public float carpan;
        [Tooltip("Koparsa zombi ölür")] public bool olumcul;
        [Tooltip("Geçici gövdede kaç kırığa bölünür")] public int kirik;
    }

    [Header("Zombi parçaları (toplam can Zombi prefabındaki Can'da: 60)")]
    public Parca[] parcalar =
    {
        new Parca { ad = "Kafa",         can = 20, carpan = 2f,   olumcul = true,  kirik = 4 },
        new Parca { ad = "Govde",        can = 55, carpan = 0.8f, olumcul = true,  kirik = 6 },
        new Parca { ad = "Kalca",        can = 45, carpan = 0.8f, olumcul = true,  kirik = 3 },
        new Parca { ad = "Kol_Ust_L",    can = 25, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Kol_Ust_R",    can = 25, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Kol_Alt_L",    can = 18, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Kol_Alt_R",    can = 18, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Bacak_Ust_L",  can = 30, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Bacak_Ust_R",  can = 30, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Bacak_Alt_L",  can = 25, carpan = 1f,   olumcul = false, kirik = 2 },
        new Parca { ad = "Bacak_Alt_R",  can = 25, carpan = 1f,   olumcul = false, kirik = 2 },
    };

    [Header("Kol ve bacak kaybı")]
    [Tooltip("İki kol da yoksa ısırma hasarı ve menzili")] public float isirmaHasari = 7f;
    public float isirmaMenzili = 1.0f;
    [Tooltip("Bir bacak koparsa hız çarpanı; iki bacakta bunun yarısı")] public float bacaksizHiz = 0.45f;

    public Parca ParcaBul(string ad)
    {
        foreach (Parca p in parcalar) if (p.ad == ad) return p;
        return new Parca { ad = ad, can = 25, carpan = 1, kirik = 2 };
    }

    static VurusAyarlari varsayilan;
    /// Sahnedeki VurusEfektleri'nin ayarı; yoksa varsayılan sayılar.
    public static VurusAyarlari Aktif
    {
        get
        {
            if (VurusEfektleri.Ornek != null && VurusEfektleri.Ornek.Ayarlar != null) return VurusEfektleri.Ornek.Ayarlar;
            if (varsayilan == null) varsayilan = CreateInstance<VurusAyarlari>();
            return varsayilan;
        }
    }
}
