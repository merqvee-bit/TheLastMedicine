using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// Final sahnesinin sürüsü (final_sozlesme.md): sisin içinden kameraya koşan yüzlerce zombi.
/// Yapay zekası, çarpışması, iskeleti ve gölgesi yoktur. Koşma klibi kurulumda birkaç hazır poza (Mesh) dönüştürülür;
/// oyunda her zombi yalnız ilerler ve sırayla poz değiştirir. Bu yüzden 200+ zombi Web'de de ucuzdur.
/// Kameranın yeri bu nesnenin yeridir, sürü +z'den -z'ye koşar. Oyun boyunca kapalı durur.
public class Suru : MonoBehaviour
{
    [Serializable]
    public class Tip
    {
        public Mesh[] pozlar;
        [Tooltip("Alt mesh sırasıyla; ilki kıyafettir")] public Material[] malzemeler;
        public Texture2D[] dokular;
    }

    public Tip[] tipler = new Tip[0];
    [SerializeField] int adet = 300;
    [SerializeField, Tooltip("Web'de zombi sayısı")] int adetWeb = 220;
    [SerializeField, Tooltip("Koşma hızı (m/sn), en az ve en çok")] Vector2 hiz = new Vector2(4.8f, 5.8f);
    [SerializeField, Tooltip("Boy çarpanı")] Vector2 boy = new Vector2(0.92f, 1.1f);
    [SerializeField, Tooltip("Bir metrede kaç poz ilerler")] float pozSikligi = 4f;
    [SerializeField, Tooltip("Koşarken öne eğilme (derece)")] float egim = 17f;
    [SerializeField, Tooltip("Son anda en öndekinin kameraya uzaklığı ve sürünün derinliği (m)")] Vector2 derinlik = new Vector2(1f, 30f);

    public int Sayi => kosanlar.Count;
    /// En öndeki zombinin kameraya uzaklığı (m)
    public float EnOndeki { get; private set; }

    class Kosan
    {
        public Transform t;
        public MeshFilter yuva;
        public Mesh[] pozlar;
        public float x, son, hiz, faz, donme;
        public int poz;
    }
    readonly List<Kosan> kosanlar = new List<Kosan>();

    /// Zombileri dizer. sure: en öndekiler kameraya kaç sn sonra varacak.
    public void Hazirla(float sure)
    {
        gameObject.SetActive(true);
        Random.State eski = Random.state;
        Random.InitState(24);
        int n = Application.platform == RuntimePlatform.WebGLPlayer ? adetWeb : adet;
        if (tipler.Length == 0) n = 0;
        var yerler = new List<Vector2>();
        for (int i = 0; i < n; i++)
        {
            // Yer, sürünün VARDIĞI andaki dizilişe göre seçilir: önde birkaç, arkaya doğru genişleyen kalabalık.
            float son = Mathf.Lerp(derinlik.x, derinlik.y, Mathf.Pow(i / (float)n, 0.65f));
            Vector2 yer = default;
            for (int deneme = 0; deneme < 12; deneme++)
            {
                yer = new Vector2(Random.Range(-1f, 1f) * (1.6f + son * 0.68f), son + Random.Range(0f, 0.9f));
                if (!yerler.Exists(y => (y - yer).sqrMagnitude < 0.6f)) break;
            }
            yerler.Add(yer);
            Ekle(tipler[i % tipler.Length], i * 2 + i / tipler.Length, yer); // yan yana duranlar aynı kıyafeti giymesin
        }
        Random.state = eski;
        Ilerlet(sure);
    }

    void Ekle(Tip tip, int kiyafet, Vector2 yer)
    {
        var o = new GameObject("Kosan");
        o.transform.SetParent(transform, false);
        o.transform.localScale = Vector3.one * Random.Range(boy.x, boy.y);
        MeshRenderer r = o.AddComponent<MeshRenderer>();
        Material[] m = (Material[])tip.malzemeler.Clone();
        if (tip.dokular.Length > 0) m[0] = ZombiKiyafet.Kopya(m[0], tip.dokular[kiyafet % tip.dokular.Length]);
        r.sharedMaterials = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        kosanlar.Add(new Kosan
        {
            t = o.transform, yuva = o.AddComponent<MeshFilter>(), pozlar = tip.pozlar, x = yer.x, son = yer.y,
            hiz = Random.Range(hiz.x, hiz.y), faz = Random.Range(0f, 10f), donme = Random.Range(-9f, 9f), poz = -1,
        });
    }

    /// Sürüyü, en öndekilerin varmasına "kalan" saniye kalmış haline getirir.
    public void Ilerlet(float kalan)
    {
        EnOndeki = float.MaxValue;
        foreach (Kosan k in kosanlar)
        {
            float z = k.son + k.hiz * kalan;
            EnOndeki = Mathf.Min(EnOndeki, z);
            float adim = k.faz + (k.son - z) * pozSikligi;
            int poz = (int)Mathf.Repeat(adim, k.pozlar.Length);
            if (poz != k.poz)
            {
                k.poz = poz;
                k.yuva.sharedMesh = k.pozlar[poz];
            }
            float salinim = Mathf.Sin(adim * 0.35f + k.faz);
            k.t.localPosition = new Vector3(k.x + salinim * 0.12f, Mathf.Abs(Mathf.Sin(adim * Mathf.PI * 2f / k.pozlar.Length)) * 0.07f, z);
            k.t.localRotation = Quaternion.Euler(0, 180f + k.donme, 0) * Quaternion.Euler(egim, 0, salinim * 4f);
        }
    }

    public void Kapat()
    {
        foreach (Kosan k in kosanlar) Destroy(k.t.gameObject);
        kosanlar.Clear();
        gameObject.SetActive(false);
    }
}
