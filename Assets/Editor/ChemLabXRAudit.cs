using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Audit XR de la scene Station (lancable en batchmode) : rig XR, locomotion, UI, primitives, scripts manquants.
/// Ecrit le rapport dans Logs/XRAudit.txt.
/// </summary>
public static class ChemLabXRAudit
{
    private const string ScenePath = "Assets/Station/Scenes/Station.unity";

    [MenuItem("Tools/Chemistry Lab/Audit XR (rapport)")]
    public static void Run()
    {
        var sb = new StringBuilder();
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject[] all = Resources.FindObjectsOfTypeAll<GameObject>()
            .Where(g => g.scene == scene).ToArray();
        sb.AppendLine($"Scene {ScenePath} : {all.Length} objets");

        // scripts manquants
        int missing = 0;
        foreach (GameObject g in all)
        {
            int n = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g);
            if (n > 0) { missing += n; sb.AppendLine($"  [MISSING SCRIPT] {Path(g)} ({n})"); }
        }
        sb.AppendLine($"Scripts manquants : {missing}");

        // composants XR cles
        string[] xrTypes = {
            "Unity.XR.CoreUtils.XROrigin", "UnityEngine.XR.Interaction.Toolkit.XRInteractionManager",
            "UnityEngine.XR.Interaction.Toolkit.Inputs.InputActionManager",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationProvider",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.SnapTurnProvider",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning.ContinuousTurnProvider",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement.ContinuousMoveProvider",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort.TunnelingVignetteController",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationArea",
            "UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.TeleportationAnchor",
            "UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable",
            "UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor",
            "UnityEngine.XR.Interaction.Toolkit.Interactors.XRRayInteractor",
            "UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor",
            "UnityEngine.XR.Interaction.Toolkit.UI.TrackedDeviceGraphicRaycaster",
            "UnityEngine.XR.Interaction.Toolkit.UI.XRUIInputModule",
            "UnityEngine.EventSystems.StandaloneInputModule",
            "UnityEngine.InputSystem.UI.InputSystemUIInputModule",
            "UnityEngine.UIElements.UIDocument",
            "VRRig", "ChemLab.Manip.ManipStation", "ChemLab.PreparationManager",
            "UnityEngine.AI.NavMeshAgent", "Unity.AI.Navigation.NavMeshSurface",
        };
        var asms = System.AppDomain.CurrentDomain.GetAssemblies();
        foreach (string tn in xrTypes)
        {
            System.Type t = asms.Select(a => a.GetType(tn)).FirstOrDefault(x => x != null);
            if (t == null) { sb.AppendLine($"  type introuvable : {tn}"); continue; }
            var comps = all.SelectMany(g => g.GetComponents(t)).Where(c => c != null).ToArray();
            int active = comps.Count(c => c is Behaviour b ? b.isActiveAndEnabled || (b.enabled && !b.gameObject.activeInHierarchy) : true);
            sb.AppendLine($"{t.Name} : {comps.Length}" + (comps.Length > 0 && comps.Length <= 4 ? "  -> " + string.Join(" | ", comps.Select(c => Path(c.gameObject) + (c is Behaviour b2 && !b2.enabled ? " (desactive)" : "") + (!c.gameObject.activeInHierarchy ? " (inactif)" : ""))) : ""));
        }

        // canvases
        foreach (GameObject g in all)
        {
            var c = g.GetComponent<Canvas>();
            if (c != null && c.isRootCanvas) sb.AppendLine($"  Canvas {c.renderMode} : {Path(g)}{(g.activeInHierarchy ? "" : " (inactif)")}");
        }
        foreach (GameObject g in all)
        {
            var d = g.GetComponent<UnityEngine.UIElements.UIDocument>();
            if (d != null) sb.AppendLine($"  UIDocument : {Path(g)} panel={(d.panelSettings != null ? d.panelSettings.name : "null")} active={g.activeInHierarchy}");
        }

        // primitives Unity (mesh integre)
        var prims = new Dictionary<string, int>();
        var primList = new List<string>();
        foreach (GameObject g in all)
        {
            var mf = g.GetComponent<MeshFilter>(); var mr = g.GetComponent<MeshRenderer>();
            if (mf == null || mr == null || mf.sharedMesh == null || !mr.enabled || !g.activeInHierarchy) continue;
            string p = AssetDatabase.GetAssetPath(mf.sharedMesh);
            if (p == "Library/unity default resources" || p.StartsWith("Resources/unity_builtin_extra"))
            {
                string m = mf.sharedMesh.name;
                prims[m] = prims.TryGetValue(m, out int k) ? k + 1 : 1;
                if (m != "Quad" && m != "Plane") primList.Add($"    {m} : {Path(g)}");
            }
        }
        sb.AppendLine("Primitives visibles : " + string.Join(", ", prims.Select(kv => kv.Key + "=" + kv.Value)));
        foreach (string l in primList.Take(200)) sb.AppendLine(l);

        // lumieres
        var lights = all.Select(g => g.GetComponent<Light>()).Where(l => l != null && l.isActiveAndEnabled).ToArray();
        sb.AppendLine($"Lumieres actives : {lights.Length} (realtime {lights.Count(l => l.lightmapBakeType == LightmapBakeType.Realtime)}, ombres {lights.Count(l => l.shadows != LightShadows.None)})");
        long tris = 0; int renderers = 0;
        foreach (GameObject g in all)
        {
            var mf = g.GetComponent<MeshFilter>(); var mr = g.GetComponent<MeshRenderer>();
            if (mf != null && mr != null && mr.enabled && g.activeInHierarchy && mf.sharedMesh != null) { renderers++; tris += mf.sharedMesh.triangles.LongLength / 3; }
            var smr = g.GetComponent<SkinnedMeshRenderer>();
            if (smr != null && smr.enabled && g.activeInHierarchy && smr.sharedMesh != null) { renderers++; tris += smr.sharedMesh.triangles.LongLength / 3; }
        }
        sb.AppendLine($"Renderers actifs : {renderers}, triangles : {tris:N0}");

        // build settings
        sb.AppendLine("Build Settings : " + string.Join(", ", EditorBuildSettings.scenes.Select(s => s.path + (s.enabled ? "" : " (off)"))));
        sb.AppendLine("Cible : " + EditorUserBuildSettings.activeBuildTarget);

        string outPath = System.IO.Path.Combine(Directory.GetCurrentDirectory(), "Logs/XRAudit.txt");
        File.WriteAllText(outPath, sb.ToString());
        Debug.Log("[XRAudit] rapport : " + outPath);
    }

    /// <summary>Relie la vignette de confort XRI au rig deja installe dans la scene Station.</summary>
    [MenuItem("Tools/Chemistry Lab/VR - Ajouter la vignette de confort")]
    public static void AssignVignette()
    {
        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        VRRig rig = Object.FindAnyObjectByType<VRRig>(FindObjectsInactive.Include);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChemLabVRSetup.VignettePrefab);
        if (rig == null || prefab == null) { Debug.LogError("[XRAudit] rig ou prefab de vignette introuvable"); return; }
        rig.ConfigureVignette(prefab);
        EditorUtility.SetDirty(rig);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[XRAudit] vignette de confort reliee au rig");
    }

    /// <summary>Batchmode : vignette puis audit.</summary>
    public static void FixAndAudit() { AssignVignette(); Run(); }

    private static string Path(GameObject g)
    {
        string p = g.name; Transform t = g.transform.parent;
        while (t != null) { p = t.name + "/" + p; t = t.parent; }
        return p;
    }
}
