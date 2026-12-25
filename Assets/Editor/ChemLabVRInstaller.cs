using System.Collections.Generic;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEditor.PackageManager.UI;
using UnityEngine;

/// <summary>
/// Installe les paquets VR officiels Unity (XR Interaction Toolkit, OpenXR, XR Management)
/// puis importe les echantillons Starter Assets et XR Device Simulator de l'XRI.
/// Utilise uniquement l'API Package Manager : compile meme sans les paquets XR.
/// </summary>
internal static class ChemLabVRInstaller
{
    private static readonly string[] Packages =
    {
        "com.unity.xr.management",
        "com.unity.xr.openxr",
        "com.unity.xr.interaction.toolkit",
    };

    private static readonly Queue<string> pending = new Queue<string>();
    private static AddRequest current;

    [MenuItem("Tools/Chemistry Lab/VR - 1. Installer les paquets")]
    private static void Install()
    {
        pending.Clear();
        foreach (string p in Packages) pending.Enqueue(p);
        Next();
    }

    private static void Next()
    {
        if (pending.Count == 0) { Debug.Log("[VR] Paquets installes. Lancez ensuite : Tools > Chemistry Lab > VR - 2. Importer les echantillons."); return; }
        string id = pending.Dequeue();
        Debug.Log("[VR] Installation de " + id + " ...");
        current = Client.Add(id);
        EditorApplication.update += Poll;
    }

    private static void Poll()
    {
        if (current == null || !current.IsCompleted) return;
        EditorApplication.update -= Poll;
        if (current.Status == StatusCode.Success) Debug.Log("[VR] OK : " + current.Result.packageId);
        else Debug.LogError("[VR] Echec : " + (current.Error != null ? current.Error.message : "inconnu"));
        current = null;
        Next();
    }

    [MenuItem("Tools/Chemistry Lab/VR - 2. Importer les echantillons")]
    private static void ImportSamples()
    {
        int imported = 0;
        foreach (Sample sample in Sample.FindByPackage("com.unity.xr.interaction.toolkit", null))
        {
            if (sample.displayName != "Starter Assets" && sample.displayName != "XR Device Simulator") continue;
            if (sample.isImported) { Debug.Log("[VR] Deja importe : " + sample.displayName); imported++; continue; }
            if (sample.Import(Sample.ImportOptions.OverridePreviousImports)) { Debug.Log("[VR] Importe : " + sample.displayName + " -> " + sample.importPath); imported++; }
            else Debug.LogError("[VR] Import impossible : " + sample.displayName);
        }
        if (imported == 0) Debug.LogError("[VR] Echantillons introuvables : le paquet XR Interaction Toolkit est-il installe ?");
    }
}
