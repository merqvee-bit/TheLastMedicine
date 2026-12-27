using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

/// Komut satırından: -executeMethod PaketDenetimi.Yazdir
/// Her paketin sürümünü, hatalarını, kullanımdan kalkma bilgisini ve Unity'nin önerdiği sürümü Console'a yazar.
public static class PaketDenetimi
{
    [MenuItem("Oyun/Dünya/Paketleri Denetle")]
    public static void Yazdir()
    {
        ListRequest istek = Client.List(false, true);
        while (!istek.IsCompleted) System.Threading.Thread.Sleep(100);
        if (istek.Status != StatusCode.Success) { Debug.LogError("[Paket] Liste alınamadı: " + istek.Error?.message); return; }

        var rapor = new StringBuilder();
        int sorunlu = 0;
        foreach (var p in istek.Result.OrderBy(p => p.name))
        {
            bool hata = p.errors != null && p.errors.Length > 0;
            string onerilen = p.versions.recommended;
            bool eski = !string.IsNullOrEmpty(onerilen) && onerilen != p.version;
            bool sorun = hata || p.isDeprecated || eski || p.versions.deprecated.Contains(p.version);
            if (sorun) sorunlu++;
            rapor.Append($"{(sorun ? "!! " : "   ")}{p.name} {p.version} ({p.source}{(p.isDirectDependency ? ", doğrudan" : "")})");
            rapor.Append($" önerilen={onerilen} uyumlu_son={p.versions.latestCompatible}");
            if (p.isDeprecated) rapor.Append($" KULLANIMDAN_KALKTI: {p.deprecationMessage}");
            if (p.versions.deprecated.Contains(p.version)) rapor.Append(" BU_SURUM_KALDIRILDI");
            if (hata) rapor.Append(" HATA: " + string.Join(" | ", p.errors.Select(e => $"{e.errorCode} {e.message}")));
            // Sürüme göre değişen alanlar (imza vb.): ad içinde sign/status/compliance geçen her özelliği yaz
            foreach (var ozellik in typeof(UnityEditor.PackageManager.PackageInfo).GetProperties())
            {
                string ad = ozellik.Name.ToLowerInvariant();
                if (!(ad.Contains("sign") || ad.Contains("status") || ad.Contains("compliance") || ad.Contains("error"))) continue;
                object deger = ozellik.GetValue(p);
                string metin = deger is System.Collections.IEnumerable e2 && !(deger is string)
                    ? "[" + string.Join(", ", e2.Cast<object>()) + "]" : Ayrinti(deger);
                rapor.Append($" {ozellik.Name}={metin}");
            }
            rapor.AppendLine();
        }
        Debug.Log($"[Paket] {istek.Result.Count()} paket, sorunlu {sorunlu}:\n{rapor}");
    }

    // Yapı nesnelerinin alanlarını da yazar (ör. imza bilgisi)
    static string Ayrinti(object o)
    {
        if (o == null) return "null";
        var t = o.GetType();
        if (t.IsPrimitive || t.IsEnum || o is string) return o.ToString();
        return "{" + string.Join(", ", t.GetProperties().Select(p => $"{p.Name}:{p.GetValue(o)}")) + "}";
    }
}
