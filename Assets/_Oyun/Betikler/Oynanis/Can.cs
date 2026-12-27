using System;
using UnityEngine;

/// Oyuncunun ve zombinin canı. Hasar ve ölüm olaylarını diğer betiklere duyurur.
public class Can : MonoBehaviour, IHasarAlir
{
    [SerializeField, Min(1)] float azamiCan = 100;

    public float Deger { get; private set; }
    public float Azami => azamiCan;
    public bool Olu => Deger <= 0;

    /// miktar, vuruşun geldiği yön
    public event Action<float, Vector3> HasarAldi;
    public event Action Oldu;

    void Awake() => Deger = azamiCan;

    public void HasarAl(float miktar, Vector3 nokta, Vector3 yon)
    {
        if (Olu || miktar <= 0) return;
        Deger = Mathf.Max(0, Deger - miktar);
        HasarAldi?.Invoke(miktar, yon);
        if (Olu) Oldu?.Invoke();
    }

    /// Azami canı değiştirir ve doldurur (dayanıklı zombi).
    public void AzamiYap(float yeni) => Deger = azamiCan = yeni;

    /// Can verir (bandaj, yeniden kalkan zombi); azamiyi geçmez.
    public void Iyiles(float miktar) => Deger = Mathf.Min(azamiCan, Deger + Mathf.Max(0, miktar));
}
