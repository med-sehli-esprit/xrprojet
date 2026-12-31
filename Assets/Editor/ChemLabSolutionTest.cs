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
/// Test Play des gestes de preparation du poste solution, avec une main XR simulee, environ une minute.
/// Rapport : Logs/SolutionTest.txt, images : Logs/solution/. En batchmode : code 0 = OK.
/// </summary>
public static class ChemLabSolutionTest
{
    private static IEnumerator<float> routine;
    private static double resumeAt, startedAt;
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly List<string> errors = new List<string>();
    private static int failures;
    private static Transform cam;
    private static DemoHand hand;
    private static XRInteractionManager manager;

    [MenuItem("Tools/Chemistry Lab/Test poste solution (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        report.Clear(); errors.Clear(); failures = 0; routine = null; startedAt = EditorApplication.timeSinceStartup;
        Directory.CreateDirectory("Logs/solution");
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
        if (more && EditorApplication.timeSinceStartup - startedAt < 220) { resumeAt = EditorApplication.timeSinceStartup + routine.Current; return; }
        if (more) Check(false, "Test trop long, interrompu");
        Finish();
    }

    private static void Check(bool ok, string what) { if (!ok) failures++; report.AppendLine((ok ? "[OK]   " : "[FAIL] ") + what); }

    private static void Look(Vector3 from, Vector3 at) => cam.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
    private static void Take(XRBaseInteractable t) { hand.transform.SetPositionAndRotation(t.transform.position, Quaternion.identity); hand.Target = t; hand.Hold = true; if (((IXRSelectInteractable)t).isSelected) manager.CancelInteractableSelection((IXRSelectInteractable)t); manager.SelectEnter((IXRSelectInteractor)hand, t); }
    private static void Drop() { var t = hand.Target; hand.Hold = false; hand.Target = null; if (t != null && t.isSelected) manager.SelectExit((IXRSelectInteractor)hand, t); }

    private static void Move(Transform part, Vector3 world) => hand.transform.position += world - part.position;
    private static SolutionStation station;
    private static bool At(string word) { int c = station.CurrentStep; return c >= 0 && station.StepText(c).ToLowerInvariant().Contains(word); }

    private static IEnumerator<float> Steps()
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        cam = origin.Camera.transform;
        foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) d.enabled = false;
        manager = Object.FindAnyObjectByType<XRInteractionManager>();
        hand = new GameObject("Main de test").AddComponent<DemoHand>();
        SolutionStation st = station = Object.FindAnyObjectByType<SolutionStation>();
        Vector3 area = st.Area.TransformPoint(new Vector3(0f, 0f, .9f)); float top = area.y + .95f;
        Vector3 head = new Vector3(area.x, area.y + 1.6f, area.z - .75f), overview = new Vector3(area.x, top, area.z);
        Transform F(string n) => st.transform.parent.Find(n);
        Look(head, overview); yield return .4f;
        ShotCamera("01_paillasse");
        Look(new Vector3(area.x, area.y + 1.6f, area.z - 2.6f), overview + Vector3.up * .5f); yield return .1f; ShotCamera("02_vue_large"); Look(head, overview);
        Vessel beaker = F("Becher 100 mL").GetComponent<Vessel>(), bottle = st.Bottle;
        WashBottle wash = F("Pissette eau distillee").GetComponent<WashBottle>(); Vessel water = wash.GetComponent<Vessel>();
        VolumetricFlask flask = F("Fiole jaugee 100 mL").GetComponent<VolumetricFlask>();
        FlaskClosure funnel = F("Entonnoir").GetComponent<FlaskClosure>(), stopper = F("Bouchon de la fiole").GetComponent<FlaskClosure>();
        Balance balance = F("Balance de precision (solution)").GetComponent<Balance>();
        Spatula spatula = F("Spatule").GetComponent<Spatula>(); StirringRod rod = F("Agitateur en verre").GetComponent<StirringRod>();
        ReagentSource jar = F("Pot de KI (solution)").GetComponent<ReagentSource>();
        XRGrabInteractable G(Component c) => c.GetComponent<XRGrabInteractable>();
        foreach (Component c in new Component[] { beaker, wash, flask, funnel, stopper, spatula, rod, jar, bottle })
            Check(c.transform.position.y > top - .02f  && (c is HandTool || Mathf.Abs(Vector3.Angle(c.transform.up, Vector3.up) - 90f) > 80f), $"{c.name} : pose et stable (hauteur {c.transform.position.y - top:0.000})");

        EpiItem.WearAll(); yield return .4f;
        Check(At("etiquette"), "EPI mis : lire l'etiquette du KI");
        Look(head, head + Vector3.forward); Take(G(jar)); yield return .1f;
        Move(jar.GetComponent<ProductLabel>().Anchor, head + Vector3.forward * .3f); yield return 1.3f;
        Check(jar.GetComponent<ProductLabel>().Read, "Etiquette du KI lue en main");
        Move(jar.transform, new Vector3(area.x - .74f, top + .003f, area.z - .24f)); yield return .1f; Drop(); yield return .3f;
        Look(head, overview);

        // ---- tare et pesee
        Check(At("tarer"), "Etape tare");
        balance.Tare(); yield return .4f;
        Check(At("tarer"), "Tarer une balance vide ne suffit pas : il faut le becher dessus");
        Take(G(beaker)); yield return .1f; Move(beaker.transform, balance.Pan.position + Vector3.up * .004f); yield return .1f; Drop(); yield return .8f; for (int k = 0; k < 20 && Mathf.Abs(balance.Displayed - 45f) >= .1f; k++) yield return .1f;   // l'affichage se stabilise (premiere image lente)
        Check(Mathf.Abs(balance.Displayed - 45f) < .1f, $"Becher sur la balance : {balance.Displayed:0.00} g");
        balance.Tare(); yield return .8f;
        Check(At("peser"), $"Balance taree ({balance.Displayed:0.00} g)");
        Take(G(spatula)); yield return .1f;
        for (int k = 0; k < 12 && beaker.Contents.Get(Sp.KISolid) < 1.1f; k++)
        {
            Move(spatula.Tip, jar.GetComponentInChildren<Mouth>().transform.position + Vector3.up * .15f); yield return .08f;
            Move(spatula.Tip, jar.GetComponentInChildren<Mouth>().transform.position - Vector3.up * .01f); yield return .1f;
            Move(spatula.Tip, beaker.Mouth.transform.position + Vector3.up * .15f); yield return .08f;
            Move(spatula.Tip, beaker.Mouth.transform.position - Vector3.up * .01f); yield return .1f;
        }
        Check(At("peser"), $"Pas encore la bonne masse : {beaker.Contents.Get(Sp.KISolid):0.00} g");
        for (int k = 0; k < 3 && beaker.Contents.Get(Sp.KISolid) < SolutionStation.TargetG - .03f; k++)
        {
            Move(spatula.Tip, jar.GetComponentInChildren<Mouth>().transform.position + Vector3.up * .15f); yield return .08f;
            Move(spatula.Tip, jar.GetComponentInChildren<Mouth>().transform.position - Vector3.up * .01f); yield return .1f;
            Move(spatula.Tip, beaker.Mouth.transform.position + Vector3.up * .08f); yield return .1f;
            for (int j = 0; j < 20 && spatula.LoadedG > 0f && beaker.Contents.Get(Sp.KISolid) < SolutionStation.TargetG - .03f; j++) { spatula.Trigger(); yield return .04f; }
        }
        float mass = beaker.Contents.Get(Sp.KISolid);
        Check(Mathf.Abs(mass - SolutionStation.TargetG) <= .051f, $"Ajustement par petites pincees a la gachette : {mass:0.00} g");
        Move(spatula.Tip, new Vector3(area.x - .4f, top + .1f, area.z - .3f)); yield return 2.2f;
        Check(At("40 ml"), $"Masse stable acceptee (balance {balance.Displayed:0.00} g)"); ShotCamera("03_pesee");
        Drop(); yield return .1f;

        // ---- eau, dissolution
        Take(G(wash)); yield return .1f; Move(wash.Nozzle, beaker.Mouth.transform.position + Vector3.up * .04f); yield return .1f;
        float full = water.Volume; yield return .3f; Check(Mathf.Approximately(full, water.Volume), "Pissette tenue sans serrer : rien ne coule");
        wash.Squeeze(true); for (int k = 0; k < 120 && beaker.Volume < 40f; k++) yield return .05f; ShotCamera("04_pissette"); wash.Squeeze(false); yield return .1f;
        Check(beaker.Volume >= 39f && beaker.Volume < 45f && SpillPuddle.All.Count == 0, $"Gachette : {beaker.Volume:0} mL dans le becher, rien a cote");
        Move(wash.transform, new Vector3(area.x - .06f, top + .003f, area.z + .16f)); yield return .1f; Drop(); yield return .2f;
        Check(At("agitateur") && beaker.Contents.TotalUndissolved > 1f, $"Reste a dissoudre : {beaker.Contents.TotalUndissolved:0.00} g");
        Take(G(rod)); yield return .1f; hand.transform.position += Vector3.up * .25f; yield return .1f;   // lever avant d'incliner : la paillasse arrete l'objet tenu
        hand.transform.rotation = Quaternion.Euler(0f, 0f, -80f); yield return .1f;
        Vector3 dip = beaker.Mouth.transform.position - Vector3.up * .05f; Move(rod.Tip, dip); yield return .2f;
        float left = beaker.Contents.TotalUndissolved; yield return .6f;
        Check(beaker.Contents.TotalUndissolved > left * .97f, "Agitateur immobile : presque rien ne se dissout");
        for (int k = 0; k < 150 && beaker.Contents.TotalUndissolved > 0f; k++) { Move(rod.Tip, dip + Quaternion.Euler(0f, k * 40f, 0f) * Vector3.forward * .018f); if (k == 20) ShotCamera("05_agitateur"); yield return .02f; }
        yield return .3f; Check(beaker.Contents.TotalUndissolved <= 0f && At("poser l'entonnoir"), "En tournant : tout est dissous");
        Move(rod.Tip, new Vector3(area.x - .2f, top + .2f, area.z - .32f)); yield return .1f; hand.transform.rotation = Quaternion.identity; yield return .05f; Drop(); yield return .1f;

        // ---- transfert, rincage
        Take(G(funnel)); yield return .1f; hand.transform.position += Vector3.up * .15f; yield return .1f; hand.transform.rotation = Quaternion.Euler(180f, 0f, 0f); yield return .1f; Move(funnel.transform, flask.Neck.transform.position + Vector3.up * .03f); yield return .3f; Drop(); yield return .6f;
        Check(flask.FunnelOn && At("verser le becher"), "Entonnoir pris par le col de la fiole");
        ShotCamera("06_entonnoir");
        for (int round = 0; round < 2; round++)
        {
            Take(G(beaker)); yield return .1f;
            for (float tilt = 0f; tilt < 128f; tilt += 6f) { hand.transform.rotation = Quaternion.Euler(0f, 0f, -tilt); yield return .02f; Move(beaker.Mouth.transform, flask.Vessel.Mouth.transform.position + new Vector3(-.03f, .07f, 0f)); yield return .03f; }
            if (round == 0) ShotCamera("07_versement");
            for (int k = 0; k < 120 && beaker.Volume > .3f; k++) yield return .05f;
            hand.transform.rotation = Quaternion.identity; yield return .05f; Move(beaker.transform, new Vector3(area.x - .3f, top + .003f, area.z - .08f)); yield return .1f; Drop(); yield return .3f;
            if (round == 1) break;
            Check(At("rincer"), $"Versement dans l'entonnoir : {flask.Vessel.Volume:0.0} mL, {flask.Vessel.Contents.Get(Sp.KISolid):0.00} g de KI, flaques {SpillPuddle.All.Count}");
            Take(G(wash)); yield return .1f; Move(wash.Nozzle, beaker.Mouth.transform.position + Vector3.up * .04f); yield return .1f;
            wash.Squeeze(true); for (int k = 0; k < 80 && beaker.Volume < 12f; k++) yield return .05f; wash.Squeeze(false); yield return .1f;
            Move(wash.transform, new Vector3(area.x - .06f, top + .003f, area.z + .16f)); yield return .1f; Drop(); yield return .2f;
        }
        Check(At("trait"), $"Becher rince : {flask.Vessel.Volume:0.0} mL, {flask.Vessel.Contents.Get(Sp.KISolid):0.00} g dans la fiole");

        // ---- trait de jauge
        Take(G(funnel)); yield return .1f; Move(funnel.transform, new Vector3(area.x + .46f, top + .15f, area.z + .16f)); yield return .1f; hand.transform.rotation = Quaternion.Euler(180f, 0f, 0f); yield return .1f; Move(funnel.transform, new Vector3(area.x + .46f, top + .04f, area.z + .16f)); yield return .1f; Drop(); yield return .3f;
        Check(!flask.FunnelOn, "Entonnoir retire");
        Look(flask.Mark + new Vector3(0f, .01f, -.4f), flask.Mark);
        Take(G(wash)); yield return .1f; Move(wash.Nozzle, flask.Neck.transform.position + new Vector3(.006f, .03f, 0f)); yield return .1f;
        wash.Squeeze(true); for (int k = 0; k < 200 && flask.Vessel.Volume < 95f; k++) yield return .03f; wash.Squeeze(false); yield return 1.4f;
        Check(!flask.AtMark && flask.Reading, $"Sous le trait ({flask.Vessel.Volume:0.0} mL) : pas valide"); ShotCamera("08_sous_le_trait");
        Look(flask.Mark + new Vector3(0f, .25f, -.35f), flask.Mark);   // yeux trop hauts pendant l'ajout : a hauteur du trait, une seconde suffit a valider la lecture
        for (int k = 0; k < 60 && flask.Vessel.Volume < 99.6f; k++) { wash.Squeeze(true); yield return .25f; wash.Squeeze(false); yield return .1f; }
        yield return 1.4f;
        bool high = flask.AtMark; float gap = flask.ApparentGapMm;
        Look(flask.Mark + new Vector3(0f, .01f, -.4f), flask.Mark); yield return 1.4f; for (int k = 0; k < 20 && !flask.AtMark; k++) yield return .1f;
        Check(flask.AtMark && !high && gap > 3f, $"Au trait par petites pressions : {flask.Vessel.Volume:0.0} mL (vu de haut on croyait {gap:0} mm au-dessus)"); ShotCamera("09_au_trait");
        Move(wash.transform, new Vector3(area.x - .06f, top + .003f, area.z + .16f)); yield return .1f; Drop(); yield return .4f;

        // ---- bouchon, homogeneisation, flacon
        Look(head, overview);
        Check(At("boucher la fiole"), "Etape bouchon");
        Take(G(stopper)); yield return .1f; hand.transform.position += Vector3.up * .15f; yield return .1f; hand.transform.rotation = Quaternion.Euler(180f, 0f, 0f); yield return .1f; Move(stopper.transform, flask.Neck.transform.position + Vector3.up * .025f); yield return .3f; Drop(); yield return .6f;
        Check(flask.Stoppered, "Bouchon pris par le col");
        Take(G(flask)); yield return .1f; Move(flask.transform, new Vector3(area.x + .1f, top + .35f, area.z - .1f)); yield return .1f;
        float before = flask.Vessel.Volume;
        for (int k = 0; k < 3; k++) for (int a = 1; a <= 12; a++) { hand.transform.rotation = Quaternion.Euler(0f, 0f, a <= 6 ? a * 28f : (12 - a) * 28f); if (k == 0 && a == 6) { yield return .2f; ShotCamera("10_retournee"); } yield return .04f; }
        yield return .4f;
        Check(flask.Inversions == 3 && Mathf.Abs(flask.Vessel.Volume - before) < .1f, $"Fiole bouchee retournee {flask.Inversions} fois sans perdre une goutte");
        Check(st.Concentration > .09f && Mathf.Abs(st.ErrorPercent) < 5f, $"Concentration calculee : {st.Concentration:0.0000} mol/L ({st.ErrorPercent:+0.0;-0.0} %)");
        Move(flask.transform, new Vector3(area.x + .24f, top + .003f, area.z + .02f)); yield return .1f; Drop(); yield return .3f;
        Take(G(stopper)); yield return .1f; Move(stopper.transform, new Vector3(area.x + .4f, top + .1f, area.z - .2f)); yield return .1f; hand.transform.rotation = Quaternion.Euler(180f, 0f, 0f); yield return .1f; Move(stopper.transform, new Vector3(area.x + .4f, top + .012f, area.z - .2f)); yield return .1f; Drop(); yield return .3f;
        Check(!flask.Stoppered, "Fiole debouchee");
        Take(G(flask)); yield return .1f;
        Move(flask.transform, new Vector3(area.x + .24f, top + .3f, area.z + .02f)); yield return .05f; hand.transform.rotation = Quaternion.Euler(0f, 0f, -24f); yield return .05f;
        for (float tilt = 24f; tilt < 80f && bottle.Volume < 15f; tilt += 1f) { hand.transform.rotation = Quaternion.Euler(0f, 0f, -tilt); yield return .02f; Move(flask.Vessel.Mouth.transform, bottle.Mouth.transform.position + new Vector3(-.01f, .16f, 0f)); yield return .05f; }
        Move(flask.transform, new Vector3(area.x + .24f, top + .3f, area.z + .02f)); yield return .05f; hand.transform.rotation = Quaternion.identity; yield return .05f; Move(flask.transform, new Vector3(area.x + .24f, top + .003f, area.z + .02f)); yield return .1f; Drop(); yield return .6f;
        Check(Vector3.Angle(bottle.transform.up, Vector3.up) < 10f, "Le flacon est reste debout");
        Check(st.Completed && bottle.Has(Sp.KI, 10f), $"Flacon rempli : {bottle.Volume:0} mL, poste termine"); ShotCamera("11_fini");
        Look(bottle.transform.position + new Vector3(0f, .08f, -.22f), bottle.transform.position + Vector3.up * .04f); yield return .1f; ShotCamera("12_flacon");

        // ---- la solution sert au poste 5
        Equipment eq = bottle.GetComponent<Equipment>();
        EquipmentSlot slot = Object.FindObjectsByType<EquipmentSlot>(FindObjectsSortMode.None).First(s => s.Id == "precip-ki");
        Check(eq.Id == "precip-ki" && slot.Process((IXRSelectInteractor)slot.Socket, (IXRSelectInteractable)G(bottle)), "Le poste 5 accepte ta solution de KI");
        Vessel tube = Object.FindObjectsByType<Vessel>(FindObjectsSortMode.None).First(v => v.name.Contains("Pb(NO3)2"));
        bottle.GetComponent<PourSpout>().PourInto(tube, .5f); yield return .3f;
        Check(tube.PrecipitateAmount > .01f, "Ta solution donne bien le precipite jaune PbI2");

        st.ResetStation(); yield return 1.6f;
        Check(!st.Completed && st.Concentration <= 0f && bottle.Volume <= 0f && eq.Id == "solution-flacon" && flask.Vessel.Volume <= 0f && !flask.Stoppered && beaker.Volume <= 0f && water.Volume > 440f, "Recommencer : tout est vide et range");
        Check(new Component[] { beaker, wash, flask, funnel, stopper, spatula, rod, jar, bottle }.All(c => c.GetComponent<Equipment>().AtHome && c.transform.position.y > top - .02f), "Recommencer : chaque objet a sa place");

        // ---- KI renverse : le poste doit l'expliquer et mener au bouton Recommencer
        for (int k = 0; k < 40 && !At("verser le becher"); k++) { st.AutoStep(); yield return .6f; }
        Check(At("verser le becher"), "Deuxieme essai : pret a verser dans la fiole");
        float all = beaker.Volume; beaker.Draw(all * .08f); yield return 1.5f;
        Check(!st.Lost && At("verser le becher"), "8 % perdus : on peut continuer");
        beaker.Draw(all * .10f); yield return 1.5f;
        Check(st.Lost && At("recommencer"), $"18 % perdus : consigne \"{st.StepText(Mathf.Max(0, st.CurrentStep))}\"");
        Look(new Vector3(area.x, area.y + 1.6f, area.z - 2.6f), overview + Vector3.up * .5f); yield return .4f; ShotCamera("13_ki_perdu"); Look(head, overview);
        st.NextTarget(out Transform arrow, out _);
        StationResetButton again = arrow != null ? arrow.GetComponent<StationResetButton>() : null;
        Check(again != null, "La fleche montre le bouton Recommencer");
        if (again != null) again.Interagir(null);
        yield return 1.6f;
        Check(!st.Lost && beaker.Volume <= 0f && !At("recommencer"), "Le bouton montre est bien celui de ce poste : tout est remis a zero");
        for (int k = 0; k < 60 && !At("deboucher"); k++) { st.AutoStep(); yield return .6f; }
        Check(At("deboucher") && st.Concentration > .09f, $"Apres Recommencer, la preparation se refait : {st.Concentration:0.000} mol/L");
        flask.Vessel.Draw(flask.Vessel.Volume - 4f); yield return 1.5f;
        Check(st.Lost && At("recommencer"), "Fiole renversee avant de remplir le flacon : explique aussi");
        st.ResetStation(); yield return 1.6f;
        Check(!st.Lost && !st.Completed && !At("recommencer"), "Remise a zero finale");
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
        File.WriteAllBytes($"Logs/solution/{file}.jpg", t.EncodeToJPG(88));
        Object.Destroy(t); Object.Destroy(rt); Object.Destroy(c.gameObject);
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        report.AppendLine($"\nErreurs console : {errors.Count}"); foreach (string e in errors.Take(10)) report.AppendLine("  " + e);
        if (errors.Count > 0) failures++;
        report.Insert(0, failures == 0 ? "RESULTAT : TOUT OK\n\n" : $"RESULTAT : {failures} probleme(s)\n\n");
        File.WriteAllText("Logs/SolutionTest.txt", report.ToString());
        Debug.Log("[SolutionTest]\n" + report);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}

