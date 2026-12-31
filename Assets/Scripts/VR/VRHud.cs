using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Panneau d'information VR : l'interface ecran (UI Toolkit) n'est pas visible dans le casque.
/// Il suit le regard en douceur (pas colle a la tete) et recopie l'invite, les messages et les resultats.
/// </summary>
public sealed class VRHud : MonoBehaviour
{
    private static VRHud instance;
    private static Interactable hovered;
    private static string confirmText;
    private static float confirmUntil;

    [SerializeField] private float distance = 1.1f;
    [SerializeField] private float below = 0.42f;
    [SerializeField] private float followAngle = 32f;

    private Transform head;
    private InterfaceLabo ui;
    private TextMesh line, lineShadow;
    private Transform panel;
    private float yaw;
    private bool initialised, following;

    public static void SetHover(Interactable target) { hovered = target; }
    public static void ClearHover(Interactable target) { if (hovered == target) hovered = null; }
    public static void Confirm(string text) { confirmText = text; confirmUntil = Time.time + 2.5f; }
    public static void Pulse(object interactor, float amplitude, float duration)
    {
        if (interactor is XRBaseInputInteractor input) input.SendHapticImpulse(amplitude, duration);
    }

    public static VRHud Create(Transform head, InterfaceLabo ui)
    {
        GameObject go = new GameObject("VR HUD");
        VRHud hud = go.AddComponent<VRHud>();
        hud.head = head; hud.ui = ui;
        hud.Build();
        instance = hud;
        return hud;
    }

    private void Build()
    {
        panel = transform;
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lineShadow = MakeText("Ombre", font, new Color(0f, 0f, 0f, 0.85f), new Vector3(0.0025f, -0.0025f, 0.002f));
        line = MakeText("Texte", font, Color.white, Vector3.zero);
    }

    private TextMesh MakeText(string name, Font font, Color color, Vector3 offset)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(panel, false);
        go.transform.localPosition = offset;
        TextMesh text = go.AddComponent<TextMesh>();
        text.font = font; text.fontSize = 48; text.characterSize = 0.0105f;
        text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
        text.richText = true; text.color = color;
        MeshRenderer r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = font.material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        return text;
    }

    private void LateUpdate()
    {
        if (head == null) return;
        float headYaw = head.eulerAngles.y;
        bool first = !initialised;
        if (first) { yaw = headYaw; initialised = true; }
        // le panneau ne suit que si l'on tourne franchement la tete (confort : pas d'affichage colle au regard)
        if (Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) > followAngle) following = true;
        if (following)
        {
            yaw = Mathf.MoveTowardsAngle(yaw, headYaw, Time.deltaTime * 150f);
            if (Mathf.Abs(Mathf.DeltaAngle(yaw, headYaw)) < 2f) following = false;
        }
        Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
        Vector3 target = head.position + rot * Vector3.forward * distance + Vector3.down * below;
        panel.position = first ? target : Vector3.Lerp(panel.position, target, Time.deltaTime * 6f);
        panel.rotation = Quaternion.LookRotation(panel.position - head.position, Vector3.up);

        string text = Compose();
        if (line.text != text) { line.text = text; lineShadow.text = StripColors(text); }
    }

    private string Compose()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        if (Time.time < confirmUntil && !string.IsNullOrEmpty(confirmText)) sb.Append("<color=#6EF08C>").Append(PcWording(confirmText)).Append("</color>\n");
        string invite = hovered != null && hovered.isActiveAndEnabled ? hovered.Invite : (ui != null && !PcMode.On ? ui.TexteInvite : string.Empty);
        if (!string.IsNullOrEmpty(invite)) sb.Append("<color=#7FE7F2>").Append(Wrap(VRWording(invite), 60)).Append("</color>\n");
        if (ui != null)
        {
            string message = ui.TexteMessage;
            if (!string.IsNullOrEmpty(message)) sb.Append(Wrap(message, 60)).Append('\n');
            string result = ui.TexteResultat;
            if (!string.IsNullOrEmpty(result)) sb.Append("<color=#FFD36E>").Append(Wrap(result, 60)).Append("</color>");
        }
        return sb.ToString().TrimEnd('\n');
    }

    /// <summary>Les invites ecrites pour le clavier deviennent des consignes manette.</summary>
    private static string VRWording(string s) => PcMode.On ? (hovered != null ? s.Replace("E : ", "Clic : ") : s) : s.Replace("E : ", "Grip : ").Replace("(Maj : goutte a goutte)", "(A maintenu : goutte a goutte)");

    private static string PcWording(string s) => PcMode.On ? s.Replace("gachette", "clic droit").Replace("Gachette", "Clic droit").Replace("B / Y", "Espace") : s;

    private static string StripColors(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", string.Empty);

    private static string Wrap(string s, int width)
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (string paragraph in s.Split('\n'))
        {
            int count = 0;
            foreach (string word in paragraph.Split(' '))
            {
                if (count > 0 && count + word.Length > width) { sb.Append('\n'); count = 0; }
                else if (count > 0) { sb.Append(' '); count++; }
                sb.Append(word); count += word.Length;
            }
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }
}
