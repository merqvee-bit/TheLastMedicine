using UnityEngine;
using UnityEngine.UI;

/// Yazının arkasındaki açık renkli şerit (kullanıcının Figma tasarımı): sağa doğru saydamlaşır. Yazı uzunsa şerit uzar;
/// uzayan yalnız dolu kısımdır, saydamlaşan ucun boyu (solma) değişmez, böylece yazı hep açık zeminde kalır. Yazı boşsa şerit de görünmez.
[RequireComponent(typeof(Image))]
public class ArayuzSeridi : MonoBehaviour
{
    [SerializeField] Text yazi;
    [SerializeField, Tooltip("Tasarımdaki genişlik (px)")] float enAz = 391f;
    [SerializeField, Tooltip("Saydamlaşan ucun boyu (px)")] float solma = 235f;

    public float Solma => solma;

    Image serit;
    string sonMetin;

    void OnEnable() => Olc();
    void LateUpdate() { if (sonMetin != yazi.text) Olc(); }

    void Olc()
    {
        if (serit == null) serit = GetComponent<Image>();
        sonMetin = yazi.text;
        serit.enabled = !string.IsNullOrEmpty(sonMetin);
        RectTransform rt = serit.rectTransform;
        serit.pixelsPerUnitMultiplier = 235f / solma; // dokunun saydam kısmı 235 px
        // Yazı saydam uca en çok üçte biri kadar girer (orası hâlâ açık renktir)
        rt.sizeDelta = new Vector2(Mathf.Max(enAz, yazi.preferredWidth + 16f + solma * 0.67f), rt.sizeDelta.y);
    }
}
