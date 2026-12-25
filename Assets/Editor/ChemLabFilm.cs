using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using ChemLab;
using ChemLab.Confort;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Enregistre les scenes de la video de presentation (camera du casque, main XR, temps fixe 30 i/s).
/// -executeMethod ChemLabFilm.Run -film postes|confort|preparation -filmOut dossier
/// Ecrit f00000.jpg... et marks.txt (image, vitesse, texte) ; le montage est fait ensuite avec ffmpeg.
/// </summary>
public static class ChemLabFilm
{
    private static bool preview; private static int W => preview ? 640 : 1920; private static int H => preview ? 360 : 1080;
    private const int Fps = 30, MaxFrames = Fps * 60 * 14;
    private static string dir, film; private static int frame, warm, lastFrame, errors; private static bool started;
    private static Camera rec; private static RenderTexture rt; private static Texture2D tex;
    private static readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
    private static Transform cam, ctrl, room; private static DemoHand hand; private static XRInteractionManager manager;

    public static void Run()
    {
        string[] a = System.Environment.GetCommandLineArgs();
        film = a[System.Array.IndexOf(a, "-film") + 1]; dir = a[System.Array.IndexOf(a, "-filmOut") + 1]; preview = System.Array.IndexOf(a, "-filmPreview") >= 0;   // apercu : 2 images par seconde, petit format
        Directory.CreateDirectory(dir);
        foreach (string f in Directory.GetFiles(dir, "f*.jpg")) File.Delete(f);
        File.WriteAllText(dir + "/marks.txt", "");
        frame = warm = 0; lastFrame = -1; started = false; rec = null; stack.Clear();
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        Application.logMessageReceived += OnLog; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string m, string s, LogType t)
    {
        if (t == LogType.Exception && !s.Contains("XRDeviceSimulatorUI") && errors++ < 5) Mark(0f, "EXCEPTION " + m.Replace('\n', ' '));
        if (m.StartsWith("[Demo]") || m.StartsWith("[Visite]")) Mark(1f, m.Replace('\n', ' '));
    }

    private static void Mark(float speed, string text) => File.AppendAllText(dir + "/marks.txt", $"{frame}\t{speed.ToString(System.Globalization.CultureInfo.InvariantCulture)}\t{text}\n");

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || Time.frameCount == lastFrame) return;
        lastFrame = Time.frameCount;
        if (warm++ < 60) return;
        if (!started)
        {
            started = true; Time.captureFramerate = Fps;
            if (film == "poste8") { film = "postes"; EpiItem.WearAll(); DemoPlayer.Run("8"); }
            else if (film == "postes") for (int i = 1; i <= 8; i++) DemoPlayer.Run(i.ToString());
            else if (film == "confort") ConfortTour.Run();
            else { Setup(); stack.Push(Preparation()); }
            return;
        }
        bool done;
        if (film == "postes")
        {
            done = !(bool)typeof(DemoPlayer).GetField("busy", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(DemoPlayer.Instance);
            ManipStation st = ManipStation.Selected;
            if (st == null || st.Title.StartsWith("1") || st.Prepared) { Tidy(true); Capture(); }   // le trajet vers la reserve n'est filme qu'une fois
        }
        else if (film == "confort") { done = ConfortTour.Finished; Capture(); }
        else { done = !Step(); Tidy(); Capture(); }
        if (done || frame >= MaxFrames) Finish(done);
    }

    /// <summary>Plans rapproches : sans le triangle du guide, le halo, l'assistante ni l'invite du bouton vise (les messages de reussite restent).</summary>
    private static void Tidy(bool guide = false)
    {
        typeof(VRHud).GetField("hovered", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null);
        foreach (VRHud h in Object.FindObjectsByType<VRHud>(FindObjectsSortMode.None)) typeof(VRHud).GetField("ui", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(h, null);
        if (guide) return;
        foreach (MonoBehaviour m in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            if (m is HintMarker || m is Halo || m is LabAssistant || m.GetType().Name == "RobotAssistant") foreach (Renderer x in m.GetComponentsInChildren<Renderer>()) x.enabled = false;
    }

    private static bool Step()
    {
        while (stack.Count > 0)
        {
            IEnumerator top = stack.Peek(); bool more;
            try { more = top.MoveNext(); } catch (System.Exception e) { Mark(0f, "EXCEPTION " + e); return false; }
            if (!more) { stack.Pop(); continue; }
            if (top.Current is IEnumerator inner) { stack.Push(inner); continue; }
            return true;
        }
        return false;
    }

    private static void Capture()
    {
        if (preview && frame % 15 != 0) { frame++; return; }
        Camera head = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().Camera;
        if (rec == null)
        {
            rec = new GameObject("Camera d'enregistrement").AddComponent<Camera>();
            rec.CopyFrom(head); rec.stereoTargetEye = StereoTargetEyeMask.None; rec.fieldOfView = 66f; rec.nearClipPlane = .03f; rec.enabled = false;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; tex = new Texture2D(W, H, TextureFormat.RGB24, false); rec.targetTexture = rt;
        }
        rec.transform.SetPositionAndRotation(head.transform.position, head.transform.rotation); rec.Render();
        RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); RenderTexture.active = null;
        File.WriteAllBytes($"{dir}/f{frame:00000}.jpg", tex.EncodeToJPG(90));
        frame++;
    }

    private static void Finish(bool ok)
    {
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; Time.captureFramerate = 0;
        Mark(0f, ok ? "FIN" : "FIN trop long");
        EditorApplication.ExitPlaymode(); EditorApplication.delayCall += () => EditorApplication.Exit(ok ? 0 : 1);
    }

    // ================================================================== main et camera
    private static void Setup()
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>(); cam = origin.Camera.transform; manager = Object.FindAnyObjectByType<XRInteractionManager>();
        room = GameObject.Find("ChemLab_Generated").transform;
        foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) { d.enabled = false; if (d.transform != cam && d.name.ToLowerInvariant().Contains("right")) ctrl = d.transform; }
        foreach (var p in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true)) p.enabled = false;
        foreach (var m in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true)) m.enabled = false;
        for (Transform t = ctrl; t != null; t = t.parent) t.gameObject.SetActive(true);
        hand = new GameObject("Main du film").AddComponent<DemoHand>(); hand.transform.SetParent(ctrl, false);
    }

    private static Vector3 Rest => cam.position + cam.right * .2f - cam.up * .24f + cam.forward * .42f;
    private static float Ease(float t) => Mathf.SmoothStep(0f, 1f, t);
    private static IEnumerator Wait(float s) { for (float t = 0f; t < s; t += 1f / Fps) yield return null; }

    private static IEnumerator View(Vector3 from, Vector3 at, float duration)
    {
        Vector3 p = cam.position; Quaternion q = cam.rotation, to = Quaternion.LookRotation(at - from);
        for (float t = 0f; t < duration; t += 1f / Fps) { float s = Ease(t / duration); cam.SetPositionAndRotation(Vector3.Lerp(p, from, s), Quaternion.Slerp(q, to, s)); if (held == null) Follow(); yield return null; }
        cam.SetPositionAndRotation(from, to); if (held == null) Follow(duration > 0f ? .25f : 1f); yield return null;
    }
    private static void Follow(float k = .25f) { ctrl.position = Vector3.Lerp(ctrl.position, Rest, k); ctrl.rotation = Quaternion.Slerp(ctrl.rotation, cam.rotation, k); }

    private static IEnumerator Reach(Vector3 p, float duration, Quaternion? rotation = null)
    {
        Vector3 a = ctrl.position; Quaternion q = ctrl.rotation, r = rotation ?? q;
        for (float t = 0f; t < duration; t += 1f / Fps) { float s = Ease(t / duration); ctrl.SetPositionAndRotation(Vector3.Lerp(a, p, s), Quaternion.Slerp(q, r, s)); yield return null; }
        ctrl.SetPositionAndRotation(p, r); yield return null;
    }

    // objet tenu : pose relative a la main, mesuree apres la prise
    private static Transform held; private static Vector3 relPos; private static Quaternion relRot;
    private static IEnumerator Grab(Component c, Vector3? at = null)
    {
        XRBaseInteractable x = c.GetComponent<XRBaseInteractable>();
        yield return Reach(at ?? c.transform.position + Vector3.up * .03f, .55f, Quaternion.LookRotation(Vector3.ProjectOnPlane(cam.forward, Vector3.up)));
        if (((IXRSelectInteractable)x).isSelected) manager.CancelInteractableSelection((IXRSelectInteractable)x);
        hand.Target = (IXRSelectInteractable)x; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, (IXRSelectInteractable)x);
        yield return Wait(.25f);
        held = x.transform; relPos = Quaternion.Inverse(ctrl.rotation) * (held.position - ctrl.position); relRot = Quaternion.Inverse(ctrl.rotation) * held.rotation;
    }
    /// <summary>Amene "part" (partie de l'objet tenu) au point voulu avec l'orientation d'objet voulue.</summary>
    private static IEnumerator Carry(Transform part, Vector3 target, float duration, Quaternion? rotation = null, float arc = 0f)
    {
        Quaternion q0 = held.rotation, q1 = rotation ?? q0; Vector3 off = Quaternion.Inverse(q0) * (part.position - held.position), from = part.position;
        for (float t = 0f; ; t += 1f / Fps)
        {
            float s = duration <= 0f ? 1f : Ease(Mathf.Clamp01(t / duration));
            Put(Vector3.Lerp(from, target, s) + Vector3.up * arc * Mathf.Sin(s * Mathf.PI), off, Quaternion.Slerp(q0, q1, s)); yield return null;
            if (t >= duration) break;
        }
    }
    private static void Put(Vector3 partAt, Vector3 off, Quaternion rot) { ctrl.rotation = rot * Quaternion.Inverse(relRot); ctrl.position = partAt - rot * off - ctrl.rotation * relPos; }
    private static IEnumerator Drop()
    {
        var t = hand.Target; hand.Hold = false; hand.Target = null; held = null;
        if (t != null && t.isSelected) manager.SelectExit((IXRSelectInteractor)hand, t);
        yield return Wait(.15f);
    }
    private static IEnumerator Back() { yield return Reach(Rest, .4f, cam.rotation); }

    // ================================================================== les scenes
    private static IEnumerator Preparation()
    {
        SolutionStation st = Object.FindAnyObjectByType<SolutionStation>();
        Vector3 c = st.Area.TransformPoint(new Vector3(0f, 0f, .9f)); float top = c.y + .95f; Transform F(string n) => st.transform.parent.Find(n);
        Vector3 P(float x, float y, float z) => new Vector3(c.x + x, top + y, c.z + z);
        Vessel beaker = F("Becher 100 mL").GetComponent<Vessel>(), bottle = st.Bottle; WashBottle wash = F("Pissette eau distillee").GetComponent<WashBottle>();
        VolumetricFlask flask = F("Fiole jaugee 100 mL").GetComponent<VolumetricFlask>(); FlaskClosure funnel = F("Entonnoir").GetComponent<FlaskClosure>(), stopper = F("Bouchon de la fiole").GetComponent<FlaskClosure>();
        Balance balance = F("Balance de precision (solution)").GetComponent<Balance>(); Spatula spatula = F("Spatule").GetComponent<Spatula>(); StirringRod rod = F("Agitateur en verre").GetComponent<StirringRod>();
        ReagentSource jar = F("Pot de KI (solution)").GetComponent<ReagentSource>(); Transform jarMouth = jar.GetComponentInChildren<Mouth>().transform;
        Sponge sponge = Object.FindObjectsByType<Sponge>(FindObjectsSortMode.None).OrderBy(s => (s.transform.position - c).sqrMagnitude).First();
        Quaternion up = Quaternion.identity, down = Quaternion.Euler(180f, 0f, 0f);
        Vector3 head = P(0f, .6f, -.72f), bench = P(0f, .02f, .02f);
        EpiItem.WearAll();
        yield return View(P(0f, .75f, -2.4f), P(0f, .35f, 0f), 0f); yield return Wait(.4f);

        // ---------------- liquide renverse et eponge
        Mark(1f, "@eponge|Liquide renversé : la flaque reste sur la paillasse et la fiche le signale");
        beaker.Add(Sp.Water, 40f);
        yield return View(head, bench, 1.2f);
        yield return Grab(beaker); yield return Carry(beaker.transform, P(-.1f, .2f, -.2f), .8f);
        yield return Carry(beaker.transform, P(-.1f, .2f, -.2f), .9f, Quaternion.Euler(0f, 0f, -95f)); yield return Wait(.9f);
        yield return Carry(beaker.transform, P(-.1f, .2f, -.2f), .5f, up); yield return Carry(beaker.transform, P(-.3f, .003f, -.08f), .7f); yield return Drop(); yield return Back(); yield return Wait(.8f);
        Mark(1f, "@eponge|On prend l'éponge et on frotte vraiment pour nettoyer");
        yield return Grab(sponge);
        for (int k = 0; k < 60 && SpillPuddle.All.Count > 0; k++) { Vector3 at = SpillPuddle.All[0].transform.position; yield return Carry(held, at + new Vector3(k % 2 == 0 ? .06f : -.06f, .006f, ((k / 2) % 3 - 1) * .035f), .2f); }
        yield return Wait(.5f); yield return Carry(held, sponge.HomePosition + Vector3.up * .004f, .7f, null, .06f); yield return Drop(); yield return Back(); yield return Wait(.5f);
        beaker.Empty();
        foreach (Contamination.Glove g in Contamination.I.Gloves) Contamination.I.NewGloves(g);

        // ---------------- poste solution
        Mark(1f, "@solution|Nouveau poste « 0 » : préparer 100 mL de solution de KI à 0,10 mol/L");
        yield return View(P(0f, .7f, -1.7f), P(0f, .3f, .1f), 1f); yield return Wait(2.2f);
        Mark(1f, "@solution|D'abord, lire l'étiquette de danger en approchant le flacon des yeux");
        yield return View(head, P(-.35f, .02f, 0f), .9f);
        Vector3 jarHome = jar.transform.position; Quaternion jarRot = jar.transform.rotation; ProductLabel label = jar.GetComponent<ProductLabel>();
        yield return Grab(jar);
        Vector3 eye = head; yield return View(eye, eye + new Vector3(-.15f, -.12f, 1f), .6f);
        Quaternion face = Quaternion.LookRotation(cam.forward) * Quaternion.Inverse(Quaternion.Inverse(jar.transform.rotation) * label.Anchor.rotation);
        yield return Carry(label.Anchor, cam.position + cam.forward * .31f, 1f, face); yield return Wait(2.6f);
        yield return Carry(held, jarHome + Vector3.up * .003f, .9f, jarRot, .08f); yield return Drop();
        Mark(1f, "@solution|Le bécher vide sur la balance, puis on fait la tare");
        yield return View(P(-.3f, .45f, -.5f), P(-.42f, .04f, .02f), .8f);
        yield return Grab(beaker); yield return Carry(beaker.transform, balance.Pan.position + Vector3.up * .004f, .9f, up, .08f); yield return Drop(); yield return Wait(.9f);
        yield return Reach(balance.transform.position + new Vector3(0f, .07f, -.12f), .5f); balance.Tare(); yield return Wait(.9f);
        Mark(2.5f, "@solution|On pèse 1,66 g de KI à la spatule, puis par petites pincées à la gâchette");
        yield return Grab(spatula);
        for (int k = 0; k < 14 && beaker.Contents.Get(Sp.KISolid) < SolutionStation.TargetG - .03f; k++)
        {
            bool fine = beaker.Contents.Get(Sp.KISolid) > 1.1f;
            yield return Carry(spatula.Tip, jarMouth.position + Vector3.up * .12f, .5f); yield return Carry(spatula.Tip, jarMouth.position - Vector3.up * .01f, .3f); yield return Carry(spatula.Tip, jarMouth.position + Vector3.up * .12f, .3f);
            yield return Carry(spatula.Tip, beaker.Mouth.transform.position + Vector3.up * .08f, .5f);
            if (fine) for (int j = 0; j < 20 && spatula.LoadedG > 0f && beaker.Contents.Get(Sp.KISolid) < SolutionStation.TargetG - .03f; j++) { spatula.Trigger(); yield return Wait(.25f); }
            else { yield return Carry(spatula.Tip, beaker.Mouth.transform.position - Vector3.up * .01f, .3f); yield return Carry(spatula.Tip, beaker.Mouth.transform.position + Vector3.up * .08f, .3f); }
        }
        yield return Carry(spatula.Tip, P(-.35f, .08f, -.3f), .6f); yield return Wait(1.9f); yield return Drop();
        Mark(1.5f, "@solution|Pissette : gâchette courte = gouttes, gâchette longue = jet");
        yield return Grab(wash); yield return Carry(wash.Nozzle, beaker.Mouth.transform.position + Vector3.up * .04f, 1f, null, .05f);
        wash.Squeeze(true); for (int k = 0; k < 240 && beaker.Volume < 40f; k++) yield return null; wash.Squeeze(false); yield return Wait(.3f);
        yield return Carry(wash.transform, P(-.06f, .003f, .16f), .9f, null, .05f); yield return Drop();
        Mark(2f, "@solution|On tourne l'agitateur : le solide ne se dissout que si on remue");
        yield return Grab(rod); yield return Carry(rod.Tip, beaker.Mouth.transform.position + Vector3.up * .1f, .8f, Quaternion.Euler(0f, 0f, -80f) * rod.transform.rotation);
        Vector3 dip = beaker.Mouth.transform.position - Vector3.up * .05f; yield return Carry(rod.Tip, dip, .4f);
        Vector3 off = Quaternion.Inverse(held.rotation) * (rod.Tip.position - held.position); Quaternion rr = held.rotation;
        for (int k = 0; k < 400 && beaker.Contents.TotalUndissolved > 0f; k++) { Put(dip + Quaternion.Euler(0f, k * 22f, 0f) * Vector3.forward * .018f, off, rr); yield return null; }
        yield return Wait(.3f); yield return Carry(rod.Tip, dip + Vector3.up * .15f, .4f); yield return Carry(held, P(-.2f, .03f, -.32f), .7f, Quaternion.Euler(0f, 0f, 80f) * rr); yield return Drop();

        Mark(1.3f, "@solution|L'entonnoir s'emboîte sur le col de la fiole jaugée");
        yield return View(P(.05f, .5f, -.6f), P(.12f, .1f, .04f), .8f);
        yield return Grab(funnel); yield return Carry(funnel.transform, flask.Neck.transform.position + Vector3.up * .12f, .9f, up); yield return Carry(funnel.transform, flask.Neck.transform.position + Vector3.up * .02f, .5f); yield return Drop(); yield return Wait(.5f);
        for (int round = 0; round < 2; round++)
        {
            if (round == 0) Mark(1.5f, "@solution|On verse la solution dans la fiole : le débit dépend de l'inclinaison");
            else
            {
                Mark(2.5f, "@solution|On rince le bécher pour ne pas perdre de KI");
                yield return Grab(wash); yield return Carry(wash.Nozzle, beaker.Mouth.transform.position + Vector3.up * .04f, .9f, null, .06f);
                wash.Squeeze(true); for (int k = 0; k < 120 && beaker.Volume < 12f; k++) yield return null; wash.Squeeze(false); yield return Wait(.2f);
                yield return Carry(wash.transform, P(-.06f, .003f, .16f), .8f, null, .06f); yield return Drop();
            }
            yield return Grab(beaker); Transform mouth = beaker.Mouth.transform;
            Vector3 over = flask.Vessel.Mouth.transform.position + new Vector3(-.03f, .07f, 0f);
            yield return Carry(mouth, over + new Vector3(-.03f, .06f, 0f), 1f, up, .06f);
            yield return Carry(mouth, over, 1.8f, Quaternion.Euler(0f, 0f, -90f));
            yield return Carry(mouth, over, .8f, Quaternion.Euler(0f, 0f, -126f)); for (int k = 0; k < 150 && beaker.Volume > .3f; k++) yield return null;
            yield return Carry(mouth, over + new Vector3(-.05f, .06f, 0f), .6f, up); yield return Carry(beaker.transform, P(-.3f, .003f, -.08f), .9f, up, .05f); yield return Drop(); yield return Wait(.2f);
        }
        Mark(2f, "@solution|On retire l'entonnoir et on complète avec de l'eau distillée");
        yield return Grab(funnel); yield return Carry(funnel.transform, flask.Neck.transform.position + Vector3.up * .14f, .5f); yield return Carry(funnel.transform, P(.46f, .045f, .16f), .8f, down, .05f); yield return Drop();
        yield return View(flask.Mark + new Vector3(0f, .01f, -.42f), flask.Mark, .8f);
        yield return Grab(wash); yield return Carry(wash.Nozzle, flask.Neck.transform.position + new Vector3(.006f, .035f, 0f), .9f, null, .12f);
        wash.Squeeze(true); for (int k = 0; k < 500 && flask.Vessel.Volume < 95f; k++) yield return null; wash.Squeeze(false); yield return Wait(.6f);
        Mark(1f, "@solution|Les yeux au niveau du trait de jauge : vu de haut, la lecture est fausse");
        for (int k = 0; k < 60 && flask.Vessel.Volume < 99.6f; k++) { wash.Squeeze(true); yield return Wait(.25f); wash.Squeeze(false); yield return Wait(.1f); }
        yield return View(flask.Mark + new Vector3(0f, .25f, -.35f), flask.Mark, .8f); yield return Wait(1.4f);
        yield return View(flask.Mark + new Vector3(0f, .01f, -.42f), flask.Mark, .8f); yield return Wait(1.8f);
        yield return Carry(wash.transform, P(-.06f, .003f, .16f), .9f, null, .12f); yield return Drop();
        Mark(1.3f, "@solution|On bouche la fiole et on la retourne 3 fois pour homogénéiser");
        yield return View(head, P(.12f, .1f, .02f), .7f);
        yield return Grab(stopper); yield return Carry(stopper.transform, flask.Neck.transform.position + Vector3.up * .1f, .8f, down); yield return Carry(stopper.transform, flask.Neck.transform.position + Vector3.up * .02f, .4f); yield return Drop(); yield return Wait(.5f);
        yield return Grab(flask); yield return Carry(flask.transform, P(.1f, .3f, -.05f), .8f);
        Vector3 center = flask.transform.position + Vector3.up * .08f; Vector3 co = Vector3.up * .08f;
        for (int k = 0; k < 3; k++) for (int a = 1; a <= 44; a++) { float an = a <= 22 ? a / 22f : (44 - a) / 22f; Put(center, co, Quaternion.Euler(0f, 0f, 172f * Ease(an))); yield return null; }
        yield return Wait(.4f); yield return Carry(flask.transform, P(.24f, .003f, .02f), .8f, up); yield return Drop(); yield return Wait(.3f);
        Mark(1.5f, "@solution|On remplit le flacon : son étiquette affiche la concentration vraiment obtenue");
        yield return Grab(stopper); yield return Carry(stopper.transform, flask.Neck.transform.position + Vector3.up * .12f, .4f); yield return Carry(stopper.transform, P(.4f, .013f, -.2f), .8f, down); yield return Drop();
        yield return Grab(flask); Transform fm = flask.Vessel.Mouth.transform; yield return Carry(flask.transform, P(.24f, .3f, .02f), .7f, up);
        Vector3 pour = bottle.Mouth.transform.position + new Vector3(-.01f, .16f, 0f); yield return Carry(fm, pour, .8f, Quaternion.Euler(0f, 0f, -24f));
        Vector3 fo = Quaternion.Inverse(held.rotation) * (fm.position - held.position);
        for (float tilt = 24f; tilt < 82f && bottle.Volume < 15f; tilt += .45f) { Put(pour, fo, Quaternion.Euler(0f, 0f, -tilt)); yield return null; }
        yield return Carry(flask.transform, P(.24f, .3f, .02f), .7f, up); yield return Carry(flask.transform, P(.24f, .003f, .02f), .6f, up); yield return Drop(); yield return Wait(.4f);
        Mark(1f, "@solution|" + $"Résultat calculé avec ce qu'on a réellement pesé et versé : {st.Concentration:0.000} mol/L".Replace('.', ','));
        yield return View(P(.1f, .4f, -.35f), P(0f, .32f, .4f), .9f); yield return Wait(3f);
        yield return View(bottle.transform.position + new Vector3(0f, .13f, -.2f), bottle.transform.position + Vector3.up * .04f, .9f); yield return Wait(1.8f);

        // ---------------- traces invisibles
        Contamination con = Contamination.I; UvLamp lamp = Object.FindAnyObjectByType<UvLamp>();
        WallSwitch sw = Object.FindObjectsByType<WallSwitch>(FindObjectsSortMode.None).First(s => s.name.Contains("eclairage"));
        RollingChair chair = Object.FindObjectsByType<RollingChair>(FindObjectsSortMode.None).OrderBy(x => x.name).First();
        Mark(1f, "@uv|Idée originale : les traces invisibles. Le gant qui touche un produit est contaminé…");
        yield return View(head, P(-.3f, .02f, 0f), .9f);
        yield return Grab(jar); yield return Carry(held, jarHome + Vector3.up * .12f, .6f); yield return Wait(.5f); yield return Carry(held, jarHome + Vector3.up * .003f, .6f); yield return Drop();
        yield return Grab(beaker); yield return Carry(held, P(-.3f, .1f, -.08f), .5f); yield return Carry(held, P(-.3f, .003f, -.08f), .5f); yield return Drop();
        yield return Reach(balance.transform.position + new Vector3(0f, .07f, -.11f), .5f);
        var tare = balance.GetComponentInChildren<XRSimpleInteractable>(); hand.Target = tare; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, tare); yield return Wait(.3f); yield return Drop(); yield return Back();
        Mark(1f, "@uv|… puis il marque tout ce qu'il touche, sans que rien ne soit annoncé");
        Vector3 back = chair.transform.TransformPoint(new Vector3(0f, .98f, -.3f)), behind = Vector3.ProjectOnPlane(chair.transform.TransformDirection(new Vector3(.35f, 0f, -1f)), Vector3.up).normalized;
        yield return View(back + behind * .95f + Vector3.up * .45f, back, 0f); yield return Wait(.3f); yield return Grab(chair, back); yield return Wait(.5f); yield return Drop(); yield return Back(); yield return Wait(.3f);
        Mark(1f, "@uv|On éteint la lumière du labo avec l'interrupteur…");
        Vector3 S = sw.transform.position; yield return View(S + new Vector3(-.12f, .15f, .75f), S + new Vector3(-.15f, .02f, 0f), 0f); yield return Wait(.4f);
        XRPokeInteractor poke = ctrl.GetComponentInChildren<XRPokeInteractor>(); Vector3 tip = poke != null ? Quaternion.Inverse(ctrl.rotation) * (poke.GetAttachTransform(null).position - ctrl.position) : Vector3.zero;
        Quaternion wallRot = Quaternion.LookRotation(sw.transform.forward); Contamination.Glove glove = con.GloveOf(ctrl);
        yield return Reach(S - sw.transform.forward * .15f - wallRot * tip, .7f, wallRot); yield return Reach(S - sw.transform.forward * .015f - wallRot * tip, .3f, wallRot); yield return Wait(.35f); yield return Reach(S - sw.transform.forward * .2f - wallRot * tip, .3f, wallRot);
        yield return Back(); yield return Wait(.8f);
        Mark(1f, "@uv|… et on prend la lampe UV (gâchette = allumer)");
        Vector3 L = lamp.transform.position; yield return View(L + new Vector3(.12f, .3f, .7f), L + new Vector3(-.05f, .1f, 0f), 1f);
        yield return Grab(lamp, L + Vector3.up * .06f); yield return Carry(held, L + new Vector3(0f, .1f, .25f), .5f);
        IEnumerator Aim(Vector3 at, float d) { Vector3 from = cam.position + cam.right * .16f - cam.up * .13f + cam.forward * .1f; yield return Carry(held, from, d, Quaternion.LookRotation(at - from)); }
        yield return Aim(L + new Vector3(-.2f, .15f, -.05f), .6f); lamp.Toggle(); yield return Wait(1f);
        Mark(1f, "@uv|Sous la lampe UV, les empreintes apparaissent : l'interrupteur…");
        yield return View(S + new Vector3(-.05f, .1f, .5f), S, 1f); yield return Aim(S, .6f); yield return Wait(2f);
        Mark(1f, "@uv|… la chaise…");
        yield return View(back + behind * .95f + Vector3.up * .35f, back, 0f); yield return Aim(back + new Vector3(.25f, .1f, 0f), 0f); yield return Aim(back, .9f); yield return Wait(1.8f);
        Mark(1f, "@uv|… et le matériel de la paillasse");
        yield return View(P(-.15f, .55f, -.65f), P(-.2f, .02f, .02f), 0f); yield return Aim(P(.3f, .05f, 0f), 0f); yield return Aim(P(.2f, .05f, .02f), .4f); yield return Aim(P(-.06f, .06f, .16f), 1f); yield return Wait(.5f); yield return Aim(beaker.transform.position + Vector3.up * .04f, .9f); yield return Wait(1f); yield return Aim(balance.transform.position + new Vector3(0f, .04f, -.06f), .9f); yield return Wait(1.2f);
        yield return View(beaker.transform.position + new Vector3(.02f, .2f, -.36f), beaker.transform.position + Vector3.up * .04f, .9f); yield return Aim(beaker.transform.position + Vector3.up * .04f, .5f); yield return Wait(1.6f);
        Mark(1f, "@uv|Le tableau liste les traces trouvées, avec le produit d'origine");
        Vector3 B = room.TransformPoint(new Vector3(-1.3f, 1.82f, -4.8f)); yield return View(B + new Vector3(0f, 0f, .95f), B, 0f); yield return Aim(B + new Vector3(0f, -.6f, 0f), 0f); yield return Wait(3.6f);
        Mark(1f, "@uv|Pour nettoyer : un gant propre pris dans la boîte…");
        yield return View(P(0f, .5f, -.85f), P(0f, 0f, 0f), 0f); yield return Aim(P(-.1f, .02f, -.1f), 0f);
        yield return Carry(held, P(-.52f, .03f, -.36f), .8f, Quaternion.LookRotation(beaker.transform.position + Vector3.up * .05f - P(-.52f, .03f, -.36f))); yield return Drop();
        GloveBox box = Object.FindObjectsByType<GloveBox>(FindObjectsSortMode.None).OrderBy(b => (b.transform.position - c).sqrMagnitude).First();
        yield return View(box.transform.position + new Vector3(-.05f, .4f, -.5f), box.transform.position, .8f); yield return Reach(box.Opening - Vector3.forward * .15f, .5f, Quaternion.identity); yield return Reach(box.Opening, .4f); yield return Wait(.8f); yield return Reach(box.Opening - Vector3.forward * .2f, .4f);
        Mark(1f, "@uv|… puis on frotte la trace avec l'éponge");
        yield return View(beaker.transform.position + new Vector3(.05f, .3f, -.42f), beaker.transform.position + Vector3.up * .03f, .8f);
        yield return Grab(sponge); UvTraces trace = beaker.GetComponent<UvTraces>(); Vector3 rub = beaker.transform.position + new Vector3(0f, .05f, -.065f);
        yield return Carry(held, rub + Vector3.back * .08f, .9f, null, .06f);
        for (int k = 0; k < 40 && (k < 6 || trace != null && trace.Dirty); k++) yield return Carry(held, rub + new Vector3(k % 2 == 0 ? .035f : -.035f, (k % 4) * .018f - .01f, 0f), .16f);
        yield return Wait(.4f); yield return Carry(held, sponge.HomePosition + Vector3.up * .004f, .8f, null, .08f); yield return Drop(); yield return Back(); yield return Wait(1f);
        Mark(0f, $"bilan : poste termine {st.Completed}, trouvees {con.FoundCount} / {con.DirtyCount}, becher sale {trace != null && trace.Dirty}, lumiere {sw.On}, gant {glove.Load:0.00}");
    }
}
