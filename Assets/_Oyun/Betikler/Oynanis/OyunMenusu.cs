using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Ana menü, kontroller ekranı, duraklatma ve bitiş ekranı. Hangi ekranın açık olduğunu oyunun durumundan çıkarır.
/// Klavye: W/S ya da ok tuşları seçer, Enter onaylar, Esc ya da Backspace geri döner.
/// Fare: satırın üstüne gelmek seçer, basmak onaylar (MenuSatiri). Boş yere tıklamak bir şey yapmaz.
/// Seçilen iş karenin sonunda (LateUpdate) çalışır: aynı tuş ya da tık o karede oyuna geçmez (ateş etmez, yeniden duraklatmaz).
public class OyunMenusu : MonoBehaviour
{
    public enum Ekran { Yok, Ana, Kontroller, Duraklat, Bitis }

    [SerializeField] GameObject anaEkran;
    [SerializeField] GameObject kontrollerEkrani;
    [SerializeField] GameObject duraklatEkrani;
    [SerializeField] GameObject bitisEkrani;
    [SerializeField, Tooltip("Ana menünün solundaki koyu geçiş (yazı okunsun diye). Dokusu kodla üretilir.")] Image solGecis;
    [SerializeField] MenuKamera kamera;

    public Ekran Acik { get; private set; }
    /// "Başla" seçildi, oyuna geçiliyor (menü müziği bunu görünce söner).
    public bool Basliyor => basliyor;
    public MenuSatiri SeciliSatir => secili >= 0 && secili < satirlar.Count ? satirlar[secili] : null;
    public IReadOnlyList<MenuSatiri> Satirlar => satirlar;

    readonly List<MenuSatiri> satirlar = new List<MenuSatiri>();
    OyunYoneticisi oyun;
    OyunYoneticisi.Hal sonDurum;
    Ekran donus = Ekran.Ana;   // Kontroller ekranı kapanınca dönülecek yer
    MenuSatiri bekleyen;       // bu karede seçilen iş
    int secili;
    bool ilkKare = true, basliyor;

    void Awake()
    {
        if (solGecis != null) solGecis.sprite = YatayGecis();
        // Tarayıcıda oyundan çıkılmaz: sekme kapatılır.
        if (Application.platform == RuntimePlatform.WebGLPlayer)
            foreach (MenuSatiri s in GetComponentsInChildren<MenuSatiri>(true))
                if (s.Is == MenuSatiri.Eylem.Cikis) s.gameObject.SetActive(false);
        foreach (GameObject e in new[] { anaEkran, kontrollerEkrani, duraklatEkrani, bitisEkrani })
            if (e != null) e.SetActive(false);
    }

    void Start() => oyun = OyunYoneticisi.Ornek;

    void Update()
    {
        if (oyun == null) return;
        OyunYoneticisi.Hal durum = oyun.Durum;
        if (ilkKare || durum != sonDurum)
        {
            // Durumun değiştiği karede girdi okunmaz: duraklatan Esc aynı karede "devam" sayılmasın.
            ilkKare = false;
            sonDurum = durum;
            Ac(EkranSec(durum));
            return;
        }
        if (Acik == Ekran.Yok) return;

        bool etkin = Acik != Ekran.Bitis || oyun.YenidenBaslatilabilir;
        foreach (MenuSatiri s in satirlar)
        {
            s.Etkin = etkin;
            if (s.Is == MenuSatiri.Eylem.Sarsinti) s.Metin = "Ekran sarsıntısı: " + (VurusEfektleri.SarsintiAcik ? "AÇIK" : "KAPALI");
        }
        if (!etkin) { bekleyen = null; return; }

        if (Girdi.MenuAsagi) Sec(secili + 1, true);
        else if (Girdi.MenuYukari) Sec(secili - 1, true);

        if (Girdi.MenuOnay) bekleyen = SeciliSatir;
        else if (Girdi.MenuGeri) Geri();
        else if (Girdi.YenidenBaslat && (Acik == Ekran.Duraklat || Acik == Ekran.Bitis)) bekleyen = Bul(MenuSatiri.Eylem.YenidenBaslat);
        else if (Girdi.Sarsinti && Acik == Ekran.Duraklat) bekleyen = Bul(MenuSatiri.Eylem.Sarsinti);
    }

    void LateUpdate()
    {
        if (bekleyen == null) return;
        MenuSatiri s = bekleyen;
        bekleyen = null;
        if (s.isActiveAndEnabled && s.Etkin) Calistir(s.Is);
    }

    Ekran EkranSec(OyunYoneticisi.Hal durum)
    {
        switch (durum)
        {
            case OyunYoneticisi.Hal.Baslamadi: return basliyor ? Ekran.Yok : Ekran.Ana;
            case OyunYoneticisi.Hal.Duraklatildi: return Ekran.Duraklat;
            case OyunYoneticisi.Hal.Kazanildi:
            case OyunYoneticisi.Hal.Kaybedildi: return Ekran.Bitis;
            default: return Ekran.Yok;
        }
    }

    void Ac(Ekran ekran, MenuSatiri.Eylem ilkSecim = MenuSatiri.Eylem.Basla)
    {
        Acik = ekran;
        bekleyen = null;
        Goster(anaEkran, ekran == Ekran.Ana);
        Goster(kontrollerEkrani, ekran == Ekran.Kontroller);
        Goster(duraklatEkrani, ekran == Ekran.Duraklat);
        Goster(bitisEkrani, ekran == Ekran.Bitis);

        satirlar.Clear();
        GameObject kok = ekran == Ekran.Ana ? anaEkran : ekran == Ekran.Kontroller ? kontrollerEkrani
                       : ekran == Ekran.Duraklat ? duraklatEkrani : ekran == Ekran.Bitis ? bitisEkrani : null;
        if (kok == null) return;
        foreach (MenuSatiri s in kok.GetComponentsInChildren<MenuSatiri>(false)) satirlar.Add(s);
        int ilk = satirlar.FindIndex(s => s.Is == ilkSecim);
        Sec(ilk < 0 ? 0 : ilk, false);
    }

    // Uçta durur, başa sarmaz: W'ye basılı tutan oyuncu "Başla"dan aşağı atlamaz.
    void Sec(int sira, bool sesli)
    {
        if (satirlar.Count == 0) return;
        sira = Mathf.Clamp(sira, 0, satirlar.Count - 1);
        if (sesli && sira != secili) Sesler.Arayuz(Sesler.Ayar.uiGezin);
        secili = sira;
        for (int i = 0; i < satirlar.Count; i++) satirlar[i].Secili = i == secili;
    }

    public void FareyleSec(MenuSatiri satir)
    {
        int sira = satirlar.IndexOf(satir);
        if (sira >= 0 && satir.Etkin) Sec(sira, true);
    }

    public void FareyleOnayla(MenuSatiri satir)
    {
        if (!satirlar.Contains(satir) || !satir.Etkin) return;
        FareyleSec(satir);
        bekleyen = satir;
    }

    MenuSatiri Bul(MenuSatiri.Eylem eylem) => satirlar.Find(s => s.Is == eylem);

    void Geri()
    {
        if (Acik == Ekran.Kontroller) bekleyen = Bul(MenuSatiri.Eylem.Geri);
        else if (Acik == Ekran.Duraklat) bekleyen = Bul(MenuSatiri.Eylem.Devam);
    }

    void Calistir(MenuSatiri.Eylem eylem)
    {
        // Geri dönen satırlar (Geri, Devam) ayrı sesle; menü sesleri duraklatmada da çalar.
        bool geri = eylem == MenuSatiri.Eylem.Geri || eylem == MenuSatiri.Eylem.Devam;
        Sesler.Arayuz(geri ? Sesler.Ayar.uiGeri : Sesler.Ayar.uiSec);
        switch (eylem)
        {
            case MenuSatiri.Eylem.Basla:
                // Fare kilidi tık ya da tuş anında istenir (tarayıcı başka zaman vermez).
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                basliyor = true;
                Ac(Ekran.Yok);
                if (kamera != null) kamera.OyunaGec(oyun.Basla);
                else oyun.Basla();
                break;
            case MenuSatiri.Eylem.Kontroller:
                donus = Acik;
                Ac(Ekran.Kontroller, MenuSatiri.Eylem.Geri);
                break;
            case MenuSatiri.Eylem.Geri:
                Ac(donus, MenuSatiri.Eylem.Kontroller);
                break;
            case MenuSatiri.Eylem.Devam: oyun.DevamEt(); break;
            case MenuSatiri.Eylem.YenidenBaslat: oyun.YenidenBaslat(); break;
            case MenuSatiri.Eylem.AnaMenu: oyun.AnaMenuyeDon(); break;
            case MenuSatiri.Eylem.Sarsinti: VurusEfektleri.SarsintiAcik = !VurusEfektleri.SarsintiAcik; break;
            case MenuSatiri.Eylem.Cikis: Application.Quit(); break;
        }
    }

    static void Goster(GameObject o, bool goster)
    {
        if (o != null && o.activeSelf != goster) o.SetActive(goster);
    }

    // Solda koyu, sağa doğru saydamlaşan doku: başlık kutusuz okunur, sahnenin sağı açık kalır.
    static Sprite YatayGecis()
    {
        const int en = 64;
        Texture2D doku = new Texture2D(en, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < en; x++)
            doku.SetPixel(x, 0, new Color(1, 1, 1, Mathf.SmoothStep(1f, 0f, x / (en - 1f))));
        doku.Apply();
        return Sprite.Create(doku, new Rect(0, 0, en, 1), new Vector2(0.5f, 0.5f));
    }
}
