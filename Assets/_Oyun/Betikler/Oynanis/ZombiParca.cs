using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Zombinin 11 parçasından biri (SAHNE.md, "Parçalı karakter sözleşmesi").
/// Kendi çarpışması ve canı vardır. Mermi hasarı (çarpanla) hem parçaya hem zombinin toplam canına yazılır.
/// Parçanın canı bitince parça gizlenir, Cell Fracture kırıkları mermi yönünde saçılır.
/// Alt parçalar (kolun alt yarısı gibi) birlikte kopar.
public class ZombiParca : MonoBehaviour, IHasarAlir
{
    [SerializeField, Tooltip("Sözleşmedeki ad: Kafa, Govde, Kalca, Kol_Ust_L ... Bacak_Alt_R")] string parcaAdi;
    [SerializeField, Tooltip("Bu parçanın görünen meshleri (alt parçalarınki hariç)")] Renderer[] ciziciler;
    [SerializeField, Tooltip("ST_X_Kirik içindeki bu parçanın boş objesi; altındaki her mesh bir kırık. Boşsa geçici kutu kırıklar.")] Transform kirikSablonu;
    [SerializeField, Tooltip("Kırık iç yüz malzemesi (geçici kırıklarda)")] Material icMalzeme;
    [SerializeField, HideInInspector, Tooltip("Kemiğe bağlı meshte parça pivotunun kemiğe göre yeri (bindpose)")] Matrix4x4 pivotOfseti = Matrix4x4.identity;

    public string Ad => parcaAdi;
    public float Can { get; private set; }
    public bool Koptu { get; private set; }
    public VurusAyarlari.Parca Ayar { get; private set; }

    Zombi zombi;
    Collider[] carpismalar;
    readonly List<ZombiParca> altParcalar = new List<ZombiParca>();
    Material[][] asilMalzemeler;
    static Mesh kupMesh;
    float azami;

    void Awake() => Hazirla();

    // Uyurken (kapalıyken) ölen zombinin parçalarında Awake çalışmamış olabilir.
    void Hazirla()
    {
        if (carpismalar != null) return;
        zombi = GetComponentInParent<Zombi>(true);
        if (zombi != null && zombi.TryGetComponent(out ZombiKiyafet kiyafet)) kiyafet.Giy(); // materyaller aşağıda okunur
        Ayar = VurusAyarlari.Aktif.ParcaBul(parcaAdi);
        Can = azami = Ayar.can * (zombi != null && parcaAdi != "Kafa" ? zombi.Dayaniklilik : 1f); // kafa her tipte aynı
        // Kendi çarpışmaları: altında olup başka bir parçaya ait olmayanlar
        var liste = new List<Collider>();
        foreach (Collider c in GetComponentsInChildren<Collider>(true))
            if (c.GetComponentInParent<ZombiParca>(true) == this) liste.Add(c);
        carpismalar = liste.ToArray();
        Transform kok = zombi != null ? zombi.transform : transform.root;
        foreach (ZombiParca p in kok.GetComponentsInChildren<ZombiParca>(true))
            if (p != this && AltParca(p)) altParcalar.Add(p);
        MalzemeleriOku();
    }

    void MalzemeleriOku()
    {
        asilMalzemeler = new Material[ciziciler.Length][];
        for (int i = 0; i < ciziciler.Length; i++) asilMalzemeler[i] = ciziciler[i].sharedMaterials;
    }

    /// Zombi dayanıklı oldu: parçanın canı artar, kızaran materyali yeniden okunur.
    public void Dayaniklilastir(float carpan, float kafaCani)
    {
        Hazirla();
        Can = azami = parcaAdi == "Kafa" ? kafaCani : azami * carpan;
        MalzemeleriOku();
    }

    // Geçici gövde: alt parçanın pivotu bu parçanın altındadır.
    // Kemiğe bağlı model (birleştirmede eklendi): parçalar kemiklerin kardeş çocuklarıdır; alt parçanın kemiği bu parçanın kemiğinin altındadır.
    bool AltParca(ZombiParca p)
    {
        if (p.transform.parent.GetComponentInParent<ZombiParca>(true) == this) return true;
        Transform kemik = transform.parent;
        return GetComponent<Renderer>() != null && p.transform.parent != kemik && p.transform.parent.IsChildOf(kemik);
    }

    public void HasarAl(float miktar, Vector3 nokta, Vector3 yon)
    {
        Hazirla();
        if (Koptu || zombi == null || zombi.Olu) return;
        float hasar = miktar * Ayar.carpan;
        Can -= hasar;
        StartCoroutine(Parla());
        bool kopacak = Can <= 0;
        // Fikir F5: gövdeden vurulan zombi bazen dağılmaz, yere düşer ve kalkar. Kafa bunun dışındadır.
        if (kopacak && Ayar.olumcul && parcaAdi != "Kafa" && zombi.OlumYerineDus())
        {
            Can = azami * FikirAyarlari.Aktif.kalkinceCan;
            return;
        }
        if (kopacak) Kop(nokta, yon, true);
        zombi.ParcaVuruldu(this, hasar, nokta, yon, kopacak);
    }

    /// Parçayı (ve alt parçalarını) gizler, kırıklarını saçar.
    /// butun: kırıklarına ayrılmaz, olduğu gibi tek parça düşer (zombi ölürken kalan uzuvlar).
    public void Kop(Vector3 nokta, Vector3 yon, bool hissettir, bool butun = false)
    {
        if (Koptu) return;
        Hazirla();
        Koptu = true;
        // Ölümcül parça (kafa, gövde, kalça) kopunca zombi ölür: ona bağlı uzuvlar da bütün düşer.
        bool altButun = butun || (Ayar.olumcul && VurusAyarlari.Aktif.olumdeButunUzuv);
        foreach (ZombiParca alt in altParcalar) alt.Kop(alt.transform.position, yon, false, altButun);
        foreach (Collider c in carpismalar) c.enabled = false;

        VurusEfektleri ef = VurusEfektleri.Ornek;
        float hiz = VurusAyarlari.Aktif.kirikHizi;
        if (ef != null)
        {
            if (butun && ButunFirlat(ef, yon, hiz * 0.6f)) { }
            else if (kirikSablonu != null) SablonKiriklari(ef, yon, hiz);
            else KutuKiriklari(ef, yon, hiz);
            ef.Kopma(transform.position, yon, hissettir);
        }
        foreach (Renderer r in ciziciler) r.enabled = false;
    }

    // Parçanın kendi meshi tek kırık olarak düşer. Kemiğe bağlı (skinned) meshte yapılamaz: false döner, parça kırıklarına ayrılır.
    bool ButunFirlat(VurusEfektleri ef, Vector3 yon, float hiz)
    {
        foreach (Renderer r in ciziciler)
            if (!(r is MeshRenderer) || r.GetComponent<MeshFilter>() == null) return false;
        for (int i = 0; i < ciziciler.Length; i++)
        {
            Transform t = ciziciler[i].transform;
            ef.KirikFirlat(ciziciler[i].GetComponent<MeshFilter>().sharedMesh, asilMalzemeler[i], t.position, t.rotation, t.lossyScale, Sacilma(yon, t.position, hiz));
        }
        return true;
    }

    void SablonKiriklari(VurusEfektleri ef, Vector3 yon, float hiz)
    {
        // Şablon parçayla aynı pivotta: kırığın parçaya göre yeri, parçanın şimdiki duruşuna uygulanır.
        Matrix4x4 sablonTers = pivotOfseti * kirikSablonu.worldToLocalMatrix;
        foreach (MeshFilter mf in kirikSablonu.GetComponentsInChildren<MeshFilter>(true))
        {
            Matrix4x4 m = transform.localToWorldMatrix * (sablonTers * mf.transform.localToWorldMatrix);
            Vector3 konum = m.GetColumn(3);
            ef.KirikFirlat(mf.sharedMesh, mf.GetComponent<Renderer>().sharedMaterials, konum, m.rotation, m.lossyScale,
                Sacilma(yon, konum, hiz));
        }
    }

    // Geçici gövde: her kutu birkaç küçük kutuya bölünür.
    void KutuKiriklari(VurusEfektleri ef, Vector3 yon, float hiz)
    {
        if (kupMesh == null)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            kupMesh = g.GetComponent<MeshFilter>().sharedMesh;
            Destroy(g);
        }
        for (int c = 0; c < ciziciler.Length; c++)
        {
            Transform t = ciziciler[c].transform;
            Vector3 olcek = t.lossyScale;
            int adet = Mathf.Max(olcek.x, olcek.y, olcek.z) < 0.07f ? 1 : Mathf.Max(1, Ayar.kirik); // göz gibi küçük süsler bölünmez
            // Uzun eksen boyunca dilimle (kutu birim küp, boyutu ölçeğinde)
            int e = olcek.y >= olcek.x && olcek.y >= olcek.z ? 1 : olcek.x >= olcek.z ? 0 : 2;
            Vector3 eksen = e == 0 ? t.right : e == 1 ? t.up : t.forward;
            float boy = olcek[e];
            Vector3 parcaOlcek = olcek;
            parcaOlcek[e] /= adet;
            // Asıl malzeme (parlama sürerken beyaz olabilir); eklem yanındaki dilim kopma yüzeyi gibi iç malzemeyle
            Material[] dis = asilMalzemeler[c];
            Material[] icYuz = icMalzeme != null ? new[] { icMalzeme } : dis;
            int eklem = 0;
            for (int i = 0; i < adet; i++)
            {
                Vector3 konum = t.position + eksen * boy * ((i + 0.5f) / adet - 0.5f);
                Vector3 enYakin = t.position + eksen * boy * ((eklem + 0.5f) / adet - 0.5f);
                if ((konum - transform.position).sqrMagnitude < (enYakin - transform.position).sqrMagnitude) eklem = i;
            }
            for (int i = 0; i < adet; i++)
            {
                Vector3 konum = t.position + eksen * boy * ((i + 0.5f) / adet - 0.5f);
                ef.KirikFirlat(kupMesh, adet > 1 && i == eklem ? icYuz : dis, konum, t.rotation, parcaOlcek * 0.92f, Sacilma(yon, konum, hiz));
            }
        }
    }

    Vector3 Sacilma(Vector3 yon, Vector3 konum, float hiz)
    {
        Vector3 disari = konum - transform.position;
        return (yon.normalized * 0.8f + disari.normalized * 0.4f + Vector3.up * 0.5f + Random.insideUnitSphere * 0.3f) * hiz;
    }

    /// Oynanışı Kur çağırır (prefab kurulurken).
    public void Kur(string ad, Renderer[] cizici, Transform sablon, Material ic, Matrix4x4 ofset)
    {
        parcaAdi = ad;
        ciziciler = cizici;
        kirikSablonu = sablon;
        icMalzeme = ic;
        pivotOfseti = ofset;
    }

    // Parlama yarıda kalırsa (zombi uyutuldu) asıl malzemeye dön.
    void OnDisable()
    {
        if (asilMalzemeler == null) return;
        for (int i = 0; i < ciziciler.Length; i++) if (ciziciler[i] != null) ciziciler[i].sharedMaterials = asilMalzemeler[i];
    }

    IEnumerator Parla()
    {
        Material beyaz = VurusEfektleri.Ornek != null ? VurusEfektleri.Ornek.Beyaz : null;
        if (beyaz == null) yield break;
        for (int i = 0; i < ciziciler.Length; i++)
        {
            var b = new Material[asilMalzemeler[i].Length];
            for (int j = 0; j < b.Length; j++) b[j] = beyaz;
            ciziciler[i].sharedMaterials = b;
        }
        yield return new WaitForSeconds(VurusAyarlari.Aktif.parlamaSuresi);
        for (int i = 0; i < ciziciler.Length; i++) ciziciler[i].sharedMaterials = asilMalzemeler[i];
    }
}
