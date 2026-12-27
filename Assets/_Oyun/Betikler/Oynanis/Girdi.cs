using UnityEngine;
using UnityEngine.InputSystem;

/// Bütün kontroller tek yerde (CLAUDE.md, "Kontroller"). Projede yeni Input System etkin;
/// klavye ve fare doğrudan okunur. Bir tuşu değiştirmek için yalnız bu dosyaya bak.
public static class Girdi
{
    static Keyboard K => Keyboard.current;
    static Mouse F => Mouse.current;

    /// x: sağ/sol (D/A), y: ileri/geri (W/S)
    public static Vector2 Hareket
    {
        get
        {
            if (K == null) return Vector2.zero;
            float x = (K.dKey.isPressed ? 1 : 0) - (K.aKey.isPressed ? 1 : 0);
            float y = (K.wKey.isPressed ? 1 : 0) - (K.sKey.isPressed ? 1 : 0);
            return new Vector2(x, y);
        }
    }

    public static bool Kos => K != null && (K.leftShiftKey.isPressed || K.rightShiftKey.isPressed);
    /// Eğil / doğrul (aç/kapa)
    public static bool Egil => K != null && K.cKey.wasPressedThisFrame;
    /// Basılı tutuldukça eğil. Tarayıcıda okunmaz: Ctrl+W sekmeyi kapatır.
#if UNITY_WEBGL && !UNITY_EDITOR
    public static bool EgilBasili => false;
    public const string EgilTusu = "C";
#else
    public static bool EgilBasili => K != null && (K.leftCtrlKey.isPressed || K.rightCtrlKey.isPressed);
    public const string EgilTusu = "Ctrl / C";
#endif
    public static Vector2 Bakis => F != null ? F.delta.ReadValue() : Vector2.zero;
    public static bool Ates => F != null && F.leftButton.wasPressedThisFrame;
    public static bool Doldur => K != null && K.rKey.wasPressedThisFrame;
    public static bool It => (F != null && F.rightButton.wasPressedThisFrame) || (K != null && K.fKey.wasPressedThisFrame);
    public static bool Etkilesim => K != null && K.eKey.wasPressedThisFrame;
    /// Açılış ve final sahnesini geç
    public static bool Gec => K != null && (K.eKey.wasPressedThisFrame || K.spaceKey.wasPressedThisFrame);
    /// El feneri (oyun akarken). Duraklatma ekranında aynı tuş sarsıntı kısayoludur (Sarsinti).
    public static bool Fener => K != null && K.tKey.wasPressedThisFrame;
    public static bool KameraDegistir => K != null && K.vKey.wasPressedThisFrame;
    public static bool Duraklat => K != null && K.escapeKey.wasPressedThisFrame;
    public static bool Tikla => F != null && F.leftButton.wasPressedThisFrame;
    public static bool YenidenBaslat => K != null && K.rKey.wasPressedThisFrame;

    // Menüler (ana menü, duraklatma, bitiş): klavyeyle gezilir, fareyle de tıklanır.
    public static bool MenuYukari => K != null && (K.upArrowKey.wasPressedThisFrame || K.wKey.wasPressedThisFrame);
    public static bool MenuAsagi => K != null && (K.downArrowKey.wasPressedThisFrame || K.sKey.wasPressedThisFrame);
    public static bool MenuOnay => K != null && (K.enterKey.wasPressedThisFrame || K.numpadEnterKey.wasPressedThisFrame);
    public static bool MenuGeri => K != null && (K.escapeKey.wasPressedThisFrame || K.backspaceKey.wasPressedThisFrame);
    /// Duraklatma ekranında ekran sarsıntısını açıp kapatan kısayol
    public static bool Sarsinti => K != null && K.tKey.wasPressedThisFrame;
}
