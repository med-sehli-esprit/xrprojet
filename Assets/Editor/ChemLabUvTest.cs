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
/// Test Play de l'exercice des traces invisibles (gants, lampe UV, eponge) avec une main XR simulee.
/// Rapport : Logs/UvTest.txt, images : Logs/uv/. Lancable en batchmode (code 0 = OK).
/// </summary>
public static class ChemLabUvTest
{
    private static IEnumerator<float> routine;
    private static double resumeAt, startedAt;
    private static readonly StringBuilder report = new StringBuilder();
    private static readonly List<string> errors = new List<string>();
    private static int failures;
    private static Transform cam;
    private static DemoHand hand;
    private static XRInteractionManager manager;

    [MenuItem("Tools/Chemistry Lab/Test traces UV (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        report.Clear(); errors.Clear(); failures = 0; routine = null; startedAt = EditorApplication.timeSinceStartup;
        Directory.CreateDirectory("Logs/uv");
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
        yield return .5f;
        Contamination c = Contamination.I; UvLamp lamp = Object.FindAnyObjectByType<UvLamp>();
        LabLighting lighting = Object.FindAnyObjectByType<LabLighting>();
        Transform room = GameObject.Find("ChemLab_Generated").transform;
        SolutionStation st = station = Object.FindAnyObjectByType<SolutionStation>();
        Vector3 area = st.Area.TransformPoint(new Vector3(0f, 0f, .9f)); float top = area.y + .95f;
        Vector3 head = new Vector3(area.x, area.y + 1.6f, area.z - .75f);
        Transform F(string n) => st.transform.parent.Find(n);
        XRGrabInteractable G(Component x) => x.GetComponent<XRGrabInteractable>();
        Component jar = F("Pot de KI (solution)"), beaker = F("Becher 100 mL"), flask = F("Fiole jaugee 100 mL"), rod = F("Agitateur en verre");
        Balance balance = F("Balance de precision (solution)").GetComponent<Balance>();
        Vector3 wall = room.TransformPoint(new Vector3(-1.3f, 1.3f, -4.8f));
        Look(room.TransformPoint(new Vector3(-.75f, 1.6f, -3.1f)), room.TransformPoint(new Vector3(-.75f, 1.5f, -4.8f))); yield return .1f; ShotCamera("01_panneau");
        Look(wall + new Vector3(0f, .15f, .75f), wall + Vector3.up * .15f); yield return .1f; ShotCamera("02_lampe");
        Look(new Vector3(area.x, area.y + 1.5f, area.z - 1.7f), new Vector3(area.x, .85f + area.y, area.z)); yield return .1f; ShotCamera("03_paillasse");
        float ambient = RenderSettings.ambientIntensity; Color sky = RenderSettings.ambientSkyColor;
        EpiItem.WearAll(); Look(head, new Vector3(area.x, top, area.z)); yield return .3f;

        IEnumerable<float> Handle(Component x, Vector3 to)
        {
            Vector3 home = x.transform.position; Quaternion rot = x.transform.rotation;
            hand.transform.SetPositionAndRotation(x.transform.position + Vector3.up * .05f, Quaternion.identity); hand.Target = G(x); hand.Hold = true;
            manager.SelectEnter((IXRSelectInteractor)hand, G(x)); yield return .3f;
            hand.transform.position += to; yield return .2f; hand.transform.position -= to; yield return .1f; Drop(); yield return .15f;
        }
        Contamination.Glove glove = c.GloveOf(hand.transform);
        UvTraces T(Component x) => x.GetComponentInChildren<UvTraces>();

        // ---- gant propre puis sale
        foreach (float w in Handle(rod, Vector3.up * .1f)) yield return w;
        Check(c.DirtyCount == 0 && glove.Load <= 0f, "Gant propre : l'agitateur reste propre");
        foreach (float w in Handle(jar, Vector3.up * .1f)) yield return w;
        Check(glove.Load > .99f && c.DirtyCount == 0, $"Pot de KI tenu : gant sali par {glove.Product} ({glove.Load:0.00})");
        foreach (float w in Handle(beaker, Vector3.up * .1f)) yield return w;
        foreach (float w in Handle(flask, Vector3.up * .1f)) yield return w;
        Check(T(beaker) != null && T(beaker).Count == 11 && T(beaker).OverlayCount > 0 && T(flask) != null && T(flask).Dirty, $"Le becher et la fiole portent une trace de main ({(T(beaker) != null ? T(beaker).OverlayCount : 0)} maillages)");
        Check(T(flask).Strength < T(beaker).Strength && Mathf.Abs(glove.Load - .64f) < .01f, $"La trace faiblit a chaque contact ({T(beaker).Strength:0.00} puis {T(flask).Strength:0.00})");
        // bouton vise de loin puis touche
        var tare = balance.GetComponentInChildren<XRSimpleInteractable>();
        int before = c.DirtyCount;
        hand.transform.position = balance.transform.position + new Vector3(0f, .5f, -.8f); hand.Target = tare; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, tare); yield return .3f; Drop(); yield return .2f;
        Check(c.DirtyCount == before, "Balance visee au rayon de loin : aucune trace");
        hand.transform.position = balance.transform.position + new Vector3(0f, .06f, -.12f); hand.Target = tare; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, tare); yield return .3f; Drop(); yield return .2f;
        Check(c.DirtyCount == before + 1, $"Balance touchee : trace ({T(balance)?.OverlayCount} maillages, point {balance.transform.InverseTransformPoint(T(balance).World(0))}, sur {T(balance).name})");
        RollingChair chair = Object.FindObjectsByType<RollingChair>(FindObjectsSortMode.None).OrderBy(x => x.name).First();
        hand.transform.position = chair.transform.TransformPoint(new Vector3(0f, .95f, -.2f)); hand.Target = chair; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, chair); yield return .3f; Drop(); yield return .2f;
        Check(T(chair) != null && T(chair).Dirty, $"Chaise attrapee : trace ({T(chair)?.OverlayCount} maillages, point {chair.transform.InverseTransformPoint(T(chair).World(0))})");
        // visage
        hand.transform.position = head + Vector3.forward * .1f; yield return .3f;
        Check(c.FaceDirty, "Main sale pres des yeux : lunettes salies"); hand.transform.position = head + new Vector3(.4f, -.6f, .2f);
        Check(!c.BoardText.Contains("Trouvees") && c.FoundCount == 0, "Rien n'est annonce avant l'inspection");

        // ---- interrupteur touche par la vraie main (sale)
        WallSwitch sw = Object.FindObjectsByType<WallSwitch>(FindObjectsSortMode.None).First(s => s.name.Contains("eclairage"));
        foreach (var m in Object.FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(FindObjectsSortMode.None)) m.enabled = false;
        NearFarInteractor near = origin.GetComponentsInChildren<NearFarInteractor>(true).First(h => h.transform.parent.name.Contains("Right"));
        for (Transform t = near.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
        Contamination.Glove real = c.GloveOf(near.transform); real.Load = 1f; real.Product = glove.Product; real.Tint = glove.Tint;
        Transform ctl = near.transform.parent; Vector3 away = ctl.position;
        yield return 1.2f;
        foreach (XRPokeInteractor poke in ctl.GetComponentsInChildren<XRPokeInteractor>()) poke.enabled = false;
        ctl.position += sw.transform.position + new Vector3(0f, 0f, .02f) - near.transform.position; yield return .5f;
        Check(!sw.On && T(sw) != null && T(sw).Dirty, $"Interrupteur touche : lumiere eteinte et trace dessus (gant {real.Load:0.00})");
        ctl.position = away; yield return .9f;
        Check(c.Dark, "Salle dans le noir");

        // ---- lampe
        G(lamp).transform.GetPositionAndRotation(out Vector3 lampHome, out _);
        hand.transform.SetPositionAndRotation(lampHome, Quaternion.identity); hand.Target = G(lamp); hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, G(lamp)); yield return .3f;
        Check(Vector3.Angle(lamp.Lens.forward, hand.transform.forward) < 3f && !lamp.On, "Lampe en main : pointe devant, eteinte");
        Check(T(lamp) == null, "La lampe ne garde pas de trace");
        void Aim(Vector3 from, Vector3 at) => hand.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
        Look(head, new Vector3(area.x - .2f, top, area.z + .1f)); yield return .3f; ShotCamera("04_noir_sans_lampe");
        Vector3 mid = (beaker.transform.position + flask.transform.position) * .5f + Vector3.up * .05f;
        Aim(head + new Vector3(.15f, -.35f, .1f), mid); yield return .3f;
        Check(c.FoundCount == 0, "Lampe eteinte : rien trouve");
        ((IXRActivateInteractable)G(lamp)).OnActivated(new ActivateEventArgs { interactableObject = G(lamp) }); yield return .7f;
        foreach (Component x in new[] { beaker, flask }) { Aim(head + new Vector3(.15f, -.35f, .1f), x.transform.position + Vector3.up * .05f); yield return .25f; }
        Check(lamp.On && T(beaker).Seen && T(flask).Seen, $"Gachette : la lampe revele le becher et la fiole ({c.FoundCount} trouvees)");
        Aim(head + new Vector3(.15f, -.35f, .1f), beaker.transform.position + Vector3.up * .05f); yield return .2f; ShotCamera("05_traces_verrerie");
        Look(beaker.transform.position + new Vector3(.02f, .16f, -.3f), beaker.transform.position + Vector3.up * .04f); Aim(cam.position + new Vector3(.12f, -.05f, 0f), beaker.transform.position + Vector3.up * .04f); yield return .3f; ShotCamera("06_becher_pres");
        Look(balance.transform.position + new Vector3(.05f, .45f, -.45f), balance.transform.position); Aim(cam.position + new Vector3(.12f, -.1f, 0f), balance.transform.position); yield return .3f; ShotCamera("07_balance");
        Vector3 ch = chair.transform.position + Vector3.up * .95f;
        Look(ch + new Vector3(.5f, .35f, -.9f), ch); Aim(cam.position + new Vector3(.12f, -.1f, 0f), ch); yield return .4f; ShotCamera("08_chaise");
        Check(T(chair).Seen, "Trace de la chaise trouvee");
        Look(sw.transform.position + new Vector3(0f, .1f, .55f), sw.transform.position); Aim(cam.position + new Vector3(.12f, -.1f, 0f), sw.transform.position); yield return .4f; ShotCamera("09_interrupteur");
        Check(T(sw).Seen, "Trace de l'interrupteur trouvee");
        ctl.position = cam.position + new Vector3(-.12f, -.12f, -.4f); yield return .2f; Aim(cam.position + new Vector3(.15f, -.1f, 0f), ctl.position); yield return .4f; ShotCamera("10_gant");
        Check(real.Seen, "Gant sale vu sous la lampe");
        Aim(cam.position + cam.forward * .4f, cam.position); yield return .3f;
        Check(!c.BoardText.Contains("Encore cachees : 1") && c.BoardText.Contains("Tes lunettes"), "Lampe retournee vers soi : trace sur les lunettes");
        Look(wall + new Vector3(0f, .35f, 1.05f), wall + Vector3.up * .35f); yield return .3f; ShotCamera("11_tableau");
        Check(c.FoundCount == c.DirtyCount, $"Tout est trouve : {c.FoundCount} / {c.DirtyCount}");

        // ---- lumiere allumee : la fluorescence est noyee
        sw.Interagir(null); yield return .8f;
        Look(head, mid); Aim(head + new Vector3(.15f, -.35f, .1f), mid); yield return .3f; ShotCamera("12_lumiere_allumee");
        yield return .1f; sw.Interagir(null); yield return .8f;

        // ---- gants propres puis eponge
        Drop(); yield return .1f; Check(!lamp.AtHome, "Lampe lachee dans la salle");
        GloveBox box = Object.FindObjectsByType<GloveBox>(FindObjectsSortMode.None).OrderBy(b => (b.transform.position - area).sqrMagnitude).First();
        Look(box.transform.position + new Vector3(0f, .35f, -.55f), box.transform.position); glove.Load = .9f; hand.transform.position = box.Opening; yield return .7f;
        Check(glove.Load <= 0f, "Main plongee dans la boite : gant propre");
        Check(Object.FindObjectsByType<GloveBox>(FindObjectsSortMode.None).Length == 10, "10 boites de gants");
        foreach (float w in Handle(beaker, Vector3.up * .1f)) yield return w;
        Check(glove.Load > .3f, $"Gant propre sur un becher sale : resali ({glove.Load:0.00})");
        c.NewGloves(glove); c.NewGloves(real);
        Sponge sponge = Object.FindObjectsByType<Sponge>(FindObjectsSortMode.None).OrderBy(s => (s.transform.position - area).sqrMagnitude).First();
        hand.transform.SetPositionAndRotation(sponge.transform.position, Quaternion.identity); hand.Target = G(sponge); hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, G(sponge)); yield return .2f;
        foreach (UvTraces t in new[] { T(beaker), T(flask), T(balance), T(chair), T(sw) })
        {
            if (t == null) { Check(false, "trace manquante"); continue; }
            Vector3 at = t.World(0); Vector3 side = new Vector3(0f, .5f, at.z < area.z - 3f ? .6f : -.6f); Look(at + side, at); yield return .1f; int start = t.Count;
            hand.transform.position = at + side.normalized * .04f; yield return .15f; bool still = t.Dirty;
            for (int k = 0; k < 40 && t.Dirty; k++) { at = t.World(0) + side.normalized * .04f; hand.transform.position = at + new Vector3(Mathf.Sin(k * 1.6f) * .025f, .01f, 0f); yield return .03f; }
            Check(still && !t.Dirty, $"Eponge frottee sur {t.Label} : {start} taches effacees");
        }
        for (int k = 0; k < 40 && c.FaceDirty; k++) { hand.transform.position = cam.position + cam.forward * .15f + cam.right * Mathf.Sin(k * 1.6f) * .03f; yield return .03f; }
        Check(!c.FaceDirty && c.DirtyCount == 0, $"Lunettes essuyees : reste {c.DirtyCount} trace");
        Drop(); yield return .1f;

        // ---- la lampe tombee revient a son support ; Recommencer nettoie le poste
        yield return 2.6f;
        Check(lamp.AtHome && (lamp.transform.position - lampHome).magnitude < .01f && !lamp.On, "Lampe tombee : revenue sur son support, eteinte");
        Check(Mathf.Approximately(RenderSettings.ambientIntensity, ambient) && RenderSettings.ambientSkyColor == sky, "Lampe eteinte : ambiance generale retablie");
        foreach (float w in Handle(jar, Vector3.up * .1f)) yield return w;
        foreach (float w in Handle(beaker, Vector3.up * .1f)) yield return w;
        bool dirty = T(beaker).Dirty; st.ResetStation(); yield return .5f;
        Check(dirty && !T(beaker).Dirty, "Recommencer : le poste redevient propre");
        // flaque
        c.NewGloves(glove); SpillPuddle.Add(new Vector3(area.x - .1f, top + .2f, area.z - .3f), 20f, new Color(.6f, .8f, 1f, .5f)); yield return 1f;
        hand.transform.position = SpillPuddle.All[0].transform.position + Vector3.up * .02f; yield return .2f;
        Check(glove.Load > .7f, "Main dans une flaque : gant sali");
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
        File.WriteAllBytes($"Logs/uv/{file}.jpg", t.EncodeToJPG(88));
        Object.Destroy(t); Object.Destroy(rt); Object.Destroy(c.gameObject);
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        report.AppendLine($"\nErreurs console : {errors.Count}"); foreach (string e in errors.Take(10)) report.AppendLine("  " + e);
        if (errors.Count > 0) failures++;
        report.Insert(0, failures == 0 ? "RESULTAT : TOUT OK\n\n" : $"RESULTAT : {failures} probleme(s)\n\n");
        File.WriteAllText("Logs/UvTest.txt", report.ToString());
        Debug.Log("[UvTest]\n" + report);
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failures == 0 ? 0 : 1);
    }
}

