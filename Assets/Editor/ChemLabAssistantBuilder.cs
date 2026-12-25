using System.IO;
using System.Linq;
using ChemLab;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Import Humanoid des FBX Mixamo (Assets/Imported/Mixamo) et reglage des clips.</summary>
internal sealed class MixamoImport : AssetPostprocessor
{
    private bool IsMixamo => assetPath.Replace('\\', '/').Contains("/Imported/Mixamo/");
    private bool IsCharacter => Path.GetFileNameWithoutExtension(assetPath) == "Olivia";

    private void OnPreprocessModel()
    {
        if (!IsMixamo) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        mi.animationType = ModelImporterAnimationType.Human;
        mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        mi.importAnimation = !IsCharacter;
        mi.importCameras = false; mi.importLights = false;
        if (IsCharacter) mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
    }

    private void OnPreprocessAnimation()
    {
        if (!IsMixamo || IsCharacter) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        string name = Path.GetFileNameWithoutExtension(assetPath);
        bool loop = name.Contains("Idle") || name.Contains("Walk") || name.Contains("Talking") || name.Contains("Clapping");
        ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.name = name; c.loopTime = loop;
            c.lockRootRotation = true; c.keepOriginalOrientation = true;
            c.lockRootHeightY = true; c.keepOriginalPositionY = true;
            c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
        }
        mi.clipAnimations = clips;
    }
}

/// <summary>Cree l'Animator Controller et place l'assistante de labo dans l'annexe chimie.</summary>
internal static class ChemLabAssistantBuilder
{
    private const string Folder = "Assets/Imported/Mixamo/";
    private const string ControllerPath = Folder + "Assistante.controller";
    private const string ObjectName = "Assistante de labo (Mixamo)";

    [MenuItem("Tools/Chemistry Lab/Assistante - Importer et placer")]
    private static void Build()
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets/Imported/Mixamo" }))
            AssetDatabase.ImportAsset(AssetDatabase.GUIDToAssetPath(guid), ImportAssetOptions.ForceUpdate);

        // textures integrees au FBX Mixamo : extraites pour que les materiaux URP les retrouvent
        ModelImporter character = AssetImporter.GetAtPath(Folder + "Olivia.fbx") as ModelImporter;
        if (character != null && !AssetDatabase.IsValidFolder(Folder + "Textures"))
        {
            AssetDatabase.CreateFolder("Assets/Imported/Mixamo", "Textures");
            character.ExtractTextures(Folder + "Textures");
            AssetDatabase.Refresh();
            AssetDatabase.ImportAsset(Folder + "Olivia.fbx", ImportAssetOptions.ForceUpdate);
        }
        RemapMaterials();
        AnimatorController controller = BuildController();
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "Olivia.fbx");
        if (controller == null || model == null) { Debug.LogError("[Assistante] FBX Mixamo introuvables dans " + Folder); return; }

        GameObject old = GameObject.Find(ObjectName);
        if (old != null) Object.DestroyImmediate(old);

        GameObject lab = GameObject.Find("ChemLab_Generated");
        Vector3 spawn = lab != null ? lab.transform.TransformPoint(new Vector3(0.6f, 0f, -3.2f)) : Vector3.zero;
        GameObject root = new GameObject(ObjectName);
        root.transform.SetPositionAndRotation(spawn, Quaternion.Euler(0f, 180f, 0f));
        GameObject body = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
        body.name = "Olivia";
        Animator animator = body.GetComponent<Animator>();
        if (animator == null) animator = body.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        foreach (SkinnedMeshRenderer r in body.GetComponentsInChildren<SkinnedMeshRenderer>()) r.updateWhenOffscreen = false;

        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.radius = 0.28f; agent.height = 1.7f; agent.baseOffset = 0f;
        root.AddComponent<LabAssistant>().Configure(animator);

        Undo.RegisterCreatedObjectUndo(root, "Assistante");
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log("[Assistante] Olivia placee dans l'annexe chimie (" + spawn + "), controller : " + ControllerPath);
    }

    // Materiaux URP Lit explicites (diffuse + normal Mixamo) : rendu fiable quel que soit l'import des materiaux FBX
    private static void RemapMaterials()
    {
        string fbx = Folder + "Olivia.fbx";
        ModelImporter mi = AssetImporter.GetAtPath(fbx) as ModelImporter;
        if (mi == null) return;
        if (!AssetDatabase.IsValidFolder(Folder + "Materials")) AssetDatabase.CreateFolder("Assets/Imported/Mixamo", "Materials");
        Material[] embedded = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().ToArray();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        int index = 0;
        foreach (Material source in embedded)
        {
            Texture baseMap = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;
            if (baseMap == null && source.HasProperty("_MainTex")) baseMap = source.GetTexture("_MainTex");
            string id = (1001 + index++).ToString();
            string prefix = baseMap != null ? baseMap.name.Replace("_Diffuse", "") : "Ch11_" + id;
            if (baseMap == null) baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(Folder + "Textures/" + prefix + "_Diffuse.png");
            string normalPath = Folder + "Textures/" + prefix + "_Normal.png";
            if (AssetImporter.GetAtPath(normalPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }
            Texture normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);

            string matPath = Folder + "Materials/" + source.name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(lit); AssetDatabase.CreateAsset(m, matPath); }
            m.shader = lit;
            m.SetTexture("_BaseMap", baseMap); m.SetColor("_BaseColor", Color.white);
            if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.3f);
            EditorUtility.SetDirty(m);
            mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), source.name), m);
            Debug.Log($"[Assistante] materiau {source.name} -> {(baseMap != null ? baseMap.name : "AUCUNE texture")}{(normal != null ? " + normal" : "")}");
        }
        AssetDatabase.SaveAssets();
        mi.SaveAndReimport();
    }

    private static AnimationClip Clip(string file)
    {
        return AssetDatabase.LoadAllAssetsAtPath(Folder + "Animations/" + file + ".fbx")
            .OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
    }

    private static AnimatorController BuildController()
    {
        AnimationClip idle = Clip("Breathing Idle"), walk = Clip("Female Walk"), point = Clip("Pointing Forward"), talk = Clip("Talking"), clap = Clip("Clapping");
        if (idle == null || walk == null || point == null || talk == null || clap == null) { Debug.LogError("[Assistante] clip manquant"); return null; }

        AssetDatabase.DeleteAsset(ControllerPath);
        AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        c.AddParameter("Speed", AnimatorControllerParameterType.Float);
        c.AddParameter("Talk", AnimatorControllerParameterType.Bool);
        c.AddParameter("Point", AnimatorControllerParameterType.Trigger);
        c.AddParameter("Clap", AnimatorControllerParameterType.Trigger);
        AnimatorStateMachine sm = c.layers[0].stateMachine;

        AnimatorState sIdle = sm.AddState("Idle", new Vector3(300, 0, 0)); sIdle.motion = idle;
        AnimatorState sWalk = sm.AddState("Marche", new Vector3(300, 120, 0)); sWalk.motion = walk;
        AnimatorState sTalk = sm.AddState("Explique", new Vector3(560, 0, 0)); sTalk.motion = talk;
        AnimatorState sPoint = sm.AddState("Montre", new Vector3(560, 120, 0)); sPoint.motion = point;
        AnimatorState sClap = sm.AddState("Applaudit", new Vector3(560, -120, 0)); sClap.motion = clap;
        sm.defaultState = sIdle;

        Link(sIdle, sWalk, 0.2f).AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
        Link(sTalk, sWalk, 0.2f).AddCondition(AnimatorConditionMode.Greater, 0.15f, "Speed");
        Link(sWalk, sIdle, 0.25f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        Link(sIdle, sTalk, 0.3f).AddCondition(AnimatorConditionMode.If, 0f, "Talk");
        Link(sTalk, sIdle, 0.3f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Talk");
        AnyTo(sm, sPoint, "Point");
        AnyTo(sm, sClap, "Clap");
        Exit(sPoint, sIdle, 0.92f);
        Exit(sClap, sIdle, 1.85f);                                            // ~2 cycles de bravo
        Link(sPoint, sTalk, 0.3f).AddCondition(AnimatorConditionMode.If, 0f, "Talk"); // montre puis explique sans attendre la fin du clip
        AssetDatabase.SaveAssets();
        return c;
    }

    private static AnimatorStateTransition Link(AnimatorState from, AnimatorState to, float duration)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = false; t.duration = duration;
        return t;
    }

    private static void AnyTo(AnimatorStateMachine sm, AnimatorState to, string trigger)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.hasExitTime = false; t.duration = 0.2f; t.canTransitionToSelf = false;
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
    }

    private static void Exit(AnimatorState from, AnimatorState to, float exitTime)
    {
        AnimatorStateTransition t = from.AddTransition(to);
        t.hasExitTime = true; t.exitTime = exitTime; t.duration = 0.25f;
    }
}
