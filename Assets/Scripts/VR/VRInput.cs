using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.XR;

/// <summary>
/// Etat du mode VR et boutons des manettes (Input System : fonctionne avec un casque OpenXR
/// et avec le XR Device Simulator).
/// </summary>
public static class VRInput
{
    /// <summary>Vrai quand le rig XR remplace le joueur bureau.</summary>
    public static bool Active { get; set; }

    /// <summary>Memes boutons au clavier (mode sans casque, voir PcMode).</summary>
    public static bool PcPrimary, PcSecondary, PcBack;

    public static bool RightPrimary => PcPrimary || Button(XRController.rightHand, "primaryButton", false);
    public static bool LeftPrimary => PcSecondary || Button(XRController.leftHand, "primaryButton", false);
    /// <summary>B ou Y : valider / quitter une commande.</summary>
    public static bool BackPressed => PcBack || Button(XRController.rightHand, "secondaryButton", true) || Button(XRController.leftHand, "secondaryButton", true);

    private static bool Button(XRController controller, string name, bool thisFrame)
    {
        if (!Active || controller == null) return false;
        ButtonControl button = controller.TryGetChildControl<ButtonControl>(name);
        if (button == null) return false;
        return thisFrame ? button.wasPressedThisFrame : button.isPressed;
    }
}
