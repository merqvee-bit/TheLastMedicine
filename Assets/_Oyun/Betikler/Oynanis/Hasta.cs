using UnityEngine;

/// Hastanede yatakta yatan, zombi olmamış hasta (dalga3_sozlesme.md, C): nefes alır, ara sıra kıpırdar, hafifçe inler.
/// Mermi ve itme işlemez; zombi sayılmaz.
public class Hasta : MonoBehaviour
{
    [SerializeField] KlipOynatici klip;
    [SerializeField] AudioSource ses;
    [SerializeField, Tooltip("0'dan başlar; hangi inlemeyi kullandığı")] int sira;
    [SerializeField, Tooltip("Oyuncu bu kadar yakınken inler (m)")] float duyulma = 7f;
    [SerializeField] Vector2 inlemeAraligi = new Vector2(12f, 25f), kipirdamaAraligi = new Vector2(8f, 20f);

    public int InlemeSayisi { get; private set; }

    static float ortakSonraki; // aynı anda tek hasta inler
    Transform oyuncu;
    float sonrakiInleme, sonrakiKipirdama;

    void Start()
    {
        if (!FikirAyarlari.Aktif.hastalar) { gameObject.SetActive(false); return; }
        GameObject o = GameObject.FindWithTag("Player");
        if (o != null) oyuncu = o.transform;
        sonrakiInleme = Time.time + Random.Range(2f, inlemeAraligi.y);
        sonrakiKipirdama = Time.time + Random.Range(2f, kipirdamaAraligi.y);
    }

    void Update()
    {
        if (!OyunYoneticisi.OyunAkiyor || oyuncu == null) return;
        if (Time.time >= sonrakiKipirdama)
        {
            sonrakiKipirdama = Time.time + Random.Range(kipirdamaAraligi.x, kipirdamaAraligi.y);
            if (klip != null) klip.Araya();
        }
        if (Time.time < sonrakiInleme || Time.time < ortakSonraki) return;
        if (Kat.Bul(oyuncu.position) != Kat.Bul(transform.position) || (oyuncu.position - transform.position).sqrMagnitude > duyulma * duyulma) return;
        sonrakiInleme = Time.time + Random.Range(inlemeAraligi.x, inlemeAraligi.y);
        SesGrubu g = Sesler.Ayar.hastaInleme;
        if (!g.Var) return;
        ses.clip = g.klipler[sira % g.klipler.Length];
        ses.volume = g.seviye;
        ses.pitch = sira >= g.klipler.Length ? 0.94f : 1f;
        ses.Play();
        InlemeSayisi++;
        ortakSonraki = Time.time + ses.clip.length + 1f;
    }
}
