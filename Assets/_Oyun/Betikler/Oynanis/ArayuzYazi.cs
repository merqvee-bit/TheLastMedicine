using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// Arayüzdeki bütün yazılar. Metin Türkçe verilir ve Türkçe okunur (text); yalnız EKRANA çizilirken çevrilir,
/// çünkü Trajan'da ş, ğ, İ ve birkaç işaretin yeri boştur: ş→s, ğ→g, İ→I, kesme → ’. Ç, Ö, Ü ve ı fontta vardır.
public class ArayuzYazi : Text
{
    [SerializeField, Tooltip("Menü seçenekleri büyük harfle yazılır")] bool buyukHarf;
    [SerializeField, TextArea] string kaynak = "";

    public bool BuyukHarf
    {
        get => buyukHarf;
        set { buyukHarf = value; base.text = Cevir(kaynak, buyukHarf); }
    }

    /// Ekranda görünen hali
    public string Ekrandaki => m_Text;

    // Text çizerken de bu özelliği okur: o sırada çevrilmiş hali verilir.
    bool ciziliyor;
    public override string text
    {
        get => ciziliyor ? m_Text : kaynak;
        set
        {
            if (kaynak == value) return;
            kaynak = value ?? "";
            base.text = Cevir(kaynak, buyukHarf);
        }
    }

    protected override void OnPopulateMesh(VertexHelper v)
    {
        ciziliyor = true;
        base.OnPopulateMesh(v);
        ciziliyor = false;
    }

    static readonly StringBuilder yapici = new StringBuilder(128);

    public static string Cevir(string metin, bool buyuk = false)
    {
        yapici.Clear();
        foreach (char h in metin)
        {
            char c = h;
            if (buyuk) c = c == 'i' ? 'İ' : c == 'ı' ? 'I' : char.ToUpperInvariant(c);
            switch (c)
            {
                case 'ş': c = 's'; break;
                case 'Ş': c = 'S'; break;
                case 'ğ': c = 'g'; break;
                case 'Ğ': c = 'G'; break;
                case 'İ': c = 'I'; break;
                case '\'': c = '’'; break;
                case '+': case '"': case '#': case '<': case '=': case '>': case '@': case '\\': case '^': case '|': case '~': case '·': continue;
            }
            yapici.Append(c);
        }
        return yapici.ToString();
    }
}
