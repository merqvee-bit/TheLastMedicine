using UnityEditor;
using UnityEditor.SceneManagement;

/// Editör açılınca sahne boşsa (Untitled) oyunun tek sahnesi Sehir.unity'yi açar.
/// Oturum başına bir kez çalışır; komut satırı (batchmode) açılışlarında hiçbir şey yapmaz.
[InitializeOnLoad]
static class SehirAc
{
    const string Sahne = "Assets/_Oyun/Sahneler/Sehir.unity";
    const string Bayrak = "Oyun.SehirAcildi";

    static SehirAc()
    {
        if (UnityEngine.Application.isBatchMode || SessionState.GetBool(Bayrak, false)) return;
        EditorApplication.delayCall += Ac;
    }

    static void Ac()
    {
        SessionState.SetBool(Bayrak, true);
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        var etkin = EditorSceneManager.GetActiveScene();
        if (!string.IsNullOrEmpty(etkin.path) || etkin.isDirty) return; // kullanıcı bir sahne açmışsa dokunma
        EditorSceneManager.OpenScene(Sahne);
    }
}
