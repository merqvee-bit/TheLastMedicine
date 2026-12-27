using UnityEngine;
using UnityEngine.UI;

/// Kontroller ekranındaki tuş sütunu: eğilme tuşu tarayıcıda yalnız C, Windows'ta Ctrl / C.
[RequireComponent(typeof(Text))]
public class EgilmeMetni : MonoBehaviour
{
    public const string Yer = "Ctrl / C";

    void Awake()
    {
        Text t = GetComponent<Text>();
        t.text = t.text.Replace(Yer, Girdi.EgilTusu);
    }
}
