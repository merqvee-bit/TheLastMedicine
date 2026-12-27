using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Annenin telsiz cümleleri. Oyun prefabında durur; cümleler, süreleri ve kayıtları SesAyarlari dosyasındadır.
/// Kalan süre bir cümlenin değerine inince o cümle sıraya girer; ilaç alınınca son cümle girer.
/// Bir cümle bitmeden yenisi başlamaz. Cümle çalarken ekranda yazı olarak da çıkar. Baştaki ve sondaki bip ile cızırtı
/// kaydın içindedir (Araclar/ses_uret/telsiz_isle.py ekler); kod ayrıca bip çalmaz.
/// Kaydı (klibi) olmayan cümle atlanır: ses, bip ve yazı çıkmaz. Kayıt Sesler/Telsiz'e S_Telsiz_Anne_01..11 adıyla
/// konup "Oynanışı Kur" çalıştırılınca kod değişmeden çalar.
public class Telsiz : MonoBehaviour
{
    public AudioSource Ses { get; private set; }
    public AudioSource Cizirti { get; private set; }
    /// En son söylenen cümlenin sırası (-1: henüz yok), söylenen ve kaydı olmadığı için atlanan cümle sayısı.
    public int SonCumle { get; private set; } = -1;
    public int Soylenen { get; private set; }
    public int Atlanan { get; private set; }
    public bool Konusuyor { get; private set; }

    readonly Queue<int> sira = new Queue<int>();
    bool[] tetiklendi;
    OyunYoneticisi oyun;

    void Awake()
    {
        Ses = Kaynak("Telsiz_Ses", false);
        Cizirti = Kaynak("Telsiz_Cizirti", true);
        Cizirti.clip = Sesler.Ayar.telsizCizirti;
        Cizirti.volume = Sesler.Ayar.cizirtiSeviyesi;
    }

    void Start()
    {
        oyun = OyunYoneticisi.Ornek;
        tetiklendi = new bool[Sesler.Ayar.telsiz.Length];
    }

    void Update()
    {
        if (oyun == null) return;
        if (oyun.Durum == OyunYoneticisi.Hal.Kazanildi || oyun.Durum == OyunYoneticisi.Hal.Kaybedildi || oyun.Durum == OyunYoneticisi.Hal.Final || oyun.Durum == OyunYoneticisi.Hal.KotuSon)
        {
            // Oyun bitti: telsiz susar.
            if (Konusuyor) { StopAllCoroutines(); Ses.Stop(); Cizirti.Stop(); Konusuyor = false; }
            sira.Clear();
            return;
        }
        if (oyun.Durum != OyunYoneticisi.Hal.Oynaniyor || oyun.KesintiSuruyor) return; // F7: sessizlikte telsiz de susar

        SesAyarlari a = Sesler.Ayar;
        for (int i = 0; i < a.telsiz.Length; i++)
        {
            SesAyarlari.TelsizSatiri s = a.telsiz[i];
            bool zamani = s.kalanSure >= 0 ? oyun.KalanSure <= s.kalanSure : oyun.IlacAlindi;
            if (tetiklendi[i] || !zamani) continue;
            tetiklendi[i] = true;
            if (s.klip == null && !a.kayitsizAltYazi) Atlanan++;
            else sira.Enqueue(i);
        }
        if (!Konusuyor && sira.Count > 0 && !VeronicaSesi.TelsizBeklesin) StartCoroutine(Soyle(sira.Dequeue()));
    }

    IEnumerator Soyle(int i)
    {
        SesAyarlari a = Sesler.Ayar;
        SesAyarlari.TelsizSatiri s = a.telsiz[i];
        Konusuyor = true;
        SonCumle = i;
        Soylenen++;
        Hud.AltYazi(s.cumle, s.klip == null ? a.altYaziSuresi : Mathf.Max(a.altYaziSuresi, s.klip.length + 0.5f));

        if (s.klip == null) yield return new WaitForSeconds(a.altYaziSuresi); // yalnız yazı (kayitsizAltYazi açıksa)
        else
        {
            Ses.clip = s.klip;
            Ses.volume = a.telsizSeviyesi;
            Ses.Play();
            yield return new WaitForSeconds(Mathf.Max(s.klip.length, a.altYaziSuresi));
            // Süreli son cümleden sonra cızırtı biraz sürer ve kesilir (bağlantı koptu).
            if (SonSureli(i) && Cizirti.clip != null)
            {
                Cizirti.Play();
                yield return new WaitForSeconds(a.cizirtiSuresi);
                Cizirti.Stop();
            }
        }
        Konusuyor = false;
    }

    // Süreye bağlı cümlelerin sonuncusu mu (kalan süresi en küçük olan)?
    static bool SonSureli(int i)
    {
        SesAyarlari.TelsizSatiri[] t = Sesler.Ayar.telsiz;
        if (t[i].kalanSure < 0) return false;
        foreach (SesAyarlari.TelsizSatiri s in t)
            if (s.kalanSure >= 0 && s.kalanSure < t[i].kalanSure) return false;
        return true;
    }

    AudioSource Kaynak(string ad, bool dongu)
    {
        AudioSource s = new GameObject(ad).AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false;
        s.loop = dongu;
        return s;
    }
}
