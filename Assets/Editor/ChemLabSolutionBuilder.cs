using System.Collections.Generic;
using System.Linq;
using ChemLab;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Poste "0 - Preparer une solution" : tout le materiel est sur la paillasse (balance, spatule, pissette, agitateur,
/// entonnoir, fiole jaugee, bouchon, flacon a etiqueter). Peut etre relance seul : ne remplace que son propre groupe.
/// </summary>
internal static partial class ChemLabExperimentsBuilder
{
    private const string SolutionGroup = "Preparation - poste solution";
    private const string SolutionButton = "Bouton aller - 0 - Preparer une solution";
    private const float SolutionX = -6.6f, SolutionZ = .6f;

    /// <summary>Lancable en batchmode : ouvre la scene Station, installe et enregistre.</summary>
    public static void RunSolution() { EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single); InstallSolution(); }

    [MenuItem("Tools/Chemistry Lab/Preparation - Poste solution (fiole jaugee)")]
    private static void InstallSolution()
    {
        GameObject r = GameObject.Find("ChemLab_Generated");
        if (r == null) throw new System.InvalidOperationException("[Solution] ChemLab_Generated introuvable : ouvrez Station.unity.");
        root = r.transform;
        ChemLabBuilder.UseRoot(root);
        objectives = root.GetComponent<ChemistryRoomObjectives>();
        CreateMaterials();
        BuildSolutionStation();
        ChemLabPrecisionBuilder.Apply(root);
        ChemLabBuilder.RebuildStationNavMesh();
        EditorSceneManager.MarkSceneDirty(r.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(r.scene);
    }

    private static void BuildSolutionStation()
    {
        Transform old = root.Find(SolutionGroup);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        Transform previous = group;
        group = new GameObject(SolutionGroup).transform; group.SetParent(root, false);
        int first = root.childCount;
        Benches.Clear();
        SolutionStation st = SolutionBench(SolutionX, SolutionZ);
        var created = new List<Transform>();
        for (int i = first; i < root.childCount; i++) created.Add(root.GetChild(i));
        foreach (Transform t in created) t.SetParent(group, true);
        ChemLabDecor.DressExtraBenches(root, Benches, group);
        SolutionWelcomeButton(st);
        group = previous;
        Debug.Log("[Solution] poste installe.");
    }

    private static SolutionStation SolutionBench(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "0 - Preparer une solution", "100 mL de KI a 0,10 mol/L\npesee, dissolution, trait de jauge", out SolutionStation st);

        // balance
        GameObject scaleObj = Obj("Balance de precision (solution)", B(bay, -.62f, .14f));
        GameObject scaleModel = FitModel(scaleObj, "machine_electronic_scale", .26f, false, byLargest: true);
        Bounds sb = WorldBounds(scaleModel);
        BoxCollider scol = scaleObj.AddComponent<BoxCollider>(); scol.center = scaleObj.transform.InverseTransformPoint(sb.center); scol.size = sb.size;
        ChemLabBuilder.SetInteractableLayer(scaleObj);
        GameObject pan = new GameObject("Plateau"); pan.transform.SetParent(scaleObj.transform, false); pan.transform.position = new Vector3(sb.center.x, sb.max.y, sb.center.z + sb.size.z * .08f);
        TMPro.TextMeshPro screen = Text(scaleObj.transform, "Ecran balance", "0.00 g", Vector3.zero, new Vector2(.12f, .035f), .35f, new Color(.55f, 1f, .8f));
        screen.transform.position = new Vector3(sb.center.x, sb.min.y + sb.size.y * .55f, sb.min.z - .003f);
        Balance balance = scaleObj.AddComponent<Balance>();
        balance.Configure(pan.transform, new Vector3(sb.size.x * .4f, .08f, sb.size.z * .35f), screen);

        // reactif et outils
        GameObject jar = Obj("Pot de KI (solution)", B(bay, -.74f, -.24f));
        GameObject jarModel = FitModel(jar, "bottle_plastic_bottle_medium", .13f, false);
        SourceMouth(jar, jarModel, Sp.KISolid, "KI");
        MakeGrabbable(jar, .2f); jar.AddComponent<Equipment>().Configure("solution-ki", "Pot de KI");
        Spatula spatula = Equip(BuildSpatula(B(bay, -.5f, -.3f)), "solution-spatule", "Spatule");
        spatula.Configure(spatula.Tip.GetChild(0), .5f);
        StirringRod rod = Equip(BuildRod(B(bay, -.28f, -.32f)), "solution-agitateur", "Agitateur");

        // verrerie
        Vessel beaker = Equip(MakeVessel("Becher 100 mL", "bottle_glassware_beaker_medium", B(bay, -.3f, -.08f), .085f, 120f, 45f, true, true, label: "Becher"), "solution-becher", "Becher");
        Vessel wash = Equip(MakeVessel("Pissette eau distillee", "misc_wash_bottle", B(bay, -.06f, .16f), .19f, 500f, 40f, true, false, label: "Eau distillee", fill: Sp.Water, fillMl: 450f, glass: false), "solution-pissette", "Pissette");
        FlatBase(wash.gameObject, .06f);
        Bounds wb = WorldBounds(wash.transform.Cast<Transform>().First(t => t.name.StartsWith("Modele")).gameObject);
        GameObject nozzle = new GameObject("Bec"); nozzle.transform.SetParent(wash.transform, false);
        nozzle.transform.position = new Vector3(wb.min.x + .001f, wb.min.y + wb.size.y * .885f, wb.center.z);   // bout du tube coude du modele
        wash.gameObject.AddComponent<WashBottle>().Configure(nozzle.transform);

        VolumetricFlask flask = BuildFlask(B(bay, .24f, .02f), out FlaskClosure stopper, B(bay, .4f, -.2f));
        FlaskClosure funnel = BuildFunnel(B(bay, .46f, .16f));

        Vessel bottle = Equip(MakeVessel("Flacon compte-gouttes a etiqueter", "bottle_glassware_reagent_bottle_medium", B(bay, .6f, -.08f), .085f, 30f, 25f, true, true, drops: true), "solution-flacon", "Flacon vide");
        FlatBase(bottle.gameObject, .055f); bottle.GetComponent<Rigidbody>().mass = .25f;   // ne bascule pas au moindre contact
        Mouth bm = bottle.GetComponentInChildren<Mouth>(); bm.Configure(.022f, .04f);   // on verse de haut (la fiole est plus grande que le flacon) : petite tolerance
        SmallLabel(bottle.transform, "KI  ... mol/L", new Vector3(0f, .032f, -.03f), true);
        TMPro.TMP_Text bottleLabel = bottle.GetComponentInChildren<TMPro.TextMeshPro>();

        // la fiole en premier : son col doit lacher l'entonnoir ou le bouchon avant qu'ils soient ranges
        foreach (Component c in new Component[] { flask, funnel, stopper, beaker, wash, bottle, jar.transform, spatula, rod }) bay.Fixed.Add(c.transform);
        st.Configure(beaker, bottle, wash.GetComponent<WashBottle>(), flask, funnel, stopper, balance, spatula, rod, jar.GetComponent<ReagentSource>(), bottleLabel);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.SolutionNaOH,
            "m = C x M x V = 0,10 mol/L x 166 g/mol x 0,100 L = 1,66 g",
            "Une solution de concentration connue demande une masse precise et un volume precis : c'est le role de la balance et de la fiole jaugee. Rincer le becher recupere tout le KI. Ton flacon peut servir au poste 5 (precipites).");
        Built.Remove(st);   // le tableau d'accueil a son propre bouton pour ce poste
        return st;
    }

    /// <summary>Fond plat : une capsule seule ferait basculer le flacon pose.</summary>
    private static void FlatBase(GameObject go, float width)
    {
        BoxCollider c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, .004f, 0f); c.size = new Vector3(width, .008f, width);
    }

    private static StirringRod BuildRod(Vector3 p)
    {
        GameObject go = Obj("Agitateur en verre", p + Vector3.up * .004f);
        GameObject m = FitModel(go, "heating_equipment_stirring_stick", .2f, true, byLargest: true);
        m.transform.RotateAround(WorldBounds(m).center, Vector3.forward, 90f);
        Recenter(go, m);
        Bounds b = WorldBounds(m);
        GameObject tip = new GameObject("Pointe"); tip.transform.SetParent(go.transform, false); tip.transform.position = b.center + Vector3.right * (b.extents.x - .004f);
        BoxCollider c = go.AddComponent<BoxCollider>(); c.center = go.transform.InverseTransformPoint(b.center); c.size = new Vector3(b.size.x, .012f, .014f);
        MakeGrabbable(go, .03f);
        StirringRod rod = go.AddComponent<StirringRod>(); rod.ConfigureTip(tip.transform);
        return rod;
    }

    private static VolumetricFlask BuildFlask(Vector3 p, out FlaskClosure stopper, Vector3 stopperPlace)
    {
        const float h = .2f;
        const string file = "bottle_glassware_volumetric_flask_medium";
        Vessel v = MakeVessel("Fiole jaugee 100 mL", file, p, h, 112f, 60f, true, true);
        Equip(v, "solution-fiole", "Fiole jaugee");
        GameObject go = v.gameObject;

        // le bouchon fait partie du modele : il devient un objet a part
        GameObject model = go.transform.Cast<Transform>().First(t => t.name.StartsWith("Modele")).gameObject;
        PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Transform cap = model.GetComponentsInChildren<Transform>().First(t => t.name.EndsWith("_cap"));
        float neckTop = h * .955f;
        GameObject stop = Obj("Bouchon de la fiole", p + Vector3.up * neckTop);
        cap.SetParent(stop.transform, true);
        BoxCollider sc = stop.AddComponent<BoxCollider>(); sc.center = new Vector3(0f, -.012f, 0f); sc.size = new Vector3(.036f, .04f, .036f);
        MakeGrabbable(stop, .02f);
        stopper = Equip(stop.AddComponent<FlaskClosure>(), "solution-bouchon", "Bouchon"); stopper.Configure(FlaskClosure.Kind.Stopper);
        stop.transform.localPosition = stopperPlace + Vector3.up * .009f; stop.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);   // pose a l'envers, sur sa tete

        // colliders a la forme de la fiole : panse large, col fin (sinon le col renverse ce qui est a cote en versant)
        foreach (Transform w in go.transform.Cast<Transform>().Where(x => x.name.StartsWith("Paroi")).ToList()) Object.DestroyImmediate(w.gameObject);
        BoxCollider bulb = go.AddComponent<BoxCollider>(); bulb.center = new Vector3(0f, h * .18f, 0f); bulb.size = new Vector3(h * .3f, h * .32f, h * .3f);
        CapsuleCollider tube = go.AddComponent<CapsuleCollider>(); tube.radius = h * .062f; tube.height = h * .64f; tube.center = new Vector3(0f, h * .63f, 0f);

        // forme interieure relevee sur le modele (fractions de la hauteur)
        float[] y = { .045f, .06f, .10f, .18f, .24f, .34f, .38f, .42f, .95f }, r = { .11f, .135f, .171f, .157f, .121f, .065f, .054f, .050f, .050f };
        float mark = h * .62f;
        Object.DestroyImmediate(go.transform.Find("Niveau de liquide/Liquide").gameObject);
        GameObject liq = new GameObject("Liquide de la fiole", typeof(MeshFilter), typeof(MeshRenderer));
        liq.transform.SetParent(go.transform, false);
        MeshRenderer lr = liq.GetComponent<MeshRenderer>(); lr.sharedMaterial = liquid; lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Transform depot = go.transform.Find("Depot");
        v.Configure("Fiole jaugee 100 mL", 112f, 60f, go.transform.Find("Niveau de liquide"), lr, go.transform.Find("Poudre au fond"), depot, depot.GetComponentInChildren<Renderer>(true));

        // trait de jauge et contenance graves sur le verre
        Material ink = ChemLabConfortBuilder.Mat("Encre graduations", new Color(.92f, .97f, 1f), 0f, .2f);
        float ro = h * .0625f + .0004f;
        ChemLabConfortBuilder.Part(go.transform, "Trait de jauge", Lathe("Trait de jauge", new[] { new Vector2(ro, -.0005f), new Vector2(ro + .0004f, -.0005f), new Vector2(ro + .0004f, .0005f), new Vector2(ro, .0005f) }, true), ink, new Vector3(0f, mark, 0f));
        SmallLabel(go.transform, "100 mL", new Vector3(0f, h * .17f, -h * .184f - .002f), true);

        Mouth mouth = go.GetComponentInChildren<Mouth>(); mouth.transform.localPosition = new Vector3(0f, neckTop, 0f);
        GameObject neck = new GameObject("Col de la fiole"); neck.transform.SetParent(go.transform, false); neck.transform.localPosition = new Vector3(0f, neckTop, 0f);
        SphereCollider zone = neck.AddComponent<SphereCollider>(); zone.isTrigger = true; zone.radius = .04f;
        XRSocketInteractor socket = neck.AddComponent<XRSocketInteractor>(); socket.attachTransform = neck.transform; socket.showInteractableHoverMeshes = true;

        Transform card = new GameObject("Lecture du trait").transform; card.SetParent(go.transform, false);
        ChemLabConfortBuilder.Part(card, "Fond", ChemLabConfortBuilder.RoundedBox("Lecture du trait", new Vector3(.13f, .04f, .006f), .0025f), ChemLabConfortBuilder.Mat("Plaque anthracite", new Color(.07f, .1f, .14f), .3f, .5f), new Vector3(0f, 0f, .004f));
        TMPro.TMP_Text t = ChemLabConfortBuilder.Label(card, "", Vector3.zero, new Vector2(.122f, .034f), .14f, Color.white);

        VolumetricFlask f = go.AddComponent<VolumetricFlask>();
        f.Configure(100f, y.Select(a => a * h).ToArray(), r.Select(a => a * h).ToArray(), mark, liq.GetComponent<MeshFilter>(), socket, card, t);
        card.gameObject.SetActive(false);
        return f;
    }

    private static FlaskClosure BuildFunnel(Vector3 p)
    {
        // origine a l'endroit ou le cone repose sur le col (rayon 10 mm)
        const float cup = .038f;
        GameObject go = Obj("Entonnoir", p + Vector3.up * cup);
        Mesh mesh = Lathe("Entonnoir", new[]
        {
            new Vector2(.0055f, -.05f), new Vector2(.0065f, -.012f), new Vector2(.0100f, 0f), new Vector2(.0370f, .032f), new Vector2(.0370f, cup),
            new Vector2(.0355f, cup), new Vector2(.0355f, .033f), new Vector2(.0085f, .001f), new Vector2(.0052f, -.012f), new Vector2(.0042f, -.05f)
        }, true);
        ChemLabConfortBuilder.Part(go.transform, "Cone", mesh, MatFor("Plastique bleu entonnoir", new Color(.35f, .65f, .95f, .45f), 0f, .7f, true), Vector3.zero);
        BoxCollider c = go.AddComponent<BoxCollider>(); c.center = new Vector3(0f, .021f, 0f); c.size = new Vector3(.07f, .034f, .07f);
        MakeGrabbable(go, .03f);
        FlaskClosure f = Equip(go.AddComponent<FlaskClosure>(), "solution-entonnoir", "Entonnoir"); f.Configure(FlaskClosure.Kind.Funnel);
        go.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);   // pose a l'envers, sur son bord
        return f;
    }

    /// <summary>Solide de revolution autour de Y a partir d'un profil (rayon, hauteur).</summary>
    internal static Mesh Lathe(string name, Vector2[] profile, bool closed)
    {
        const int seg = 40;
        var v = new List<Vector3>(); var t = new List<int>();
        int edges = closed ? profile.Length : profile.Length - 1;
        for (int e = 0; e < edges; e++)
        {
            Vector2 a = profile[e], b = profile[(e + 1) % profile.Length];
            int start = v.Count;   // sommets dedoubles a chaque bande : aretes nettes
            for (int i = 0; i <= seg; i++)
            {
                float ang = i * Mathf.PI * 2f / seg; Vector3 d = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                v.Add(d * a.x + Vector3.up * a.y); v.Add(d * b.x + Vector3.up * b.y);
            }
            for (int i = 0; i < seg; i++) { int k = start + i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
        }
        return ChemLabConfortBuilder.Save(name, v, null, t);
    }

    private static void SolutionWelcomeButton(SolutionStation st)
    {
        Transform board = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tableau d'accueil");
        if (board == null) { Debug.LogWarning("[Solution] tableau d'accueil introuvable"); return; }
        Transform old = board.Find(SolutionButton); if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject b = new GameObject(SolutionButton);
        b.transform.SetParent(board, false); b.transform.localPosition = new Vector3(0f, .785f, -.035f);
        Visual(b.transform, "Touche", PrimitiveType.Cube, Vector3.zero, new Vector3(2.06f, .13f, .02f), MatFor("Bouton accueil", new Color(.1f, .35f, .45f), .2f, .6f));
        BoxCollider bc = b.AddComponent<BoxCollider>(); bc.size = new Vector3(2.06f, .13f, .02f);
        Text(b.transform, "Libelle", st.Title, new Vector3(0f, 0f, -.012f), new Vector2(1.9f, .11f), .3f, Color.white).fontSizeMin = .05f;
        ChemLabBuilder.SetInteractableLayer(b);
        b.AddComponent<StationGoButton>().Configure(st);
    }
}
