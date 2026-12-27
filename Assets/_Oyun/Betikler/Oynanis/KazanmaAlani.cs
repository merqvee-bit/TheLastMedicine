using UnityEngine;

/// Veronica'nın evinin içi. İlaçla bu kutunun içine girince oyun kazanılır.
/// (Tetikleyici olayı yerine her karede "oyuncu kutunun içinde mi" diye bakar; ışınlamada da çalışır.)
[RequireComponent(typeof(BoxCollider))]
public class KazanmaAlani : MonoBehaviour
{
    BoxCollider alan;
    Transform oyuncu;

    void Start()
    {
        alan = GetComponent<BoxCollider>();
        GameObject o = GameObject.FindWithTag("Player");
        if (o != null) oyuncu = o.transform;
    }

    /// Oyuncu evin içinde mi?
    public bool Icinde => oyuncu != null && alan.bounds.Contains(oyuncu.position + Vector3.up * 0.9f);

    void Update()
    {
        OyunYoneticisi oyun = OyunYoneticisi.Ornek;
        if (oyun != null && oyun.IlacAlindi && oyun.Durum == OyunYoneticisi.Hal.Oynaniyor && Icinde) oyun.Kazan();
    }
}
