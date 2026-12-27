using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Menüdeki tek bir seçenek ("Başla", "Kontroller", "Devam" ...).
/// Fare üstüne gelince seçilir, basınca çalışır; klavyeyi OyunMenusu okur.
/// Seçili satırın şeridi parlar ve yazısı siyah olur; öbürlerinin şeridi soluk, yazısı açık renktir.
public class MenuSatiri : MonoBehaviour, IPointerEnterHandler, IPointerMoveHandler, IPointerDownHandler
{
    public enum Eylem { Basla, Kontroller, Cikis, Devam, YenidenBaslat, AnaMenu, Sarsinti, Geri }

    [SerializeField] Eylem eylem;
    [SerializeField] Text yazi;
    [SerializeField] Image serit;
    [SerializeField] Color seritRengi = new Color(0.851f, 0.851f, 0.851f);
    [SerializeField, Range(0, 1), Tooltip("Seçili olmayan satırın şeridi")] float solukSerit = 0.15f;
    [SerializeField, Range(0, 1), Tooltip("Seçili olmayan satırın yazısı")] float solukYazi = 0.75f;
    [SerializeField, Tooltip("Seçim geçişinin süresi (sn)")] float gecisSuresi = 0.15f;

    public Eylem Is => eylem;
    public bool Secili { get; set; }
    /// Kapalıyken satır soluk görünür ve tepki vermez (bitiş ekranının ilk 1,5 saniyesi).
    public bool Etkin { get; set; } = true;

    OyunMenusu menu;
    float gecis;

    public string Metin
    {
        get => yazi.text;
        set { if (yazi.text != value) yazi.text = value; }
    }

    void Awake() => menu = GetComponentInParent<OyunMenusu>(true);

    // Ekran yeniden açılınca geçiş yarım kalmış görünmesin.
    void OnEnable()
    {
        gecis = Secili ? 1 : 0;
        Ciz();
    }

    void Update()
    {
        gecis = Mathf.MoveTowards(gecis, Secili ? 1 : 0, Time.unscaledDeltaTime / Mathf.Max(0.01f, gecisSuresi));
        Ciz();
    }

    void Ciz()
    {
        float t = Mathf.SmoothStep(0, 1, gecis), gorunur = Etkin ? 1f : 0.35f;
        Color s = seritRengi, y = Color.Lerp(seritRengi, Color.black, t);
        s.a = Mathf.Lerp(solukSerit, 1f, t) * gorunur;
        y.a = Mathf.Lerp(solukYazi, 1f, t) * gorunur;
        serit.color = s;
        yazi.color = y;
    }

    // Fare kımıldamadan altına satır geldiyse (ekran yeni açıldıysa) seçim değişmez:
    // duraklatınca "Devam" seçili kalır, farenin durduğu yerdeki satıra atlamaz.
    public void OnPointerEnter(PointerEventData olay)
    {
        if (olay.IsPointerMoving() && menu != null) menu.FareyleSec(this);
    }

    public void OnPointerMove(PointerEventData olay)
    {
        if (olay.IsPointerMoving() && menu != null) menu.FareyleSec(this);
    }

    // Bırakınca değil basınca çalışır: tarayıcı fare kilidini ancak basılan tıkın bırakılışında verir.
    public void OnPointerDown(PointerEventData olay)
    {
        if (olay.button == PointerEventData.InputButton.Left && menu != null) menu.FareyleOnayla(this);
    }
}
