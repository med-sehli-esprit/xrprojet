using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Test Play des gestes de preparation (menisque, etiquettes, eponge) avec une main XR simulee, moins d'une minute.
/// Rapport : Logs/PreparationTest.txt, images : Logs/preparation/. En batchmode : code 0 = OK.
/// </summary>
public static class ChemLabPrecisionTest
{
    private static IEnumerator<float> routine;
    private static double resumeAt, startedAt;
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly List<string> errors = new List<string>();
    private static int failures;
    private static Transform cam;
    private static DemoHand hand;
    private static XRInteractionManager manager;

    [MenuItem("Tools/Chemistry Lab/Test preparation (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        report.Clear(); errors.Clear(); failures = 0; routine = null; startedAt = EditorApplication.timeSinceStartup;
        Directory.CreateDirectory("Logs/preparation");
        Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (stack.Contains("XRDeviceSimulatorUI")) { report.AppendLine("[INFO] erreur connue du simulateur XRI (batchmode sans clavier/souris)"); return; }
        errors.Add($"{type}: {msg}\n{stack}");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (routine == null) { routine = Steps(); resumeAt = EditorApplication.timeSinceStartup + 3; return; }
        if (EditorApplication.timeSinceStartup < resumeAt) return;
        bool more;
        try { more = routine.MoveNext(); } catch (System.Exception e) { Check(false, "Exception : " + e); more = false; }
        if (more && EditorApplication.timeSinceStartup - startedAt < 150) { resumeAt = EditorApplication.timeSinceStartup + routine.Current; return; }
        if (more) Check(false, "Test trop long, interrompu");
        Finish();
    }

    private static void Check(bool ok, string what) { if (!ok) failures++; report.AppendLine((ok ? "[OK]   " : "[FAIL] ") + what); }

    private static void Look(Vector3 from, Vector3 at) => cam.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
    private static void Take(XRBaseInteractable t) { hand.transform.SetPositionAndRotation(t.transform.position, Quaternion.identity); hand.Target = t; hand.Hold = true; if (((IXRSelectInteractable)t).isSelected) manager.CancelInteractableSelection((IXRSelectInteractable)t); manager.SelectEnter((IXRSelectInteractor)hand, t); }
    private static void Drop() { var t = hand.Target; hand.Hold = false; hand.Target = null; if (t != null && t.isSelected) manager.SelectExit((IXRSelectInteractor)hand, t); }

    private static IEnumerator<float> Steps()
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        cam = origin.Camera.transform;
        foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) d.enabled = false;
        manager = Object.FindAnyObjectByType<XRInteractionManager>();
        hand = new GameObject("Main de test").AddComponent<DemoHand>();
        ManipStation st = ManipStation.All.First(s => s is ElephantStation);
        Vector3 area = st.Area.TransformPoint(new Vector3(0f, 0f, .9f));   // centre de la paillasse
        Look(new Vector3(area.x, area.y + 1.6f, area.z - .9f), area + Vector3.up);
        yield return .3f;
        ProductLabel[] labels = Object.FindObjectsByType<ProductLabel>(FindObjectsSortMode.None);
        Check(labels.Length >= 6 && labels.Count(l => l.Required) == 6, $"{labels.Length} etiquettes, dont {labels.Count(l => l.Required)} obligatoires");
        foreach (ProductLabel l in labels) Check(l.Anchor != null, "Etiquette de " + l.Product);
        st.AutoStep(); yield return .6f; st.AutoStep(); yield return .8f;
        Check(st.Prepared && st.NextTarget(out _, out string text) && text.Contains("etiquette"), "Apres le materiel, l'etape suivante est la lecture de l'etiquette");

        // ---- etiquette
        ProductLabel label = labels.First(l => l.Product.StartsWith("Eau oxygenee"));
        var bottle = label.GetComponent<XRGrabInteractable>();
        Vector3 head = new Vector3(area.x, area.y + 1.6f, area.z - .9f); Look(head, head + Vector3.forward);
        Look(label.Anchor.position - Vector3.forward * .25f, label.Anchor.position);
        yield return 1.2f;
        Check(!label.Read, "Se pencher sur le flacon sans le prendre ne suffit pas");
        Look(head, head + Vector3.forward);
        Take(bottle); yield return .2f;
        Check(bottle.isSelected && ((IXRSelectInteractable)bottle).firstInteractorSelecting == (IXRSelectInteractor)hand, "Flacon pris en main");
        hand.transform.position += head + Vector3.forward * .7f - label.Anchor.position; yield return 1.2f;
        Check(!label.Read, "Flacon tenu a 70 cm : trop loin pour lire");
        hand.transform.rotation = Quaternion.Euler(0f, 180f, 0f); yield return .1f;
        hand.transform.position += head + Vector3.forward * .3f - label.Anchor.position; yield return 1.2f;
        Check(!label.Read, "Etiquette tournee de l'autre cote : rien a lire");
        hand.transform.rotation = Quaternion.identity; yield return .1f;
        hand.transform.position += head + Vector3.forward * .3f - label.Anchor.position; yield return 1.2f;
        Check(label.Read, "Etiquette face aux yeux a 30 cm : lue");
        ShotCamera("01_etiquette");
        yield return .3f;

        // ---- flaque : le flacon est incline au-dessus de la paillasse, sans recipient dessous
        hand.transform.position += new Vector3(area.x + .1f, area.y, area.z - .25f) + Vector3.up * (1.25f - 0f) - bottle.transform.position; yield return .2f;
        Look(new Vector3(area.x, area.y + 1.5f, area.z - .7f), new Vector3(area.x + .1f, area.y + .95f, area.z - .2f));
        int before = SpillPuddle.All.Count;
        hand.transform.rotation = Quaternion.Euler(0f, 0f, 95f); yield return .5f;
        hand.transform.rotation = Quaternion.identity; yield return 1.5f;
        Check(SpillPuddle.All.Count > before, $"Liquide verse a cote : {SpillPuddle.All.Count} flaque(s), {SpillPuddle.All.Sum(p => p.Ml):0} mL");
        if (SpillPuddle.All.Count == 0) yield break;
        SpillPuddle puddle = SpillPuddle.All[0];
        float height = puddle.transform.position.y - area.y;
        Check(puddle.Radius > .015f && height > .9f && height < 1.05f, $"Flaque sur la paillasse (hauteur {height:0.000} m, rayon {puddle.Radius * 100f:0.0} cm)");
        Check(SpillPuddle.Near(st.Area), "Le poste signale le liquide renverse");
        ShotCamera("02_flaque");
        Drop(); bottle.GetComponent<Equipment>().ReturnHome(); yield return .3f;

        // ---- eponge
        Sponge sponge = Object.FindObjectsByType<Sponge>(FindObjectsSortMode.None).OrderBy(s => (s.transform.position - puddle.transform.position).sqrMagnitude).First();
        Check(Object.FindObjectsByType<Sponge>(FindObjectsSortMode.None).Length == 9, "Une eponge par poste");
        Check(Vector3.Angle(sponge.transform.up, Vector3.up) < 3f && Mathf.Abs(sponge.transform.position.y - puddle.transform.position.y) < .01f, "L'eponge est posee a plat sur la paillasse");
        Vector3 spongeHome = sponge.transform.position;
        Take(sponge.GetComponent<XRGrabInteractable>()); yield return .1f;
        hand.transform.position += puddle.transform.position + Vector3.up * .15f - sponge.transform.position; yield return .1f;
        float ml = puddle.Ml;
        for (int i = 0; i < 10; i++) { hand.transform.position += Vector3.right * (i % 2 == 0 ? .05f : -.05f); yield return .03f; }
        Check(Mathf.Approximately(ml, puddle.Ml), "Eponge agitee au-dessus : la flaque reste");
        hand.transform.position += puddle.transform.position + Vector3.up * .003f - sponge.transform.position; yield return .1f;
        ml = puddle.Ml; yield return .6f;
        Check(Mathf.Approximately(ml, puddle.Ml), "Eponge posee sans frotter : la flaque reste");
        ShotCamera("03_eponge");
        int strokes = 0;
        while (SpillPuddle.All.Count > 0 && strokes < 120)
        {
            SpillPuddle p = SpillPuddle.All[0];
            hand.transform.position += p.transform.position + new Vector3(strokes % 2 == 0 ? .04f : -.04f, .003f, 0f) - sponge.transform.position; strokes++; yield return .03f;
        }
        Check(SpillPuddle.All.Count == 0 && !SpillPuddle.Near(st.Area), $"Eponge frottee : paillasse seche en {strokes} mouvements");
        Drop(); yield return .2f;

        // ---- menisque
        MeniscusReading reading = Object.FindAnyObjectByType<MeniscusReading>();
        Vessel cylinder = reading.GetComponent<Vessel>();
        Look(head, head + Vector3.forward); cylinder.Add(Sp.H2O2, 40f); yield return 1.5f;
        Check(st.NextTarget(out _, out text) && text.Contains("menisque"), "Apres le versement, l'etape suivante est la lecture du volume");
        Vector3 s0 = reading.Surface;
        Look(s0 + new Vector3(0f, .3f, -.4f), s0); yield return 1.4f;
        Check(!st.NextTarget(out _, out _), "Pendant la lecture, le halo du guide s'efface");
        Check(!reading.ReadOk && reading.ApparentMl > 45f, $"Yeux trop hauts ({reading.EyeAngle:0} degres) : on lit {reading.ApparentMl:0} mL au lieu de {cylinder.Volume:0}");
        ShotCamera("04_menisque_trop_haut");
        Look(s0 + new Vector3(0f, -.15f, -.4f), s0); yield return 1.4f;
        Check(!reading.ReadOk && reading.ApparentMl < 38f, $"Yeux trop bas : on lit {reading.ApparentMl:0} mL");
        Look(s0 + new Vector3(0f, .01f, -.4f), s0); yield return .4f;
        Check(!reading.ReadOk, "Passage rapide au bon niveau : pas encore valide");
        yield return 1f;
        Check(reading.ReadOk && Mathf.Abs(reading.ApparentMl - 40f) < 2f, $"Yeux au niveau du menisque : lecture juste ({reading.ApparentMl:0} mL)");
        ShotCamera("05_menisque_juste");
        yield return .4f;
        Check(st.NextTarget(out _, out text) && text.Contains("savon"), "Lecture validee : le poste passe a la suite");

        // ---- recommencer
        SpillPuddle.Add(new Vector3(area.x + .1f, area.y + 1.3f, area.z - .2f), 5f, Color.cyan); yield return .3f;
        Check(SpillPuddle.All.Count == 1, "Flaque ajoutee avant Recommencer");
        st.ResetStation(); yield return 1.2f;
        Check(SpillPuddle.All.Count == 0 && !reading.ReadOk && !label.Read && (sponge.transform.position - spongeHome).magnitude < .02f, "Recommencer : flaque effacee, lectures oubliees, eponge rangee");
    }

    private static void ShotCamera(string file)
    {
        Camera c = new GameObject("cam test").AddComponent<Camera>();
        c.CopyFrom(Camera.main); c.stereoTargetEye = StereoTargetEyeMask.None; c.fieldOfView = 60f; c.nearClipPlane = .03f; c.enabled = false;
        c.transform.SetPositionAndRotation(cam.position, cam.rotation);
        RenderTexture rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        Texture2D t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        RenderTexture.active = null; c.targetTexture = null;
        File.WriteAllBytes($"Logs/preparation/{file}.jpg", t.EncodeToJPG(88));
        Object.Destroy(t); Object.Destroy(rt); Object.Destroy(c.gameObject);
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        report.AppendLine($"\nErreurs console : {errors.Count}"); foreach (string e in errors.Take(10)) report.AppendLine("  " + e);
        if (errors.Count > 0) failures++;
        report.Insert(0, failures == 0 ? "RESULTAT : TOUT OK\n\n" : $"RESULTAT : {failures} probleme(s)\n\n");
        File.WriteAllText("Logs/PreparationTest.txt", report.ToString());
        Debug.Log("[PreparationTest]\n" + report);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
