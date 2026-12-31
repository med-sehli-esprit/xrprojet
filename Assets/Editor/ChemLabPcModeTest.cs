using System.Collections.Generic;
using System.IO;
using System.Text;
using ChemLab;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Test en mode Play du mode clavier/souris (PcMode) : vraies touches simulees (ZQSD, clic, molette, F1), puis
/// experiences entieres jouees en ne faisant que regarder, cliquer et tourner la molette.
/// Temp/pcmode.txt : postes a jouer (ex. "1,2" ; vide = clavier seul). Rapport : Logs/PcModeTest.txt.
/// </summary>
public static class ChemLabPcModeTest
{
    private static IEnumerator<float> routine; private static double resumeAt, startedAt;
    private static readonly StringBuilder report = new StringBuilder(); private static readonly List<string> errors = new List<string>();
    private static int failures; private static PcMode pc; private static Transform room; private static string stations = "";
    private static Keyboard keys; private static Mouse mouse;

    [MenuItem("Tools/Chemistry Lab/Test mode clavier-souris (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        stations = File.Exists("Temp/pcmode.txt") ? File.ReadAllText("Temp/pcmode.txt").Trim() : "";
        Directory.CreateDirectory("Logs/pcmode");
        report.Clear(); errors.Clear(); failures = 0; routine = null; startedAt = EditorApplication.timeSinceStartup;
        Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
        errors.Add($"{type}: {msg}\n{stack}");
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) { if (routine != null) { EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; routine = null; Restore(); } return; }
        if (routine == null) { routine = Steps(); resumeAt = EditorApplication.timeSinceStartup + 3; return; }
        if (EditorApplication.timeSinceStartup < resumeAt) return;
        bool more;
        try { more = routine.MoveNext(); } catch (System.Exception e) { Check(false, "Exception : " + e); more = false; }
        if (more && EditorApplication.timeSinceStartup - startedAt < 1500) { resumeAt = EditorApplication.timeSinceStartup + routine.Current; return; }
        if (more) Check(false, "Test trop long, interrompu");
        if (errors.Count > 0) { failures++; report.AppendLine($"[FAIL] {errors.Count} erreur(s) console :"); foreach (string e in errors.GetRange(0, Mathf.Min(5, errors.Count))) report.AppendLine(e); }
        report.AppendLine(failures == 0 ? "TOUT OK" : failures + " ECHEC(S)");
        File.WriteAllText("Logs/PcModeTest.txt", report.ToString());
        Restore();
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog; routine = null;
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        if (Application.isBatchMode) EditorApplication.Exit(failures == 0 ? 0 : 1); else EditorApplication.ExitPlaymode();
    }

    /// <summary>Rend la vraie souris et le vrai clavier, meme si le test a ete arrete en route.</summary>
    [InitializeOnLoadMethod]
    private static void Restore()
    {
        foreach (InputDevice d in InputSystem.devices.ToArray())
        {
            if (d.name.StartsWith("Clavier de test") || d.name.StartsWith("Souris de test")) InputSystem.RemoveDevice(d);
            else if ((d is Mouse || d is Keyboard) && !d.enabled) { InputSystem.EnableDevice(d); Debug.Log("[Test PC] reactive : " + d.name); }
        }
        keys = null; mouse = null;
    }

    private static void Check(bool ok, string what) { if (!ok) failures++; report.AppendLine((ok ? "[OK]   " : "[FAIL] ") + what); }
    private static void Shot(string name) => ScreenCapture.CaptureScreenshot(Path.GetFullPath($"Logs/pcmode/{name}.png"));
    private static void Hold(params Key[] down) { InputSystem.QueueStateEvent(keys, new KeyboardState(down)); }
    private static void Buttons(bool left = false, bool right = false, float wheel = 0f, Vector2 delta = default)
    {
        MouseState s = new MouseState { scroll = new Vector2(0f, wheel), delta = delta };
        if (left) s = s.WithButton(MouseButton.Left); if (right) s = s.WithButton(MouseButton.Right);
        InputSystem.QueueStateEvent(mouse, s);
    }

    private static IEnumerator<float> Steps()
    {
        pc = Object.FindAnyObjectByType<PcMode>();
        Check(pc != null, "Sans casque : mode clavier/souris propose"); if (pc == null) yield break;
        ChemistryRoomObjectives o = Object.FindAnyObjectByType<ChemistryRoomObjectives>(); room = o.transform;
        keys = InputSystem.AddDevice<Keyboard>("Clavier de test"); mouse = InputSystem.AddDevice<Mouse>("Souris de test");
        foreach (InputDevice d in InputSystem.devices) if ((d is Mouse || d is Keyboard) && d != keys && d != mouse) { InputSystem.DisableDevice(d); }   // la vraie souris du PC ne doit pas bouger la vue pendant le test
        keys.MakeCurrent(); mouse.MakeCurrent();
        Transform rig = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>().transform;
        if (stations == "")
        {
            Shot("00_accueil"); yield return .3f;
            Buttons(left: true); yield return .2f; Buttons(); yield return .4f;
            Check(pc.Active, "Un clic demarre le mode");
            if (!pc.Active) pc.Activate();
            float eyes = pc.Eyes.position.y - rig.position.y; Check(Mathf.Abs(eyes - 1.6f) < .05f, $"Yeux a {eyes:0.00} m");
            Vector3 p = rig.position; Hold(Key.W); yield return .8f; Hold(); yield return .2f;
            Vector3 moved = rig.position - p; Check(Vector3.Dot(moved, rig.forward) > .6f, $"Z : avance de {moved.magnitude:0.00} m");
            Check(Mathf.Abs(rig.position.y - p.y) < .1f, "Les pieds restent au sol");
            float yaw = rig.eulerAngles.y; Buttons(delta: new Vector2(200f, 0f)); yield return .2f; Buttons(); yield return .1f;
            Check(Mathf.Abs(Mathf.DeltaAngle(yaw, rig.eulerAngles.y)) > 5f || Cursor.lockState != CursorLockMode.Locked, $"Souris : tourne de {Mathf.DeltaAngle(yaw, rig.eulerAngles.y):0} deg (curseur {Cursor.lockState})");

            // prendre, pencher, poser un becher avec de vrais evenements souris
            EquipmentSlot any = null; Equipment beaker = null;
            foreach (Equipment e in Equipment.All) if (!e.InSlot && e.GetComponent<PourSpout>() != null && e.GetComponent<Vessel>().Volume > 30f) { beaker = e; break; }
            Check(beaker != null, "Un flacon libre : " + (beaker != null ? beaker.DisplayName : "aucun")); if (beaker == null) yield break;
            Vector3 home = beaker.transform.position;
            foreach (float w in Face(beaker.transform, beaker.Grab)) yield return w;
            Shot("01_viser"); yield return .2f;
            Buttons(left: true); yield return .15f; Buttons(); yield return .8f;
            Check(pc.Held == beaker.Grab, "Clic : pris (" + pc.AimName + ")");
            pc.LookAt(pc.Eyes.position + rig.forward + Vector3.down * .1f); yield return .8f; Shot("02_tenu");
            for (int i = 0; i < 6; i++) { Buttons(wheel: -120f); yield return .06f; Buttons(); yield return .06f; }
            yield return .8f; float tilt = Vector3.Angle(beaker.transform.up, Vector3.up); Shot("03_penche"); yield return .2f;
            Check(tilt > 25f && tilt < 45f, $"Molette : 6 crans = {tilt:0} deg");
            for (int i = 0; i < 6; i++) { Buttons(wheel: 120f); yield return .06f; Buttons(); yield return .06f; }
            yield return .6f; pc.LookAt(home); yield return .6f;
            Buttons(left: true); yield return .15f; Buttons(); yield return 1.3f;
            Check(pc.Held == null && Vector3.Angle(beaker.transform.up, Vector3.up) < 5f && Mathf.Abs(beaker.transform.position.y - home.y) < .03f, $"Clic : pose debout (ecart de hauteur {(beaker.transform.position.y - home.y) * 100f:0.0} cm)");

            // F1 : demo, puis reprise
            ManipStation st = Station("5"); Vector3 a = room.InverseTransformPoint(st.Area.position); pc.MoveTo(room.TransformPoint(new Vector3(a.x, 0f, Lane(a.z))), Quaternion.identity); yield return .3f;
            Hold(Key.F1); yield return .15f; Hold(); yield return 2.5f;
            Check(DemoPlayer.Running, "F1 : la demo du poste demarre (" + DemoPlayer.Status + ")"); Shot("04_demo"); yield return 3f;
            Hold(Key.F1); yield return .15f; Hold(); yield return .6f;
            Check(!DemoPlayer.Running, "F1 : la demo s'arrete");
            p = rig.position; Hold(Key.S); yield return .6f; Hold(); yield return .2f;
            Check((rig.position - p).magnitude > .3f, "Apres la demo, on reprend la main"); Check(Mathf.Abs(pc.Eyes.position.y - rig.position.y - 1.6f) < .1f, "Yeux a la bonne hauteur apres la demo");
            yield break;
        }
        pc.Activate(); yield return .5f; Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
        foreach (string n in stations.Split(',')) foreach (float w in n == "0" ? Solution() : Play(Station(n))) { yield return w; }
        yield break;
    }

    /// <summary>Poste 0 : la preparation complete, seulement avec le regard, le clic, le clic droit et la molette.</summary>
    private static IEnumerable<float> Solution()
    {
        SolutionStation st = (SolutionStation)Station("0"); double t0 = EditorApplication.timeSinceStartup;
        Transform F(string n) => st.transform.parent.Find(n);
        Vessel beaker = F("Becher 100 mL").GetComponent<Vessel>(), bottle = st.Bottle; Transform wash = F("Pissette eau distillee");
        VolumetricFlask flask = F("Fiole jaugee 100 mL").GetComponent<VolumetricFlask>(); Balance balance = F("Balance de precision (solution)").GetComponent<Balance>();
        Transform funnel = F("Entonnoir"), stopper = F("Bouchon de la fiole"), rod = F("Agitateur en verre"), jar = F("Pot de KI (solution)"); Spatula spatula = F("Spatule").GetComponent<Spatula>();
        bool At(string word) { int c = st.CurrentStep; return c >= 0 && st.StepText(c).ToLowerInvariant().Contains(word); }
        string Where(Transform t) => $"{t.name} {(t.position - st.Area.position) * 100f} cm, penche {Vector3.Angle(t.up, Vector3.up):0}";
        IEnumerable<float> Get(Transform t) { XRGrabInteractable g = t.GetComponent<XRGrabInteractable>(); foreach (float w in Face(t, g)) yield return w; pc.Press(); yield return .1f; foreach (float w in Settle()) yield return w; if (pc.Held != g && t.GetComponent<EpiItem>() == null) report.AppendLine("       pas pris : " + t.name + " / vise " + pc.AimName); }
        IEnumerable<float> Put(Vector3 at) { pc.LookAt(at); yield return .7f; pc.Press(); foreach (float w in Settle()) yield return w; yield return .3f; }
        IEnumerable<float> Back() { Transform t = pc.Held != null ? pc.Held.transform : null; pc.LookAt(pc.Eyes.position + Vector3.up); yield return .3f; pc.Press(); foreach (float w in Settle()) yield return w; yield return .4f; if (t != null && !(t.GetComponent<HandTool>() != null) && Vector3.Angle(t.up, Vector3.up) > 5f) Check(false, "Repose de travers : " + Where(t)); }
        IEnumerable<float> Over(Vessel v) { foreach (float w in Face(v.Mouth.transform, null)) yield return w; yield return .8f; }

        foreach (EpiItem.Kind k in new[] { EpiItem.Kind.Blouse, EpiItem.Kind.Lunettes, EpiItem.Kind.Gants })
            foreach (EpiItem e in Object.FindObjectsByType<EpiItem>(FindObjectsInactive.Exclude)) if (e.Type == k) { foreach (float w in Get(e.transform)) yield return w; break; }
        Check(EpiItem.AllWorn, "Poste 0 : EPI mis en cliquant dessus");
        Vector3 area = st.Area.TransformPoint(new Vector3(0f, 0f, .9f)); lane = room.InverseTransformPoint(area + Vector3.back * .8f).z;
        foreach (float w in Get(jar)) yield return w; pc.LookAt(pc.Eyes.position + pc.Eyes.parent.forward); pc.Inspect(true); yield return 2f; pc.Inspect(false);
        Check(jar.GetComponent<ProductLabel>().Read, "F : etiquette lue"); foreach (float w in Back()) yield return w;
        foreach (float w in Get(beaker.transform)) yield return w; foreach (float w in Put(balance.Pan.position)) yield return w; yield return 1.2f;
        Check(Mathf.Abs(balance.Displayed - 45f) < .2f, $"Becher pose sur la balance : {balance.Displayed:0.00} g"); Shot("0_balance");
        foreach (float w in Face(balance.transform, balance)) yield return w; Check(pc.Aimed == balance, "La balance se vise (" + pc.AimName + ")"); if (pc.Aimed == balance) pc.Press(); yield return 1f;
        Check(At("peser"), $"Tare : {balance.Displayed:0.00} g");

        foreach (float w in Get(spatula.transform)) yield return w;
        float Ki() => beaker.Contents.Get(Sp.KISolid);
        for (int k = 0; k < 12 && Ki() < SolutionStation.TargetG - .03f; k++)
        {
            foreach (float w in Face(jar.GetComponentInChildren<Mouth>().transform, null)) yield return w; for (int i = 0; i < 15 && spatula.LoadedG <= 0f; i++) yield return .1f; if (spatula.LoadedG <= 0f) report.AppendLine("       vide " + Trace(jar.GetComponentInChildren<Mouth>().transform.position, spatula.Tip.position));
            float took = spatula.LoadedG; string from = pc.SnapName; foreach (float w in Over(beaker)) yield return w;
            if (Ki() < 1.1f) { pc.Wheel(-6f, true); for (int i = 0; i < 12 && spatula.LoadedG > 0f; i++) yield return .1f; if (k == 0) Shot("0_spatule"); }
            else for (int i = 0; i < 25 && spatula.LoadedG > 0f && Ki() < SolutionStation.TargetG - .03f; i++) { pc.Use(true); yield return .06f; pc.Use(false); yield return .06f; }
        }
        Check(Mathf.Abs(Ki() - SolutionStation.TargetG) <= .051f, $"Pesee a la spatule : {Ki():0.00} g"); foreach (float w in Back()) yield return w; yield return 2f;
        Check(At("40 ml"), "Pesee acceptee");
        Vector3 bench = beaker.transform.position;

        IEnumerable<float> Water(Vessel v, float until) { for (int i = 0; i < 2; i++) { pc.Use(true); for (int k = 0; k < 160 && v.Volume < until; k++) { yield return .05f; } pc.Use(false); yield return .1f; } }
        foreach (float w in Get(wash)) yield return w; foreach (float w in Over(beaker)) yield return w; Shot("0_pissette"); report.AppendLine($"       bec de la pissette : {pc.SnapName} ecart {(wash.GetComponent<WashBottle>().Nozzle.position - beaker.Mouth.transform.position) * 1000f} mm"); foreach (float w in Water(beaker, 40f)) yield return w;
        Check(beaker.Volume >= 39f && beaker.Volume < 48f, $"Clic droit maintenu : {beaker.Volume:0} mL d'eau"); if (beaker.Volume < 30f) { lane = float.NaN; yield break; } foreach (float w in Back()) yield return w;
        foreach (float w in Get(rod)) yield return w; foreach (float w in Over(beaker)) yield return w; Vector3 m = beaker.Mouth.transform.position;
        for (int k = 0; k < 400 && beaker.Contents.TotalUndissolved > 0f; k++) { pc.LookAt(m + Quaternion.Euler(0f, k * 50f, 0f) * Vector3.forward * .03f); if (k == 40) Shot("0_agitateur"); yield return .03f; }
        yield return .3f; Check(beaker.Contents.TotalUndissolved <= 0f, "Souris en rond : tout est dissous"); foreach (float w in Back()) yield return w;

        foreach (float w in Get(funnel)) yield return w; foreach (float w in Face(flask.transform, null)) yield return w; yield return .8f; string aim = pc.SnapName; pc.Press(); foreach (float w in Settle()) yield return w; yield return .5f;
        Check(flask.FunnelOn, "Entonnoir mis sur la fiole (" + aim + ")"); Shot("0_entonnoir");
        IEnumerable<float> Empty() { foreach (float w in Get(beaker.transform)) yield return w; foreach (float w in Over(flask.Vessel)) yield return w; pc.Wheel(-22f, false); for (int k = 0; k < 120 && beaker.Volume > .3f; k++) yield return .05f; Shot("0_verser"); pc.Wheel(22f, false); yield return 1.6f; foreach (float w in Back()) yield return w; }
        foreach (float w in Empty()) yield return w; Check(At("rincer"), $"Verse dans l'entonnoir : {flask.Vessel.Volume:0.0} mL, flaques {SpillPuddle.All.Count}");
        foreach (float w in Get(wash)) yield return w; foreach (float w in Over(beaker)) yield return w; foreach (float w in Water(beaker, 12f)) yield return w; foreach (float w in Back()) yield return w;
        foreach (float w in Empty()) yield return w; Check(At("trait"), $"Becher rince : {flask.Vessel.Volume:0.0} mL");

        Vector3 aside = flask.transform.position + room.right * .22f;
        foreach (float w in Get(funnel)) yield return w; foreach (float w in Put(aside)) yield return w; Check(!flask.FunnelOn, "Entonnoir retire et pose a cote");
        foreach (float w in Get(wash)) yield return w; foreach (float w in Over(flask.Vessel)) yield return w; foreach (float w in Water(flask.Vessel, 94f)) yield return w;
        pc.SetEyes(flask.Mark.y - room.position.y + .01f); pc.LookAt(flask.Mark); yield return .3f; pc.TestLean = true; yield return .8f;
        for (int k = 0; k < 60 && flask.Vessel.Volume < 99.7f; k++) { pc.Use(true); yield return .2f; pc.Use(false); yield return .1f; if (k == 3) Shot("0_trait"); }
        yield return 1.5f; Check(flask.AtMark, $"Au trait, yeux baisses : {flask.Vessel.Volume:0.0} mL ({pc.SnapName}, {(flask.Mark - pc.Eyes.position).magnitude:0.00} m)"); pc.TestLean = false; pc.SetEyes(1.6f); yield return .6f; foreach (float w in Back()) yield return w;
        foreach (float w in Get(stopper)) yield return w; foreach (float w in Face(flask.transform, null)) yield return w; yield return .8f; pc.Press(); foreach (float w in Settle()) yield return w; yield return .5f; Check(flask.Stoppered, "Fiole bouchee");
        foreach (float w in Get(flask.transform)) yield return w; pc.LookAt(pc.Eyes.position + pc.Eyes.parent.forward); pc.Shake(true); yield return 1.3f; Shot("0_retourner"); for (int k = 0; k < 90 && flask.Inversions < 3; k++) yield return .1f; pc.Shake(false); yield return 1.5f;
        Check(flask.Inversions >= 3, $"R : fiole retournee {flask.Inversions} fois"); foreach (float w in Back()) yield return w;
        foreach (float w in Get(stopper)) yield return w; foreach (float w in Put(aside)) yield return w; Check(!flask.Stoppered, "Fiole debouchee");
        foreach (float w in Get(flask.transform)) yield return w; foreach (float w in Over(bottle)) yield return w;
        for (int k = 0; k < 24 && bottle.Volume < 14f; k++) { pc.Wheel(-1f, false); yield return .25f; } Shot("0_flacon"); pc.Wheel(24f, false); yield return 1.6f; foreach (float w in Back()) yield return w; yield return .5f;
        Check(st.Completed, $"Poste 0 fait au clavier et a la souris en {EditorApplication.timeSinceStartup - t0:0} s : flacon {bottle.Volume:0} mL, {st.Concentration:0.0000} mol/L ({st.ErrorPercent:+0.0;-0.0} %), etape {st.CurrentStep + 1}");
        lane = float.NaN; File.WriteAllText("Logs/PcModePartiel.txt", report.ToString());
    }

    private static string Trace(Vector3 goal, Vector3 part)
    {
        string t = $"{pc.SnapName}, ecart {(part - goal) * 1000f} mm, regard devie de {Vector3.Angle(pc.Eyes.forward, goal - pc.Eyes.position):0.0} deg, distance {(goal - pc.Eyes.position).magnitude:0.00}, devant :";
        RaycastHit[] hs = Physics.RaycastAll(pc.Eyes.position, pc.Eyes.forward, 3f, ~0, QueryTriggerInteraction.Ignore); System.Array.Sort(hs, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit h in hs) t += $" {h.collider.name}@{h.distance:0.00}";
        return t;
    }

    private static ManipStation Station(string n) { foreach (ManipStation s in ManipStation.All) if (s.Title.StartsWith(n)) return s; return null; }
    private static float lane = float.NaN;   // poste 0 : on se tient de l'autre cote de la paillasse
    private static float Lane(float z) => !float.IsNaN(lane) ? lane : z < -1f ? -4.15f : z < 6.5f ? 3.6f : z < 11f ? 7.75f : 11.95f;
    private static Vector3 Middle(Transform t)
    {
        Bounds b = default; bool any = false;
        foreach (Collider c in t.GetComponentsInChildren<Collider>()) if (!c.isTrigger && c.gameObject.layer != VRInteractableBridge.ProxyLayer) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
        return any ? b.center : t.position;
    }

    /// <summary>Se placer devant l'objet et le regarder ; si autre chose est vise, un pas de cote comme un vrai joueur.</summary>
    private static IEnumerable<float> Face(Transform t, Component wanted)
    {
        Vector3 at = Middle(t), l = room.InverseTransformPoint(at);
        if (!float.IsNaN(lane)) l.x = Mathf.Lerp(l.x, room.InverseTransformPoint(Station("0").Area.position).x, .3f);
        foreach (float side in new[] { 0f, .35f, -.35f, .7f, -.7f })
        {
            pc.MoveTo(room.TransformPoint(new Vector3(Mathf.Clamp(l.x + side, -10f, 10f), 0f, Lane(l.z))), Quaternion.identity);
            Vector3 d = at - pc.Eyes.position; d.y = 0f;
            if (d.magnitude > 1.1f) pc.MoveTo(pc.Eyes.position + d.normalized * (d.magnitude - 1.1f), Quaternion.identity);   // s'approcher de la paillasse
            foreach (float up in new[] { 0f, .03f, -.03f })
            {
                pc.LookAt(at + Vector3.up * up); yield return .12f;
                if (wanted == null || pc.Aimed == wanted) yield break;
            }
        }
        report.AppendLine($"       vise mal : {t.name} a {(at - pc.Eyes.position).magnitude:0.00} m -> {pc.AimName}");
    }

    private static IEnumerable<float> Settle() { for (int i = 0; i < 40; i++) { yield return .1f; if (!pc.Acting) yield break; } }
    private static IEnumerable<float> Drop(ManipStation st)
    {
        if (pc.Held == null) yield break;
        Equipment e = pc.Held.GetComponent<Equipment>(); EquipmentSlot slot = null;
        if (e != null) foreach (EquipmentSlot s in Object.FindObjectsByType<EquipmentSlot>(FindObjectsInactive.Exclude)) if (s.Id == e.Id && !s.Filled && (s.transform.position - st.Area.position).magnitude < 4f) slot = s;
        if (slot != null) foreach (float w in Face(slot.transform, null)) yield return w; else pc.LookAt(pc.Eyes.position + Vector3.up);
        yield return .5f; pc.Press(); foreach (float w in Settle()) yield return w;
    }

    private static IEnumerable<float> Play(ManipStation st)
    {
        string tag = st.Title.Substring(0, 1); double t0 = EditorApplication.timeSinceStartup; double watching = -1; bool poured = false; int last = -1, tries = 0, same = 0; Transform lastTarget = null; var useless = new HashSet<Transform>(); var shots = new HashSet<string>();
        while (!st.Completed && EditorApplication.timeSinceStartup - t0 < 240)
        {
            int step = st.CurrentStep; if (step != last) { last = step; tries = 0; useless.Clear(); }
            if (!st.NextTarget(out Transform target, out string text)) { yield return .4f; continue; }
            if (++tries > (tag == "1" ? 30 : 12) || (tries > 4 && lastTarget == target && ++same > 4)) { Shot(tag + "_bloque"); report.AppendLine($"       etape {step + 1} bloquee : {text} -> {target.name}, tenu {(pc.Held != null ? pc.Held.name : "rien")}, vise {pc.SnapName}"); break; }
            if (lastTarget != target) { lastTarget = target; same = 0; }
            Transform held0 = pc.Held != null ? pc.Held.transform : null;
            string low = text.ToLowerInvariant(); bool shake = low.Contains("agiter"), watch = low.Contains("attend") || low.Contains("observ") || low.Contains("regard") || low.Contains("menisque");
            if (watch && !low.Contains("menisque") && held0 == null) { tries--; same = 0; if (watching < 0) watching = EditorApplication.timeSinceStartup; if (EditorApplication.timeSinceStartup - watching > 90) { report.AppendLine("       rien ne se passe : " + text); break; } } else watching = -1;
            XRGrabInteractable grab = target.GetComponent<XRGrabInteractable>(); Transform held = pc.Held != null ? pc.Held.transform : null;
            Equipment eq = target.GetComponent<Equipment>();
            bool take = target.GetComponent<EpiItem>() != null || (eq != null && !eq.InSlot && held != target && grab != null) || (held == null && grab != null && !watch) || (held != null && grab != null && useless.Contains(target)) || (poured && held != target && grab != null && target.name.StartsWith("Flacon"));
            if (take)
            {
                if (held != null) { foreach (float w in Drop(st)) yield return w; }
                useless.Remove(target); poured = false;
                foreach (float w in Face(target, grab)) yield return w;
                pc.Press(); yield return .1f; foreach (float w in Settle()) yield return w;
                if (target.GetComponent<EpiItem>() == null && pc.Held != grab) report.AppendLine($"       pas pris : {target.name} (tenu : {(pc.Held != null ? pc.Held.name : "rien")})");
                continue;
            }
            if (target.GetComponent<EquipmentSlot>() is EquipmentSlot slot)
            {
                foreach (float w in Face(target, null)) yield return w; yield return .6f;
                if (shots.Add("slot")) { Shot(tag + "_emplacement"); yield return .2f; }
                pc.Press(); foreach (float w in Settle()) yield return w; yield return .3f;
                if (!slot.Filled) report.AppendLine($"       pas ancre : {slot.Label} ({pc.SnapName})");
                continue;
            }
            if (low.Contains("etiquette") && held == target)
            {
                pc.LookAt(pc.Eyes.position + pc.Eyes.parent.forward); pc.Inspect(true); yield return 2.2f; Shot(tag + "_etiquette"); yield return .3f; pc.Inspect(false); continue;
            }
            if (shake && held == target) { pc.Shake(true); yield return 2.5f; pc.Shake(false); foreach (float w in Drop(st)) yield return w; continue; }
            if (watch) { foreach (float w in Drop(st)) yield return w; if (low.Contains("menisque") && target.GetComponent<MeniscusReading>() is MeniscusReading mr) { foreach (float w in Face(target, null)) yield return w; pc.SetEyes(mr.Surface.y - room.position.y); pc.LookAt(mr.Surface); yield return .3f; pc.TestLean = true; yield return 2.8f; Shot(tag + "_menisque"); yield return .2f; pc.TestLean = false; pc.SetEyes(1.6f); yield return .6f; } else { pc.LookAt(Middle(target)); yield return 1.5f; } continue; }
            if (target.GetComponent<Interactable>() is Interactable it && grab == null)
            {
                foreach (float w in Drop(st)) yield return w; foreach (float w in Face(target, it)) yield return w;
                if (pc.Aimed != it) report.AppendLine($"       bouton pas vise : {target.name}"); pc.Press(); yield return .6f; continue;
            }
            Mouth mouth = target.GetComponentInChildren<Mouth>();
            HandTool tool = held != null ? held.GetComponent<HandTool>() : null; Vessel source = held != null ? held.GetComponent<Vessel>() : null;
            if (held == target) { foreach (float w in Drop(st)) yield return w; continue; }
            foreach (float w in Face(mouth != null ? mouth.transform : target, null)) yield return w; yield return .7f;
            if (tool != null)
            {
                if (tool is Match m && !m.Lit) { pc.Use(true); yield return .2f; pc.Use(false); }
                bool scoop = tool is Spatula s0 && s0.LoadedG <= 0f;
                if (tool is Spatula && !scoop) pc.Wheel(-6f, true);
                for (int i = 0; i < 25 && st.CurrentStep == step; i++) { yield return .1f; if (tool is Spatula s1 && s1.LoadedG > 0f == scoop) break; if (i == 6 && shots.Add(tool.name + target.name)) Shot($"{tag}_outil_{tool.name}_{target.name}"); }
                report.AppendLine($"       {tool.name} -> {target.name} : {pc.SnapName}" + (mouth != null ? $", pointe a {(tool.Tip.position - mouth.transform.position) * 1000f} mm, rayon {mouth.Radius * 1000f:0}, dans {Mouth.Find(tool.Tip.position, .01f, tool.gameObject)?.transform.parent.name}, bloque {held.GetComponent<XRGrabInteractable>().startingSingleGrabTransformers.Count}/{held.GetComponent<SolidGrabTransformer>()?.Blocked}" : ""));
                pc.LookAt(pc.Eyes.position + pc.Eyes.parent.forward); yield return .5f;
            }
            else if (source != null)
            {
                float before = source.Volume; int turned = 0; Vessel dest = target.GetComponent<Vessel>(); string aim = pc.SnapName;
                while (turned < 21 && st.CurrentStep == step) { pc.Wheel(-1f, false); turned++; yield return .12f; if (turned == 14 && shots.Add("verser")) Shot(tag + "_verser"); }
                for (int i = 0; i < 80 && st.CurrentStep == step && source.Volume > .05f; i++) yield return .1f;
                report.AppendLine($"       verse {source.name} -> {target.name} : {aim}, {before - source.Volume:0.0} mL, perdu {held.GetComponent<PourSpout>()?.SpilledMl:0.0} mL, dest {(dest != null ? dest.Volume : -1f):0.0} mL");
                poured = before - source.Volume > .02f; pc.Wheel(turned, false); yield return 1f;
            }
            else { foreach (float w in Drop(st)) yield return w; yield return .5f; }
            yield return .1f; if (st.CurrentStep == step && st.NextTarget(out Transform next, out _) && next == target) useless.Add(target);
        }
        foreach (float w in Drop(st)) yield return w;
        Shot(tag + "_fin"); yield return .3f;
        Check(st.Completed, $"{st.Title} jouee a la souris en {EditorApplication.timeSinceStartup - t0:0} s" + (st.Completed ? "" : $" : arret a l'etape {st.CurrentStep + 1}")); File.WriteAllText("Logs/PcModePartiel.txt", report.ToString());
    }
}
