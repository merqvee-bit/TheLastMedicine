using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Final sürüsünün pozları: zombi modelinin yürüme klibinden eşit aralıklı kareler alınır ve her biri tek Mesh'e birleştirilir.
/// Dosyalar Prefablar/Suru altındadır; varsa yeniden pişirilmez (model değişirse klasörü sil, "Oynanışı Kur"u çalıştır).
public static class SuruPisir
{
    const string Klasor = "Assets/_Oyun/Prefablar/Suru";
    const int PozSayisi = 10;

    // Modellerde koşma klibi yok: yürümenin bacak ve kol açısı büyütülür, gövde öne eğik durur (Suru.egim).
    const float BacakAbartma = 1.55f, KolAbartma = 1.8f;
    static readonly string[] Bacaklar = { "K_Bacak_Ust_L", "K_Bacak_Ust_R", "K_Bacak_Alt_L", "K_Bacak_Alt_R" };
    static readonly string[] Kollar = { "K_Kol_Ust_L", "K_Kol_Ust_R", "K_Kol_Alt_L", "K_Kol_Alt_R" };

    /// ornek: sahnede duran, materyalleri bağlanmış model. uzanan: kolları ileri uzanır (Yakala klibi), yoksa savrulur.
    /// Alt meshler: önce kıyafet, sonra parlayan gözler.
    public static Suru.Tip Pisir(GameObject ornek, List<AnimationClip> klipler, bool uzanan, Texture2D[] dokular)
    {
        AnimationClip klip = klipler.First(k => k.name == "Yurume"), yakala = klipler.FirstOrDefault(k => k.name == "Yakala");
        Transform[] kemikler = ornek.GetComponentsInChildren<Transform>();
        List<Transform> bacak = kemikler.Where(k => Bacaklar.Contains(k.name)).ToList(), kol = kemikler.Where(k => Kollar.Contains(k.name)).ToList();
        // Ortalama duruş: abartma bunun çevresinde yapılır
        klipler.First(k => k.name == "Bekleme").SampleAnimation(ornek, 0f);
        Dictionary<Transform, Quaternion> durus = bacak.Concat(kol).ToDictionary(k => k, k => k.localRotation), ileri = null;
        if (uzanan && yakala != null)
        {
            yakala.SampleAnimation(ornek, yakala.length * 0.5f);
            ileri = kol.ToDictionary(k => k, k => k.localRotation);
        }
        var gruplar = new List<Material>();
        foreach (Renderer r in ornek.GetComponentsInChildren<Renderer>())
            foreach (Material m in r.sharedMaterials)
                if (m != null && !m.name.EndsWith("_Ic") && !gruplar.Contains(m)) gruplar.Add(m);
        gruplar = gruplar.OrderBy(m => m.name.EndsWith("_Isik") ? 1 : 0).ToList();

        Directory.CreateDirectory(Klasor);
        var pozlar = new Mesh[PozSayisi];
        for (int i = 0; i < PozSayisi; i++)
        {
            string yol = $"{Klasor}/{ornek.name}_{i}.asset";
            pozlar[i] = AssetDatabase.LoadAssetAtPath<Mesh>(yol);
            if (pozlar[i] != null && pozlar[i].subMeshCount == gruplar.Count) continue;
            klip.SampleAnimation(ornek, klip.length * i / PozSayisi);
            foreach (Transform k in bacak) k.localRotation = Quaternion.SlerpUnclamped(durus[k], k.localRotation, BacakAbartma);
            foreach (Transform k in kol)
                k.localRotation = ileri != null ? Quaternion.Slerp(k.localRotation, ileri[k], 0.8f) : Quaternion.SlerpUnclamped(durus[k], k.localRotation, KolAbartma);
            Mesh yeni = Birlestir(ornek, gruplar);
            yeni.name = $"{ornek.name}_{i}";
            MeshUtility.SetMeshCompression(yeni, ModelImporterMeshCompression.Medium);
            AssetDatabase.DeleteAsset(yol);
            AssetDatabase.CreateAsset(yeni, yol);
            pozlar[i] = yeni;
        }
        Debug.Log($"[SuruPisir] {ornek.name}: {PozSayisi} poz, {pozlar[0].vertexCount} köşe, {pozlar[0].triangles.Length / 3} üçgen, {string.Join(", ", gruplar.Select(g => g.name))}, boy {pozlar[0].bounds.size.y:0.00}");
        return new Suru.Tip { pozlar = pozlar, malzemeler = gruplar.ToArray(), dokular = dokular };
    }

    static Mesh Birlestir(GameObject kok, List<Material> gruplar)
    {
        Matrix4x4 tersi = kok.transform.worldToLocalMatrix;
        var gecici = new List<Mesh>();
        var altlar = new CombineInstance[gruplar.Count];
        for (int g = 0; g < gruplar.Count; g++)
        {
            var parcalar = new List<CombineInstance>();
            foreach (Renderer r in kok.GetComponentsInChildren<Renderer>())
            {
                Mesh m;
                if (r is SkinnedMeshRenderer s) { m = new Mesh(); s.BakeMesh(m, true); gecici.Add(m); }
                else m = r.GetComponent<MeshFilter>().sharedMesh;
                for (int i = 0; i < r.sharedMaterials.Length && i < m.subMeshCount; i++)
                    if (r.sharedMaterials[i] == gruplar[g])
                        parcalar.Add(new CombineInstance { mesh = m, subMeshIndex = i, transform = tersi * r.transform.localToWorldMatrix });
            }
            var alt = new Mesh();
            alt.CombineMeshes(parcalar.ToArray(), true, true);
            gecici.Add(alt);
            altlar[g] = new CombineInstance { mesh = alt };
        }
        var sonuc = new Mesh();
        sonuc.CombineMeshes(altlar, false, false);
        sonuc.uv2 = null;
        sonuc.colors = null;
        sonuc.tangents = null;
        sonuc.RecalculateBounds();
        sonuc.Optimize();
        foreach (Mesh m in gecici) Object.DestroyImmediate(m);
        return sonuc;
    }
}
