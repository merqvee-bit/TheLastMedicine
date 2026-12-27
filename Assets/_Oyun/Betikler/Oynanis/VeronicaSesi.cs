using UnityEngine;

/// Veronica'nın oyundaki sözleri (ses_animasyon_sozlesme.md, A). Oyun prefabında durur; cümleler ve kayıtlar SesAyarlari.veronica'dadır.
/// Her söz en çok bir kez söylenir. Anne telsizdeyse bekler; beklemesi 5 sn'yi geçen söz atlanır. Kaydı yoksa yalnız yazı çıkar.
/// Açılış ve final sözlerini kendi sahneleri söyler (AcilisSahnesi, FinalSahnesi, KotuSon). Anahtar: FikirAyarlari.veronicaSozleri.
[DefaultExecutionOrder(-10)] // Telsiz'den önce: ilaç alınınca önce Veronica konuşur
public class VeronicaSesi : MonoBehaviour
{
    /// SesAyarlari.veronica'nın sırası
    public enum Soz { Acilis1, Acilis2, Cikis, Hastane, Karanlik, Mermi, Ilac, Final, Telsiz }
    static readonly Soz[] Oyundakiler = { Soz.Ilac, Soz.Cikis, Soz.Hastane, Soz.Karanlik, Soz.Mermi }; // aynı anda gelirse önceliği

    [SerializeField, Tooltip("Sırası bu kadar sn'de gelmeyen söz atlanır")] float enCokBekleme = 5f;

    static VeronicaSesi ornek;
    /// Veronica konuşuyor ya da ilaç sözünün sırası onda: telsiz başlamaz.
    public static bool TelsizBeklesin => ornek != null && FikirAyarlari.Aktif.veronicaSozleri && (ornek.Konusuyor || ornek.IlacSozuBekliyor);

    public AudioSource Ses { get; private set; }
    public bool Konusuyor => Time.time < bitis;
    public Soz? SonSoz { get; private set; }
    public int Soylenen { get; private set; }
    public int Atlanan { get; private set; }

    readonly float[] istek = new float[9]; // 0: gelmedi, artı: istendiği an, eksi: söylendi ya da atlandı
    float bitis;
    OyunYoneticisi oyun;
    Telsiz telsiz;
    Oyuncu oyuncu;
    Tabanca tabanca;

    bool IlacSozuBekliyor => oyun != null && oyun.IlacAlindi && istek[(int)Soz.Ilac] >= 0f;

    void Awake()
    {
        ornek = this;
        Ses = new GameObject("Ses_Veronica").AddComponent<AudioSource>();
        Ses.transform.SetParent(transform, false);
        Ses.playOnAwake = false;
    }

    void OnDestroy() { if (ornek == this) ornek = null; }

    void Start()
    {
        oyun = OyunYoneticisi.Ornek;
        telsiz = GetComponent<Telsiz>();
        GameObject o = GameObject.FindWithTag("Player");
        if (o == null) return;
        oyuncu = o.GetComponent<Oyuncu>();
        tabanca = o.GetComponent<Tabanca>();
    }

    /// Sözün satırı; kaydı olmayabilir.
    public static SesAyarlari.VeronicaSatiri Satir(Soz s) => Sesler.Ayar.veronica[(int)s];

    void Update()
    {
        if (oyun == null || oyuncu == null || !FikirAyarlari.Aktif.veronicaSozleri) return;
        if (oyun.Durum == OyunYoneticisi.Hal.Duraklatildi) return;
        if (oyun.Durum != OyunYoneticisi.Hal.Oynaniyor)
        {
            Ses.Stop();
            bitis = 0f;
            return;
        }

        int kat = Kat.Bul(oyuncu.transform.position);
        Iste(Soz.Cikis, Kat.Disarida(oyuncu.transform.position));
        Iste(Soz.Hastane, kat != Kat.Disari);
        Iste(Soz.Karanlik, kat == 2);
        Iste(Soz.Mermi, tabanca.Sarjordeki + tabanca.Yedek == 0);
        Iste(Soz.Ilac, oyun.IlacAlindi && !oyun.KesintiSuruyor);

        foreach (Soz s in Oyundakiler)
        {
            int i = (int)s;
            if (istek[i] <= 0f) continue;
            if (!Konusuyor && !telsiz.Konusuyor && !Yakalama.Suruyor && !oyun.KesintiSuruyor) Soyle(s);
            else if (Time.time - istek[i] > enCokBekleme) { istek[i] = -1f; Atlanan++; }
        }
    }

    void Iste(Soz s, bool zamani)
    {
        if (zamani && istek[(int)s] == 0f) istek[(int)s] = Mathf.Max(Time.time, 0.001f);
    }

    void Soyle(Soz s)
    {
        SesAyarlari.VeronicaSatiri satir = Satir(s);
        istek[(int)s] = -1f;
        SonSoz = s;
        Soylenen++;
        float sure = satir.klip != null ? satir.klip.length + 0.4f : Sesler.Ayar.veronicaYaziSuresi;
        if (satir.klip != null)
        {
            Ses.clip = satir.klip;
            Ses.volume = Sesler.Ayar.veronicaSeviyesi;
            Ses.Play();
        }
        bitis = Time.time + sure;
        Hud.VeronicaYazisi(satir.cumle, Mathf.Max(sure, Sesler.Ayar.veronicaYaziSuresi));
    }
}
