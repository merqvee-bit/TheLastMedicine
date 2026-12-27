using UnityEngine;

/// Onaylanan oynanış ekleri ve sayıları (Belgeler/Notlar/fikir_2412.md, dalga2_sozlesme.md). Her biri tek anahtarla kapanır.
/// Dosya: Prefablar/Resources/FikirAyarlari.asset. "KURULUM" yazan anahtar değişince "Oynanışı Kur" yeniden çalıştırılır.
/// F7'nin anahtarı ortamda: OrtamAyarlari.ilacKesintisi.
[CreateAssetMenu(menuName = "Oyun/Fikir Ayarları", fileName = "FikirAyarlari")]
public class FikirAyarlari : ScriptableObject
{
    [HideInInspector, Tooltip("Dosyanın sürümü; \"Oynanışı Kur\" eski dosyayı bir kez yeni varsayılanlara çeker")] public int surum;
    public const int GuncelSurum = 5;

    [Header("F1: Erkek, Uzun ve Kısa zombi (KURULUM; sayıları OynanisKur.cs, ZombiTipleri)")]
    public bool zombiTipleri = true;

    [Header("F2: Eğilme (Ctrl basılı, C aç/kapa; Web'de yalnız C)")]
    public bool egilme = true;
    [Tooltip("Eğik yürüme hızı (m/sn)")] public float egikHiz = 1.6f;
    [Tooltip("Eğik oyuncunun boyu (m); ayakta 1,7")] public float egikBoy = 1.1f;
    [Tooltip("Habersiz zombinin görüş mesafesi çarpanı")] public float egikGorusCarpani = 0.5f;
    [Tooltip("Habersiz zombi arkasındaki eğik oyuncuyu bu yakınlıkta sezer (m); ayakta 3")] public float egikSezme = 1.2f;
    [Tooltip("Habersiz zombi arkadan itilince sersemleme (sn); normali 2")] public float arkadanSersem = 4f;

    [Header("F4: Bandaj (E) (KURULUM)")]
    public bool bandaj = true;
    public float bandajCani = 25f;

    [Header("F5: Düşen zombi bazen kalkar (kafası, gövdesi ve bacakları sağlamsa, en çok bir kez)")]
    public bool kalkanZombi = true;
    [Range(0, 1)] public float kalkmaSansi = 0.3f;
    [Tooltip("Yerde kaldığı süre (sn)")] public float yerdeSuresi = 3.5f;
    [Range(0, 1), Tooltip("Kalkınca kalan canı")] public float kalkinceCan = 0.4f;

    [Header("F6: Mermi kutusu, oyuncunun mermisi azken dolu, çokken az verir")]
    public bool mermiAyari = true;
    [Tooltip("Toplam mermi (şarjör + yedek) bundan azsa kutu dolu verir")] public int mermiEsigi = 36;
    [Tooltip("Mermisi çok olana verilen")] public int azMermi = 10;

    [Header("Bol mermi (24 Aralık, kullanıcının isteği)")]
    [Tooltip("Kapalıyken eskisi gibi: yedek 36, kutu 12, yolda kutu yok")] public bool bolMermi = true;
    [Tooltip("Başlangıçtaki yedek mermi (şarjördeki 12 ayrıca)")] public int baslangicYedek = 60;
    [Tooltip("Dolu mermi kutusunun verdiği")] public int kutuMermisi = 18;
    [Tooltip("Yolun üstünde açıkta duran 6 kutu (KURULUM)")] public bool yolKutulari = true;

    [Header("Pusula")]
    public bool pusula = true;

    [Header("Girilen evler: kapı, ganimet, zombi (KURULUM; ST_Ev_Girilir modelleri sahnedeyse)")]
    public bool girilenEvler = true;
    [Tooltip("Kapıları ilk kullanıma kadar bu kadar aralık durur (derece; 0 = kapalı) (KURULUM)")] public float evKapiAraligi = 22f;
    [Tooltip("Pusulada, girilmemiş ev bu yakınlıktayken ev simgesi çıkar (m; 0 = çıkmaz)")] public float evSimgesiMesafesi = 70f;

    [Header("Yakalayan zombi")]
    public bool yakalama = true;
    [Range(0, 1), Tooltip("Her tipten bu kadarı yakalar")] public float yakalayanOrani = 0.25f;
    [Tooltip("Zombi oyuncunun önünde bu açının içindeyse yakalar (derece, her iki yana)")] public float yakalamaAcisi = 70f;
    [Tooltip("Yakalarken zombinin oyuncuya uzaklığı (m)")] public float yakalamaUzakligi = 0.55f;
    [Tooltip("Saniyede kaç can gider")] public float yakalamaHasari = 8f;
    [Tooltip("Kurtulmak için kaç isabet")] public float kurtulmaIsabeti = 3f;
    [Tooltip("Yakalayan dayanıklıysa kaç isabet")] public float kurtulmaIsabetiDayanikli = 4f;
    [Tooltip("Şarjör boşken kurtulmak için kaç kez itme tuşu")] public float kurtulmaItmesi = 6f;
    [Tooltip("Yakalama en çok bu kadar sürer (sn)")] public float yakalamaEnCok = 5f;
    [Tooltip("Yakalama bittikten sonra bu kadar sn yenisi olmaz")] public float yakalamaArasi = 8f;

    [Header("Dayanıklı zombi (gövdeye 6, kafaya 3 isabet; rengi kızıl)")]
    public bool dayanikliZombi = true;
    [Range(0, 1), Tooltip("Her tipten bu kadarı dayanıklıdır")] public float dayanikliOrani = 0.25f;
    [Tooltip("Canı (normal zombi 60; gövdeye bir mermi 16 alır)")] public float dayanikliCan = 90f;
    [Tooltip("Kafasının canı (kafaya bir mermi 40 alır)")] public float dayanikliKafa = 100f;
    [Tooltip("Kafadan vurulunca sendelediği süre (sn)")] public float dayanikliSendeleme = 0.6f;
    public Color dayanikliRenk = new Color(1f, 0.6f, 0.54f);

    [Header("Azgınlaşma: vurulup ölmeyen zombi bağırır ve hızlanır")]
    public bool azginlasma = true;
    [Tooltip("Son isabetten sonra kaç sn sürer")] public float azginSure = 6f;
    public float azginHiz = 1.35f;
    [Tooltip("Saldırı hazırlığının çarpanı")] public float azginHazirlik = 0.7f;

    [Header("Ara sıra yeni zombi (havuz KURULUM'da konur)")]
    public bool yeniZombi = true;
    [Tooltip("İki yeni zombinin arası (sn)")] public Vector2 yeniZombiAraligi = new Vector2(40f, 70f);
    [Tooltip("Oyuncuya uzaklığı (m); hastanede alt sınır 8")] public Vector2 yeniZombiUzakligi = new Vector2(20f, 35f);

    [Header("Hastane: izleyen zombi, dönüşteki yakalaması ve hastalar (KURULUM)")]
    public bool izleyenZombi = true;
    [Tooltip("İlaç alınıp zemin kata inilince arkadan yakalar (izleyenZombi ve yakalama açıksa)")] public bool jumpscare = true;
    [Tooltip("Bu yakalamada can bunun altına inmez")] public float jumpscareCanSiniri = 25f;
    public bool hastalar = true;

    [Header("Zombi sesi başka katta ve duvarın arkasında kısık, boğuk")]
    public bool duvarSesi = true;

    [Header("Final sahnesi: kazanınca annenin başı, siren ve sürü (E ya da Boşluk geçer)")]
    [Tooltip("Kapalıyken eskisi gibi doğrudan kazanma ekranı gelir")] public bool finalSahnesi = true;

    [Header("Açılış sahnesi: ana menüden Başla'da annenin başı ve konuşma (E ya da Boşluk geçer)")]
    [Tooltip("Kapalıyken oyun eskisi gibi doğrudan başlar")] public bool acilisSahnesi = true;
    [Tooltip("Kapalıyken annenin sözleri yalnız yazıdır")] public bool acilisSesi = true;

    [Header("Kötü son (ses_animasyon_sozlesme.md, C; E ya da Boşluk geçer)")]
    [Tooltip("Can ya da süre bitince kısa sahne; kapalıyken doğrudan kaybetme ekranı")] public bool kotuSon = true;
    [Tooltip("Can bitince kamera yana ve yere düşer, kollar düşer, ekran kararır")] public bool olmeDususu = true;

    [Header("Veronica konuşur (cümleleri ve kayıtları SesAyarlari.veronica)")]
    [Tooltip("Kapalıyken oyunda ve finalde söz yok, açılışta yalnız yazı")] public bool veronicaSozleri = true;

    [Header("Birinci şahısta kol hareketleri (ses_animasyon_sozlesme.md, B)")]
    [Tooltip("Eşya alırken sol el uzanır, iterken iki kol öne gider")] public bool kolHareketleri = true;
    [Tooltip("Sol el şarjörü çıkarıp takar; kapalıyken kollar aşağı inip çıkar")] public bool sarjorHareketi = true;

    [Header("Annenin açılıştaki hareketleri (aynı belge, B4)")]
    [Tooltip("Uyanıp başını çevirir, konuşurken kıpırdar, arada öksürür; kapalıyken yalnız nefes alır")] public bool anneHareketleri = true;

    [Header("Hastanede yol (efe_notlari_sozlesme.md, C)")]
    [Tooltip("Sağ üstte bulunulan kat (yalnız hastanede)")] public bool katGostergesi = true;
    [Tooltip("Pusula sıradaki merdiveni gösterir, görev satırı kata göre yazar, merdiven kapılarında ışıyan oklar durur")] public bool hastaneYolu = true;

    static FikirAyarlari aktif;
    /// Dosyanın çalışan kopyası; dosya yoksa yukarıdaki varsayılanlar.
    public static FikirAyarlari Aktif
    {
        get
        {
            if (aktif != null) return aktif;
            FikirAyarlari dosya = Resources.Load<FikirAyarlari>("FikirAyarlari");
            return aktif = dosya != null ? Instantiate(dosya) : CreateInstance<FikirAyarlari>();
        }
    }
}
