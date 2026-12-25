using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Test automatique en mode Play (lancable en batchmode) : rig VR, vignette, teleportation,
/// EPI enfiles par le geste, puis chaque poste prepare et realise etape par etape.
/// Rapport : Logs/PlayTest.txt. En batchmode, l'editeur se ferme a la fin (code 0 = OK).
/// </summary>
public static class ChemLabPlayTest
{
    private const string ScenePath = "Assets/Station/Scenes/Station.unity";
    private static IEnumerator<float> routine;
    private static double resumeAt;
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly List<string> errors = new List<string>();
    private static int failures;

    [MenuItem("Tools/Chemistry Lab/Test automatique (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        report.Clear(); errors.Clear(); failures = 0; routine = null;
        Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            if (errors.Count < 40) errors.Add($"{type}: {msg}\n{stack.Split('\n').FirstOrDefault()}");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (routine == null) { routine = Steps(); resumeAt = EditorApplication.timeSinceStartup + 4; return; }
        if (EditorApplication.timeSinceStartup < resumeAt) return;
        bool more;
        try { more = routine.MoveNext(); }
        catch (System.Exception e) { Check(false, "Exception dans le test : " + e); more = false; }
        if (more) { resumeAt = EditorApplication.timeSinceStartup + routine.Current; return; }
        Finish();
    }

    private static void Check(bool ok, string what)
    {
        if (!ok) failures++;
        report.AppendLine((ok ? "[OK]   " : "[FAIL] ") + what);
    }

    private static IEnumerator<float> Steps()
    {
        // 1. rig VR
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        Check(VRInput.Active && origin != null && origin.isActiveAndEnabled, "Rig XR actif (XR Origin)");
        Camera cam = origin != null ? origin.Camera : Camera.main;
        var vignette = cam != null ? cam.GetComponentInChildren<TunnelingVignetteController>(true) : null;
        Check(vignette != null && vignette.locomotionVignetteProviders.Count >= 1,
            $"Vignette de confort sous la camera ({(vignette != null ? vignette.locomotionVignetteProviders.Count : 0)} fournisseurs)");
        Check(Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None).Length > 0, $"Zones de teleportation : {Object.FindObjectsByType<TeleportationArea>(FindObjectsSortMode.None).Length}");
        Check(Object.FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None).Length > 0, $"Points de teleportation : {Object.FindObjectsByType<TeleportationAnchor>(FindObjectsSortMode.None).Length}");
        Check(Object.FindAnyObjectByType<VRHud>() != null, "Panneau VR (HUD monde) cree");
        Check(Object.FindAnyObjectByType<ChemLab.ChemistryGuide>() != null, "Guide (fleche) present");

        // 2. EPI par le geste
        // sans casque, XRI desactive les manettes non suivies : on reactive la main droite pour le test
        foreach (var m in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None)) m.enabled = false;
        foreach (var nf in Object.FindObjectsByType<NearFarInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (nf.transform.parent != null && nf.transform.parent.name.Contains("Right"))
                for (Transform t = nf.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        yield return .3f;
        NearFarInteractor hand = Object.FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None)
            .FirstOrDefault(h => h.name.Contains("Near-Far") && h.transform.parent != null && h.transform.parent.name.Contains("Right"))
            ?? Object.FindAnyObjectByType<NearFarInteractor>();
        Check(hand != null, "Interacteur main droite trouve");
        foreach (var drv in cam.GetComponents<Behaviour>()) if (drv.GetType().Name.Contains("TrackedPoseDriver")) drv.enabled = false;
        foreach (EpiItem.Kind kind in new[] { EpiItem.Kind.Lunettes, EpiItem.Kind.Blouse, EpiItem.Kind.Gants })
        {
            EpiItem epi = Object.FindObjectsByType<EpiItem>(FindObjectsSortMode.None).FirstOrDefault(e => e.Type == kind);
            if (epi == null || hand == null) { Check(false, "EPI introuvable : " + kind); continue; }
            var grab = epi.GetComponent<XRGrabInteractable>();
            // l'eleve se place loin de l'EPI, puis le saisit
            cam.transform.position = epi.transform.position + new Vector3(0f, .6f, -1.5f);
            hand.interactionManager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)grab);
            yield return .8f;
            Check(grab.isSelected && !EpiItem.IsWorn(kind), $"{kind} : saisi mais pas encore enfile (geste requis)");
            // l'eleve l'amene sur lui (yeux pour les lunettes, torse sinon)
            for (int i = 0; i < 20 && !EpiItem.IsWorn(kind); i++)
            {
                cam.transform.position = epi.transform.position + (kind == EpiItem.Kind.Lunettes ? Vector3.zero : Vector3.up * .4f);
                yield return .05f;
            }
            Check(EpiItem.IsWorn(kind), $"{kind} : enfile en l'amenant sur soi");
            if (grab != null && grab.isSelected) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
        }
        Check(EpiItem.AllWorn, "EPI complets");
        foreach (var drv in cam.GetComponents<Behaviour>()) if (drv.GetType().Name.Contains("TrackedPoseDriver")) drv.enabled = true;

        // 3. chaque poste : materiel + gestes, jusqu'a "BRAVO", puis Recommencer
        foreach (ManipStation st in ManipStation.All.ToArray())
        {
            if (st == null) continue;
            int lastStep = -2; double stuckSince = EditorApplication.timeSinceStartup; bool timeout = false;
            while (!st.Completed)
            {
                int step = st.CurrentStep;
                if (step != lastStep) { lastStep = step; stuckSince = EditorApplication.timeSinceStartup; }
                else if (EditorApplication.timeSinceStartup - stuckSince > 25) { timeout = true; break; }
                try { st.AutoStep(); } catch (System.Exception e) { Check(false, $"{st.Title} : exception a l'etape {step + 1} : {e.GetType().Name} {e.Message}"); timeout = true; break; }
                yield return .6f;
            }
            Check(!timeout, timeout ? $"{st.Title} : bloque a l'etape {lastStep + 1}/{st.StepCount}" : $"{st.Title} : preparation + {st.StepCount} etapes terminees");
            st.ResetStation();
            yield return 1.2f;
            Check(st.CurrentStep >= 0 && st.CurrentStep <= 1 && !st.Completed, $"{st.Title} : Recommencer remet le poste a zero (etape {st.CurrentStep + 1})");
        }
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        report.AppendLine();
        report.AppendLine($"Erreurs console pendant le test : {errors.Count}");
        foreach (string e in errors) report.AppendLine("  " + e);
        if (errors.Count > 0) failures++;
        report.Insert(0, failures == 0 ? "RESULTAT : TOUT OK\n\n" : $"RESULTAT : {failures} probleme(s)\n\n");
        string outPath = Path.Combine(Directory.GetCurrentDirectory(), "Logs/PlayTest.txt");
        File.WriteAllText(outPath, report.ToString());
        Debug.Log("[PlayTest] rapport : " + outPath + "\n" + report);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
