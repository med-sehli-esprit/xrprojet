using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Test en mode Play (lancable en batchmode) : mains 3D, corps, origine au sol, saisie solide et robot ARC-7.
/// Rapport : Logs/VRBodyTest.txt, images dans Logs/vrbody/. Code 0 = OK.
/// </summary>
public static class ChemLabVRBodyTest
{
    private static IEnumerator<float> routine; private static double resumeAt, startedAt;
    private static readonly StringBuilder report = new StringBuilder(); private static readonly List<string> errors = new List<string>();
    private static int failures; private static Transform cam; private static XRInteractionManager manager;

    [MenuItem("Tools/Chemistry Lab/Test mains, corps et saisie (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        Directory.CreateDirectory("Logs/vrbody");
        report.Clear(); errors.Clear(); failures = 0; routine = null; startedAt = EditorApplication.timeSinceStartup;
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
        if (routine == null) { routine = Steps(); resumeAt = EditorApplication.timeSinceStartup + 4; return; }
        if (EditorApplication.timeSinceStartup < resumeAt) return;
        bool more;
        try { more = routine.MoveNext(); } catch (System.Exception e) { Check(false, "Exception : " + e); more = false; }
        if (more && EditorApplication.timeSinceStartup - startedAt < 150) { resumeAt = EditorApplication.timeSinceStartup + routine.Current; return; }
        if (more) Check(false, "Test trop long, interrompu");
        Finish();
    }

    private static void Check(bool ok, string what) { if (!ok) failures++; report.AppendLine((ok ? "[OK]   " : "[FAIL] ") + what); }

    private static IEnumerator<float> Steps()
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        VRRig rig = Object.FindAnyObjectByType<VRRig>();
        cam = origin.Camera.transform; manager = Object.FindAnyObjectByType<XRInteractionManager>();
        Check(origin.RequestedTrackingOriginMode == Unity.XR.CoreUtils.XROrigin.TrackingOriginMode.Floor, "Origine de suivi : sol (Floor)");
        float eyes = cam.position.y - origin.transform.position.y;
        Check(eyes > 1.2f && eyes < 2f, $"Sans casque, la vue reste a hauteur d'yeux ({eyes:0.00} m)");

        foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) d.enabled = false;
        foreach (var m in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true)) m.enabled = false;
        VRHand[] hands = origin.GetComponentsInChildren<VRHand>(true);
        Check(hands.Length == 2, $"{hands.Length} mains 3D");
        VRHand left = hands.First(h => h.Left), right = hands.First(h => !h.Left);
        foreach (VRHand h in hands) for (Transform t = h.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
        Check(!origin.GetComponentsInChildren<Transform>(true).Any(t => t.name.EndsWith("Controller Visual") && t.gameObject.activeSelf), "Modeles des manettes masques");
        VRBody body = Object.FindAnyObjectByType<VRBody>();
        Check(body != null, "Corps du joueur present"); if (body == null) yield break;

        SolutionStation st = Object.FindAnyObjectByType<SolutionStation>();
        Vector3 area = st.Area.TransformPoint(new Vector3(0f, 0f, .9f)); float top = area.y + .95f;
        rig.TeleportTo(new Vector3(area.x, 0f, area.z - 1.6f), Quaternion.identity);
        cam.position = new Vector3(area.x, origin.transform.position.y + 1.65f, area.z - 1.6f); cam.rotation = Quaternion.identity;
        void Hands(float forward, float down, float side)
        {
            foreach (VRHand h in hands) h.transform.parent.SetPositionAndRotation(cam.position + Vector3.forward * forward + Vector3.down * down + Vector3.right * (h.Left ? -side : side), Quaternion.identity);
        }
        Hands(.38f, .28f, .17f); yield return 1f;

        // ---- doigts
        Transform tip = right.GetComponentsInChildren<Transform>().First(t => t.name.EndsWith("HandMiddle4"));
        right.Forced = left.Forced = 0f; yield return .5f; float open = (tip.position - right.Wrist.position).magnitude;
        Shot("01_mains_ouvertes", cam.position, Quaternion.Euler(30f, 0f, 0f));
        right.Forced = left.Forced = 1f; yield return .5f; float closed = (tip.position - right.Wrist.position).magnitude;
        Shot("02_mains_fermees", cam.position, Quaternion.Euler(30f, 0f, 0f));
        Check(closed < open * .75f, $"Grip : les doigts se ferment ({open * 100f:0.0} -> {closed * 100f:0.0} cm)");
        Shot("03_main_droite_pres", right.transform.position + new Vector3(-.28f, .08f, -.05f), Quaternion.LookRotation(new Vector3(.28f, -.08f, .05f)));
        right.Forced = left.Forced = 0f; yield return .5f;
        Shot("04_main_droite_ouverte", right.transform.position + new Vector3(-.28f, .08f, -.05f), Quaternion.LookRotation(new Vector3(.28f, -.08f, .05f)));

        // ---- corps
        Check(body.WristGap(left) < .01f && body.WristGap(right) < .01f, $"Bras relies aux mains (ecart {body.WristGap(left) * 1000f:0} et {body.WristGap(right) * 1000f:0} mm)");
        Shot("05_corps_vu_par_soi", cam.position, Quaternion.Euler(62f, 0f, 0f));
        Shot("06_corps_de_cote", cam.position + new Vector3(1.7f, -.4f, .5f), Quaternion.LookRotation(new Vector3(-1.7f, -.35f, -.4f)));
        Shot("07_corps_de_face", cam.position + new Vector3(.3f, -.2f, 1.45f), Quaternion.LookRotation(new Vector3(-.3f, -.5f, -1.45f)));
        float hips = body.HipsPosition.y; cam.position += Vector3.down * .5f; Hands(.38f, .28f, .17f); yield return .4f;
        Check(body.HipsPosition.y < hips - .4f && Mathf.Abs(body.LowestFoot) < .2f, $"Accroupi : bassin {hips - body.HipsPosition.y:0.00} m plus bas, pied a {body.LowestFoot:0.00} m du sol");
        Shot("08_accroupi", cam.position + new Vector3(1.7f, .1f, .5f), Quaternion.LookRotation(new Vector3(-1.7f, -.45f, -.4f)));
        cam.position += Vector3.up * .5f; Hands(.38f, .28f, .17f); yield return .2f;

        // ---- gants
        Check(!right.Gloved, "Main nue avant l'EPI"); EpiItem.WearAll(); yield return .3f;
        Check(right.Gloved && left.Gloved, "Gants mis : les mains portent des gants");
        Shot("09_gants", cam.position, Quaternion.Euler(35f, 0f, 0f));

        // ---- saisie solide avec la vraie main XRI
        NearFarInteractor near = right.transform.parent.GetComponentInChildren<NearFarInteractor>(true);
        foreach (VRHand h in hands) foreach (var i in h.transform.parent.GetComponentsInChildren<XRBaseInteractor>()) if (i != near) i.enabled = false;
        DemoHand hand = new GameObject("Main de test").AddComponent<DemoHand>();
        hand.transform.SetParent(right.transform.parent, false);
        cam.position = new Vector3(area.x, origin.transform.position.y + 1.6f, area.z - .7f);
        XRGrabInteractable G(string n) => st.transform.parent.Find(n).GetComponent<XRGrabInteractable>();
        foreach (string item in new[] { "Becher 100 mL", "Fiole jaugee 100 mL", "Spatule" })
        {
            XRGrabInteractable g = G(item); Vector3 home = g.transform.position; Transform ctl = right.transform.parent;
            SolidGrabTransformer solid = g.GetComponent<SolidGrabTransformer>();
            ctl.SetPositionAndRotation(home + Vector3.up * .05f, Quaternion.identity);
            hand.Target = g; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, g); yield return .4f;
            for (int i = 0; i < 10; i++) { ctl.position += Vector3.up * .02f; yield return .02f; }
            Check(!solid.Blocked && g.transform.position.y > home.y + .1f, $"{item} : suit la main quand rien ne gene");
            if (item.StartsWith("Becher")) Shot("10_becher_en_main", ctl.position + new Vector3(-.12f, .22f, -.42f), Quaternion.LookRotation(new Vector3(.12f, -.2f, .42f)));
            for (int i = 0; i < 25; i++) { ctl.position += Vector3.down * .02f; yield return .02f; }
            float low = g.colliders.Where(c => c != null && !c.isTrigger).Min(c => c.bounds.min.y);
            Check(solid.Blocked && low > top - .012f, $"{item} : main 30 cm sous le plan, l'objet reste dessus (bas a {(low - top) * 1000f:0} mm du plan)");
            if (low < top - .012f) report.AppendLine($"[INFO] {item} objet {g.transform.position:F3} main {ctl.position:F3} tenu {g.isSelected} transformateurs {g.singleGrabTransformersCount} colliders " + string.Join(" ; ", g.colliders.Select(c => $"{c.name} {c.GetType().Name} {c.bounds.min:F3} {c.bounds.max:F3}")) + " dessous " + string.Join(" ; ", Physics.OverlapSphere(home, .3f).Where(c => c.attachedRigidbody == null).Select(c => $"{c.name} {c.bounds.min:F3} {c.bounds.max:F3}")));
            for (int i = 0; i < 20; i++) { ctl.position += Vector3.up * .02f; yield return .02f; }
            yield return .1f; Check(!solid.Blocked, $"{item} : libre des que la main remonte");
            ctl.position += home + Vector3.up * .004f - g.transform.position; yield return .15f;
            hand.Hold = false; hand.Target = null; if (g.isSelected) manager.SelectExit((IXRSelectInteractor)hand, g); yield return .3f;
        }

        // ---- robot ARC-7
        RobotAssistant robot = Object.FindAnyObjectByType<RobotAssistant>(); NavMeshAgent agent = robot.GetComponent<NavMeshAgent>();
        Vector3 from = robot.transform.position; float away = Flat(from - cam.position);
        report.AppendLine($"[INFO] ARC-7 : sur le NavMesh = {agent.isOnNavMesh}, position {from:F1}, distance au joueur {away:0.0} m");
        rig.TeleportTo(new Vector3(0f, 0f, -4f), Quaternion.identity); yield return .5f;
        Vector3 start = robot.transform.position; yield return 5f;
        Check(agent.isOnNavMesh && (robot.transform.position - start).magnitude + (start - from).magnitude > .5f, $"ARC-7 suit le joueur ({(robot.transform.position - start).magnitude:0.0} m en 5 s, joueur a {Flat(robot.transform.position - cam.position):0.0} m)");
    }

    private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

    private static void Shot(string file, Vector3 at, Quaternion rotation)
    {
        Camera c = new GameObject("cam test").AddComponent<Camera>();
        c.CopyFrom(Camera.main); c.stereoTargetEye = StereoTargetEyeMask.None; c.fieldOfView = 70f; c.nearClipPlane = .03f; c.enabled = false;
        c.transform.SetPositionAndRotation(at, rotation);
        RenderTexture rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        Texture2D t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        RenderTexture.active = null; c.targetTexture = null;
        File.WriteAllBytes($"Logs/vrbody/{file}.jpg", t.EncodeToJPG(88));
        Object.Destroy(t); Object.Destroy(rt); Object.Destroy(c.gameObject);
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        report.AppendLine($"\nErreurs console : {errors.Count}"); foreach (string e in errors.Take(10)) report.AppendLine("  " + e);
        if (errors.Count > 0) failures++;
        report.Insert(0, failures == 0 ? "RESULTAT : TOUT OK\n\n" : $"RESULTAT : {failures} probleme(s)\n\n");
        File.WriteAllText("Logs/VRBodyTest.txt", report.ToString());
        Debug.Log("[VRBodyTest]\n" + report);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
