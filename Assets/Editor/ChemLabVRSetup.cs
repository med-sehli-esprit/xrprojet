using System.Reflection;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;

/// <summary>Configure OpenXR + XR Interaction Toolkit et installe le rig VR dans la scene ouverte.</summary>
internal static class ChemLabVRSetup
{
    private const string Samples = "Assets/Samples/XR Interaction Toolkit/3.7.0/";
    private const string OriginPrefab = Samples + "Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
    private const string SimulatorPrefab = Samples + "XR Device Simulator/XR Device Simulator.prefab";
    internal const string VignettePrefab = Samples + "Starter Assets/TunnelingVignette/TunnelingVignette.prefab";
    private const string RigName = "VR_Rig";

    [MenuItem("Tools/Chemistry Lab/VR - 3. Configurer OpenXR et installer le rig")]
    private static void Setup()
    {
        ConfigureProject();
        InstallRig();
    }

    [MenuItem("Tools/Chemistry Lab/VR - Activer ou desactiver le mode VR")]
    private static void Toggle()
    {
        VRRig rig = Object.FindAnyObjectByType<VRRig>(FindObjectsInactive.Include);
        if (rig == null) { Debug.LogError("[VR] Pas de VR_Rig dans la scene : lancez d'abord VR - 3."); return; }
        Undo.RecordObject(rig, "Mode VR");
        rig.VrEnabled = !rig.VrEnabled;
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        EditorSceneManager.SaveScene(rig.gameObject.scene);
        Debug.Log(rig.VrEnabled ? "[VR] Mode VR ACTIVE (rig XR + simulateur sans casque)." : "[VR] Mode VR desactive : joueur clavier/souris.");
    }

    [MenuItem("Tools/Chemistry Lab/VR - Diagnostic (Play)")]
    private static void Diagnostic()
    {
        XROrigin o = Object.FindAnyObjectByType<XROrigin>();
        if (o == null) { Debug.Log("[VR] pas d'XR Origin actif"); return; }
        Transform c = o.Camera.transform;
        Debug.Log($"[VR] origin {o.transform.position} rot {o.transform.eulerAngles} | camera {c.position} rot {c.eulerAngles} local {c.localPosition} | offset {o.CameraFloorOffsetObject.transform.localPosition} | main={Camera.main?.name}");
        foreach (var i in o.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor>()) Debug.Log("[VR] interactor " + i.name + " actif=" + i.isActiveAndEnabled + " pos " + i.transform.position);
    }

    private static void ConfigureProject()
    {
        // Couche d'interaction 31 = Teleport (attendue par les interacteurs de teleportation du Starter Assets)
        System.Type layers = typeof(XRInteractionManager).Assembly.GetType("UnityEngine.XR.Interaction.Toolkit.InteractionLayerSettings");
        object settings = layers?.GetMethod("GetInstanceOrLoadOnly", BindingFlags.Static | BindingFlags.NonPublic)?.Invoke(null, null);
        if (settings != null)
        {
            layers.GetMethod("SetLayerNameAt", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(settings, new object[] { 31, "Teleport" });
            EditorUtility.SetDirty((Object)settings);
        }
        else Debug.LogWarning("[VR] InteractionLayerSettings introuvable : nommez la couche 31 'Teleport' dans Project Settings > XR Interaction Toolkit.");

        PlayerSettings.runInBackground = true;

        // XR Plug-in Management : OpenXR sur PC, initialise au demarrage
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget perTarget) || perTarget == null)
        {
            perTarget = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(perTarget, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, perTarget, true);
        }
        if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Standalone)) perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Standalone)) perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Standalone);
        XRGeneralSettings general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Standalone);
        general.InitManagerOnStart = true;
        XRPackageMetadataStore.AssignLoader(general.AssignedSettings, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Standalone);
        EditorUtility.SetDirty(general); EditorUtility.SetDirty(perTarget);

        // Profils de manettes : Quest (Touch / Touch Plus), Index, Vive, profil simple
        OpenXRSettings openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Standalone);
        if (openxr != null)
        {
            Enable<OculusTouchControllerProfile>(openxr);
            Enable<MetaQuestTouchPlusControllerProfile>(openxr);
            Enable<ValveIndexControllerProfile>(openxr);
            Enable<HTCViveControllerProfile>(openxr);
            Enable<KHRSimpleControllerProfile>(openxr);
            EditorUtility.SetDirty(openxr);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[VR] Projet configure : OpenXR (PC), profils de manettes, couche Teleport, Run In Background.");
    }

    private static void Enable<T>(OpenXRSettings settings) where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
    {
        T feature = settings.GetFeature<T>();
        if (feature != null) { feature.enabled = true; EditorUtility.SetDirty(feature); }
    }

    private static void InstallRig()
    {
        GameObject originAsset = AssetDatabase.LoadAssetAtPath<GameObject>(OriginPrefab);
        GameObject simulatorAsset = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
        if (originAsset == null) { Debug.LogError("[VR] Prefab introuvable : " + OriginPrefab); return; }

        GameObject old = GameObject.Find(RigName);
        if (old != null) Object.DestroyImmediate(old);

        JoueurInteraction player = Object.FindAnyObjectByType<JoueurInteraction>();
        GameObject desktopCamera = null;
        foreach (Camera cam in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            if (cam.CompareTag("MainCamera") && cam.GetComponentInParent<XROrigin>() == null) { desktopCamera = cam.gameObject; break; }

        GameObject root = new GameObject(RigName);
        new GameObject("XR Interaction Manager", typeof(XRInteractionManager)).transform.SetParent(root.transform, false);
        GameObject origin = (GameObject)PrefabUtility.InstantiatePrefab(originAsset, root.transform);
        if (player != null)
        {
            Vector3 forward = Vector3.ProjectOnPlane(player.transform.forward, Vector3.up);
            origin.transform.SetPositionAndRotation(new Vector3(player.transform.position.x, 0f, player.transform.position.z),
                forward.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(forward) : Quaternion.identity);
        }
        VRRig rig = root.AddComponent<VRRig>();
        rig.Configure(origin.GetComponent<XROrigin>(), desktopCamera, player, simulatorAsset);
        rig.ConfigureVignette(AssetDatabase.LoadAssetAtPath<GameObject>(VignettePrefab));

        Undo.RegisterCreatedObjectUndo(root, "Rig VR");
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveScene(root.scene);
        Debug.Log($"[VR] Rig installe dans '{root.scene.name}' (joueur : {(player != null ? player.name : "aucun")}, camera bureau : {(desktopCamera != null ? desktopCamera.name : "aucune")}).");
    }
}
