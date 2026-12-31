using System.Collections;
using System.Collections.Generic;
using ChemLab.Confort;
using ChemLab.Manip;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Jouer sans casque, simplement : souris pour regarder, clic pour prendre et poser, molette pour pencher.
/// L'objet tenu va ou l'on regarde : au-dessus d'un recipient pour verser, pointe dans le pot pour un outil.
/// Ce sont les memes objets XR et les memes regles qu'avec les manettes : verser, peser, tremper restent des gestes.
/// Demarre au premier clic ; avec un casque ce composant n'existe pas.
/// </summary>
[DefaultExecutionOrder(-200)]   // la main bouge avant que XRI place l'objet tenu
public sealed class PcMode : MonoBehaviour
{
    private const float PickRange = 2.4f, HoldRange = 1.45f, SnapRange = 1.75f, SnapRadius = .075f, Hover = .04f;
    private enum Snap { None, Surface, Slot, Neck, Mouth, Flame, Gas }

    private XROrigin origin; private Transform cam, offset, right, left;
    private JoueurInteraction player; private GameObject simulator;
    private CharacterController body; private XRInteractionManager manager; private DemoHand hand;
    private float pitch, eye = 1.6f, offsetY, fall;
    private bool active, wasDemo, help = true;

    // objet tenu
    private XRGrabInteractable held; private SolidGrabTransformer solid; private bool acting;
    private Vector3 relPos; private Quaternion relRot;                  // objet vu de la main
    private Vector3 pos; private Quaternion rot;                        // pose demandee pour l'objet
    private Quaternion upright, resting;                                // orientation tenue / posee, sans le cap
    private Vector3 centre, homePos; private Quaternion homeRot; private float half;
    private float tilt, tiltGoal, lift, turning; private bool inspecting, shaking, using_;

    // visee
    private Snap snap; private Component snapOwner; private Vector3 snapPoint; private float snapRadius;
    private Component aimed; private string aimName;
    private float nextScan;
    private Mouth[] mouths = new Mouth[0]; private EquipmentSlot[] slots = new EquipmentSlot[0]; private BunsenBurner[] burners = new BunsenBurner[0]; private HofmannCell[] cells = new HofmannCell[0]; private VolumetricFlask[] flasks = new VolumetricFlask[0];
    private readonly RaycastHit[] hits = new RaycastHit[32];

    /// <summary>Vrai quand on joue au clavier et a la souris.</summary>
    public static bool On { get; private set; }
    public bool Active => active;
    public bool Acting => acting;
    public XRGrabInteractable Held => held;
    public Transform Eyes => cam;
    public Component Aimed => aimed;
    public string AimName => aimName;
    public string SnapName => snap + (snapOwner != null ? " " + (snapOwner is Mouth ? snapOwner.transform.parent.name : snapOwner.name) : "");

    public void Configure(XROrigin rig, JoueurInteraction desktopPlayer, GameObject xrSimulator)
    { origin = rig; player = desktopPlayer; simulator = xrSimulator; cam = rig.Camera.transform; offset = rig.CameraFloorOffsetObject.transform; }

    // ------------------------------------------------------------------ mise en route
    public void Activate()
    {
        if (active) return;
        active = On = true;
        if (simulator != null) Destroy(simulator);
        foreach (var m in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true)) m.enabled = false;
        foreach (var p in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true)) p.enabled = false;
        foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true))
        {
            d.enabled = false;
            string n = d.name.ToLowerInvariant();
            if (d.transform == cam) continue;
            if (n.Contains("right")) right = d.transform; else if (n.Contains("left")) left = d.transform;
        }
        foreach (Transform h in new[] { left, right })
        {
            if (h == null) continue;
            for (Transform t = h; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            foreach (XRBaseInteractor i in h.GetComponentsInChildren<XRBaseInteractor>(true)) if (!(i is DemoHand)) i.enabled = false;   // rayons et doigts : la souris vise a leur place
        }
        manager = FindAnyObjectByType<XRInteractionManager>();
        GameObject go = new GameObject("Main souris");
        go.transform.SetParent(right, false);
        hand = go.AddComponent<DemoHand>();
        body = origin.GetComponentInChildren<CharacterController>();
        if (body != null) { body.radius = .2f; body.height = 1.7f; body.center = new Vector3(0f, .87f, 0f); }
        offsetY = offset.localPosition.y;
        Sync();
        Lock(true);
        Debug.Log("[PC] Mode clavier/souris actif.");
    }

    private void OnDestroy() { On = false; VRInput.PcPrimary = VRInput.PcSecondary = VRInput.PcBack = false; }

    private void Start() { if (!Application.isEditor && !Application.isBatchMode) Activate(); }   // dans l'editeur : au premier clic (les tests automatiques pilotent eux-memes le rig)

    private static void Lock(bool on) { Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None; Cursor.visible = !on; }

    /// <summary>Remet le rig sous la camera (au depart, et apres une demo qui deplace la camera seule).</summary>
    private void Sync()
    {
        Vector3 at = cam.position, f = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (f.sqrMagnitude < 1e-3f) f = origin.transform.forward;
        pitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(cam.forward.y, -1f, 1f)) * Mathf.Rad2Deg, -80f, 80f);
        MoveTo(at, Quaternion.LookRotation(f));
    }

    /// <summary>Place le joueur (pieds au sol sous "at").</summary>
    public void MoveTo(Vector3 at, Quaternion facing)
    {
        if (body != null) body.enabled = false;
        origin.transform.SetPositionAndRotation(new Vector3(at.x, origin.transform.position.y, at.z), Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
        if (body != null) body.enabled = true;
        lean = 0f; leaning = false; ApplyEyes(); RestHands(1f);
    }

    // F sans etiquette a lire : se pencher vers ce qu'on regarde (menisque, trait de jauge), comme on avance la tete en vrai
    private void ApplyEyes() { cam.localPosition = new Vector3(0f, eye - offsetY, 0f) + leanTo * Mathf.SmoothStep(0f, 1f, lean); cam.localRotation = Quaternion.Euler(pitch, 0f, 0f); }

    // ------------------------------------------------------------------ clavier et souris
    private void Update()
    {
        Keyboard k = Keyboard.current; Mouse m = Mouse.current;
        if (!active)
        {
            if (Application.isBatchMode || DemoPlayer.Running || k == null || m == null) return;
            if (m.leftButton.wasPressedThisFrame || k.wKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame) Activate();
            else if (k.f1Key.wasPressedThisFrame) { Activate(); ToggleDemo(); }
            return;
        }
        if (Time.timeScale == 0f) return;   // pause (Echap)
        if (k != null && k.f1Key.wasPressedThisFrame) ToggleDemo();
        if (DemoPlayer.Running) { wasDemo = true; return; }
        if (wasDemo) { wasDemo = false; Sync(); }

        bool command = player != null && player.EnCommande;   // une machine de la station lit elle-meme ZQSD et la souris
        if (k != null && m != null)
        {
            if (m.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) { Lock(true); return; }
            if (Cursor.lockState == CursorLockMode.Locked) { Vector2 d = m.delta.ReadValue() * .07f; Look(d.x, -d.y); }
            if (!command)
            {
                // touches physiques : ZQSD sur un clavier AZERTY
                Vector2 go = new Vector2((k.dKey.isPressed ? 1f : 0f) - (k.aKey.isPressed ? 1f : 0f), (k.wKey.isPressed ? 1f : 0f) - (k.sKey.isPressed ? 1f : 0f));
                Walk(go, k.leftShiftKey.isPressed);
                eye = Mathf.Clamp(eye + ((k.vKey.isPressed ? 1f : 0f) - (k.cKey.isPressed ? 1f : 0f)) * Time.deltaTime * .7f, .7f, 1.9f);
                float w = m.scroll.ReadValue().y; if (Mathf.Abs(w) >= 60f) w /= 120f;
                if (w != 0f) Wheel(w, k.leftShiftKey.isPressed);
                if (m.leftButton.wasPressedThisFrame) Press();
                if (m.rightButton.wasPressedThisFrame) Use(true);
                if (m.rightButton.wasReleasedThisFrame) Use(false);
                bool near = k.fKey.isPressed || m.middleButton.isPressed; inspecting = near && held != null && held.GetComponent<ProductLabel>() != null; Lean((near && !inspecting) || testLean);
                shaking = held != null && k.rKey.isPressed;
            }
            VRInput.PcPrimary = k.spaceKey.isPressed && !k.leftShiftKey.isPressed; VRInput.PcSecondary = k.spaceKey.isPressed && k.leftShiftKey.isPressed;
            VRInput.PcBack = !command && k.spaceKey.wasPressedThisFrame;
            if (k.tabKey.wasPressedThisFrame) help = !help;
        }
        Step();
    }

    // l'objet rejoint la main en douceur apres la prise : on remesure sa place dans la main tant que rien ne le retient
    // (pas pendant un geste automatique : une coroutine bouge la main apres XRI, l'objet a alors une image de retard)
    private void LateUpdate()
    {
        if (held == null || acting || solid != null && solid.Blocked || !hand.IsSelecting((IXRSelectInteractable)held)) return;
        Quaternion inv = Quaternion.Inverse(right.rotation);
        relRot = inv * held.transform.rotation; relPos = inv * (held.transform.position - right.position);
    }

    /// <summary>Une image : visee puis placement de la main (les tests l'appellent via Update).</summary>
    private void Step()
    {
        lean = Mathf.MoveTowards(lean, leaning ? 1f : 0f, Time.deltaTime * 2.5f);
        ApplyEyes();
        if (Time.time >= nextScan) { nextScan = Time.time + .5f; Scan(); }
        if (held != null && !acting && (!held.gameObject.activeInHierarchy || !hand.IsSelecting((IXRSelectInteractable)held))) Forget();   // EPI enfile, fil plonge...
        Aim();
        if (held == null) { if (!acting) RestHands(12f * Time.deltaTime); else RestLeft(12f * Time.deltaTime); return; }
        RestLeft(12f * Time.deltaTime);
        if (!acting) Follow();
    }

    public void Look(float yaw, float down) { origin.transform.Rotate(0f, yaw, 0f); pitch = Mathf.Clamp(pitch + down, -80f, 85f); }
    public void LookAt(Vector3 world)
    {
        Vector3 d = world - cam.position;
        origin.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 0f);
        pitch = Mathf.Clamp(-Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, -80f, 85f);
        ApplyEyes();
    }
    public void SetEyes(float height) { eye = Mathf.Clamp(height, .7f, 1.9f); ApplyEyes(); }
    private void Lean(bool on)
    {
        if (on == leaning) return;
        leaning = on;
        if (!on) return;
        float d = 1.2f;
        foreach (RaycastHit h in Physics.RaycastAll(cam.position, cam.forward, 2f, ~0, QueryTriggerInteraction.Ignore))
            if (!h.collider.transform.IsChildOf(origin.transform) && (held == null || !h.collider.transform.IsChildOf(held.transform)) && (player == null || !h.collider.transform.IsChildOf(player.transform))) d = Mathf.Min(d, h.distance);
        if (snap == Snap.Mouth) d = Vector3.Distance(cam.position, snapPoint);
        leanTo = cam.parent.InverseTransformVector(cam.forward * Mathf.Clamp(d - .38f, 0f, .9f));
    }
    private bool leaning; private float lean; private Vector3 leanTo;

    public bool TestLean { set => testLean = value; }
    private bool testLean;
    public void Inspect(bool on) { testInspect = on; }
    public void Shake(bool on) { testShake = on; }
    private bool testInspect, testShake;

    private void Walk(Vector2 go, bool run)
    {
        if (body == null || !body.enabled) return;
        Vector3 v = origin.transform.right * go.x + origin.transform.forward * go.y;
        fall = body.isGrounded ? -.5f : fall - 9.81f * Time.deltaTime;
        if (go == Vector2.zero && body.isGrounded) return;   // immobile : ne pas quitter la chaise
        body.Move((Vector3.ClampMagnitude(v, 1f) * (run ? 3.4f : 1.9f) + Vector3.up * fall) * Time.deltaTime);
    }

    public void Wheel(float steps, bool vertical)
    {
        if (held == null) { if (aimed is WristKnob knob) knob.SetValue(knob.Value + steps / Mathf.Max(1, knob.Notches)); return; }
        bool pours = held.GetComponent<PourSpout>() != null && held.GetComponent<WashBottle>() == null;
        if (pours && !vertical) tiltGoal = Mathf.Clamp(tiltGoal - steps * 6f, 0f, 180f);   // molette vers soi : pencher
        else lift = Mathf.Clamp(lift + steps * .015f, -.12f, .2f);
    }

    /// <summary>Clic gauche : prendre, poser ou actionner ce qu'on vise.</summary>
    public void Press()
    {
        if (acting) return;
        if (held != null) { StartCoroutine(PutDown()); return; }
        if (aimed is XRGrabInteractable g) StartCoroutine(Take(g));
        else if (aimed is RollingChair chair) chair.Sit();
        else if (aimed is Interactable it && it.Disponible) { it.Interagir(player); VRHud.SetHover(null); }
    }

    /// <summary>Clic droit : gachette de l'objet tenu.</summary>
    public void Use(bool on)
    {
        if (held == null) { using_ = false; return; }
        if (on == using_) return;
        using_ = on;
        IXRActivateInteractable a = held;
        if (on) a.OnActivated(new ActivateEventArgs { interactableObject = held }); else a.OnDeactivated(new DeactivateEventArgs { interactableObject = held });
    }

    private void ToggleDemo()
    {
        if (DemoPlayer.Running) { DemoPlayer.Stop(); VRHud.Confirm("Demo arretee : a toi !"); return; }
        ManipStation best = null; float near = 7f;
        foreach (ManipStation s in ManipStation.All) { float d = Flat(s.Area.position - cam.position).magnitude; if (d < near) { near = d; best = s; } }
        if (best == null) { VRHud.Confirm("Demo : approche-toi d'un poste de chimie"); return; }
        if (best is SolutionStation) { VRHud.Confirm("Pas de demo pour ce poste : choisis un poste de 1 a 8"); return; }
        if (acting) return;
        if (held != null) Forget();
        StartCoroutine(Demo(best));
    }

    private IEnumerator Demo(ManipStation s)
    {
        acting = true;
        if (s.Completed) { s.ResetStation(); yield return new WaitForSeconds(1f); }   // deja reussie : on repart de zero
        acting = false;
        DemoPlayer.Run(s.Title.Split(' ')[0]);
    }

    // ------------------------------------------------------------------ viser
    private void Scan()
    {
        mouths = FindObjectsByType<Mouth>(FindObjectsInactive.Exclude); slots = FindObjectsByType<EquipmentSlot>(FindObjectsInactive.Exclude); burners = FindObjectsByType<BunsenBurner>(FindObjectsInactive.Exclude);
        cells = FindObjectsByType<HofmannCell>(FindObjectsInactive.Exclude); flasks = FindObjectsByType<VolumetricFlask>(FindObjectsInactive.Exclude);
    }

    private void Aim()
    {
        Ray ray = new Ray(cam.position, cam.forward);
        int n = Physics.RaycastNonAlloc(ray, hits, 6f, ~0, QueryTriggerInteraction.Collide);
        System.Array.Sort(hits, 0, n, ByDistance.I);
        if (held == null) { AimFree(ray, n); return; }
        aimed = null; aimName = null;

        // premiere surface pleine
        RaycastHit surface = default; bool hit = false;
        for (int i = 0; i < n && !hit; i++)
        {
            Collider c = hits[i].collider;
            if (c.isTrigger || c.gameObject.layer == VRInteractableBridge.ProxyLayer || c.transform.IsChildOf(held.transform) || c.transform.IsChildOf(origin.transform) || (player != null && c.transform.IsChildOf(player.transform))) continue;
            Equipment screen = c.GetComponentInParent<Equipment>();
            if (screen != null && screen.GetComponentInChildren<Mouth>() == null) continue;   // ecran de protection, petit materiel : on vise a travers
            surface = hits[i]; hit = true;
        }
        Snap was = snap; Component owner = snapOwner;
        snap = Snap.None; snapOwner = null;
        float best = float.MaxValue, reach = hit ? surface.distance + .25f : SnapRange;
        Transform touched = hit ? surface.collider.transform : null;

        void Offer(Snap kind, Component who, Vector3 p, float open, Transform bodyOf, float tolerance)
        {
            Vector3 d = p - ray.origin; float along = Vector3.Dot(d, ray.direction);
            if (along < .15f || d.magnitude > SnapRange) return;
            float off = (d - ray.direction * along).magnitude;
            bool on = bodyOf != null && touched != null && touched.IsChildOf(bodyOf);
            if (on) off *= .3f; else if (off > tolerance || along > reach) return;
            if (kind == was && who == owner) off *= .6f;   // pas de saut entre deux cibles voisines
            if (off < best) { best = off; snap = kind; snapOwner = who; snapPoint = p; snapRadius = open; }
        }

        Equipment e = held.GetComponent<Equipment>(); HandTool tool = held.GetComponent<HandTool>();
        if (e != null) foreach (EquipmentSlot s in slots) if (s != null && !s.Filled && s.Id == e.Id) Offer(Snap.Slot, s, s.transform.position, 0f, null, .14f);
        if (held.GetComponent<FlaskClosure>() != null) { foreach (VolumetricFlask f in flasks) if (f != null && !f.Neck.hasSelection) Offer(Snap.Neck, f, f.Neck.transform.position, 0f, f.transform, SnapRadius); }
        else if (tool is Match) { foreach (HofmannCell c in cells) if (c != null) Offer(Snap.Gas, c, c.TopH2.position, 0f, c.transform, .12f); }
        else if (tool != null || held.GetComponent<PourSpout>() != null || held.GetComponent<WashBottle>() != null)
        {
            foreach (Mouth m in mouths)
            {
                if (m == null || !m.isActiveAndEnabled || m.transform.IsChildOf(held.transform) || (tool == null && m.Vessel == null)) continue;
                Offer(Snap.Mouth, m, m.transform.position, m.Radius, m.Vessel != null ? m.Vessel.transform : m.Source != null ? m.Source.transform : m.transform, SnapRadius);
            }
            if (tool is FlameLoop) foreach (BunsenBurner b in burners) if (b != null) Offer(Snap.Flame, b, b.FlamePoint.position + Vector3.up * .07f, 0f, b.transform, .12f);
        }
        if (snap != was || snapOwner != owner) lift = 0f;
        if (snap != Snap.None) { aimName = Name(snapOwner); return; }
        if (hit && surface.distance < HoldRange && surface.normal.y > .6f) { snap = Snap.Surface; snapPoint = surface.point; }
        else { snapPoint = ray.GetPoint(hit ? Mathf.Clamp(surface.distance - .15f, .3f, .55f) : .55f) - cam.up * .06f; }
    }

    private void AimFree(Ray ray, int n)
    {
        Component found = null, ghost = null;
        for (int i = 0; i < n; i++)
        {
            Collider c = hits[i].collider;
            if (hits[i].distance > PickRange + .8f || c.transform.IsChildOf(origin.transform) || (player != null && c.transform.IsChildOf(player.transform))) continue;
            Component t = Target(c, hits[i].distance);
            if (t is Interactable && c.gameObject.layer == VRInteractableBridge.ProxyLayer) { if (ghost == null) ghost = t; continue; }   // boite invisible : un vrai objet dedans passe d'abord
            if (t != null) { found = t; break; }
            if (!c.isTrigger) break;
        }
        // petits objets (spatule, bouchon) : un peu de tolerance autour du viseur
        if (!(found is XRGrabInteractable) && Physics.SphereCast(ray, .025f, out RaycastHit wide, PickRange, ~0, QueryTriggerInteraction.Ignore) && Target(wide.collider, wide.distance) is XRGrabInteractable small) found = small;
        if (found == null) found = ghost;
        Interactable before = aimed as Interactable;
        aimed = found; aimName = found != null ? Name(found) : null;
        if (before != aimed) { if (before != null) VRHud.ClearHover(before); if (aimed is Interactable now) VRHud.SetHover(now); }
    }

    private Component Target(Collider c, float distance)
    {
        if (manager != null && manager.TryGetInteractableForCollider(c, out IXRInteractable x))
        {
            if (x is UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation.BaseTeleportationInteractable) return null;
            if (x is XRGrabInteractable g) return distance <= PickRange && g.isActiveAndEnabled ? g : null;
            if (x is RollingChair || x is WristKnob) return (Component)x;
        }
        Interactable it = c.isTrigger ? null : c.GetComponentInParent<Interactable>();
        return it != null && it.Disponible ? it : null;
    }

    private static string Name(Component c)
    {
        if (c == null) return null;
        if (c is VolumetricFlask || c is EquipmentSlot || c is BunsenBurner || c is HofmannCell) return c is EquipmentSlot s ? "Emplacement : " + s.Label : c is BunsenBurner ? "Flamme" : c is HofmannCell ? "Tube H2" : c.name;
        Equipment e = c.GetComponentInParent<Equipment>();
        if (e != null) return e.DisplayName;
        if (c is Mouth m) return m.Vessel != null ? m.Vessel.name : m.Source != null ? m.Source.Label : m.name;
        return c is RollingChair ? "Chaise" : c is WristKnob ? "Molette murale" : c is Interactable i ? i.Invite.Replace("E : ", "") : c.name;
    }

    // ------------------------------------------------------------------ tenir
    private Quaternion Heading => Quaternion.Euler(0f, origin.transform.eulerAngles.y, 0f);

    /// <summary>Orientation voulue, et le point de l'objet (repere objet) a amener sur un point du monde.</summary>
    private void Desired(out Quaternion r, out Vector3 local, out Vector3 world)
    {
        r = Heading * (snap != Snap.Neck && held.GetComponent<FlaskClosure>() != null ? resting : upright); local = centre; world = snapPoint;
        Vector3 ahead = Flat(cam.forward), side = cam.right;
        if (inspecting || testInspect)
        {
            // de pres : etiquette face aux yeux
            if (held.TryGetComponent(out ProductLabel label)) { local = Local(label.Anchor.position); Vector3 front = r * (Quaternion.Inverse(held.transform.rotation) * label.Front); r = Quaternion.FromToRotation(Flat(front), ahead) * r; }
            world = cam.position + cam.forward * .28f;
            return;
        }
        if (held.TryGetComponent(out UvLamp lamp)) { r = cam.rotation * Quaternion.Inverse(Quaternion.Inverse(held.transform.rotation) * lamp.Lens.rotation); world = cam.position + cam.forward * .45f + side * .12f - cam.up * .16f; return; }

        HandTool tool = held.GetComponent<HandTool>(); PourSpout spout = held.GetComponent<PourSpout>(); WashBottle wash = held.GetComponent<WashBottle>();
        switch (snap)
        {
            case Snap.Surface: world = snapPoint + Vector3.up * (half + (held.GetComponent<Sponge>() != null ? .002f : Hover) + lift); break;
            case Snap.Slot: world = snapPoint + Vector3.up * (half + .06f); return;
            case Snap.Neck: local = Vector3.zero; world = snapPoint + Vector3.up * .06f; return;
            case Snap.Gas: case Snap.Flame: r = TipDown(tool, r, ahead); local = Local(tool.Tip.position); world = snapPoint + Vector3.up * lift; return;
            case Snap.Mouth when tool != null:
                Mouth m = (Mouth)snapOwner;
                r = TipDown(tool, r, ahead); local = Local(tool.Tip.position);
                float depth = tool is StirringRod ? -.045f : tool is Spatula && m.Vessel != null ? .07f : -.012f;   // spatule au-dessus du becher : clic droit = petite pincee, molette vers soi = tout verser
                world = snapPoint + Vector3.up * (depth + lift) + Wander(depth + lift < .03f ? Mathf.Max(0f, snapRadius - .012f) * .7f : 0f);
                return;
            case Snap.Mouth when wash != null: local = Local(wash.Nozzle.position); world = snapPoint + Vector3.up * (.04f + lift); return;
            case Snap.Mouth when spout != null:
                Vessel v = held.GetComponent<Vessel>(); bool drops = v.CapacityMl <= 30f;
                if (v.Mouth != null) local = Local(v.Mouth.transform.position);
                world = snapPoint + Vector3.up * ((drops ? .07f : .16f) + lift) - side * spout.LipRadius;   // la levre basse au-dessus de l'ouverture visee
                break;
        }
        if (tilt > .1f) r = Quaternion.AngleAxis(-tilt, Vector3.Cross(side, Vector3.up).normalized) * r;
    }

    // les petits mouvements de souris deplacent la pointe dans le recipient : c'est ainsi qu'on remue
    private Vector3 Wander(float limit)
    {
        if (limit <= 0f || Mathf.Abs(cam.forward.y) < .05f) return Vector3.zero;
        Vector3 on = cam.position + cam.forward * ((snapPoint.y - cam.position.y) / cam.forward.y) - snapPoint; on.y = 0f;
        return Vector3.ClampMagnitude(on, limit);
    }

    private Quaternion TipDown(HandTool tool, Quaternion r, Vector3 ahead)
    {
        Vector3 axis = r * Local(tool.Tip.position).normalized;
        return Quaternion.FromToRotation(axis, (Vector3.down + ahead * (tool is Spatula ? .8f : .35f)).normalized) * r;
    }

    private Vector3 Local(Vector3 world) => Quaternion.Inverse(held.transform.rotation) * (world - held.transform.position);

    private void Follow()
    {
        float dt = Time.deltaTime;
        // R : agiter ; une fiole bouchee se retourne lentement, comme on le fait pour homogeneiser
        bool shake = shaking || testShake, turn = shake && held.TryGetComponent(out VolumetricFlask flask) && flask.Stoppered;
        turning = turn ? turning + dt : 0f;
        tilt = turn ? 85f - 85f * Mathf.Cos(turning * 2.6f) : Mathf.MoveTowards(tilt, tiltGoal, dt * 90f);
        Desired(out Quaternion r, out Vector3 local, out Vector3 world);
        float ease = 1f - Mathf.Exp(-13f * dt);
        rot = Quaternion.Slerp(rot, r, ease);
        pos = Vector3.Lerp(pos, world - rot * local, ease);
        Place(shake && !turn ? cam.right * Mathf.Sin(Time.time * 26f) * .06f : Vector3.zero);
    }

    private void Place(Vector3 extra)
    {
        Quaternion h = rot * Quaternion.Inverse(relRot);
        right.SetPositionAndRotation(pos + extra - h * relPos, h);
    }

    private void RestHands(float ease)
    {
        RestLeft(ease);
        if (right == null) return;
        right.position = Vector3.Lerp(right.position, Rest(1f), ease);
        right.rotation = Quaternion.Slerp(right.rotation, Quaternion.LookRotation(cam.forward, Vector3.up), ease);
    }
    private void RestLeft(float ease)
    {
        if (left == null) return;
        left.position = Vector3.Lerp(left.position, Rest(-1f), ease);
        left.rotation = Quaternion.Slerp(left.rotation, Quaternion.LookRotation(Flat(cam.forward), Vector3.up), ease);
    }
    private Vector3 Rest(float s) => cam.position + cam.right * .27f * s - Vector3.up * .5f + Flat(cam.forward) * Mathf.Lerp(.3f, .12f, pitch / 45f);   // regard vers la paillasse : les mains libres degagent la vue
    private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

    // ------------------------------------------------------------------ prendre et poser
    private IEnumerator Take(XRGrabInteractable g)
    {
        acting = true;
        VRHud.SetHover(null);
        Bounds b = Shape(g);
        // la main prend l'objet par la droite : il reste visible, etiquette comprise
        yield return Glide(b.center + cam.right * Mathf.Min(.05f, Mathf.Max(0f, Mathf.Min(b.extents.x, b.extents.z) - .005f)), .22f);
        if (g == null || !g.gameObject.activeInHierarchy) { acting = false; yield break; }
        homePos = g.transform.position; homeRot = g.transform.rotation;
        IXRSelectInteractable s = g;
        if (s.isSelected) manager.CancelInteractableSelection(s);
        hand.Target = g; hand.Hold = true;
        manager.SelectEnter((IXRSelectInteractor)hand, s);
        yield return null; yield return null;
        if (!hand.IsSelecting(s)) { hand.Hold = false; hand.Target = null; acting = false; yield break; }

        Brush(g); g.throwOnDetach = false;   // on pose, on ne lance pas
        held = g; solid = g.GetComponent<SolidGrabTransformer>(); tilt = tiltGoal = lift = 0f; using_ = false; snap = Snap.None; snapOwner = null;
        Transform o = g.transform;
        relRot = Quaternion.Inverse(right.rotation) * o.rotation; relPos = Quaternion.Inverse(right.rotation) * (o.position - right.position);
        pos = o.position; rot = o.rotation;
        centre = Quaternion.Inverse(homeRot) * (b.center - homePos); half = b.extents.y;
        Quaternion cap = Quaternion.Inverse(Heading);
        resting = cap * homeRot;
        bool closure = g.GetComponent<FlaskClosure>() != null;
        upright = g.GetComponent<Vessel>() != null || closure ? cap * Quaternion.FromToRotation(homeRot * Vector3.up, Vector3.up) * homeRot : resting;
        if (closure) resting = cap * Quaternion.FromToRotation(homeRot * Vector3.up, Vector3.down) * homeRot;   // entonnoir et bouchon se posent a l'envers, meme repris sur la fiole

        if (g.TryGetComponent(out EpiItem epi))
        {
            // geste d'habillage : lunettes vers les yeux, blouse et gants vers le torse
            Vector3 from = pos;
            for (float t = 0f; t < 1.6f && g.gameObject.activeInHierarchy; t += Time.deltaTime)
            {
                Vector3 to = epi.Type == EpiItem.Kind.Lunettes ? cam.position + Flat(cam.forward) * .1f : cam.position - Vector3.up * .4f + Flat(cam.forward) * .14f;
                pos = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / .8f)); Place(Vector3.zero);
                yield return null;
            }
            Forget();
        }
        acting = false;
    }

    private IEnumerator Glide(Vector3 to, float seconds)
    {
        Vector3 from = right.position; Quaternion r0 = right.rotation, r1 = Quaternion.LookRotation(Flat(cam.forward));
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds) { float s = Mathf.SmoothStep(0f, 1f, t); right.SetPositionAndRotation(Vector3.Lerp(from, to, s), Quaternion.Slerp(r0, r1, s)); yield return null; }
        right.SetPositionAndRotation(to, r1);
    }

    private IEnumerator PutDown()
    {
        Use(false);
        Vector3 to; Quaternion r; bool home = false;
        bool stands = held.GetComponent<Vessel>() != null;
        Quaternion flat = Heading * (stands ? upright : resting);
        switch (snap)
        {
            case Snap.Slot: r = flat; to = snapPoint + Vector3.up * (half + .012f) - r * centre; break;
            case Snap.Neck: r = Heading * upright; to = snapPoint + Vector3.up * .02f; break;
            case Snap.Surface: r = flat; to = snapPoint + Vector3.up * (half + .004f) - r * centre; break;
            default:
                if ((homePos - cam.position).magnitude > 2.2f) { VRHud.Confirm("Regarde une table pour y poser l'objet"); yield break; }
                r = homeRot; to = homePos + Vector3.up * .003f; home = true; break;   // rien de pose-able sous le viseur : retour a sa place
        }
        acting = true; tiltGoal = tilt = 0f;
        if (home) yield return Carry(to + Vector3.up * .14f, r, .35f);
        yield return Carry(to, r, .28f);
        Forget();
        yield return new WaitForSeconds(.25f);
        acting = false;
    }

    private IEnumerator Carry(Vector3 to, Quaternion r, float seconds)
    {
        Vector3 p0 = pos; Quaternion r0 = rot;
        for (float t = 0f; t < 1f; t += Time.deltaTime / seconds) { float s = Mathf.SmoothStep(0f, 1f, t); pos = Vector3.Lerp(p0, to, s); rot = Quaternion.Slerp(r0, r, s); Place(Vector3.zero); yield return null; }
        pos = to; rot = r; Place(Vector3.zero); yield return null;
    }

    /// <summary>A la souris on ne contourne pas les objets : ce qu'on tient ne bouscule donc pas le reste du materiel (paillasse et murs l'arretent toujours).</summary>
    private void Brush(XRGrabInteractable g)
    {
        foreach (XRGrabInteractable other in FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Exclude))
        {
            if (other == g) continue;
            foreach (Collider a in g.colliders) foreach (Collider b in other.colliders)
            {
                if (a == null || b == null || a.isTrigger || b.isTrigger || Physics.GetIgnoreCollision(a, b)) continue;   // deja ignore (bouchon dans son col) : ne pas y toucher
                Physics.IgnoreCollision(a, b, true); brushed.Add((a, b));
            }
        }
    }
    private void Unbrush() { foreach ((Collider a, Collider b) in brushed) if (a != null && b != null) Physics.IgnoreCollision(a, b, false); brushed.Clear(); }
    private readonly List<(Collider, Collider)> brushed = new List<(Collider, Collider)>();

    private void Forget()
    {
        Unbrush();
        IXRSelectInteractable s = held;
        if (held != null) Use(false);
        hand.Hold = false; hand.Target = null; held = null; using_ = false; tilt = tiltGoal = lift = 0f; snap = Snap.None; snapOwner = null;
        if (s != null && hand.IsSelecting(s)) manager.SelectExit((IXRSelectInteractor)hand, s);
    }

    private static Bounds Shape(XRGrabInteractable g)
    {
        Bounds b = default; bool any = false;
        foreach (Collider c in g.colliders) if (c != null && c.enabled && !c.isTrigger) { if (!any) { b = c.bounds; any = true; } else b.Encapsulate(c.bounds); }
        return any ? b : new Bounds(g.transform.position, Vector3.one * .04f);
    }

    private sealed class ByDistance : IComparer<RaycastHit> { public static readonly ByDistance I = new ByDistance(); public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance); }

    // ------------------------------------------------------------------ affichage
    private GUIStyle small, big;
    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        float u = Screen.height / 1080f;
        if (small == null) { small = new GUIStyle(GUI.skin.label) { richText = true, wordWrap = false }; big = new GUIStyle(small) { alignment = TextAnchor.UpperCenter }; }
        small.fontSize = Mathf.RoundToInt(20f * u); big.fontSize = Mathf.RoundToInt(24f * u);
        if (!active) { if (!DemoPlayer.Running) Banner("<b>Clic : jouer au clavier et a la souris</b>      F1 : demo du poste le plus proche", Screen.height * .9f, u); return; }
        if (Time.timeScale == 0f) return;
        if (DemoPlayer.Running) { Banner("Demo automatique      F1 : arreter et prendre la main", Screen.height * .85f, u); return; }

        float d = 6f * u; GUI.color = aimed != null || snapOwner != null ? new Color(.4f, 1f, .7f) : new Color(1f, 1f, 1f, .8f);
        GUI.DrawTexture(new Rect(Screen.width * .5f - d * .5f, Screen.height * .5f - d * .5f, d, d), Texture2D.whiteTexture); GUI.color = Color.white;
        string line = Hint();
        if (line != null) Banner(line, Screen.height * .85f, u);
        if (!help) return;
        string text = "<b>Touches</b> (Tab : cacher)\nZQSD  marcher   (Maj : courir)\nSouris  regarder\nClic  prendre / poser / appuyer\nMolette  pencher, monter ou descendre\nClic droit  gachette\nF  regarder de pres\nR  agiter / retourner la fiole\nC / V  baisser / lever les yeux\nE  machines de la station\nEspace  se lever\nF1  demo du poste\nEchap  pause";
        Box(new Rect(18f * u, Screen.height - 372f * u, 385f * u, 352f * u)); GUI.Label(new Rect(32f * u, Screen.height - 363f * u, 380f * u, 345f * u), text, small);
    }

    private string Hint()
    {
        if (held == null) return aimed is XRGrabInteractable ? "Clic : prendre  <b>" + aimName + "</b>" : aimed is RollingChair ? "Clic : s'asseoir" : aimed is WristKnob ? "Molette : tourner le bouton" : null;
        string s = "Clic : " + (snap == Snap.Slot ? "poser ici" : snap == Snap.Neck ? "mettre sur la fiole" : snap == Snap.Surface ? "poser" : "remettre a sa place");
        HandTool tool = held.GetComponent<HandTool>();
        if (held.GetComponent<WashBottle>() != null) s += "      Clic droit maintenu : faire couler";
        else if (held.GetComponent<PourSpout>() != null) s += "      Molette vers toi : pencher" + (tiltGoal > 0f ? $" ({tiltGoal:0} deg)" : "");
        else if (tool is Spatula) s += "      Clic droit : petite pincee      Molette vers toi : plonger la spatule";
        else if (tool is Match) s += "      Clic droit : craquer l'allumette";
        else if (tool is Tweezers) s += "      Clic droit : lacher";
        else if (tool is StirringRod) s += "      Bouge la souris : remuer";
        else if (held.GetComponent<UvLamp>() != null) s += "      Clic droit : allumer";
        if (held.GetComponent<ProductLabel>() != null) s += "      F : lire l'etiquette";
        return (snapOwner != null ? "<b>" + aimName + "</b>      " : "") + s;
    }

    private void Banner(string text, float y, float u)
    {
        GUIContent c = new GUIContent(text); Vector2 size = big.CalcSize(c);
        Rect r = new Rect((Screen.width - size.x) * .5f, y, size.x, size.y);
        Box(new Rect(r.x - 16f * u, r.y - 6f * u, r.width + 32f * u, r.height + 12f * u)); GUI.Label(r, c, big);
    }
    private static void Box(Rect r) { GUI.color = new Color(.02f, .06f, .09f, .72f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = Color.white; }
}
