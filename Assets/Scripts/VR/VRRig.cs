using System.Collections;
using System.Collections.Generic;
using ChemLab;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Turning;
using UnityEngine.XR.Management;

/// <summary>
/// Mode VR (XR Interaction Toolkit) : remplace la scientifique 3e personne par le rig XR.
/// - locomotion continue (stick gauche), rotation par crans et teleportation (stick droit) ;
/// - saisie des objets (XR Grab), ancrage sur les emplacements (XR Socket), postes utilisables au rayon ;
/// - sans casque branche : mode clavier/souris simple (PcMode) ; le XR Device Simulator reste la jusqu'au premier clic dans l'editeur.
/// La logique du laboratoire n'est pas dupliquee : le joueur bureau reste present (invisible) et suit la tete.
/// </summary>
[DefaultExecutionOrder(-1000)]
public sealed class VRRig : MonoBehaviour
{
    [SerializeField] private bool vrEnabled = true;
    [SerializeField] private XROrigin origin;
    [SerializeField] private GameObject desktopCamera;
    [SerializeField] private JoueurInteraction player;
    [SerializeField] private GameObject simulatorPrefab;
    [SerializeField] private bool simulatorWithoutHeadset = true;
    [SerializeField] private bool pcModeWithoutHeadset = true;   // decocher pour garder le XR Device Simulator
    [SerializeField] private float padDistanceFromSign = 1.55f;
    [SerializeField] private GameObject vignettePrefab;   // confort : vignette pendant la locomotion continue

    [SerializeField] private Mesh bodyMesh;                // corps visible du joueur (scientifique sans tete ni mains)

    private Transform head;
    private Rigidbody playerBody;
    private InteractionLayerMask teleportLayer;

    public bool VrEnabled { get => vrEnabled; set => vrEnabled = value; }
    public void Configure(XROrigin xrOrigin, GameObject desktopCam, JoueurInteraction desktopPlayer, GameObject simulator)
    { origin = xrOrigin; desktopCamera = desktopCam; player = desktopPlayer; simulatorPrefab = simulator; }
    public void ConfigureVignette(GameObject prefab) { vignettePrefab = prefab; }
    public void ConfigureBody(Mesh mesh) { bodyMesh = mesh; }

    private void Awake()
    {
        VRInput.Active = vrEnabled && origin != null;
        if (!VRInput.Active) { if (origin != null) origin.gameObject.SetActive(false); return; }
        origin.gameObject.SetActive(true);
        head = origin.Camera != null ? origin.Camera.transform : null;
        if (origin.Camera != null)
        {
            UniversalAdditionalCameraData data = origin.Camera.GetComponent<UniversalAdditionalCameraData>();
            if (data != null) data.renderPostProcessing = true;
        }
        if (desktopCamera != null) desktopCamera.SetActive(false);
        AddComfortVignette();
        if (player != null) PrepareDesktopPlayer();
        teleportLayer = InteractionLayerMask.GetMask("Teleport");
    }

    private void OnDestroy() { if (VRInput.Active) VRInput.Active = false; }

    // Bonne pratique XR (confort) : le champ de vision se resserre pendant le deplacement et la rotation continus.
    // La teleportation et la rotation par crans sont instantanees : pas de vignette.
    private void AddComfortVignette()
    {
        if (head == null || vignettePrefab == null || head.GetComponentInChildren<TunnelingVignetteController>(true) != null) return;
        GameObject vignette = Instantiate(vignettePrefab, head, false);
        vignette.name = "Vignette de confort";
        TunnelingVignetteController controller = vignette.GetComponent<TunnelingVignetteController>();
        if (controller == null) return;
        controller.locomotionVignetteProviders.Clear();
        foreach (LocomotionProvider provider in origin.GetComponentsInChildren<LocomotionProvider>(true))
            if (provider is ContinuousMoveProvider || provider is ContinuousTurnProvider)
                controller.locomotionVignetteProviders.Add(new LocomotionVignetteProvider { locomotionProvider = provider, enabled = true });
    }

    private IEnumerator Start()
    {
        if (!VRInput.Active) yield break;
        yield return null;   // OpenXR est initialise au demarrage : on sait maintenant si un casque repond
        XRGeneralSettings settings = XRGeneralSettings.Instance;
        bool headset = settings != null && settings.Manager != null && settings.Manager.activeLoader != null;
        GameObject simulator = !headset && simulatorWithoutHeadset && simulatorPrefab != null ? Instantiate(simulatorPrefab) : null;
        if (!headset && pcModeWithoutHeadset) gameObject.AddComponent<PcMode>().Configure(origin, player, simulator);
        Debug.Log(headset ? "[VR] Casque detecte : mode VR." : "[VR] Aucun casque : clavier et souris.");

        VRHud.Create(head, player != null ? player.Interface : null);
        BuildTeleportation();
        BridgeScene();
        while (true) { yield return new WaitForSeconds(1f); BridgeScene(); }
    }

    // Le joueur bureau devient un "corps" invisible qui suit la tete : zones, objectifs et guide continuent de fonctionner
    private void PrepareDesktopPlayer()
    {
        foreach (MonoBehaviour b in player.GetComponents<MonoBehaviour>())
            if (b is PlayerMotor || b is PlayerAnimator) b.enabled = false;
        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Animator animator = player.GetComponentInChildren<Animator>();
        if (animator != null) animator.enabled = false;
        foreach (Renderer r in player.GetComponentsInChildren<Renderer>()) r.enabled = false;
        if (animator != null && bodyMesh != null && head != null) VRBody.Attach(animator, bodyMesh, head, origin.transform, origin.GetComponentsInChildren<VRHand>(true));
        playerBody = player.GetComponent<Rigidbody>();
        if (playerBody == null) playerBody = player.gameObject.AddComponent<Rigidbody>();
        playerBody.isKinematic = true; playerBody.useGravity = false;
        playerBody.interpolation = RigidbodyInterpolation.Interpolate;
        CapsuleCollider body = player.gameObject.AddComponent<CapsuleCollider>();
        body.isTrigger = true; body.radius = 0.25f; body.height = 1.7f; body.center = new Vector3(0f, 0.85f, 0f);
    }

    private void FixedUpdate()
    {
        if (!VRInput.Active || playerBody == null || head == null) return;
        Vector3 feet = new Vector3(head.position.x, origin.transform.position.y, head.position.z);
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        playerBody.MovePosition(feet);
        if (forward.sqrMagnitude > 1e-4f) playerBody.MoveRotation(Quaternion.LookRotation(forward));
    }

    private void Update()
    {
        if (!VRInput.Active || player == null) return;
        if (player.EnCommande && VRInput.BackPressed) player.QuitterCommande();
    }

    /// <summary>Deplace le rig (pieds sur position, regard vers rotation) : outils de test.</summary>
    public void TeleportTo(Vector3 position, Quaternion rotation)
    {
        if (origin == null) return;
        CharacterController cc = origin.GetComponent<CharacterController>();
        bool ccOn = cc != null && cc.enabled; if (ccOn) cc.enabled = false;
        origin.MatchOriginUpCameraForward(Vector3.up, rotation * Vector3.forward);
        origin.MoveCameraToWorldLocation(new Vector3(position.x, position.y + origin.CameraInOriginSpaceHeight, position.z));
        if (ccOn) cc.enabled = true;
    }

    private readonly HashSet<Interactable> failed = new HashSet<Interactable>();
    private int bridged; private bool reported;

    private void BridgeScene()
    {
        foreach (Interactable it in FindObjectsByType<Interactable>(FindObjectsInactive.Exclude))
        {
            if (it == null) continue;
            if (it is LabItem item) { VRLabItemBridge.Ensure(item); continue; }
            if (it is RequirementSocket socket) { if (socket.GetComponent<VRSocketBridge>() == null) VRSocketBridge.Attach(socket, player); continue; }
            if (it.GetComponent<VRInteractableBridge>() == null && !failed.Contains(it))
            {
                if (VRInteractableBridge.Attach(it, player) == null) { failed.Add(it); Debug.LogWarning("[VR] Aucune cible pour " + it.name); }
                else bridged++;
            }
        }
        if (!reported) { reported = true; Debug.Log($"[VR] {bridged} postes/boutons utilisables au rayon, {FindObjectsByType<VRLabItemBridge>(FindObjectsInactive.Exclude).Length} objets saisissables, {FindObjectsByType<VRSocketBridge>(FindObjectsInactive.Exclude).Length} ancrages."); }
    }

    // Sols : teleportation libre. Devant chaque panneau de poste : point de teleportation oriente vers la paillasse.
    private void BuildTeleportation()
    {
        int floors = 0, pads = 0;
        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsInactive.Exclude))
        {
            if (c.isTrigger || c is CharacterController || c.GetComponentInParent<XROrigin>() != null) continue;
            Bounds b = c.bounds;
            if (b.size.x < 2.5f || b.size.z < 2.5f || b.size.y > 0.6f || b.max.y < -0.3f || b.max.y > 0.3f) continue;
            AddInteractable<TeleportationArea>(c.transform, "XR Teleportation", new List<Collider> { c });
            floors++;
        }
        foreach (Transform t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude))
        {
            if (!t.name.StartsWith("Panneau - ")) continue;
            Vector3 toViewer = t.rotation * Vector3.back; toViewer.y = 0f;
            if (toViewer.sqrMagnitude < 1e-4f) continue;
            toViewer.Normalize();
            // devant le panneau, sur le sol : si le point tombe sur une paillasse, on recule jusqu'au sol libre
            Vector3 position = new Vector3(t.position.x, 0f, t.position.z) + toViewer * padDistanceFromSign;
            for (float extra = 0f; extra <= 2.5f; extra += .25f)
            {
                Vector3 p = new Vector3(t.position.x, 0f, t.position.z) + toViewer * (padDistanceFromSign + extra);
                if (!Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out RaycastHit hit, 3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                position = new Vector3(p.x, hit.point.y, p.z);
                if (hit.point.y < .25f) break;
            }
            CreatePad(t.name.Substring("Panneau - ".Length), position, Quaternion.LookRotation(-toViewer));
            pads++;
        }
        Debug.Log($"[VR] Teleportation : {floors} sols, {pads} points devant les postes.");
    }

    private T AddInteractable<T>(Transform parent, string name, List<Collider> colliders) where T : XRBaseInteractable
    {
        GameObject holder = new GameObject(name);
        holder.SetActive(false);
        holder.transform.SetParent(parent, false);
        T interactable = holder.AddComponent<T>();
        interactable.colliders.AddRange(colliders);
        interactable.interactionLayers = teleportLayer;
        holder.SetActive(true);
        return interactable;
    }

    private void CreatePad(string label, Vector3 position, Quaternion facing)
    {
        GameObject pad = new GameObject("Point de teleportation - " + label);
        pad.transform.SetPositionAndRotation(position + Vector3.up * 0.012f, facing);
        BoxCollider zone = pad.AddComponent<BoxCollider>();
        zone.size = new Vector3(0.9f, 0.02f, 0.9f);
        pad.AddComponent<TeleportPadVisual>().Build(label);
        pad.SetActive(false);
        TeleportationAnchor anchor = pad.AddComponent<TeleportationAnchor>();
        anchor.colliders.Add(zone);
        anchor.interactionLayers = teleportLayer;
        anchor.teleportAnchorTransform = pad.transform;
        anchor.matchOrientation = MatchOrientation.TargetUpAndForward;
        pad.SetActive(true);
    }
}
