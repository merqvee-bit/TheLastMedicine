using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// Karakter FBX'lerinin içe aktarma kuralı ve zombinin Animator denetleyicisi (karakter_sozlesme.md).
///   - ST_Zombi / ST_Manken_Zombi / ST_Veronica / ST_Manken_Veronica: Generic rig (oynanış kodu yalnız Animator parametresi yollar,
///     yeniden hedefleme ve IK kullanmaz; klipler bu iskelet için yapıldı). Klip adları kısa: "ST_X|Bekleme" -> "Bekleme".
///     Bekleme, Yurume, Kosma, Sersem döngülü; Saldiri döngüsüz. Kök hareketi yok.
///   - _Kirik ve ST_Kollar_FP: animasyonsuz, Animator yok.
///   - Denetleyici: Modeller/<model>_Animator.controller. Parametreler SAHNE.md: Hiz, Hazirlik, Sersem, Olu, Saldir.
public class KarakterKurali : AssetPostprocessor
{
    const string ModelKlasoru = "Assets/_Oyun/Modeller";
    static readonly string[] Karakterler = { "ST_Zombi", "ST_Manken_Zombi", "ST_Veronica", "ST_Manken_Veronica" };
    static readonly string[] Dongululer = { "Bekleme", "Yurume", "Kosma", "Sersem" };

    // Zombi.hazirlikSuresi (0,8 sn) ile Saldiri klibindeki vuruş karesi (0,5 sn) aynı ana düşsün
    const float SaldiriHizi = 0.5f / 0.8f;

    static string Ad(string yol) => Path.GetFileNameWithoutExtension(yol);
    static bool Karakter(string yol) => yol.StartsWith(ModelKlasoru) && Karakterler.Contains(Ad(yol));
    static bool Animasyonsuz(string yol) => yol.StartsWith(ModelKlasoru) &&
        (Ad(yol) == "ST_Kollar_FP" || Karakterler.Any(k => Ad(yol) == k + "_Kirik"));

    public override uint GetVersion() => 2;

    void OnPreprocessModel()
    {
        var m = (ModelImporter)assetImporter;
        if (Karakter(assetPath))
        {
            // Blender'ın iskelet düğümü (-90°) dosyanın tek kökü; Unity onu prefab köküne katlayınca dönüşü atıyor
            // ve K_Kalca'nın +90°'si yalnız kalıp manken yatıyor. Hiyerarşiyi korumak iskelet düğümünü dönüşüyle tutar.
            m.preserveHierarchy = true;
            m.animationType = ModelImporterAnimationType.Generic;
            m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            m.importAnimation = true;
            m.optimizeGameObjects = false; // parçalar ve çarpışmalar kemiklerin altında kalmalı
        }
        else if (Animasyonsuz(assetPath))
        {
            m.animationType = ModelImporterAnimationType.None;
            m.importAnimation = false;
        }
    }

    void OnPreprocessAnimation()
    {
        if (!Karakter(assetPath)) return;
        var m = (ModelImporter)assetImporter;
        var klipler = m.defaultClipAnimations;
        if (klipler == null || klipler.Length == 0) return;
        foreach (var k in klipler)
        {
            int ayrac = k.name.LastIndexOf('|');
            if (ayrac >= 0) k.name = k.name.Substring(ayrac + 1);
            k.loopTime = Dongululer.Contains(k.name);
            k.loopPose = false;
            k.lockRootRotation = k.lockRootHeightY = k.lockRootPositionXZ = false;
        }
        m.clipAnimations = klipler;
    }

    /// Şehri Yerleştir modelleri kopyaladıktan sonra çağırır: her karakter modeli için denetleyiciyi kurar.
    public static void Denetleyiciler()
    {
        foreach (string ad in Karakterler)
        {
            string yol = $"{ModelKlasoru}/{ad}.fbx";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(yol) != null) Denetleyici(ad, yol);
        }
    }

    static void Denetleyici(string ad, string fbx)
    {
        var klipler = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name);
        AnimationClip Klip(string k) => klipler.TryGetValue(k, out var c) ? c : null;

        string yol = $"{ModelKlasoru}/{ad}_Animator.controller";
        AssetDatabase.DeleteAsset(yol); // her seferinde aynı sonuç
        var ac = AnimatorController.CreateAnimatorControllerAtPath(yol);
        ac.AddParameter("Hiz", AnimatorControllerParameterType.Float);
        ac.AddParameter("Hazirlik", AnimatorControllerParameterType.Float);
        ac.AddParameter("Sersem", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Olu", AnimatorControllerParameterType.Bool);
        ac.AddParameter("Saldir", AnimatorControllerParameterType.Trigger);

        var sm = ac.layers[0].stateMachine;
        var bekleme = sm.AddState("Bekleme", new Vector3(300, 0));
        bekleme.motion = Klip("Bekleme");
        sm.defaultState = bekleme;

        // Yürüyüş klibi yerinde yürür (ilerlemeyi NavMesh yapar); oynatma hızı ajanın hızıyla (m/sn) çarpılır, ayak az kayar
        var yurume = sm.AddState("Yurume", new Vector3(300, 120));
        yurume.motion = Klip("Yurume") != null ? Klip("Yurume") : Klip("Kosma");
        yurume.speedParameter = "Hiz";
        yurume.speedParameterActive = true;

        var t = bekleme.AddTransition(yurume);
        t.hasExitTime = false; t.duration = 0.15f;
        t.AddCondition(AnimatorConditionMode.Greater, 0.15f, "Hiz");
        t = yurume.AddTransition(bekleme);
        t.hasExitTime = false; t.duration = 0.2f;
        t.AddCondition(AnimatorConditionMode.Less, 0.15f, "Hiz");

        if (Klip("Saldiri") != null)
        {
            var saldiri = sm.AddState("Saldiri", new Vector3(600, 0));
            saldiri.motion = Klip("Saldiri");
            saldiri.speed = SaldiriHizi;
            t = sm.AddAnyStateTransition(saldiri);
            t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0, "Saldir");
            t = saldiri.AddTransition(bekleme);
            t.hasExitTime = true; t.exitTime = 0.92f; t.duration = 0.15f;
        }
        if (Klip("Sersem") != null)
        {
            var sersem = sm.AddState("Sersem", new Vector3(600, 120));
            sersem.motion = Klip("Sersem");
            t = sm.AddAnyStateTransition(sersem);
            t.hasExitTime = false; t.duration = 0.1f; t.canTransitionToSelf = false;
            t.AddCondition(AnimatorConditionMode.If, 0, "Sersem");
            t = sersem.AddTransition(bekleme);
            t.hasExitTime = false; t.duration = 0.2f;
            t.AddCondition(AnimatorConditionMode.IfNot, 0, "Sersem");
        }
        EditorUtility.SetDirty(ac);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Karakter] {ad}_Animator.controller: klipler {string.Join(", ", klipler.Keys)}");
    }

    /// Model yerleştirilirken (ModelTak) çağrılır: Animator'ı olan modele denetleyicisini bağlar.
    public static void AnimatorBagla(Transform model)
    {
        var anim = model.GetComponent<Animator>();
        if (anim == null || anim.runtimeAnimatorController != null) return;
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{ModelKlasoru}/{model.name}_Animator.controller");
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }
}
