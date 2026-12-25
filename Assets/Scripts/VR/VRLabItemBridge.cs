using ChemLab;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Saisie VR (XR Grab Interactable) d'un objet de laboratoire.
/// Tant que l'objet est valide sur son emplacement, il est verrouille : seule l'ancre (socket) peut le tenir.
/// </summary>
[DisallowMultipleComponent]
public sealed class VRLabItemBridge : MonoBehaviour, IXRSelectFilter
{
    private LabItem item;
    private XRGrabInteractable grab;

    public XRGrabInteractable Grab => grab;
    public LabItem Item => item;
    /// <summary>Verrouille : les mains ne peuvent plus le prendre (objet valide ou en place pour l'experience).</summary>
    public bool Locked { get; set; }

    public bool canProcess => isActiveAndEnabled;
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => !Locked || interactor is XRSocketInteractor;

    public static VRLabItemBridge Ensure(LabItem item)
    {
        if (item == null) return null;
        VRLabItemBridge bridge = item.GetComponent<VRLabItemBridge>();
        if (bridge != null) return bridge;
        if (item.GetComponent<Rigidbody>() == null) return null;
        bridge = item.gameObject.AddComponent<VRLabItemBridge>();
        bridge.item = item;
        bridge.grab = item.GetComponent<XRGrabInteractable>();
        if (bridge.grab == null) bridge.grab = item.gameObject.AddComponent<XRGrabInteractable>();
        bridge.grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        bridge.grab.useDynamicAttach = true;      // on saisit l'objet la ou la main le touche
        bridge.grab.throwOnDetach = false;        // verrerie : on pose, on ne lance pas
        bridge.grab.selectFilters.Add(bridge);
        bridge.grab.selectEntered.AddListener(bridge.OnGrab);
        bridge.grab.selectExited.AddListener(bridge.OnRelease);
        bridge.grab.hoverEntered.AddListener(a => { if (!(a.interactorObject is XRSocketInteractor)) VRHud.SetHover(item); });
        bridge.grab.hoverExited.AddListener(a => VRHud.ClearHover(item));
        return bridge;
    }

    private void OnGrab(SelectEnterEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        item.BeginExternalHold();
        VRHud.Pulse(args.interactorObject, 0.25f, 0.06f);
    }

    private void OnRelease(SelectExitEventArgs args)
    {
        if (args.interactorObject is XRSocketInteractor) return;
        item.EndExternalHold();
    }
}
