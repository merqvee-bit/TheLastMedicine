using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

/// Kaybedince oynayan kötü son (Belgeler/Notlar/ses_animasyon_sozlesme.md, C); sonra bilinen kaybetme ekranı gelir.
/// Can bitince: düşme, karanlık, kalp durur, telsizden anne seslenir; gözler yerde açılır, Veronica ayağa kalkar ve
/// evine doğru sendeleyerek yürür (o da onlardan biri oldu). Süre bitince: annenin nefesi durur, kamera
/// yanındaki telsize döner, Veronica seslenir, cevap yoktur; bir kez daha seslenir, telsiz cızırdayıp söner.
/// E ya da Boşluk geçer. OyunYoneticisi "KotuSon" durumundayken çalışır. Anahtarlar: FikirAyarlari.kotuSon ve olmeDususu.
/// Oda kadrajı, oyunun adı ve geçme yazısı FinalSahnesi'nindir.
public class KotuSon : MonoBehaviour
{
    public enum Asama { Yok, Dusme, Karanlik, Uyanma, Sokak, Oda, Yazi }

    [Header("Can bitince (sn)")]
    [SerializeField] float dusme = 1.5f;
    [SerializeField, Tooltip("Karanlık: kalp yavaşlar, durur; sonra annenin sesi")] float karanlik = 3.6f;
    [SerializeField, Tooltip("Kalbin durduğu an (düşmenin başından)")] float kalpDurma = 2.8f;
    [SerializeField] float uyanma = 3f;
    [SerializeField, Tooltip("Evine doğru yürüyüş")] float sokak = 3.2f;
    [SerializeField] Color anneRengi = new Color(0.95f, 0.75f, 0.4f), veronicaRengi = new Color(0.86f, 0.84f, 0.78f);
    [SerializeField] string anneSozu = "Veronica... neredesin kızım?";

    [Header("Süre bitince (sn)")]
    [SerializeField, Tooltip("Oyundan karanlığa geçiş")] float gecis = 0.8f;
    [SerializeField, Tooltip("Son soluğun bittiği, kameranın telsize döndüğü ve Veronica'nın seslendiği an")] Vector3 odaAnlari = new Vector3(3.6f, 4.6f, 5.6f);
    [SerializeField, Tooltip("Sözden sonra hiçbir sesin olmadığı an")] float cevapsizlik = 1.5f;
    [SerializeField, Tooltip("Cızırtının başlaması ile ikinci \"Anne?..\" arası")] float ikinciOncesi = 0.5f;
    [SerializeField, Tooltip("Cızırtı ve telsizin ışığı bu sürede söner")] float sonme = 1.2f;
    [SerializeField, Tooltip("Telsiz söndükten sonra yavaş karartma")] float sonKarartma = 1.5f;
    [SerializeField, Tooltip("Kaydı SesAyarlari.veronicaTelsiz2; yoksa bu söz atlanır")] string ikinciSoz = "Anne?..";

    [Header("Son yazı (sn)")]
    [SerializeField] float yaziSuresi = 1.4f;

    [Header("Bulanık, yeşilimsi görüş")]
    [SerializeField] Color gorusRengi = new Color(0.62f, 0.92f, 0.5f, 0.8f);
    [SerializeField, Tooltip("Görüntünün yüksekliği (piksel); çizilen resim bunun üçte birine küçültülür: bulanıklık")] int gorusYuksekligi = 288;

    [Header("Kurulumun bağladıkları")]
    [SerializeField] FinalSahnesi final;
    [SerializeField, Tooltip("Sokaktaki yürüyüşün başı ve sonu, yerde (dünya)")] Vector3 sokakBasi, sokakSonu;
    [SerializeField, Tooltip("Yürürken bakılan yer: evin kapısı (dünya)")] Vector3 evKapisi;
    [SerializeField] Text yazi;
    [SerializeField, Tooltip("Ekranı karartan siyah resim (MenuKamera ile ortak)")] Image perde;
    [SerializeField, Tooltip("Bulanık görüntünün çizildiği yer")] RawImage gorus;

    public Asama Simdi { get; private set; }
    public AudioSource Kalp { get; private set; }
    public AudioSource Ses { get; private set; }
    public AudioSource Cizirti { get; private set; }
    /// Telsizin ışığı (1: yanıyor, 0: söndü)
    public float TelsizIsigi { get; private set; } = 1f;

    Oyuncu oyuncu;
    OyuncuKamera kontrol;
    Camera kam, bulanik;
    RenderTexture[] ufak;
    Action bitince;
    Coroutine akis;
    bool olum, uzun;
    float basladi, oyunAcisi;

    void Awake()
    {
        Kalp = Kaynak("Ses_Kalp");
        Ses = Kaynak("Ses_KotuSon");
        Cizirti = Kaynak("Ses_KotuSon_Cizirti");
        Cizirti.loop = true;
        yazi.text = "";
        gorus.enabled = false;
    }

    AudioSource Kaynak(string ad)
    {
        AudioSource s = new GameObject(ad).AddComponent<AudioSource>();
        s.transform.SetParent(transform, false);
        s.playOnAwake = false;
        s.ignoreListenerPause = true; // odada ortam sesleri susar, bunlar duyulur
        return s;
    }

    /// Bu nedenle kaybedilince gösterilecek bir şey var mı
    public static bool Var(bool olum) => FikirAyarlari.Aktif.kotuSon || (olum && FikirAyarlari.Aktif.olmeDususu);

    /// Kötü sonu oynatır, sonunda (ya da geçilince) "bitince"yi çağırır. olum: can bitti; değilse süre bitti.
    public void Basla(bool olum, Action bitince)
    {
        this.bitince = bitince;
        this.olum = olum;
        uzun = FikirAyarlari.Aktif.kotuSon;
        GameObject o = GameObject.FindWithTag("Player");
        oyuncu = o.GetComponent<Oyuncu>();
        kontrol = o.GetComponent<OyuncuKamera>();
        kam = kontrol.Kamera;
        oyunAcisi = kam.fieldOfView;
        basladi = Time.unscaledTime;
        if (uzun) final.IpucuGoster(true);
        akis = StartCoroutine(Akis());
    }

    void Update()
    {
        // Ölürken basılan tuş (E, Boşluk) yanlışlıkla geçmesin diye biraz bekler.
        if (Simdi != Asama.Yok && Girdi.Gec && Time.unscaledTime - basladi > 0.8f) Bitir();
    }

    IEnumerator Akis()
    {
        if (olum)
        {
            Simdi = Asama.Dusme;
            if (uzun) StartCoroutine(KalpDurur());
            if (FikirAyarlari.Aktif.olmeDususu) yield return Dus();
            else yield return Zaman(gecis, t => Perde(t / gecis));
            Perde(1f);
            if (uzun) { SahneyiAl(); yield return OlumSonu(); }
        }
        else
        {
            Simdi = Asama.Oda;
            yield return Zaman(gecis, t => Perde(t / gecis));
            SahneyiAl();
            yield return OdaSonu();
        }
        if (uzun) yield return Yazi();
        Bitir();
    }

    // Şehir boşalır, kamera oyuncudan alınır.
    void SahneyiAl()
    {
        FinalSahnesi.ZombileriKapat();
        kontrol.SahneyeVer();
        kam.fieldOfView = oyunAcisi;
    }

    // ---- Can bitince ----

    // Kafa yana ve yere düşer; kamera, kollar ve fener onun çocuğudur. Boş olan yana düşülür.
    IEnumerator Dus()
    {
        if (!kontrol.BirinciSahis) kontrol.Gorunum(true);
        Transform kafa = oyuncu.Kafa;
        Vector3 ilk = kafa.localPosition;
        Quaternion ilkDonus = kafa.localRotation;
        float yan = BosYan(oyuncu.transform.position, oyuncu.transform.right);
        Vector3 son = new Vector3(yan * 0.4f, 0.22f, 0.1f);
        Quaternion sonDonus = Quaternion.Euler(-4f, yan * 6f, -Mathf.Sign(yan == 0 ? 1 : yan) * 78f);
        const float yere = 0.85f; // yere değdiği an
        bool carpti = false;
        yield return Zaman(dusme, t =>
        {
            float s = Mathf.Clamp01(t / yere), agir = s * s;
            kafa.localPosition = Vector3.Lerp(ilk, son, agir);
            kafa.localRotation = Quaternion.Slerp(ilkDonus, sonDonus, Mathf.SmoothStep(0, 1, s));
            // Yere değince küçük bir sekme
            if (t > yere) kafa.localPosition += Vector3.up * (0.05f * Mathf.Sin(Mathf.Clamp01((t - yere) / 0.22f) * Mathf.PI));
            if (t > yere && !carpti)
            {
                carpti = true;
                if (VurusEfektleri.Ornek != null) VurusEfektleri.Ornek.Sars(0.6f);
            }
            if (kontrol.Kollar != null) kontrol.Kollar.Dusus = agir;
            Perde(Mathf.InverseLerp(yere + 0.05f, dusme, t));
        });
    }

    // Kaydı (S_Kalp_Durma) varsa o, yoksa kritik nabız yavaşlayarak çalar.
    IEnumerator KalpDurur()
    {
        SesAyarlari a = Sesler.Ayar;
        bool kayit = a.kalpDurma != null;
        Kalp.clip = kayit ? a.kalpDurma : a.nabizKritik != null ? a.nabizKritik : a.nabiz;
        if (Kalp.clip == null) yield break;
        Kalp.loop = !kayit;
        Kalp.pitch = 1f;
        Kalp.volume = a.nabizSeviyesi.y;
        Kalp.Play();
        if (kayit) yield break;
        yield return Zaman(kalpDurma, t =>
        {
            float s = t / kalpDurma;
            Kalp.pitch = Mathf.Lerp(1f, 0.38f, s);
            Kalp.volume = a.nabizSeviyesi.y * Mathf.Clamp01((1f - s) * 3f);
        });
        Kalp.Stop();
    }

    IEnumerator OlumSonu()
    {
        SesAyarlari a = Sesler.Ayar;
        Simdi = Asama.Karanlik;
        float bekle = Mathf.Max(0f, kalpDurma - dusme) + 0.2f;
        yield return new WaitForSeconds(bekle);
        float soz = Mathf.Max(karanlik - bekle, 2f);
        if (a.telsizKotuSon != null)
        {
            Cal(a.telsizKotuSon, a.telsizSeviyesi);
            soz = Mathf.Max(soz, a.telsizKotuSon.length + 0.2f);
        }
        yazi.color = anneRengi;
        yazi.text = anneSozu;
        yield return new WaitForSeconds(soz);
        yazi.text = "";

        Simdi = Asama.Uyanma;
        GorusAc();
        Vector3 yer = oyuncu.transform.position;
        Quaternion yon = Quaternion.LookRotation(AcikYon(yer));
        float yan = BosYan(yer, yon * Vector3.right);
        bool hirladi = false;
        yield return Zaman(uyanma, t =>
        {
            UyanmaKamerasi(yer, yon, yan, t);
            if (t > 0.7f && !hirladi) { hirladi = true; Hirla(); }
            // Göz iki kez aralanır, sonunda bir an kapanır.
            float goz = t < 0.45f ? 0.7f * Mathf.Sin(t / 0.45f * Mathf.PI) : Mathf.Clamp01((t - 0.45f) / 0.5f);
            Perde(1f - Mathf.Min(goz, Mathf.InverseLerp(uyanma, uyanma - 0.25f, t)));
        });

        Simdi = Asama.Sokak;
        bool ikinci = false;
        yield return Zaman(sokak, t =>
        {
            SokakKamerasi(t);
            if (t > 1f && !ikinci) { ikinci = true; Hirla(); }
            Perde(Mathf.Max(1f - t / 0.3f, Mathf.InverseLerp(sokak - 0.8f, sokak, t)));
        });
    }

    // Yerden sarsak kalkış: önce baş kalkar, dizde duraklar, sonra ayağa.
    void UyanmaKamerasi(Vector3 yer, Quaternion yon, float yan, float t)
    {
        float k = Mathf.InverseLerp(1f, uyanma, t);
        float yukari = 0.55f * Mathf.SmoothStep(0, 1, k / 0.42f) + 0.45f * Mathf.SmoothStep(0, 1, (k - 0.55f) / 0.45f);
        float isaret = yan == 0 ? 1 : Mathf.Sign(yan);
        float sallan = Mathf.Sin(t * 5f) * 5f * Mathf.Sin(k * Mathf.PI);
        Vector3 p = yer + Vector3.up * Mathf.Lerp(0.22f, 1.42f, yukari) + yon * Vector3.right * (yan * 0.4f * (1f - yukari));
        kam.transform.SetPositionAndRotation(p, yon * Quaternion.Euler(Mathf.Lerp(-4f, 0f, yukari) + 16f * Mathf.Sin(k * Mathf.PI), sallan, -isaret * 78f * (1f - yukari) + sallan));
    }

    // Aksak adımlarla eve doğru.
    void SokakKamerasi(float t)
    {
        float adim = t * 3.6f, s = Mathf.Clamp01((t + 0.12f * Mathf.Sin(adim * 2f)) / sokak);
        Vector3 p = Vector3.Lerp(sokakBasi, sokakSonu, s) + Vector3.up * (1.4f - 0.07f * Mathf.Abs(Mathf.Sin(adim)));
        Quaternion bak = Quaternion.LookRotation(evKapisi + Vector3.up * 1.2f - p);
        kam.transform.SetPositionAndRotation(p + bak * Vector3.right * (0.09f * Mathf.Sin(adim)), bak * Quaternion.Euler(4f + 2f * Mathf.Sin(adim * 2f), 3f * Mathf.Sin(adim * 0.5f), 7f * Mathf.Sin(adim)));
    }

    // ---- Süre bitince ----

    IEnumerator OdaSonu()
    {
        SesAyarlari a = Sesler.Ayar;
        SesAyarlari.VeronicaSatiri soz = VeronicaSesi.Satir(VeronicaSesi.Soz.Telsiz);
        AudioClip ikinci = a.veronicaTelsiz2;
        const float pay = 0.1f; // ses, yazıdan ve ışıktan önce bitsin
        // Anlar: söz biter, sessizlik, cızırtı, ikinci söz, cızırtı ve ışık söner, kararır
        float sozSonu = odaAnlari.z + (soz.klip != null ? soz.klip.length + pay : 3f);
        float cizirtiBasi = sozSonu + cevapsizlik, ikinciBasi = cizirtiBasi + ikinciOncesi, ikinciSonu = ikinciBasi + (ikinci != null ? ikinci.length + pay : 0f);
        float sondu = ikinciSonu + sonme, bitis = sondu + sonKarartma;
        Uyut(0f);
        int adim = 0;
        yield return Zaman(bitis, t =>
        {
            OdaKamerasi(Mathf.SmoothStep(0, 1, Mathf.InverseLerp(odaAnlari.y, odaAnlari.z + 0.4f, t)), t / sozSonu, Mathf.SmoothStep(0, 1, Mathf.InverseLerp(sozSonu, bitis, t)));
            if (adim == 0 && t >= odaAnlari.x) { adim = 1; AudioListener.pause = true; } // rüzgar da susar
            if (adim == 1 && t >= odaAnlari.z) { adim = 2; Seslen(soz.klip, soz.cumle); }
            if (adim == 2 && t >= sozSonu) { adim = 3; Ses.Stop(); yazi.text = ""; }
            if (adim == 3 && t >= cizirtiBasi)
            {
                adim = 4;
                Cizirti.clip = a.telsizCizirti;
                Cizirti.volume = 0f;
                if (Cizirti.clip != null) Cizirti.Play();
            }
            if (adim == 4 && t >= ikinciBasi) { adim = 5; if (ikinci != null) Seslen(ikinci, ikinciSoz); }
            if (adim == 5 && t >= ikinciSonu) { adim = 6; yazi.text = ""; }
            // Cızırtı ikinci sözün altında sürer, sonra ışıkla birlikte söner.
            float kalan = 1f - Mathf.InverseLerp(ikinciSonu, sondu, t);
            Cizirti.volume = a.cizirtiSeviyesi * Mathf.InverseLerp(cizirtiBasi, cizirtiBasi + 0.12f, t) * kalan;
            if (adim == 6) Isik(kalan);
            Perde(Mathf.Max(1f - t / 0.9f, Mathf.InverseLerp(sondu, bitis, t)));
        });
        Ses.Stop();
        Cizirti.Stop();
    }

    void Seslen(AudioClip klip, string cumle)
    {
        Cal(klip, Sesler.Ayar.telsizSeviyesi);
        yazi.color = veronicaRengi;
        yazi.text = "VERONICA:  " + cumle;
    }

    // Telsizin ışıyan yüzeyleri (M_Telsiz_Isik) kararır; malzeme dosyası değişmez.
    void Isik(float guc)
    {
        TelsizIsigi = guc;
        if (final.TelsizEsyasi == null) return;
        foreach (Renderer r in final.TelsizEsyasi.GetComponentsInChildren<Renderer>())
        {
            Material[] m = r.sharedMaterials;
            for (int i = 0; i < m.Length; i++)
            {
                if (m[i] == null || !m[i].name.StartsWith("M_Telsiz_Isik")) continue;
                isikRengi ??= new MaterialPropertyBlock();
                isikRengi.SetColor("_EmissionColor", m[i].GetColor("_EmissionColor") * guc);
                isikRengi.SetColor("_BaseColor", m[i].GetColor("_BaseColor") * Mathf.Lerp(0.1f, 1f, guc));
                r.SetPropertyBlock(isikRengi, i);
            }
        }
    }
    MaterialPropertyBlock isikRengi;

    // Anne gözleri kapalı yatar, son zayıf soluklarını verir ve kıpırdamaz (klip son karesinde kalır).
    void Uyut(float bastan)
    {
        AnimationClip k = final.AnneKlibi.Klip("NefesDurma");
        if (k != null) final.AnneKlibi.Oynat("NefesDurma", sure: 4.2f, dur: k.length - 0.01f, bastan: Mathf.Min(bastan, k.length - 0.01f));
    }

    // Sandalyeden anneye bakar; telsiz 1'e giderken komodindeki telsize döner ve yaklaşır; son: cevap beklerken çok yavaş yaklaşma.
    void OdaKamerasi(float telsiz, float yakin, float son = 0f)
    {
        final.OturmaKadraji(kam, oyunAcisi, Mathf.Lerp(5.2f, 7.5f, yakin), 0f);
        if (final.TelsizEsyasi == null || telsiz <= 0f) return;
        Vector3 hedef = final.TelsizEsyasi.position + Vector3.up * 0.06f, yer = kam.transform.position;
        yer = Vector3.Lerp(yer, hedef + (yer - hedef).normalized * 1.1f, telsiz * 0.75f);
        kam.transform.SetPositionAndRotation(yer, Quaternion.Slerp(kam.transform.rotation, Quaternion.LookRotation(hedef - yer), telsiz));
        kam.fieldOfView = Mathf.Lerp(kam.fieldOfView, Mathf.Lerp(24f, 20f, son), telsiz);
    }

    // ---- Ortak ----

    IEnumerator Yazi()
    {
        Simdi = Asama.Yazi;
        Perde(1f);
        GorusKapat();
        AudioListener.pause = true;
        yield return new WaitForSeconds(0.4f);
        yield return Zaman(0.5f, t => final.LogoSaydamligi(t / 0.5f));
        yield return new WaitForSeconds(yaziSuresi);
        yield return Zaman(0.3f, t => final.LogoSaydamligi(1f - t / 0.3f));
    }

    // Kaybetme ekranının arkasında son görüntü kalır.
    void Bitir()
    {
        StopAllCoroutines();
        bool sonra = uzun;
        Simdi = Asama.Yok;
        Kalp.Stop();
        Ses.Stop();
        Cizirti.Stop();
        yazi.text = "";
        GorusKapat();
        final.LogoSaydamligi(0f);
        final.IpucuGoster(false);
        if (sonra)
        {
            SahneyiAl();
            if (olum) SokakKamerasi(sokak * 0.8f);
            else { Uyut(99f); OdaKamerasi(0f, 1f); }
        }
        bitince?.Invoke();
        StartCoroutine(PerdeyiAc());
    }

    IEnumerator PerdeyiAc()
    {
        for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.6f)
        {
            Perde(1f - t);
            yield return null;
        }
        Perde(0f);
    }

    void Hirla()
    {
        AudioClip k = Sesler.Ayar.zombiInleme.Sec();
        if (k != null) Cal(k, 0.8f);
    }

    void Cal(AudioClip klip, float seviye)
    {
        if (klip == null) return;
        Ses.clip = klip;
        Ses.volume = seviye;
        Ses.Play();
    }

    static IEnumerator Zaman(float sure, Action<float> uygula)
    {
        for (float t = 0; t < sure; t += Time.deltaTime)
        {
            uygula(t);
            yield return null;
        }
        uygula(sure);
    }

    void Perde(float koyuluk)
    {
        perde.color = new Color(0, 0, 0, Mathf.Clamp01(koyuluk));
        perde.enabled = koyuluk > 0.001f;
    }

    // Sahne küçük bir dokuya da çizilir ve büyütülüp yarı saydam üste konur: ucuz bulanıklık (Web'de de çalışır).
    void GorusAc()
    {
        bulanik = new GameObject("Bulanik_Kamera").AddComponent<Camera>();
        bulanik.CopyFrom(kam);
        bulanik.cullingMask &= ~(1 << 5); // arayüz
        bulanik.depth = kam.depth - 1;
        bulanik.targetTexture = new RenderTexture(gorusYuksekligi * 16 / 9, gorusYuksekligi, 16) { filterMode = FilterMode.Bilinear };
        bulanik.transform.SetParent(kam.transform, false);
        bulanik.transform.SetLocalPositionAndRotation(new Vector3(0.012f, 0, 0), Quaternion.Euler(0, 0.6f, 0)); // hafif çift görme
        UniversalAdditionalCameraData ek = bulanik.GetUniversalAdditionalCameraData();
        ek.renderShadows = false;
        ek.renderPostProcessing = true;
        // Kademe kademe küçültme pikselleri karıştırır (PS1 karelerini de).
        ufak = new RenderTexture[4];
        for (int i = 0; i < ufak.Length; i++)
        {
            int y = Mathf.Max(24, gorusYuksekligi >> (i + 1));
            ufak[i] = new RenderTexture(y * 16 / 9, y, 0) { filterMode = FilterMode.Bilinear };
        }
        gorus.texture = ufak[1];
        gorus.color = gorusRengi;
        gorus.enabled = true;
    }

    // Bir önceki karenin görüntüsü küçültülüp yeniden büyütülür.
    void LateUpdate()
    {
        if (bulanik == null) return;
        Graphics.Blit(bulanik.targetTexture, ufak[0]);
        Graphics.Blit(ufak[0], ufak[2]);
        Graphics.Blit(ufak[2], ufak[3]);
        Graphics.Blit(ufak[3], ufak[1]);
    }

    void GorusKapat()
    {
        gorus.enabled = false;
        gorus.texture = null;
        if (bulanik == null) return;
        RenderTexture d = bulanik.targetTexture;
        bulanik.targetTexture = null;
        Destroy(d);
        foreach (RenderTexture u in ufak) Destroy(u);
        Destroy(bulanik.gameObject);
        bulanik = null;
    }

    // Yana düşecek yer: 1 sağ, -1 sol; iki yan da doluysa 0.
    static float BosYan(Vector3 yer, Vector3 sag)
    {
        foreach (float yan in new[] { 1f, -1f })
            if (!Physics.SphereCast(yer + Vector3.up * 0.4f, 0.12f, sag * yan, out _, 0.45f, Katman.GorusKesen, QueryTriggerInteraction.Ignore)) return yan;
        return 0f;
    }

    // Uyanınca duvara bakmasın: önü en açık yön (şimdiki yön biraz kayırılır).
    Vector3 AcikYon(Vector3 yer)
    {
        Vector3 enIyi = oyuncu.transform.forward;
        float enUzak = -1f;
        for (int i = 0; i < 8; i++)
        {
            Vector3 yon = Quaternion.Euler(0, i * 45f, 0) * oyuncu.transform.forward;
            float uzak = Physics.SphereCast(yer + Vector3.up, 0.2f, yon, out RaycastHit c, 8f, Katman.GorusKesen, QueryTriggerInteraction.Ignore) ? c.distance : 8f;
            if (i == 0) uzak += 2f;
            if (uzak > enUzak) { enUzak = uzak; enIyi = yon; }
        }
        return enIyi;
    }
}
