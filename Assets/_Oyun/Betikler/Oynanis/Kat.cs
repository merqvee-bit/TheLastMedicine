using UnityEngine;

/// Hastanenin katları (Belgeler/Notlar/kat_sozlesme.md). "İçeride mi" x-z'ye, kat y'ye göre bulunur.
public static class Kat
{
    public const int Disari = -1;
    const float BirinciKat = 3.6f, IkinciKat = 7.6f;

    /// Nokta hastanenin içindeyse katı (0, 1, 2), değilse Disari.
    public static int Bul(Vector3 p)
    {
        Vector4 d = OrtamYonetici.HastaneIci; // x1, z1, x2, z2
        if (p.x < d.x || p.x > d.z || p.z < d.y || p.z > d.w) return Disari;
        return p.y > IkinciKat ? 2 : p.y > BirinciKat ? 1 : 0;
    }

    /// Hiçbir binanın içinde değil
    public static bool Disarida(Vector3 p) => Bolge(p) == Disari;

    const int VeronicaEvi = 10, IlkGirilenEv = 11;
    static OrtamYonetici ortam;

    /// Sesin geçmediği bölümler: hastane katı (0-2), Veronica'nın evi (10), girilen evler (11, 12, 13), dışarısı (-1).
    public static int Bolge(Vector3 p)
    {
        int kat = Bul(p);
        if (kat != Disari) return kat;
        if (Icinde(OrtamYonetici.EvIci, p)) return VeronicaEvi;
        if (ortam == null) ortam = Object.FindAnyObjectByType<OrtamYonetici>();
        if (ortam != null)
            for (int i = 0; i < ortam.girilenEvler.Length; i++)
                if (Icinde(ortam.girilenEvler[i].ic, p)) return IlkGirilenEv + i;
        return Disari;
    }

    /// İki bölüm de hastanede mi (arada duvar değil döşeme var)
    public static bool IkisiDeHastane(int a, int b) => a >= 0 && a <= 2 && b >= 0 && b <= 2;

    static bool Icinde(Vector4 d, Vector3 p) => p.x >= d.x && p.x <= d.z && p.z >= d.y && p.z <= d.w;
}
