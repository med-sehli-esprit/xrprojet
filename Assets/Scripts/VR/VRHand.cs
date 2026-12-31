using ChemLab.Manip;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Main 3D attachee a une manette (chapitre 6) : le Blend Tree "Grip" ferme les doigts selon
/// "XRI Left/Right Interaction/Select Value". Une fois les gants mis (EPI), la main porte un gant.
/// Ce n'est pas du hand tracking : la pose vient de la manette.
/// </summary>
[RequireComponent(typeof(Animator))]
public sealed class VRHand : MonoBehaviour
{
    private const float HoldingGrip = .62f;   // doigts autour de l'objet, sans le traverser

    [SerializeField] private bool left;
    [SerializeField] private InputActionReference gripValue;
    [SerializeField] private Transform wrist;
    [SerializeField] private SkinnedMeshRenderer skin;
    [SerializeField] private Material glove;

    private static readonly int GripId = Animator.StringToHash("Grip");
    private Animator animator;
    private XRBaseInteractor[] interactors;
    private Material[] bare, gloved;
    private bool wearing;
    private int children;

    public bool Left => left;
    public Transform Wrist => wrist;
    public float Grip { get; private set; }
    public bool Gloved => wearing;
    /// <summary>Valeur imposee par les tests sans casque (negative : lecture normale).</summary>
    public float Forced { get; set; } = -1f;

    public void Configure(bool isLeft, InputActionReference grip, Transform wristBone, SkinnedMeshRenderer renderer, Material gloveMaterial)
    { left = isLeft; gripValue = grip; wrist = wristBone; skin = renderer; glove = gloveMaterial; }

    private void Awake()
    {
        animator = GetComponent<Animator>();
        bare = skin.sharedMaterials;
        gloved = new Material[bare.Length];
        for (int i = 0; i < gloved.Length; i++) gloved[i] = glove;
    }

    private void Update()
    {
        float target = Forced >= 0f ? Forced : gripValue != null && gripValue.action != null ? gripValue.action.ReadValue<float>() : 0f;
        if (Holding()) target = HoldingGrip;
        Grip = Mathf.MoveTowards(Grip, target, Time.deltaTime * 9f);
        animator.SetFloat(GripId, Grip);

        bool worn = EpiItem.IsWorn(EpiItem.Kind.Gants);
        if (worn == wearing || glove == null) return;
        wearing = worn;
        skin.sharedMaterials = worn ? gloved : bare;
    }

    private bool Holding()
    {
        Transform controller = transform.parent;
        if (controller == null) return false;
        if (interactors == null || children != controller.childCount) { children = controller.childCount; interactors = controller.GetComponentsInChildren<XRBaseInteractor>(true); }
        foreach (XRBaseInteractor i in interactors) if (i != null && i.isActiveAndEnabled && i.hasSelection) return true;
        return false;
    }
}
