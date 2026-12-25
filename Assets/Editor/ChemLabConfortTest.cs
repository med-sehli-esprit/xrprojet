using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using ChemLab.Confort;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Test Play des interactions d'environnement (chaises, eclairage, climatisation) avec une main XR simulee.
/// Rapport : Logs/ConfortTest.txt, images : Logs/confort/. Lancable en batchmode (code 0 = OK).
/// </summary>
public static class ChemLabConfortTest
{
    private static IEnumerator<float> routine;
    private static double resumeAt, startedAt;
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly List<string> errors = new List<string>();
    private static int failures;
    private static Transform room;

    [MenuItem("Tools/Chemistry Lab/Test confort (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        report.Clear(); errors.Clear(); failures = 0; routine = null; startedAt = EditorApplication.timeSinceStartup;
        Directory.CreateDirectory("Logs/confort");
        Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        if (stack.Contains("XRDeviceSimulatorUI")) { report.AppendLine("[INFO] erreur connue du simulateur XRI (pas de clavier/souris en batchmode)"); return; }
        errors.Add($"{type}: {msg}\n{stack}");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (routine == null) { routine = Steps(); resumeAt = EditorApplication.timeSinceStartup + 4; return; }
        if (EditorApplication.timeSinceStartup < resumeAt) return;
        bool more;
        try { more = routine.MoveNext(); } catch (System.Exception e) { Check(false, "Exception : " + e); more = false; }
        if (more && EditorApplication.timeSinceStartup - startedAt < 240) { resumeAt = EditorApplication.timeSinceStartup + routine.Current; return; }
        if (more) Check(false, "Test trop long, interrompu");
        Finish();
    }

    private static void Check(bool ok, string what) { if (!ok) failures++; report.AppendLine((ok ? "[OK]   " : "[FAIL] ") + what); }

    private static IEnumerator<float> Steps()
    {
        room = GameObject.Find("ChemLab_Generated").transform;
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        Transform cam = origin.Camera.transform;
        foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) d.enabled = false;
        cam.localPosition = new Vector3(0f, 1.6f - origin.CameraFloorOffsetObject.transform.localPosition.y, 0f); cam.localRotation = Quaternion.identity;
        VRRig rig = Object.FindAnyObjectByType<VRRig>();
        rig.TeleportTo(room.TransformPoint(new Vector3(-.05f, 0f, -3.4f)), Quaternion.Euler(0f, 180f, 0f));
        DemoHand hand = new GameObject("Main de test").AddComponent<DemoHand>();
        XRInteractionManager manager = Object.FindAnyObjectByType<XRInteractionManager>();
        yield return .3f;

        // ---- eclairage
        LabLighting lighting = Object.FindAnyObjectByType<LabLighting>();
        WallSwitch lightSwitch = Object.FindObjectsByType<WallSwitch>(FindObjectsSortMode.None).First(s => s.name.Contains("eclairage"));
        WristKnob dimmer = Knob("intensite"), warmth = Knob("ambiance"), thermostat = Knob("thermostat");
        Light lamp = room.Find("Plafonnier chimie").GetComponent<Light>();
        Light other = GameObject.Find("Experiences/Plafonnier").GetComponent<Light>(); float otherIntensity = other.intensity;
        float full = lamp.intensity;
        Check(lighting.LampCount >= 14 && full > 1f && lightSwitch.On, $"Eclairage allume au depart ({lighting.LampCount} lampes, plafonnier {full:0.0})");
        Shot("01_pupitre", new Vector3(-.05f, 1.5f, -3.75f), new Vector3(-.05f, 1.35f, -4.8f), 60f);
        Shot("02_entree", new Vector3(-.05f, 1.6f, -2.4f), new Vector3(-.05f, 2.1f, -4.8f), 75f);
        Shot("03_salle_allumee", new Vector3(0f, 2.6f, 2f), new Vector3(0f, .8f, 12f), 75f);

        // toucher du doigt : la vraie main XRI est amenee sur la plaque
        foreach (var m in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None)) m.enabled = false;
        NearFarInteractor finger = origin.GetComponentsInChildren<NearFarInteractor>(true).First(h => h.transform.parent.name.Contains("Right"));
        for (Transform t = finger.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        Transform controller = finger.transform.parent;
        void Finger(Vector3 world) { controller.position += world - finger.transform.position; }
        Finger(lightSwitch.transform.position + room.forward * .4f);
        yield return 1.3f;
        Check(lightSwitch.On, "Main devant l'interrupteur sans le toucher : rien ne bascule");
        Finger(lightSwitch.transform.position + room.forward * .02f);
        yield return .9f;
        Check(!lightSwitch.On && lamp.intensity < .01f && !lamp.enabled, $"Interrupteur touche : lumiere eteinte (plafonnier {lamp.intensity:0.00})");
        Check(Mathf.Approximately(other.intensity, otherIntensity), "La salle de physique garde son eclairage");
        yield return 1f;
        Check(!lightSwitch.On, "Doigt laisse sur la plaque : une seule bascule");
        Shot("04_salle_eteinte", new Vector3(0f, 2.6f, 2f), new Vector3(0f, .8f, 12f), 75f);
        Finger(lightSwitch.transform.position + room.forward * .4f); yield return .3f;
        Finger(lightSwitch.transform.position + room.forward * .02f); yield return .9f;
        Check(lightSwitch.On && Mathf.Abs(lamp.intensity - full) < .05f, "Deuxieme toucher : lumiere rallumee");
        Finger(room.TransformPoint(new Vector3(0f, 1f, 0f)));

        // molettes : saisir puis tourner le poignet
        foreach (float w in Turn(hand, manager, dimmer, 90f)) yield return w;   // anti-horaire vu de face
        yield return .6f;
        Check(Mathf.Abs(dimmer.Value - .5f) < .03f && lamp.intensity < full * .62f && lamp.intensity > full * .48f, $"Intensite baissee en tournant le poignet de 90 degres (valeur {dimmer.Value:0.00}, plafonnier {lamp.intensity:0.0})");
        foreach (float w in Turn(hand, manager, warmth, 80f)) yield return w;
        yield return .3f;
        Check(warmth.Value < .1f && lamp.color.b < lamp.color.r - .25f, $"Ambiance chaude (couleur {lamp.color})");
        Shot("05_ambiance_chaude", new Vector3(0f, 2.6f, 2f), new Vector3(0f, .8f, 12f), 75f);
        foreach (float w in Turn(hand, manager, warmth, -80f)) yield return w;
        foreach (float w in Turn(hand, manager, dimmer, -100f)) yield return w;
        yield return .6f;
        Check(Mathf.Approximately(dimmer.Value, 1f) && Mathf.Abs(lamp.intensity - full) < .05f, "Sens horaire : retour a 100 %");

        // ---- climatisation
        AirConditioning air = Object.FindAnyObjectByType<AirConditioning>();
        WallSwitch airSwitch = Object.FindObjectsByType<WallSwitch>(FindObjectsSortMode.None).First(s => s.name.Contains("climatisation"));
        AirConditionerUnit unit = Object.FindObjectsByType<AirConditionerUnit>(FindObjectsSortMode.None).First(u => u.name.Contains("entree"));
        Check(!air.On && !unit.Blowing && unit.Opening < .01f && Mathf.Abs(air.RoomTemperature - 27f) < .2f, $"Clim a l'arret au depart, salle a {air.RoomTemperature:0.0} C");
        airSwitch.Interagir(null);
        foreach (float w in Turn(hand, manager, thermostat, 45f)) yield return w;
        float before = air.RoomTemperature;
        yield return 4f;
        Check(air.On && unit.Blowing && unit.Opening > .9f, "Clim en marche : volet ouvert, souffle visible");
        Check(air.Setpoint < 20f && air.RoomTemperature < before - .8f, $"Consigne {air.Setpoint:0.0} C : la salle refroidit ({before:0.0} -> {air.RoomTemperature:0.0} C)");
        Shot("06_clim_froid", new Vector3(.9f, 1.8f, -2.6f), new Vector3(-.05f, 2.5f, -4.8f), 70f);
        foreach (float w in Turn(hand, manager, thermostat, -170f)) yield return w;
        before = air.RoomTemperature; yield return 4f;
        Check(air.Setpoint > 29f && air.RoomTemperature > before + .5f, $"Consigne {air.Setpoint:0.0} C : la salle se rechauffe ({before:0.0} -> {air.RoomTemperature:0.0} C)");
        Shot("07_clim_chaud", new Vector3(.9f, 1.8f, -2.6f), new Vector3(-.05f, 2.5f, -4.8f), 70f);
        airSwitch.Interagir(null); yield return 3.5f;
        Check(!air.On && !unit.Blowing && unit.Opening < .05f, "Clim arretee : souffle coupe, volet ferme");

        // ---- chaises
        RollingChair[] chairs = Object.FindObjectsByType<RollingChair>(FindObjectsSortMode.None).OrderBy(c => c.name).ToArray();
        Check(chairs.Length == 6, $"Chaises : {chairs.Length}");
        RollingChair chair = chairs[1]; Rigidbody rb = chair.GetComponent<Rigidbody>();
        Shot("08_chaise", chair.transform, new Vector3(1f, 1.3f, 1.3f), .5f);
        Vector3 from = chair.transform.position;
        hand.transform.SetPositionAndRotation(chair.transform.TransformPoint(new Vector3(0f, .85f, -.2f)), Quaternion.identity);
        Grab(hand, manager, chair); yield return .2f;
        Check(chair.isSelected, "Chaise attrapee par le dossier");
        for (int i = 0; i < 40; i++) { hand.transform.position += room.TransformDirection(new Vector3(0f, .005f, -.04f)); yield return .03f; }
        yield return .4f;
        Vector3 moved = room.InverseTransformVector(chair.transform.position - from);
        Check(moved.z < -1.3f && Mathf.Abs(chair.transform.position.y - from.y) < .01f, $"La chaise roule avec la main et reste au sol (deplacement {moved})");
        float yaw = chair.transform.eulerAngles.y;
        for (int i = 0; i < 20; i++) { hand.transform.rotation = Quaternion.Euler(0f, 3f, 0f) * hand.transform.rotation; yield return .03f; }
        yield return .5f;
        Check(Mathf.Abs(Mathf.DeltaAngle(yaw, chair.transform.eulerAngles.y) - 60f) < 8f, $"Tourner la main fait pivoter la chaise ({Mathf.DeltaAngle(yaw, chair.transform.eulerAngles.y):0} degres)");
        Check(Vector3.Angle(chair.transform.up, Vector3.up) < 1f, "La chaise reste bien droite");
        // contre la reserve (bord z 4,9) : elle doit buter, pas traverser
        for (int i = 0; i < 40; i++) { hand.transform.position += room.TransformDirection(new Vector3(0f, 0f, -.1f)); yield return .03f; }
        yield return .5f;
        float z = room.InverseTransformPoint(chair.transform.position).z;
        Check(z > 5f, $"La chaise bute contre la paillasse (z = {z:0.00}, bord a 4,92)");
        Release(hand, manager, chair); yield return .3f;

        // s'asseoir
        RollingChair seat = chairs[4];
        hand.transform.position = seat.transform.position + Vector3.up * .8f;
        Grab(hand, manager, seat); yield return .2f;
        float standing = cam.position.y; var offset = origin.CameraFloorOffsetObject.transform; float offsetY = offset.localPosition.y;
        ((IXRActivateInteractable)seat).OnActivated(new ActivateEventArgs { interactableObject = seat });
        yield return 1f;
        Vector3 gap = cam.position - seat.transform.position; gap.y = 0f;
        Check(seat.Occupied && gap.magnitude < .2f && Mathf.Abs(cam.position.y - 1.2f) < .12f, $"Assis : regard a {cam.position.y:0.00} m (debout {standing:0.00}), ecart au siege {gap.magnitude:0.00} m");
        Check(Vector3.Angle(Vector3.ProjectOnPlane(cam.forward, Vector3.up), seat.transform.forward) < 5f, "Assis : le regard suit l'avant de la chaise");
        ShotCamera("09_assis", cam);
        yaw = seat.transform.eulerAngles.y;
        origin.RotateAroundCameraUsingOriginUp(45f); yield return .3f;
        Check(seat.Occupied && Mathf.Abs(Mathf.DeltaAngle(yaw, seat.transform.eulerAngles.y) - 45f) < 2f, "Assis : tourner fait pivoter le siege");
        rig.TeleportTo(room.TransformPoint(new Vector3(0f, 0f, 1f)), Quaternion.identity);
        yield return .6f;
        Check(!seat.Occupied && Mathf.Abs(offset.localPosition.y - offsetY) < .001f && !seat.GetComponent<Rigidbody>().isKinematic, "Se deplacer = se lever : hauteur de vue retablie, chaise libre");
    }

    private static WristKnob Knob(string part) => Object.FindObjectsByType<WristKnob>(FindObjectsSortMode.None).First(k => k.name.Contains(part));

    private static void Grab(DemoHand hand, XRInteractionManager manager, XRBaseInteractable target)
    { hand.Target = target; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, target); }

    private static void Release(DemoHand hand, XRInteractionManager manager, XRBaseInteractable target)
    { hand.Hold = false; hand.Target = null; if (target.isSelected) manager.SelectExit((IXRSelectInteractor)hand, target); }

    /// <summary>Saisit la molette et tourne le poignet (positif = anti-horaire vu de face), 5 degres a la fois.</summary>
    private static IEnumerable<float> Turn(DemoHand hand, XRInteractionManager manager, WristKnob knob, float degrees)
    {
        hand.transform.SetPositionAndRotation(knob.transform.position, knob.transform.rotation);
        Grab(hand, manager, knob); yield return .1f;
        int steps = Mathf.CeilToInt(Mathf.Abs(degrees) / 5f);
        for (int i = 0; i < steps; i++) { hand.transform.rotation = Quaternion.AngleAxis(degrees / steps, knob.transform.forward) * hand.transform.rotation; yield return .02f; }
        yield return .1f;
        Release(hand, manager, knob); yield return .1f;
    }

    // ------------------------------------------------------------------ images
    private static void Shot(string file, Transform at, Vector3 offset, float height) => Render(file, at.position + offset, at.position + Vector3.up * height, 55f);
    private static void Shot(string file, Vector3 from, Vector3 to, float fov) => Render(file, room.TransformPoint(from), room.TransformPoint(to), fov);
    private static void ShotCamera(string file, Transform cam) => Render(file, cam.position, cam.position + cam.forward - Vector3.up * .25f, 80f);

    private static void Render(string file, Vector3 from, Vector3 to, float fov)
    {
        Camera c = new GameObject("cam test").AddComponent<Camera>();
        c.CopyFrom(Camera.main); c.stereoTargetEye = StereoTargetEyeMask.None; c.fieldOfView = fov; c.nearClipPlane = .03f; c.enabled = false;
        c.transform.position = from; c.transform.LookAt(to);
        RenderTexture rt = new RenderTexture(1280, 720, 24) { antiAliasing = 4 }; c.targetTexture = rt; c.Render();
        RenderTexture.active = rt;
        Texture2D t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); t.Apply();
        RenderTexture.active = null; c.targetTexture = null;
        File.WriteAllBytes($"Logs/confort/{file}.jpg", t.EncodeToJPG(88));
        Object.Destroy(t); Object.Destroy(rt); Object.Destroy(c.gameObject);
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        report.AppendLine($"\nErreurs console : {errors.Count}"); foreach (string e in errors.Take(10)) report.AppendLine("  " + e);
        if (errors.Count > 0) failures++;
        report.Insert(0, failures == 0 ? "RESULTAT : TOUT OK\n\n" : $"RESULTAT : {failures} probleme(s)\n\n");
        File.WriteAllText("Logs/ConfortTest.txt", report.ToString());
        Debug.Log("[ConfortTest]\n" + report);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}
