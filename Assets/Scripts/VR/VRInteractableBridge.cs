using System.Collections;
using System.Collections.Generic;
using ChemLab;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Rend un Interactable existant (poste, bouton, robinet, distributeur...) utilisable en VR :
/// on le vise avec le rayon de la manette et on appuie sur la gachette de saisie (grip).
/// La logique reste celle de l'Interactable : Interagir(joueur) est appele comme avec la touche E.
/// </summary>
[DisallowMultipleComponent]
public sealed class VRInteractableBridge : MonoBehaviour
{
    private Interactable target;
    private JoueurInteraction player;
    private XRSimpleInteractable xr;

    public Interactable Target => target;

    public static VRInteractableBridge Attach(Interactable target, JoueurInteraction player)
    {
        List<Collider> colliders = new List<Collider>();
        foreach (Collider c in target.GetComponentsInChildren<Collider>(true))
            if (!c.isTrigger && !(c is CharacterController) && c.GetComponentInParent<Interactable>() == target) colliders.Add(c);
        if (colliders.Count == 0) colliders = BuildProxies(target);
        if (colliders.Count == 0) return null;

        VRInteractableBridge bridge = target.gameObject.AddComponent<VRInteractableBridge>();
        bridge.target = target; bridge.player = player;
        // l'interactable XR vit sur un enfant cree inactif : ses colliders sont fixes avant son Awake
        GameObject holder = new GameObject("XR Interaction");
        holder.SetActive(false);
        holder.transform.SetParent(target.transform, false);
        bridge.xr = holder.AddComponent<XRSimpleInteractable>();
        bridge.xr.colliders.AddRange(colliders);
        bridge.xr.selectEntered.AddListener(bridge.OnSelect);
        bridge.xr.hoverEntered.AddListener(a => VRHud.SetHover(target));
        bridge.xr.hoverExited.AddListener(a => VRHud.ClearHover(target));
        holder.SetActive(true);
        return bridge;
    }

    /// <summary>Couche physique des cibles VR : visees par le rayon, sans aucune collision physique.</summary>
    public const int ProxyLayer = 29;
    private static bool layerReady;

    // Les postes detectes par zone (trigger) au clavier n'ont pas de collider visable :
    // on cree une boite "fantome" sur leur visuel (ou sur la zone, limitee a 1,2 m) pour le rayon XR.
    private static List<Collider> BuildProxies(Interactable target)
    {
        if (!layerReady) { for (int i = 0; i < 32; i++) Physics.IgnoreLayerCollision(ProxyLayer, i, true); layerReady = true; }
        List<Collider> result = new List<Collider>();
        bool hasBounds = false; Bounds bounds = default;
        foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
        {
            if (r.GetComponentInParent<Interactable>() != target || r is ParticleSystemRenderer || r is LineRenderer) continue;
            if (!hasBounds) { bounds = r.bounds; hasBounds = true; } else bounds.Encapsulate(r.bounds);
        }
        float cap = 1.2f;
        if (!hasBounds)
        {
            cap = 0.35f;   // zone invisible : petite cible centree, pour ne pas masquer les objets autour
            foreach (Collider c in target.GetComponentsInChildren<Collider>())
            {
                if (!c.isTrigger || c.GetComponentInParent<Interactable>() != target) continue;
                if (!hasBounds) { bounds = c.bounds; hasBounds = true; } else bounds.Encapsulate(c.bounds);
            }
        }
        if (!hasBounds) return result;
        Vector3 size = Vector3.Min(Vector3.Max(bounds.size, Vector3.one * 0.12f), Vector3.one * cap);
        GameObject proxy = new GameObject("XR Cible");
        proxy.layer = ProxyLayer;
        proxy.transform.SetParent(target.transform, true);
        proxy.transform.SetPositionAndRotation(bounds.center, Quaternion.identity);
        Vector3 s = proxy.transform.lossyScale;
        BoxCollider box = proxy.AddComponent<BoxCollider>();
        box.size = new Vector3(size.x / Mathf.Max(1e-3f, Mathf.Abs(s.x)), size.y / Mathf.Max(1e-3f, Mathf.Abs(s.y)), size.z / Mathf.Max(1e-3f, Mathf.Abs(s.z)));
        result.Add(box);
        return result;
    }

    private void Update()
    {
        if (target == null || xr == null) return;
        bool available = target.Disponible;
        if (xr.enabled != available) xr.enabled = available;
    }

    private void OnSelect(SelectEnterEventArgs args)
    {
        if (target == null || args.interactorObject is XRSocketInteractor) return;
        if (target is ItemDispenser dispenser)
        {
            // le flacon apparait directement dans la main qui a appuye
            Transform hand = args.interactorObject.GetAttachTransform(xr);
            LabItem item = dispenser.DispenseAt(hand != null ? hand.position : dispenser.transform.position + Vector3.up * 0.3f);
            if (item != null) StartCoroutine(HandOver(args.interactorObject, item));
            return;
        }
        if (target.Disponible) { Debug.Log("[VR] Utilise : " + target.name); target.Interagir(player); }
        if (xr != null && xr.isSelected && args.manager != null) StartCoroutine(Release(args.manager, args.interactorObject));
    }

    // un bouton n'est pas un objet qu'on garde en main : on relache la selection tout de suite
    private IEnumerator Release(XRInteractionManager manager, IXRSelectInteractor interactor)
    {
        yield return null;
        if (xr != null && interactor != null && interactor.IsSelecting(xr)) manager.SelectExit(interactor, xr);
    }

    private IEnumerator HandOver(IXRSelectInteractor interactor, LabItem item)
    {
        yield return null;
        VRLabItemBridge itemBridge = VRLabItemBridge.Ensure(item);
        XRInteractionManager manager = xr.interactionManager;
        if (manager == null || itemBridge == null || itemBridge.Grab == null) yield break;
        if (interactor.IsSelecting(xr)) manager.SelectExit(interactor, xr);
        manager.SelectEnter(interactor, itemBridge.Grab);
    }
}
