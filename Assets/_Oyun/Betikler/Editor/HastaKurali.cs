using System.Linq;
using UnityEditor;

/// ST_Zombi_Oturan, ST_Hasta_1..3, ST_Anne ve ST_Kollar_FP'nin içe aktarma kuralı (karakter sohbeti, 2026-12-24). KarakterKurali.cs ile aynı düzen:
/// Generic rig, hiyerarşi korunur, klip adları kısa. Otur ve Nefes döngülü; Irkil ve Kipirda bir kez oynar.
public class HastaKurali : AssetPostprocessor
{
    static readonly string[] Modeller = { "ST_Zombi_Oturan", "ST_Hasta_1", "ST_Hasta_2", "ST_Hasta_3", "ST_Anne", "ST_Kollar_FP" };
    public override int GetPostprocessOrder() => 10;   // KarakterKurali'ndan sonra: o, ST_Kollar_FP'ye "animasyonsuz" der
    bool Benim => Modeller.Any(m => assetPath.EndsWith($"/Modeller/{m}.fbx"));

    void OnPreprocessModel()
    {
        if (!Benim) return;
        var m = (ModelImporter)assetImporter;
        m.preserveHierarchy = true;             // iskelet düğümünün -90° dönüşü korunur; kapalıysa model yan yatar
        m.animationType = ModelImporterAnimationType.Generic;
        m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        m.importAnimation = true;
        m.optimizeGameObjects = false;          // K_Kafa sahnede kalsın: başı kod döndürür
    }

    void OnPreprocessAnimation()
    {
        if (!Benim) return;
        var m = (ModelImporter)assetImporter;
        var klipler = m.defaultClipAnimations;
        foreach (var k in klipler)
        {
            k.name = k.name.Substring(k.name.LastIndexOf('|') + 1);
            k.loopTime = k.name == "Otur" || k.name == "Nefes" || k.name == "Konusma" || k.name == "Dur";
            k.loopPose = false;
            k.lockRootRotation = k.lockRootHeightY = k.lockRootPositionXZ = false;
        }
        m.clipAnimations = klipler;
    }
}
