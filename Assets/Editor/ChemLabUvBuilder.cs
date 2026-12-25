using System.Linq;
using ChemLab.Confort;
using ChemLab.Manip;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Exercice "traces invisibles" : lampe UV sur son support et tableau de recherche a cote des commandes du labo,
/// boites de gants propres (une par poste). Peut etre relance : ne remplace que son propre groupe.
/// </summary>
internal static partial class ChemLabExperimentsBuilder
{
    private const string UvGroup = "Preparation - traces UV";

    /// <summary>Lancable en batchmode : ouvre la scene Station, installe et enregistre.</summary>
    public static void RunUv() { EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single); InstallUv(); }

    [MenuItem("Tools/Chemistry Lab/Preparation - Traces invisibles (lampe UV)")]
    private static void InstallUv()
    {
        GameObject r = GameObject.Find("ChemLab_Generated");
        if (r == null) throw new System.InvalidOperationException("[UV] ChemLab_Generated introuvable : ouvrez Station.unity.");
        root = r.transform;
        BuildUv();
        EditorSceneManager.MarkSceneDirty(r.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(r.scene);
    }

    private static void BuildUv()
    {
        Transform old = root.Find(UvGroup); if (old != null) Object.DestroyImmediate(old.gameObject);
        LabLighting lighting = root.GetComponentInChildren<LabLighting>(true);
        if (lighting == null) { Debug.LogWarning("[UV] eclairage absent : lancer d'abord le menu Confort"); return; }
        Transform g = new GameObject(UvGroup).transform; g.SetParent(root, false);
        Material dark = ChemLabConfortBuilder.Mat("Plaque anthracite", new Color(.07f, .1f, .14f), .3f, .5f);
        Material black = ChemLabConfortBuilder.Mat("Plastique noir", new Color(.03f, .03f, .035f), 0f, .4f);
        Material chrome = ChemLabConfortBuilder.Mat("Aluminium brosse", new Color(.72f, .75f, .78f), .9f, .6f);
        Material violet = ChemLabConfortBuilder.Mat("Bague violette", new Color(.38f, .16f, .75f), .2f, .6f);
        Color accent = new Color(.79f, .65f, 1f);

        // a droite des commandes ; repere mural : -Z local vers la salle
        Transform wall = Child(g, "Panneau traces UV", new Vector3(-1.3f, 1.3f, -4.8f)); wall.localRotation = Quaternion.Euler(0f, 180f, 0f);
        ChemLabConfortBuilder.Part(wall, "Tableau", ChemLabConfortBuilder.RoundedBox("Tableau UV", new Vector3(1.1f, .66f, .03f), .012f), dark, new Vector3(0f, .52f, -.015f)).AddComponent<BoxCollider>();
        TMP_Text text = ChemLabConfortBuilder.Label(wall, "", new Vector3(0f, .52f, -.033f), new Vector2(1.02f, .59f), .42f, Color.white);
        text.name = "Texte traces"; text.alignment = TextAlignmentOptions.TopLeft; text.textWrappingMode = TextWrappingModes.Normal; text.fontSizeMin = .1f;
        ChemLabConfortBuilder.Part(wall, "Plaque", ChemLabConfortBuilder.RoundedBox("Plaque UV", new Vector3(1.1f, .32f, .03f), .012f), dark, new Vector3(0f, -.01f, -.015f)).AddComponent<BoxCollider>();

        // support : tablette + anneau autour du manche
        ChemLabConfortBuilder.Part(wall, "Tablette", ChemLabConfortBuilder.RoundedBox("Tablette UV", new Vector3(.12f, .012f, .1f), .004f), chrome, new Vector3(-.3f, -.1f, -.08f));
        ChemLabConfortBuilder.Part(wall, "Anneau", Lathe("Anneau UV", new[] { new Vector2(.021f, -.006f), new Vector2(.027f, -.006f), new Vector2(.027f, .006f), new Vector2(.021f, .006f) }, true), chrome, new Vector3(-.3f, -.02f, -.08f));
        ChemLabConfortBuilder.Part(wall, "Bras", ChemLabConfortBuilder.RoundedBox("Bras UV", new Vector3(.014f, .01f, .036f), .003f), chrome, new Vector3(-.3f, -.02f, -.044f));
        ChemLabConfortBuilder.Label(wall, "LAMPE UV", new Vector3(-.13f, -.02f, -.033f), new Vector2(.2f, .035f), .3f, accent);

        // lampe : axe du faisceau = +Z ; posee debout, lentille en haut
        GameObject lamp = new GameObject("Lampe UV"); lamp.transform.SetParent(g, false);
        lamp.transform.position = wall.TransformPoint(new Vector3(-.3f, -.092f, -.08f)); lamp.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        Transform body = Child(lamp.transform, "Corps", Vector3.zero); body.localRotation = Quaternion.Euler(90f, 0f, 0f);   // profil le long de Y -> Z
        ChemLabConfortBuilder.Part(body, "Manche", Lathe("Manche UV", new[] { new Vector2(0f, 0f), new Vector2(.0155f, 0f), new Vector2(.017f, .002f), new Vector2(.017f, .11f), new Vector2(.019f, .114f), new Vector2(.026f, .135f), new Vector2(.026f, .16f), new Vector2(.0235f, .16f), new Vector2(.0235f, .154f), new Vector2(0f, .154f) }, false), black, Vector3.zero);
        ChemLabConfortBuilder.Part(body, "Bague", Lathe("Bague UV", new[] { new Vector2(.0262f, .141f), new Vector2(.0272f, .142f), new Vector2(.0272f, .15f), new Vector2(.0262f, .151f) }, false), violet, Vector3.zero);
        for (int i = 0; i < 5; i++) ChemLabConfortBuilder.Part(body, "Strie", Lathe("Strie UV", new[] { new Vector2(.017f, -.0015f), new Vector2(.0182f, -.0008f), new Vector2(.0182f, .0008f), new Vector2(.017f, .0015f) }, false), black, new Vector3(0f, .025f + i * .015f, 0f));
        Material glass = ChemLabConfortBuilder.Mat("Lentille UV", new Color(.12f, .06f, .25f), 0f, .9f); glass.EnableKeyword("_EMISSION"); glass.SetColor("_EmissionColor", Color.black); glass.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        GameObject lens = ChemLabConfortBuilder.Part(body, "Lentille", Lathe("Lentille UV", new[] { new Vector2(.0235f, .1545f), new Vector2(.012f, .1575f), new Vector2(0f, .1585f) }, false), glass, Vector3.zero);
        Light beam = new GameObject("Faisceau", typeof(Light)).GetComponent<Light>(); beam.transform.SetParent(lamp.transform, false); beam.transform.localPosition = new Vector3(0f, 0f, .16f);
        beam.type = LightType.Spot; beam.color = new Color(.16f, .03f, 1f); beam.intensity = .8f; beam.shadows = LightShadows.None; beam.enabled = false; beam.renderMode = LightRenderMode.ForcePixel;
        CapsuleCollider cc = lamp.AddComponent<CapsuleCollider>(); cc.direction = 2; cc.radius = .024f; cc.height = .165f; cc.center = new Vector3(0f, 0f, .08f);
        MakeGrabbable(lamp, .2f);
        lamp.GetComponent<Rigidbody>().isKinematic = true; lamp.GetComponent<Rigidbody>().useGravity = true;
        Transform grip = Child(lamp.transform, "Prise", new Vector3(0f, 0f, .06f));
        XRGrabInteractable grab = lamp.GetComponent<XRGrabInteractable>(); grab.useDynamicAttach = false; grab.attachTransform = grip;   // toujours tenue dans le bon sens
        UvLamp uv = lamp.AddComponent<UvLamp>(); uv.Configure(beam, lens.GetComponent<Renderer>());

        // boites de gants : une ici, une sur le devant de chaque paillasse
        GloveBoxAt(g, wall.TransformPoint(new Vector3(.25f, -.01f, -.075f)), wall.rotation);
        int boxes = 1;
        foreach (StationResetButton b in root.GetComponentsInChildren<StationResetButton>(true)) { GloveBoxAt(g, b.transform.position + new Vector3(-.4f, -.09f, -.255f), Quaternion.identity); boxes++; }

        Shader shader = Shader.Find("ChemLab/UvTrace"); if (shader == null) throw new System.InvalidOperationException("[UV] shader introuvable");
        const string path = "Assets/Materials/Confort/Trace UV.mat";
        Material trace = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (trace == null) { trace = new Material(shader); AssetDatabase.CreateAsset(trace, path); }
        trace.shader = shader; EditorUtility.SetDirty(trace);
        g.gameObject.AddComponent<Contamination>().Configure(trace, lighting, uv, text);
        Debug.Log($"[UV] lampe, tableau et {boxes} boites de gants installes.");
    }

    private static Transform Child(Transform parent, string name, Vector3 local) { Transform t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = local; return t; }

    private static void GloveBoxAt(Transform parent, Vector3 world, Quaternion rotation)
    {
        Transform t = Child(parent, "Boite de gants", Vector3.zero); t.SetPositionAndRotation(world, rotation);
        Material card = ChemLabConfortBuilder.Mat("Carton gants", new Color(.2f, .5f, .8f), 0f, .25f), hole = ChemLabConfortBuilder.Mat("Plastique noir", new Color(.03f, .03f, .035f), 0f, .4f), nitrile = ChemLabConfortBuilder.Mat("Gant nitrile", new Color(.45f, .7f, .95f), 0f, .35f);
        ChemLabConfortBuilder.Part(t, "Boite", ChemLabConfortBuilder.RoundedBox("Boite gants", new Vector3(.22f, .1f, .09f), .004f), card, Vector3.zero);
        ChemLabConfortBuilder.Part(t, "Ouverture", ChemLabConfortBuilder.RoundedBox("Ouverture gants", new Vector3(.12f, .04f, .003f), .0014f), hole, new Vector3(0f, .012f, -.0445f));
        ChemLabConfortBuilder.Part(t, "Gant", ChemLabConfortBuilder.RoundedBox("Gant plie", new Vector3(.07f, .022f, .03f), .0095f), nitrile, new Vector3(-.008f, .008f, -.046f)).transform.localRotation = Quaternion.Euler(18f, 0f, 7f);
        ChemLabConfortBuilder.Label(t, "GANTS PROPRES", new Vector3(0f, -.03f, -.0465f), new Vector2(.2f, .022f), .2f, Color.white);
        t.gameObject.AddComponent<GloveBox>().Configure(new Vector3(0f, .005f, -.005f), new Vector3(.22f, .11f, .12f));
    }
}
