using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// Bir döngüsü olan modeller (oturan zombi, hastalar, anne, birinci şahıs kolları): döngüyü çalar, istenince araya
/// başka klip girer, bitince döngüye döner. Denetleyici (Animator Controller) gerekmez.
public class KlipOynatici : MonoBehaviour
{
    [SerializeField] Animator animator;
    [SerializeField] AnimationClip dongu, ara;
    [SerializeField, Tooltip("Adıyla çalınabilen klipler (Oynat)")] AnimationClip[] klipler = new AnimationClip[0];

    /// Araya giren klip sürüyor
    public bool Arada => simdi != null;
    /// Araya giren klibin adı ("": döngü)
    public string Ad => simdi != null ? simdi.name : "";
    /// Araya giren klibin saniyesi
    public float An => zaman;

    PlayableGraph grafik;
    AnimationClipPlayable oynatici;
    AnimationClip simdi;
    float zaman, hiz = 1f, dur;
    int tekrar;

    void OnEnable()
    {
        zaman = UnityEngine.Random.value * 4f; // yan yana duranlar aynı anda nefes almasın
        simdi = null;
        Baslat(dongu);
    }

    void OnDisable() => Bitir();

    public void Araya()
    {
        if (!Arada) Oynat(ara);
    }

    public AnimationClip Klip(string ad) => Array.Find(klipler, k => k != null && k.name == ad);

    /// Klibi araya sokar. sure > 0: bir turu o kadar sürer. tekrar: kaç tur. dur > 0: klibin o saniyesinde donar, döngüye
    /// dönmez (DonguyeDon'a kadar). bastan: klibin kaçıncı saniyesinden başlar. Klip yoksa false.
    public bool Oynat(string ad, float sure = 0f, int tekrar = 1, float dur = 0f, float bastan = 0f) => Oynat(Klip(ad), sure, tekrar, dur, bastan);

    bool Oynat(AnimationClip klip, float sure = 0f, int tekrar = 1, float dur = 0f, float bastan = 0f)
    {
        if (klip == null || !isActiveAndEnabled) return false;
        simdi = klip;
        hiz = sure > 0f ? klip.length / sure : 1f;
        zaman = bastan;
        this.tekrar = tekrar;
        this.dur = dur;
        Baslat(klip);
        oynatici.SetTime(zaman);
        return true;
    }

    public void DonguyeDon()
    {
        if (!Arada) return;
        simdi = null;
        zaman = 0f;
        Baslat(dongu);
    }

    void Update()
    {
        if (!grafik.IsValid()) return;
        zaman += Time.deltaTime * (Arada ? hiz : 1f);
        if (Arada && dur > 0f) zaman = Mathf.Min(zaman, dur);
        else if (Arada && zaman >= simdi.length * tekrar) DonguyeDon();
        AnimationClip klip = Arada ? simdi : dongu;
        oynatici.SetTime(dur > 0f && Arada ? zaman : zaman % klip.length);
    }

    void Baslat(AnimationClip klip)
    {
        Bitir();
        if (animator != null && klip != null) {
            oynatici = AnimationPlayableUtilities.PlayClip(animator, klip, out grafik);
            oynatici.SetSpeed(0); // zamanı Update verir
        }
    }

    void Bitir()
    {
        if (grafik.IsValid()) grafik.Destroy();
    }
}
