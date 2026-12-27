using System.Collections.Generic;
using UnityEngine;

/// Öğrencinin modeli Animator ile gelince oynanış betikleri ona birkaç parametre yollar.
/// Animator yoksa ya da parametre tanımlı değilse hiçbir şey yapmaz (uyarı da basmaz).
/// Parametre adları: Hiz (float), Kosuyor (bool), Hazirlik (float), Sersem (bool), Olu (bool), Saldir/Ates/It (trigger).
public class AnimYuvasi
{
    readonly Animator animator;
    readonly HashSet<string> parametreler = new HashSet<string>();

    public AnimYuvasi(Transform govde)
    {
        animator = govde != null ? govde.GetComponentInChildren<Animator>() : null;
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (AnimatorControllerParameter p in animator.parameters) parametreler.Add(p.name);
    }

    public void Sayi(string ad, float deger) { if (parametreler.Contains(ad)) animator.SetFloat(ad, deger); }
    public void Isaret(string ad, bool deger) { if (parametreler.Contains(ad)) animator.SetBool(ad, deger); }
    /// Oynatma hızı (1 = klibin kendi hızı)
    public void Tempo(float hiz) { if (animator != null && animator.speed != hiz) animator.speed = hiz; }
    public void Tetik(string ad) { if (parametreler.Contains(ad)) animator.SetTrigger(ad); }
}
