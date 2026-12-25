using ChemLab;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Ancrage VR (XR Socket Interactor) d'un emplacement de preparation :
/// on lache l'objet au-dessus de l'emplacement, il s'y aimante s'il est correct ;
/// un objet incorrect est refuse (fantome rouge + message, comme avec la touche E).
/// </summary>
[DisallowMultipleComponent]
public sealed class VRSocketBridge : MonoBehaviour, IXRSelectFilter
{
    private RequirementSocket socket;
    private XRSocketInteractor xr;
    private JoueurInteraction player;
    private LabItem suppressed;      // objet libere par une remise a zero : on ne le reprend pas tant qu'il est la
    private float nextRejection;

    public bool canProcess => isActiveAndEnabled;

    public static VRSocketBridge Attach(RequirementSocket socket, JoueurInteraction player)
    {
        VRSocketBridge bridge = socket.gameObject.AddComponent<VRSocketBridge>();
        bridge.socket = socket; bridge.player = player;
        socket.ExternallyManaged = true;

        Transform anchor = socket.Placement != null ? socket.Placement : socket.transform;
        GameObject holder = new GameObject("XR Socket");
        holder.SetActive(false);
        holder.transform.SetParent(socket.transform, false);
        holder.transform.SetPositionAndRotation(anchor.position + Vector3.up * 0.08f, anchor.rotation);
        SphereCollider zone = holder.AddComponent<SphereCollider>();
        zone.isTrigger = true; zone.radius = 0.16f / Mathf.Max(0.01f, holder.transform.lossyScale.x);
        bridge.xr = holder.AddComponent<XRSocketInteractor>();
        bridge.xr.attachTransform = anchor;
        bridge.xr.showInteractableHoverMeshes = true;
        bridge.xr.recycleDelayTime = 0.5f;
        bridge.xr.selectFilters.Add(bridge);
        bridge.xr.selectEntered.AddListener(bridge.OnPlaced);
        bridge.xr.hoverEntered.AddListener(bridge.OnHover);
        holder.SetActive(true);

        socket.Releasing += bridge.OnReleasing;
        return bridge;
    }

    private void OnDestroy() { if (socket != null) socket.Releasing -= OnReleasing; }

    private static LabItem ItemOf(IXRInteractable interactable) => interactable?.transform != null ? interactable.transform.GetComponent<LabItem>() : null;

    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        LabItem item = ItemOf(interactable);
        if (item == null || item == suppressed) return false;
        return socket.CanAccept(item, out _);
    }

    private void OnHover(HoverEnterEventArgs args)
    {
        LabItem item = ItemOf(args.interactableObject);
        if (item == null || item == suppressed || socket.AcceptedItem == item || Time.time < nextRejection) return;
        if (socket.CanAccept(item, out string message)) return;
        nextRejection = Time.time + 1.5f;
        if (string.IsNullOrEmpty(message)) return;
        socket.Reject(item, message);
        Debug.Log("[VR] Refuse : " + item.DisplayName + " -> " + message);
        if (player != null && player.Interface != null) player.Interface.Message(message, 3f);
    }

    private void OnPlaced(SelectEnterEventArgs args)
    {
        LabItem item = ItemOf(args.interactableObject);
        if (item == null) return;
        VRLabItemBridge bridge = VRLabItemBridge.Ensure(item);
        if (bridge != null) bridge.Locked = true;
        item.EndExternalHold();
        socket.AcceptExternal(item);
        VRHud.Confirm(socket.Label + " : valide");
        Debug.Log("[VR] Ancrage : " + item.DisplayName + " pose sur " + socket.Label);
    }

    // L'experience demarre (objets deplaces vers la paillasse) ou la preparation est remise a zero
    private void OnReleasing(bool staging)
    {
        if (xr == null || !xr.hasSelection) return;
        IXRSelectInteractable held = xr.firstInteractableSelected;
        LabItem item = ItemOf(held);
        if (xr.interactionManager != null) xr.interactionManager.SelectExit(xr, held);
        VRLabItemBridge bridge = item != null ? item.GetComponent<VRLabItemBridge>() : null;
        if (bridge != null) bridge.Locked = staging;
        if (!staging) suppressed = item;
    }

    private void Update()
    {
        if (suppressed != null && (suppressed.IsHeld || Vector3.Distance(suppressed.transform.position, xr.transform.position) > 0.35f)) suppressed = null;
    }
}
