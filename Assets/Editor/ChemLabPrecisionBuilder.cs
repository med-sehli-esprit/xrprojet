using System.Collections.Generic;
using System.Linq;
using ChemLab.Manip;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Gestes de preparation : lecture du menisque (eprouvette du poste 2), lecture des etiquettes de danger
/// et eponges pour essuyer les liquides renverses. Peut etre relance : ne remplace que ses propres elements.
/// </summary>
public static class ChemLabPrecisionBuilder
{
    private const string GroupName = "Preparation - eponges";
    private const string CardName = "Fiche danger", ReadingName = "Lecture menisque", ScaleName = "Graduations";

    // produit, lecture obligatoire avant usage, consigne
    private static readonly Dictionary<string, (string product, bool required, string text)> Labels = new Dictionary<string, (string, bool, string)>
    {
        { "flamme-hcl",    ("Acide chlorhydrique", true,  "CORROSIF\nBrule la peau et les yeux\nGants + lunettes") },
        { "flamme-sels",   ("Sels metalliques",    false, "NOCIF\nNe pas avaler ni toucher\nGants") },
        { "elephant-h2o2", ("Eau oxygenee 30 %",   true,  "CORROSIF ET COMBURANT\nBrule la peau et les yeux\nGants + lunettes") },
        { "solution-ki",   ("Iodure de potassium", true,  "IRRITANT\nEviter le contact\nGants") },
        { "elephant-ki",   ("Iodure de potassium", false, "IRRITANT\nEviter le contact\nGants") },
        { "sodium-phenol", ("Phenolphtaleine",     true,  "INFLAMMABLE\nSolution dans l'alcool\nLoin de toute flamme") },
        { "precip-naoh",   ("Soude NaOH",          true,  "CORROSIF\nBrule la peau et les yeux\nGants + lunettes") },
        { "precip-portoir",("Solutions de sels",   false, "TOXIQUE\nJamais a l'evier\nBidon de recuperation") },
        { "feu-solution",  ("Glucose + soude",     true,  "CORROSIF\nContient de la soude\nGants + lunettes") },
    };

    /// <summary>Lancable en batchmode : ouvre la scene Station, installe et enregistre.</summary>
    public static void Run() { EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single); Build(); }

    [MenuItem("Tools/Chemistry Lab/Preparation - Menisque, etiquettes, eponges")]
    public static void Build()
    {
        GameObject root = GameObject.Find("ChemLab_Generated");
        if (root == null) throw new System.InvalidOperationException("[Preparation] ChemLab_Generated introuvable : ouvrez Station.unity.");
        Apply(root.transform);
        EditorSceneManager.MarkSceneDirty(root.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(root.scene);
    }

    internal static void Apply(Transform root)
    {
        Material dark = ChemLabConfortBuilder.Mat("Plaque anthracite", new Color(.07f, .1f, .14f), .3f, .5f);
        int labels = 0;
        foreach (Equipment e in root.GetComponentsInChildren<Equipment>(true))
        {
            if (Labels.TryGetValue(e.Id, out var info)) { if (AddLabel(e, info.product, info.required, info.text, dark)) labels++; }
            if (e.Id == "elephant-eprouvette") AddMeniscus(e.GetComponent<Vessel>(), dark);
        }
        int sponges = AddSponges(root);
        Debug.Log($"[Preparation] {labels} etiquettes, {sponges} eponges, lecture du menisque installees.");
    }

    private static void Remove(Transform parent, string name) { Transform t = parent.Find(name); if (t != null) Object.DestroyImmediate(t.gameObject); }
    private static T Component<T>(GameObject go) where T : Component => go.TryGetComponent(out T c) ? c : go.AddComponent<T>();

    private static Transform Card(Transform parent, string name, Vector2 size, Material back)
    {
        Remove(parent, name);
        Transform t = new GameObject(name).transform; t.SetParent(parent, false);
        ChemLabConfortBuilder.Part(t, "Fond", ChemLabConfortBuilder.RoundedBox(name, new Vector3(size.x, size.y, .006f), .0025f), back, new Vector3(0f, 0f, .004f));
        return t;
    }

    // ------------------------------------------------------------------ etiquettes de danger
    private static bool AddLabel(Equipment e, string product, bool required, string text, Material back)
    {
        Transform anchor = e.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Pictogramme")) ?? e.transform.Cast<Transform>().FirstOrDefault(t => t.name.StartsWith("Etiquette"));
        if (anchor == null)
        {
            if (required) throw new System.InvalidOperationException("[Preparation] pas d'etiquette sur " + e.name);
            Debug.Log("[Preparation] pas d'etiquette a lire sur " + e.name);
            return false;
        }
        Transform card = Card(e.transform, CardName, new Vector2(.17f, .085f), back);
        string[] lines = text.Split('\n');
        TMP_Text t = ChemLabConfortBuilder.Label(card, "", Vector3.zero, new Vector2(.155f, .075f), .16f, Color.white);
        t.text = $"<b>{product}</b>\n<color=#FF6B5E><b>{lines[0]}</b></color>\n{lines[1]}\n<color=#7CF2C8>{lines[2]}</color>";
        Component<ProductLabel>(e.gameObject).Configure(product, required, anchor, card.gameObject);
        card.gameObject.SetActive(false);
        return true;
    }

    // ------------------------------------------------------------------ menisque
    private static void AddMeniscus(Vessel v, Material back)
    {
        Transform old = v.transform.Find("Lecture du volume");   // affichage automatique du volume : remplace par la lecture a l'oeil
        if (old != null) old.gameObject.SetActive(false);
        Transform paper = v.transform.Find("Etiquette 250 mL");     // le papier cachait les graduations : la contenance est ecrite en haut de l'echelle
        if (paper != null) paper.gameObject.SetActive(false);
        Transform pivot = v.transform.Find("Niveau de liquide"), liquid = pivot.Find("Liquide");
        float full = liquid.localScale.y * 2f, bottom = pivot.localPosition.y;

        // rayon exterieur du tube, mesure sur le modele a mi-hauteur
        float radius = liquid.localScale.x * .5f;
        foreach (MeshFilter f in v.transform.Cast<Transform>().First(t => t.name.StartsWith("Modele")).GetComponentsInChildren<MeshFilter>())
            foreach (Vector3 p in f.sharedMesh.vertices)
            {
                Vector3 l = v.transform.InverseTransformPoint(f.transform.TransformPoint(p));
                float r = new Vector2(l.x, l.z).magnitude;
                if (l.y > bottom + full * .2f && l.y < bottom + full * .8f && r < liquid.localScale.x) radius = Mathf.Max(radius, r);
            }
        radius += .0006f;

        Remove(v.transform, ScaleName);
        Transform scale = new GameObject(ScaleName).transform; scale.SetParent(v.transform, false); scale.localPosition = new Vector3(0f, bottom, 0f);
        Material ink = ChemLabConfortBuilder.Mat("Encre graduations", new Color(.92f, .97f, 1f), 0f, .2f);
        ChemLabConfortBuilder.Part(scale, "Traits", Ticks(radius, full, v.CapacityMl), ink, Vector3.zero);
        for (int ml = 50; ml <= v.CapacityMl; ml += 50)
        {
            const float a = 44f;   // chiffres juste apres les grands traits
            TMP_Text n = ChemLabConfortBuilder.Label(scale, ml < v.CapacityMl ? ml.ToString() : ml + " mL", Vector3.zero, new Vector2(.026f, .012f), .12f, Color.white);
            n.enableAutoSizing = false; n.fontSize = .11f;   // chiffres de 8 mm, lisibles a 40 cm
            n.transform.localPosition = new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * radius * 1.03f, full * ml / v.CapacityMl, -Mathf.Cos(a * Mathf.Deg2Rad) * radius * 1.03f);
            n.transform.localRotation = Quaternion.Euler(0f, -a, 0f);
        }

        Transform card = Card(v.transform, ReadingName, new Vector2(.1f, .04f), back);
        TMP_Text t = ChemLabConfortBuilder.Label(card, "", Vector3.zero, new Vector2(.092f, .034f), .2f, Color.white);
        Component<MeniscusReading>(v.gameObject).Configure(card, t, radius);
        card.gameObject.SetActive(false);
        Debug.Log($"[Preparation] eprouvette : tube {radius * 1000f:0.0} mm, echelle {full * 1000f:0} mm pour {v.CapacityMl:0} mL");
    }

    /// <summary>Traits tous les 10 mL (plus longs tous les 50), en arc sur la face avant (-Z).</summary>
    private static Mesh Ticks(float radius, float height, float capacity)
    {
        var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
        for (int ml = 10; ml <= capacity; ml += 10)
        {
            bool major = ml % 50 == 0;
            float y = height * ml / capacity, half = major ? .0007f : .0004f, from = -30f, to = major ? 25f : 0f;
            const int seg = 8; int start = v.Count;
            for (int i = 0; i <= seg; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)seg) * Mathf.Deg2Rad;
                Vector3 d = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                v.Add(d * radius + Vector3.up * (y - half)); v.Add(d * radius + Vector3.up * (y + half)); n.Add(d); n.Add(d);
            }
            for (int i = 0; i < seg; i++) { int k = start + i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
        }
        return ChemLabConfortBuilder.Save("Graduations 250 mL", v, n, t);
    }

    // ------------------------------------------------------------------ eponges
    private static int AddSponges(Transform root)
    {
        Remove(root, GroupName);
        Transform group = new GameObject(GroupName).transform; group.SetParent(root, false);
        Material foam = ChemLabConfortBuilder.Mat("Eponge jaune", new Color(.95f, .78f, .25f), 0f, .05f);
        Material scrub = ChemLabConfortBuilder.Mat("Eponge verte", new Color(.12f, .42f, .22f), 0f, .05f);
        int count = 0;
        foreach (StationResetButton button in root.GetComponentsInChildren<StationResetButton>(true))   // un poste = un bouton "Recommencer"
        {
            GameObject go = new GameObject("Eponge");
            go.transform.SetParent(group, false);
            go.transform.position = button.transform.position + new Vector3(-.17f, .001f, .01f);
            ChemLabConfortBuilder.Part(go.transform, "Mousse", ChemLabConfortBuilder.RoundedBox("Eponge mousse", new Vector3(.11f, .024f, .07f), .006f), foam, new Vector3(0f, .012f, 0f));
            ChemLabConfortBuilder.Part(go.transform, "Grattoir", ChemLabConfortBuilder.RoundedBox("Eponge grattoir", new Vector3(.11f, .008f, .07f), .003f), scrub, new Vector3(0f, .027f, 0f));
            BoxCollider c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, .0155f, 0f); c.size = new Vector3(.11f, .031f, .07f);
            Rigidbody rb = go.AddComponent<Rigidbody>();
            rb.mass = .05f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            XRGrabInteractable g = go.AddComponent<XRGrabInteractable>();
            g.movementType = XRBaseInteractable.MovementType.Instantaneous; g.useDynamicAttach = true; g.throwOnDetach = false;
            go.AddComponent<Sponge>();
            count++;
        }
        return count;
    }
}
