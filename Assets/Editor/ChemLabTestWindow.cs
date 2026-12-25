using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Outil de test en mode Play : liste les objets interactifs de l'annexe chimie et place le joueur
/// devant celui choisi, face a lui. L'interaction elle-meme se fait avec la vraie touche E.
/// </summary>
internal sealed class ChemLabTestWindow : EditorWindow
{
    private Vector2 scroll;
    private string filter = "";
    private List<Interactable> items = new List<Interactable>();

    [MenuItem("Tools/Chemistry Lab/Fenetre de test (Play)")]
    private static void Open() => GetWindow<ChemLabTestWindow>("Test chimie");

    private void OnGUI()
    {
        if (!Application.isPlaying) { EditorGUILayout.HelpBox("Lancer le mode Play.", MessageType.Info); return; }
        var player = FindFirstObjectByType<JoueurInteraction>();
        if (GUILayout.Button("Rafraichir la liste") || items.Count == 0 || items.Any(i => i == null)) Refresh();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Lacher l'objet tenu") && player != null && player.Lanceur != null && player.Lanceur.Tient) player.Lanceur.Poser();
        if (GUILayout.Button("Placer le prochain prerequis (auto)")) { var pm = FindFirstObjectByType<ChemLab.PreparationManager>(); if (pm != null) pm.PlaceNextRequired(); }
        EditorGUILayout.EndHorizontal();
        // raccourci de test : solutions ideales (postes 06-08 deja verifies a la main)
        if (GUILayout.Button("Solutions pretes (auto : 06, 07, 08)"))
        {
            var rec = ChemLab.SolutionRecord.Instance;
            if (rec != null)
            {
                rec.RecordNaOHSolution(.400f, .400f, 100f); rec.RecordBuretteRinse(true); rec.RecordBuretteFilled();
                rec.RecordBubblePurged(); rec.RecordZero(0f); rec.RecordCalibration(7, true); rec.RecordCalibration(4, true);
            }
        }
        // postes a gestes : faire l'etape suivante comme le ferait l'eleve (verser, peser, flamme...)
        foreach (var m in FindObjectsByType<ChemLab.Manip.ManipStation>(FindObjectsInactive.Exclude))
        {
            EditorGUILayout.BeginHorizontal();
            int step = m.CurrentStep;
            EditorGUILayout.LabelField(m.Title + (m.Completed ? "  (termine)" : "  etape " + (step + 1)), GUILayout.Width(260));
            if (GUILayout.Button("Etape auto", GUILayout.Width(90))) m.AutoStep();
            if (GUILayout.Button("Y aller", GUILayout.Width(60)) && player != null) GoTo(player, m.Area);
            EditorGUILayout.EndHorizontal();
        }
        filter = EditorGUILayout.TextField("Filtre", filter);
        if (VRInput.Active) VRRow();
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var it in items)
        {
            if (it == null) continue;
            string label = it.name;
            if (!string.IsNullOrEmpty(filter) && label.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) < 0) continue;
            EditorGUILayout.BeginHorizontal();
            GUI.enabled = it.Disponible;
            if (GUILayout.Button(label, GUILayout.Width(300)) && player != null) GoTo(player, it.transform);
            GUI.enabled = true;
            EditorGUILayout.LabelField(Safe(it), EditorStyles.miniLabel);
            EditorGUILayout.EndHorizontal();
        }
        EditorGUILayout.EndScrollView();
        Repaint();
    }

    // Test du mode VR sans casque : on pilote les vrais interacteurs XR (main droite) depuis la fenetre
    private void VRRow()
    {
        var hand = RightHand();
        Interactable first = items.FirstOrDefault(i => i != null && (string.IsNullOrEmpty(filter) || i.name.IndexOf(filter, System.StringComparison.OrdinalIgnoreCase) >= 0));
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("VR saisir") && hand != null && first is ChemLab.LabItem li)
        {
            var b = VRLabItemBridge.Ensure(li);
            if (b != null) hand.interactionManager.SelectEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)hand, b.Grab);
        }
        if (GUILayout.Button("VR poser sur socket") && hand != null && ChemLab.LabItem.Held != null)
        {
            var held = ChemLab.LabItem.Held; var b = held.GetComponent<VRLabItemBridge>();
            var socket = FindObjectsByType<ChemLab.RequirementSocket>(FindObjectsInactive.Exclude).FirstOrDefault(s => s.ExpectedItem == held.Id && !s.IsValid);
            if (b != null && socket != null)
            {
                hand.interactionManager.SelectExit((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)hand, b.Grab);
                var xs = socket.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor>();
                held.transform.position = xs != null ? xs.transform.position : socket.transform.position + Vector3.up * .1f;
            }
        }
        if (GUILayout.Button("VR utiliser") && hand != null && first != null)
        {
            var simple = first.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactables.XRSimpleInteractable>();
            if (simple != null) hand.interactionManager.SelectEnter((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)hand, simple);
            else Debug.LogWarning("[VR] pas d'interactable XR sur " + first.name);
        }
        if (GUILayout.Button("VR lacher") && hand != null && hand.hasSelection) hand.interactionManager.SelectExit((UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor)hand, hand.firstInteractableSelected);
        EditorGUILayout.EndHorizontal();
    }

    private static UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInteractor RightHand()
    {
        foreach (var i in FindObjectsByType<UnityEngine.XR.Interaction.Toolkit.Interactors.NearFarInteractor>(FindObjectsInactive.Exclude))
            if (i.transform.parent != null && i.GetComponentInParent<Transform>().root != null && Path(i.transform).Contains("Right")) return i;
        return null;
    }
    private static string Path(Transform t) { string p = t.name; while (t.parent != null) { t = t.parent; p = t.name + "/" + p; } return p; }

    private static string Safe(Interactable it) { try { return it.Invite; } catch { return "?"; } }

    private void Refresh()
    {
        var root = GameObject.Find("ChemLab_Generated");
        items = root != null ? root.GetComponentsInChildren<Interactable>(true).OrderBy(i => i.name).ToList() : new List<Interactable>();
    }

    /// <summary>Cherche un point libre au sol a ~0,8 m de l'objet et y place le joueur, tourne vers lui.</summary>
    private static void GoTo(JoueurInteraction player, Transform target)
    {
        var cc = player.GetComponent<CharacterController>();
        float radius = cc != null ? cc.radius : .3f, height = cc != null ? cc.height : 1.8f;
        Vector3 t = target.position; t.y = 0f;
        Vector3 best = t + Vector3.back; bool found = false;
        foreach (float d in new[] { .75f, .95f, 1.2f, 1.45f })
        {
            for (int k = 0; k < 16 && !found; k++)
            {
                Vector3 dir = Quaternion.Euler(0f, k * 22.5f, 0f) * Vector3.back;
                Vector3 p = t + dir * d;
                Vector3 a = p + Vector3.up * (radius + .05f), b = p + Vector3.up * (height - radius);
                if (Physics.CheckCapsule(a, b, radius, ~0, QueryTriggerInteraction.Ignore)) continue;
                if (!Physics.Raycast(p + Vector3.up * .5f, Vector3.down, 1f)) continue;   // il faut un sol
                best = p; found = true;
            }
            if (found) break;
        }
        Vector3 look = target.position - best; look.y = 0f;
        Quaternion rot = Quaternion.LookRotation(look.sqrMagnitude > 1e-4f ? look : Vector3.forward);
        VRRig vr = VRInput.Active ? FindAnyObjectByType<VRRig>() : null;
        if (vr != null) { vr.TeleportTo(best, rot); return; }
        player.Motor.Teleport(best + Vector3.up * .05f, rot);
        if (player.Cam != null) player.Cam.Regarder(rot.eulerAngles.y, 25f);
    }
}
