using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Fikir F1: ST_Zombi_Erkek, _Uzun, _Kisa ve _Eski'nin içe aktarma kuralı. ST_Zombi ile aynı kural (KarakterKurali.cs):
/// iskelet, parça ve klip adları ortak. Denetleyici de ortaktır; tip yalnız kendi kliplerini takar (Animator Override).
public class ZombiTipKurali : AssetPostprocessor
{
    const string Klasor = "Assets/_Oyun/Modeller/";
    public static readonly string[] Modeller = { "ST_Zombi_Erkek", "ST_Zombi_Uzun", "ST_Zombi_Kisa", "ST_Zombi_Eski" };

    bool Tip => Modeller.Any(m => assetPath == $"{Klasor}{m}.fbx");
    bool Kirik => Modeller.Any(m => assetPath == $"{Klasor}{m}_Kirik.fbx");

    public override uint GetVersion() => 2;

    void OnPreprocessModel()
    {
        var m = (ModelImporter)assetImporter;
        if (Tip)
        {
            m.preserveHierarchy = true;
            m.animationType = ModelImporterAnimationType.Generic;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = true;
            m.optimizeGameObjects = false;
        }
        else if (Kirik)
        {
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
        }
    }

    void OnPreprocessAnimation()
    {
        if (!Tip) return;
        var m = (ModelImporter)assetImporter;
        ModelImporterClipAnimation[] klipler = m.defaultClipAnimations;
        foreach (ModelImporterClipAnimation k in klipler)
        {
            k.name = k.name.Substring(k.name.LastIndexOf('|') + 1);
            k.loopTime = k.name != "Saldiri";
            k.loopPose = false;
            k.lockRootRotation = k.lockRootHeightY = k.lockRootPositionXZ = false;
        }
        m.clipAnimations = klipler;
    }

    /// ST_Zombi'nin denetleyicisini bu tipin klipleriyle döndürür. Dosya yerinde güncellenir (başvurular kopmasın).
    public static AnimatorOverrideController Denetleyici(string model)
    {
        var asil = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Klasor + "ST_Zombi_Animator.controller");
        if (asil == null) return null;
        string yol = $"{Klasor}{model}_Animator.overrideController";
        var o = AssetDatabase.LoadAssetAtPath<AnimatorOverrideController>(yol);
        if (o == null)
        {
            o = new AnimatorOverrideController();
            AssetDatabase.CreateAsset(o, yol);
        }
        o.runtimeAnimatorController = asil;
        List<AnimationClip> klipler = AssetDatabase.LoadAllAssetsAtPath($"{Klasor}{model}.fbx").OfType<AnimationClip>().ToList();
        var ciftler = new List<KeyValuePair<AnimationClip, AnimationClip>>();
        o.GetOverrides(ciftler);
        for (int i = 0; i < ciftler.Count; i++)
            ciftler[i] = new KeyValuePair<AnimationClip, AnimationClip>(ciftler[i].Key, klipler.FirstOrDefault(k => k.name == ciftler[i].Key.name));
        o.ApplyOverrides(ciftler);
        EditorUtility.SetDirty(o);
        AssetDatabase.SaveAssetIfDirty(o);
        return o;
    }
}
