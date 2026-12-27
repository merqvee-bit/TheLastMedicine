using UnityEngine;

/// Mermi, itme ve zombi saldırısı hasarı bu arayüzle verir.
/// Oyuncu ve zombi (Can), barikat ve sandık (Kirilabilir) bunu uygular.
public interface IHasarAlir
{
    /// nokta: vuruş yeri, yon: vuruşun geldiği yön (birim vektör).
    void HasarAl(float miktar, Vector3 nokta, Vector3 yon);
}
