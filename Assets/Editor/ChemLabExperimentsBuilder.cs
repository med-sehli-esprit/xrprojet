using System.Collections.Generic;
using System.IO;
using ChemLab;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Labo de chimie v2 (ordre libre) : on retire le titrage, les postes 06-09, les prerequis et l'ancienne reserve,
/// puis on construit : poste EPI a l'entree, tableau d'accueil (se teleporter vers une experience),
/// reserve commune (le materiel de chaque experience, range par experience) et 8 paillasses vides
/// avec des emplacements marques ou poser le materiel avant de commencer.
/// </summary>
internal static partial class ChemLabExperimentsBuilder
{
    private const string Models = "Assets/Imported/ChemLabModels/Lab Assets/FBX/All/";
    private const string PolyHaven = "Assets/Imported/PolyHaven/";
    private const string GroupName = "Laboratoire - 8 experiences";
    private const string MatDir = "Assets/Materials/Manip";
    private const float Top = .95f;

    private static Transform root, group;
    private static ChemistryRoomObjectives objectives;
    private static readonly List<Transform> Benches = new List<Transform>();
    private static readonly List<ManipStation> Built = new List<ManipStation>();
    private static Material glass, liquid, powder, metal, copper, bakelite, plexi, wood, panel, tile, tray, slotMat, redButton, matchWood, matchHead, graphite;

    private struct Shape { public float D, B, H, M, Depth; public Shape(float d, float b, float h, float m, float depth) { D = d; B = b; H = h; M = m; Depth = depth; } }
    // fractions de la largeur (D, M) et de la hauteur (B, H, Depth) du modele : diametre du liquide, fond, hauteur pleine, rayon d'ouverture
    private static readonly Dictionary<string, Shape> Shapes = new Dictionary<string, Shape>
    {
        { "bottle_glassware_beaker_large",            new Shape(.84f, .04f, .80f, .44f, .8f) },
        { "bottle_glassware_beaker_medium",           new Shape(.84f, .04f, .80f, .44f, .8f) },
        { "bottle_glassware_beaker_small",            new Shape(.84f, .04f, .80f, .44f, .8f) },
        { "bottle_glassware_graduated_cylinder_medium_base", new Shape(.34f, .07f, .86f, .17f, .9f) },
        { "bottle_glassware_test_tube_medium",        new Shape(.74f, .05f, .86f, .38f, .9f) },
        { "bottle_glassware_reagent_bottle_medium",   new Shape(.82f, .04f, .58f, .18f, .4f) },
        { "bottle_glassware_erlenmeyer_flask_medium", new Shape(.70f, .04f, .45f, .16f, .6f) },
        { "bottle_dropper",                           new Shape(.78f, .05f, .48f, .12f, .3f) },
        { "bottle_plastic_bottle_medium",             new Shape(.80f, .04f, .60f, .22f, .5f) },
        { "bottle_glassware_volumetric_flask_medium", new Shape(.5f, .04f, .6f, .12f, .6f) },
        { "misc_wash_bottle",                         new Shape(.80f, .04f, .60f, .10f, .3f) },
    };

    // reserve commune : une section de 0,925 m par experience
    private const float ReserveZ = 4.4f, ReserveWidth = 7.8f;
    private static Vector3 R(int section, float dx, float dz) => new Vector3(-ReserveWidth * .5f + .2f + .925f * (section + .5f) + dx, Top, ReserveZ + dz);

    // paillasses : rangee A (1-4) et rangee B (5-8)
    private static readonly float[] BenchX = { -6.6f, -2.2f, 2.2f, 6.6f };
    private const float RowA = 8.6f, RowB = 12.8f, BenchWidth = 1.8f;

    [MenuItem("Tools/Chemistry Lab/Experiences a gestes - Construire")]
    private static void Build()
    {
        GameObject r = GameObject.Find("ChemLab_Generated");
        if (r == null) { Debug.LogError("[Manip] ChemLab_Generated introuvable : ouvrez Station.unity."); return; }
        root = r.transform;
        ChemLabBuilder.UseRoot(root);
        objectives = root.GetComponent<ChemistryRoomObjectives>();
        CleanRoom();

        group = new GameObject(GroupName).transform;
        group.SetParent(root, false);
        Benches.Clear(); Built.Clear();
        CreateMaterials();
        GameObject fx = Obj("Effets (ManipFX)", Vector3.zero);
        fx.AddComponent<ManipFX>().Configure(ParticleMat("Particules alpha", false), ParticleMat("Particules additives", true), ParticleLit(), liquid, metal, StreamMat());

        int first = root.childCount;
        BuildReserve();
        BuildEpi();
        BuildFlameTests(BenchX[0], RowA);
        BuildElephant(BenchX[1], RowA);
        BuildSodium(BenchX[2], RowA);
        BuildIodineClock(BenchX[3], RowA);
        BuildPrecipitates(BenchX[0], RowB);
        BuildCabbage(BenchX[1], RowB);
        BuildTrafficLight(BenchX[2], RowB);
        BuildElectrolysis(BenchX[3], RowB);
        BuildWelcome();
        // ce que les aides de ChemLabBuilder ont pose a la racine (paillasses, panneaux) rejoint le groupe
        var created = new List<Transform>();
        for (int i = first; i < root.childCount; i++) if (root.GetChild(i) != group) created.Add(root.GetChild(i));
        foreach (Transform t in created) t.SetParent(group, true);

        ChemLabDecor.DressExtraBenches(root, Benches, group);
        BuildSolutionStation();
        ChemLabPrecisionBuilder.Apply(root);
        BuildUv();
        ChemLabBuilder.RebuildStationNavMesh();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(root.gameObject.scene);
        Debug.Log($"[Manip] labo v2 construit : {Built.Count} experiences, reserve commune, poste EPI, tableau d'accueil.");
    }

    // ------------------------------------------------------------------ nettoyage : on ne garde que la salle elle-meme
    private static readonly string[] Keep =
    {
        "Mur ", "Sol annexe", "Plafond annexe", "Plinthe", "Soubassement", "Cadre gauche porte", "Cadre droit porte", "Linteau", "Joint de sol",
        "Enseigne", "Ecran - LABORATOIRE CHIMIQUE", "Plafonnier", "Dalle lumineuse", "Cadre dalle", "Sonde de reflexion", "Panneau chimie", ChemLabConfortBuilder.GroupName
    };

    private static void CleanRoom()
    {
        var doomed = new List<GameObject>();
        foreach (Transform t in root)
        {
            bool keep = false;
            foreach (string k in Keep) if (t.name.StartsWith(k)) { keep = true; break; }
            if (t.GetComponentInChildren<LabAssistant>(true) != null) keep = true;
            if (!keep) doomed.Add(t.gameObject);
        }
        var names = new SortedSet<string>();
        foreach (GameObject g in doomed) { names.Add(g.name); Object.DestroyImmediate(g); }
        Debug.Log($"[Manip] {doomed.Count} anciens elements retires : " + string.Join(", ", names));
    }

    private static void Spot(string name, float cx, float cz, float angle)
    {
        GameObject spot = new GameObject("Spot " + name, typeof(Light)); spot.transform.SetParent(group, false);
        spot.transform.localPosition = new Vector3(cx, 3.4f, cz - .3f); spot.transform.localRotation = Quaternion.Euler(80f, 0f, 0f);
        Light l = spot.GetComponent<Light>(); l.type = LightType.Spot; l.spotAngle = angle; l.range = 5f; l.intensity = 6f; l.color = new Color(1f, .97f, .92f); l.shadows = LightShadows.None;
    }

    // ================================================================== reserve commune
    private static void BuildReserve()
    {
        GameObject table = ChemLabBuilder.Cube("Paillasse reserve commune", new Vector3(0f, .86f, ReserveZ), new Vector3(ReserveWidth, .18f, 1f), new Color(.12f, .29f, .35f), true);
        Benches.Add(table.transform);
        ChemLabBuilder.CreateStationSign("RESERVE DE MATERIEL", "Le materiel de chaque experience est range ici\nPrends-le et apporte-le sur sa paillasse", new Vector3(0f, 2.55f, ReserveZ + .7f), 4.2f);
        Spot("reserve gauche", -2.2f, ReserveZ, 90f);
        Spot("reserve droite", 2.2f, ReserveZ, 90f);
        // armoires de reserve (etageres metalliques + bacs, Poly Haven CC0) de chaque cote de la table
        foreach (float sx in new[] { -5.3f, 5.3f })
        {
            GameObject shelf = Obj("Etagere de reserve", new Vector3(sx, 0f, ReserveZ + .2f));
            GameObject sm = PolyModel(shelf, "steel_frame_shelves_01", 1.8f);
            Bounds sb = WorldBounds(sm);
            BoxCollider sc = shelf.AddComponent<BoxCollider>(); sc.center = shelf.transform.InverseTransformPoint(sb.center); sc.size = sb.size;
            for (int k = 0; k < 3; k++)
            {
                GameObject bin = Obj("Bac de rangement", new Vector3(sx + (k - 1) * .3f, 0f, ReserveZ + .2f));
                bin.transform.position = new Vector3(bin.transform.position.x, sb.min.y + new[] { .07f, .43f, .79f }[k] * sb.size.y, bin.transform.position.z);
                bin.transform.SetParent(shelf.transform, true);
                PolyModel(bin, "plastic_container", .2f);
            }
        }
        string[] titles = { "1 - Tests de flamme", "2 - Dentifrice d'elephant", "3 - Sodium", "4 - Horloge a iode", "5 - Precipites", "6 - Chou rouge", "7 - Feu tricolore", "8 - Electrolyse" };
        for (int i = 0; i < titles.Length; i++)
        {
            Vector3 c = R(i, 0f, -.44f);
            TMPro.TextMeshPro t = Text(group, "Section reserve " + titles[i], titles[i], c + Vector3.up * .002f, new Vector2(.85f, .07f), .45f, new Color(.95f, .85f, .45f));
            t.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            if (i > 0)
                Visual(group, "Separation reserve", PrimitiveType.Cube, R(i, -.4625f, 0f) + Vector3.up * .004f, new Vector3(.01f, .008f, .95f), MatFor("Ligne reserve", new Color(.95f, .85f, .45f), 0f, .2f));
        }
    }

    // ================================================================== poste EPI (entree)
    private static void BuildEpi()
    {
        const float cx = -1.4f, cz = -3.4f;
        GameObject table = ChemLabBuilder.Cube("Table EPI", new Vector3(cx, .86f, cz), new Vector3(1.4f, .18f, .7f), new Color(.12f, .29f, .35f), true);
        Benches.Add(table.transform);
        ChemLabBuilder.CreateStationSign("EPI - A METTRE AVANT TOUT", "Blouse, lunettes, gants\nPrends-le et amene-le sur toi pour l'enfiler", new Vector3(cx, 2.55f, cz + .55f), 1.8f);
        Spot("EPI", cx, cz, 80f);
        Epi("Blouse", "ppe_lab_gown_folded", EpiItem.Kind.Blouse, new Vector3(cx - .4f, Top, cz - .05f), .32f);
        Epi("Lunettes de protection", "ppe_safety_glasses", EpiItem.Kind.Lunettes, new Vector3(cx + .05f, Top, cz - .05f), .16f);
        Epi("Gants", "ppe_rubber_gloves", EpiItem.Kind.Gants, new Vector3(cx + .45f, Top, cz - .05f), .2f);
    }

    private static void Epi(string name, string file, EpiItem.Kind kind, Vector3 p, float size)
    {
        GameObject go = Obj(name, p);
        GameObject m = FitModel(go, file, size, false, byLargest: true);
        Bounds b = WorldBounds(m);
        BoxCollider c = go.AddComponent<BoxCollider>(); c.center = go.transform.InverseTransformPoint(b.center); c.size = new Vector3(b.size.x, Mathf.Max(.03f, b.size.y), b.size.z);
        MakeGrabbable(go, .2f);
        go.AddComponent<EpiItem>().Configure(kind);
        SmallLabel(go.transform, name, new Vector3(0f, .005f, -.16f));
    }

    // ================================================================== tableau d'accueil
    private static void BuildWelcome()
    {
        const float cx = 6.2f, cz = -3.0f;
        GameObject board = Obj("Tableau d'accueil", new Vector3(cx, 0f, cz));
        Visual(board.transform, "Panneau", PrimitiveType.Cube, new Vector3(0f, 1.45f, 0f), new Vector3(2.2f, 1.5f, .05f), panel).AddComponent<BoxCollider>();
        Visual(board.transform, "Pied", PrimitiveType.Cube, new Vector3(0f, .35f, 0f), new Vector3(.1f, .7f, .08f), panel);
        Visual(board.transform, "Socle", PrimitiveType.Cube, new Vector3(0f, .02f, 0f), new Vector3(.8f, .04f, .4f), panel);
        TMPro.TextMeshPro title = Text(board.transform, "Titre", "<b>LABORATOIRE DE CHIMIE</b>\n<size=70%>1. Mets tes EPI (table a gauche de l'entree)\n2. Choisis une experience : vise un bouton + gachette\n3. Va chercher son materiel a la reserve et pose-le sur les emplacements jaunes</size>",
            new Vector3(0f, 1.98f, -.03f), new Vector2(2.1f, .38f), .55f, Color.white);
        title.fontSizeMin = .05f;
        for (int i = 0; i < Built.Count; i++)
        {
            ManipStation st = Built[i];
            float x = -.53f + (i % 2) * 1.06f, y = 1.62f - (i / 2) * .22f;
            GameObject b = new GameObject("Bouton aller - " + st.Title);
            b.transform.SetParent(board.transform, false); b.transform.localPosition = new Vector3(x, y, -.035f);
            Visual(b.transform, "Touche", PrimitiveType.Cube, Vector3.zero, new Vector3(1f, .18f, .02f), MatFor("Bouton accueil", new Color(.1f, .35f, .45f), .2f, .6f));
            BoxCollider bc = b.AddComponent<BoxCollider>(); bc.size = new Vector3(1f, .18f, .02f);
            TMPro.TextMeshPro t = Text(b.transform, "Libelle", st.Title, new Vector3(0f, 0f, -.012f), new Vector2(.95f, .15f), .3f, Color.white);
            t.fontSizeMin = .05f;
            ChemLabBuilder.SetInteractableLayer(b);
            b.AddComponent<StationGoButton>().Configure(st);
        }
    }

    // ================================================================== paillasse d'experience (vide au depart)
    private sealed class Bay
    {
        public float X, Z; public Transform Area; public TMPro.TextMeshPro Board; public GameObject Station;
        public readonly List<EquipmentSlot> Slots = new List<EquipmentSlot>();
        public readonly List<Transform> Fixed = new List<Transform>();
    }

    private static Bay NewBay<T>(float cx, float cz, string title, string subtitle, out T station) where T : ManipStation
    {
        Bay bay = new Bay { X = cx, Z = cz };
        bay.Area = Bench(title, cx, cz, BenchWidth, title.ToUpperInvariant(), subtitle);
        bay.Station = Obj("Poste " + title, new Vector3(cx, 0f, cz));
        bay.Board = Board(cx, cz, 1.25f);
        station = bay.Station.AddComponent<T>();
        GameObject reset = Obj("Bouton recommencer", new Vector3(cx + BenchWidth * .5f - .1f, Top, cz - .3f));
        Visual(reset.transform, "Socle", PrimitiveType.Cylinder, new Vector3(0f, .01f, 0f), new Vector3(.07f, .01f, .07f), panel);
        Visual(reset.transform, "Champignon", PrimitiveType.Sphere, new Vector3(0f, .025f, 0f), new Vector3(.05f, .025f, .05f), redButton);
        BoxCollider rc = reset.AddComponent<BoxCollider>(); rc.center = new Vector3(0f, .02f, 0f); rc.size = new Vector3(.08f, .04f, .08f);
        ChemLabBuilder.SetInteractableLayer(reset);
        reset.AddComponent<StationResetButton>().Configure(station);
        SmallLabel(reset.transform, "Recommencer", new Vector3(0f, .005f, -.07f));
        return bay;
    }

    private static void Finish(ManipStation st, Bay bay, ChemistryRoomObjectives.Experiment exp, string intro, string why)
    {
        st.ConfigureBase(bay.Board, objectives, exp, bay.Area);
        st.ConfigureCards(intro, why, bay.Slots.ToArray(), bay.Fixed.ToArray());
        Built.Add(st);
    }

    /// <summary>Emplacement marque sur la paillasse : contour jaune + etiquette ; n'accepte que le bon materiel.</summary>
    private static EquipmentSlot Slot(Bay bay, string id, string label, string why, Vector3 p, Vector2 footprint)
    {
        GameObject go = Obj("Emplacement - " + label, p);
        SphereCollider z = go.AddComponent<SphereCollider>(); z.isTrigger = true; z.radius = Mathf.Max(.09f, Mathf.Max(footprint.x, footprint.y) * .6f); z.center = new Vector3(0f, .08f, 0f);
        GameObject attach = new GameObject("Attache"); attach.transform.SetParent(go.transform, false); attach.transform.localPosition = new Vector3(0f, .002f, 0f);
        XRSocketInteractor socket = go.AddComponent<XRSocketInteractor>();
        socket.attachTransform = attach.transform;
        socket.showInteractableHoverMeshes = true;
        GameObject frame = Visual(go.transform, "Contour", PrimitiveType.Cube, new Vector3(0f, .0015f, 0f), new Vector3(footprint.x, .003f, footprint.y), slotMat);
        TMPro.TextMeshPro t = Text(go.transform, "Etiquette emplacement", label, new Vector3(0f, .004f, -footprint.y * .5f - .03f), new Vector2(Mathf.Max(.2f, footprint.x + .05f), .04f), .22f, new Color(1f, .88f, .4f));
        t.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        EquipmentSlot s = go.AddComponent<EquipmentSlot>();
        s.Configure(id, label, why, frame.GetComponent<Renderer>());
        bay.Slots.Add(s);
        return s;
    }

    private static T Equip<T>(T c, string id, string display) where T : Component
    {
        c.gameObject.AddComponent<Equipment>().Configure(id, display);
        if (Hazards.TryGetValue(id, out string danger)) Hazard(c.gameObject, danger);
        return c;
    }

    // pictogrammes de danger (style SGH) colles sur les produits dangereux de la reserve
    private static readonly Dictionary<string, string> Hazards = new Dictionary<string, string>
    {
        { "flamme-hcl", "CORROSIF" }, { "flamme-sels", "NOCIF" },
        { "elephant-h2o2", "CORROSIF" }, { "elephant-ki", "IRRITANT" },
        { "precip-naoh", "CORROSIF" }, { "precip-portoir", "TOXIQUE" },
        { "feu-solution", "CORROSIF" }, { "sodium-phenol", "INFLAMMABLE" },
    };

    private static void Hazard(GameObject go, string word)
    {
        Bounds b = WorldBounds(go);
        GameObject root = new GameObject("Pictogramme " + word);
        root.transform.SetParent(go.transform, true);
        root.transform.position = new Vector3(b.center.x + b.extents.x * .45f, b.min.y + b.size.y * .62f, b.min.z - .003f);
        root.transform.rotation = Quaternion.identity;
        float d = Mathf.Clamp(Mathf.Min(b.size.x, b.size.y) * .32f, .022f, .04f);
        GameObject red = Visual(root.transform, "Cadre rouge", PrimitiveType.Quad, Vector3.zero, new Vector3(d, d, 1f), MatFor("Pictogramme rouge", new Color(.85f, .05f, .05f), 0f, .2f));
        red.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        GameObject white = Visual(root.transform, "Fond blanc", PrimitiveType.Quad, new Vector3(0f, 0f, -.0005f), new Vector3(d * .8f, d * .8f, 1f), MatFor("Pictogramme blanc", Color.white, 0f, .2f));
        white.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
        Text(root.transform, "Symbole", "!", new Vector3(0f, 0f, -.001f), new Vector2(d * .7f, d * .7f), d * 9f, Color.black).fontStyle = TMPro.FontStyles.Bold;
        Text(root.transform, "Mention", word, new Vector3(0f, d * .95f, -.001f), new Vector2(d * 3f, d * .45f), d * 6f, new Color(1f, .3f, .25f)).fontStyle = TMPro.FontStyles.Bold;
    }

    private static Vector3 B(Bay bay, float dx, float dz) => new Vector3(bay.X + dx, Top, bay.Z + dz);

    // ================================================================== 1 - tests de flamme
    private static void BuildFlameTests(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "1 - Tests de flamme", "Chaque metal colore la flamme\nRetrouve le metal cache dans le sel X", out FlameTestStation st);

        GameObject burnerObj = Obj("Bec Bunsen", B(bay, .45f, .12f));
        GameObject burnerModel = PolyModel(burnerObj, "bunsen_burner", .2f);
        foreach (Transform part in burnerModel.GetComponentsInChildren<Transform>(true))
            if (part != null && part.name.Contains("stand")) { Object.DestroyImmediate(part.gameObject); break; }
        Bounds bb = WorldBounds(burnerModel);
        if (bb.size.y > 1e-4f) { burnerModel.transform.localScale *= .17f / bb.size.y; Recenter(burnerObj, burnerModel); bb = WorldBounds(burnerModel); }
        BoxCollider bc = burnerObj.AddComponent<BoxCollider>(); bc.center = burnerObj.transform.InverseTransformPoint(bb.center); bc.size = bb.size;
        ChemLabBuilder.SetInteractableLayer(burnerObj);
        GameObject flamePoint = new GameObject("Point de flamme"); flamePoint.transform.SetParent(burnerObj.transform, false);
        flamePoint.transform.position = TopCentre(burnerModel, bb) + Vector3.up * .004f;
        Light glow = new GameObject("Lueur de flamme").AddComponent<Light>(); glow.transform.SetParent(flamePoint.transform, false);
        glow.transform.localPosition = new Vector3(0f, .06f, 0f); glow.type = LightType.Point; glow.range = 1.2f; glow.intensity = .6f;
        BunsenBurner burner = burnerObj.AddComponent<BunsenBurner>(); burner.Configure(flamePoint.transform, glow);
        SmallLabel(burnerObj.transform, "Bec Bunsen (viser + gachette)", new Vector3(0f, .005f, -.13f));
        bay.Fixed.Add(burnerObj.transform);

        FlameLoop loop = Equip(BuildLoop(R(0, -.3f, -.22f)), "flamme-anse", "Anse de platine");
        Vessel hcl = Equip(MakeVessel("Becher HCl (nettoyage de l'anse)", "bottle_glassware_beaker_small", R(0, .05f, -.2f), .09f, 50f, 40f, true, false, label: "HCl", fill: Sp.HCl, fillMl: 30f), "flamme-hcl", "Becher de HCl");
        ReagentSource[] dishes = SaltTray(R(0, 0f, .18f));

        Slot(bay, "flamme-anse", "Anse de platine", "c'est l'anse qui porte le sel dans la flamme", B(bay, -.55f, -.2f), new Vector2(.2f, .1f));
        Slot(bay, "flamme-hcl", "Becher de HCl", "il sert a nettoyer l'anse", B(bay, -.25f, -.2f), new Vector2(.12f, .12f));
        Slot(bay, "flamme-sels", "Plateau des sels", null, B(bay, .02f, .1f), new Vector2(.5f, .16f));

        st.Configure(burner, loop, hcl, dishes);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.FlameTest,
            "Chaque metal donne une couleur a la flamme. Teste les 4 sels connus, puis le sel mystere X.",
            "La chaleur excite les electrons du metal ; en revenant a leur place ils emettent une lumiere de couleur precise (Li rouge, Na jaune, Cu vert, Sr rouge vif). C'est ainsi qu'on colore les feux d'artifice !");
    }

    /// <summary>Plateau en bois portant 5 coupelles (4 sels connus + X) : on l'apporte d'un bloc.</summary>
    private static ReagentSource[] SaltTray(Vector3 p)
    {
        GameObject trayObj = Obj("Plateau des sels", p);
        Visual(trayObj.transform, "Planche", PrimitiveType.Cube, new Vector3(0f, .006f, 0f), new Vector3(.5f, .012f, .14f), wood);
        BoxCollider c = trayObj.AddComponent<BoxCollider>(); c.center = new Vector3(0f, .015f, 0f); c.size = new Vector3(.5f, .03f, .14f);
        Sp[] salts = { Sp.LiCl, Sp.NaClSalt, Sp.CuCl2, Sp.SrCl2, Sp.SaltX };
        var list = new List<ReagentSource>();
        for (int i = 0; i < salts.Length; i++)
        {
            ReagentSource d = SaltDish(salts[i], p + new Vector3(-.2f + i * .1f, .012f, 0f), salts[i] == Sp.SaltX ? "X ?" : Chem.Formula(salts[i]));
            d.transform.SetParent(trayObj.transform, true);
            foreach (Collider col in d.GetComponents<Collider>()) if (!col.isTrigger) Object.DestroyImmediate(col);
            list.Add(d);
        }
        MakeGrabbable(trayObj, .4f);
        trayObj.AddComponent<Equipment>().Configure("flamme-sels", "Plateau des sels");
        return list.ToArray();
    }

    /// <summary>Centre des sommets les plus hauts (la buse du bec, pas le centre de la boite englobante).</summary>
    private static Vector3 TopCentre(GameObject model, Bounds b)
    {
        Vector3 sum = Vector3.zero; int n = 0;
        foreach (MeshFilter mf in model.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            foreach (Vector3 v in mf.sharedMesh.vertices)
            {
                Vector3 w = mf.transform.TransformPoint(v);
                if (w.y > b.max.y - .006f) { sum += w; n++; }
            }
        }
        return n > 0 ? new Vector3(sum.x / n, b.max.y, sum.z / n) : new Vector3(b.center.x, b.max.y, b.center.z);
    }

    private static ReagentSource SaltDish(Sp salt, Vector3 p, string text)
    {
        GameObject dish = Obj("Coupelle " + Chem.Formula(salt), p);
        GameObject m = FitModel(dish, "dish_watch_glass", .085f, true, byLargest: true);
        Bounds b = WorldBounds(m);
        BoxCollider c = dish.AddComponent<BoxCollider>(); c.center = dish.transform.InverseTransformPoint(b.center); c.size = new Vector3(b.size.x, Mathf.Max(.01f, b.size.y), b.size.z);
        Color tint = Chem.Tint(salt);
        GameObject heap = Visual(dish.transform, "Sel", PrimitiveType.Sphere, Vector3.zero, new Vector3(.045f, .01f, .045f), MatFor("Sel " + Chem.Formula(salt), tint, 0f, .2f));
        heap.transform.position = new Vector3(b.center.x, b.max.y - .003f, b.center.z);
        GameObject mouth = new GameObject("Ouverture"); mouth.transform.SetParent(dish.transform, false);
        mouth.transform.position = new Vector3(b.center.x, b.max.y + .01f, b.center.z);
        mouth.AddComponent<Mouth>().Configure(.04f, .03f);
        ReagentSource src = dish.AddComponent<ReagentSource>(); src.Configure(salt, Chem.Name(salt));
        SmallLabel(dish.transform, text, new Vector3(0f, .015f, -.06f));
        return src;
    }

    private static FlameLoop BuildLoop(Vector3 p)
    {
        GameObject tool = Obj("Anse de platine", p + Vector3.up * .012f);
        tool.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);   // posee a plat, boucle vers -X
        Visual(tool.transform, "Manche isolant", PrimitiveType.Cylinder, new Vector3(0f, -.06f, 0f), new Vector3(.012f, .06f, .012f), bakelite);
        Visual(tool.transform, "Fil de nichrome", PrimitiveType.Cylinder, new Vector3(0f, .05f, 0f), new Vector3(.0018f, .05f, .0018f), metal);
        GameObject ring = new GameObject("Boucle"); ring.transform.SetParent(tool.transform, false); ring.transform.localPosition = new Vector3(0f, .105f, 0f);
        ring.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        ring.AddComponent<MeshFilter>().sharedMesh = TorusMesh(.005f, .0009f);
        ring.AddComponent<MeshRenderer>().sharedMaterial = metal;
        GameObject bead = Visual(tool.transform, "Sel sur la boucle", PrimitiveType.Sphere, new Vector3(0f, .105f, 0f), Vector3.one * .007f, MatFor("Perle de sel", Color.white, 0f, .3f));
        CapsuleCollider col = tool.AddComponent<CapsuleCollider>(); col.direction = 1; col.radius = .009f; col.height = .13f; col.center = new Vector3(0f, -.04f, 0f);
        MakeGrabbable(tool, .03f);
        FlameLoop loop = tool.AddComponent<FlameLoop>();
        loop.ConfigureTip(ring.transform);
        loop.Configure(bead.GetComponent<Renderer>());
        return loop;
    }

    // ================================================================== 2 - dentifrice d'elephant
    private static void BuildElephant(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "2 - Dentifrice d'elephant", "Eau oxygenee + catalyseur KI\n= une colonne de mousse chaude", out ElephantStation st);

        GameObject trayObj = Obj("Bac de retention", B(bay, .5f, .05f));
        Visual(trayObj.transform, "Fond", PrimitiveType.Cube, new Vector3(0f, .005f, 0f), new Vector3(.4f, .01f, .36f), tray).AddComponent<BoxCollider>();
        foreach (var (pos, size) in new[] { (new Vector3(0f, .03f, .175f), new Vector3(.4f, .06f, .01f)), (new Vector3(0f, .03f, -.175f), new Vector3(.4f, .06f, .01f)), (new Vector3(.195f, .03f, 0f), new Vector3(.01f, .06f, .36f)), (new Vector3(-.195f, .03f, 0f), new Vector3(.01f, .06f, .36f)) })
            Visual(trayObj.transform, "Rebord", PrimitiveType.Cube, pos, size, tray).AddComponent<BoxCollider>();

        GameObject scaleObj = Obj("Balance de precision (KI)", B(bay, -.5f, .12f));
        GameObject scaleModel = FitModel(scaleObj, "machine_electronic_scale", .26f, false, byLargest: true);
        Bounds sb = WorldBounds(scaleModel);
        BoxCollider scol = scaleObj.AddComponent<BoxCollider>(); scol.center = scaleObj.transform.InverseTransformPoint(sb.center); scol.size = sb.size;
        ChemLabBuilder.SetInteractableLayer(scaleObj);
        GameObject pan = new GameObject("Plateau"); pan.transform.SetParent(scaleObj.transform, false); pan.transform.position = new Vector3(sb.center.x, sb.max.y, sb.center.z + sb.size.z * .08f);
        TMPro.TextMeshPro display = Text(scaleObj.transform, "Ecran balance", "0.00 g", Vector3.zero, new Vector2(.12f, .035f), .35f, new Color(.55f, 1f, .8f));
        display.transform.position = new Vector3(sb.center.x, sb.min.y + sb.size.y * .55f, sb.min.z - .003f);
        Balance balance = scaleObj.AddComponent<Balance>();
        balance.Configure(pan.transform, new Vector3(sb.size.x * .4f, .08f, sb.size.z * .35f), display);
        Vessel weigh = MakeVessel("Becher de pesee", "bottle_glassware_beaker_small", group.InverseTransformPoint(pan.transform.position + Vector3.up * .002f), .08f, 50f, 32f, true, true, label: "Pesee");
        bay.Fixed.Add(weigh.transform);

        GameObject thermo = Obj("Thermometre electronique", B(bay, .78f, .22f));
        FitModel(thermo, "heating_equipment_electronic_thermometer", .16f, false);
        TMPro.TextMeshPro temp = Text(thermo.transform, "Temperature", "20 C", new Vector3(0f, .2f, 0f), new Vector2(.16f, .05f), .45f, new Color(1f, .85f, .5f));
        Vessel hot = MakeVessel("Pissette eau chaude", "misc_wash_bottle", B(bay, -.15f, .2f), .19f, 250f, 30f, true, true, label: "Eau chaude", fill: Sp.HotWater, fillMl: 200f, glass: false);
        bay.Fixed.Add(hot.transform);

        Vessel cyl = Equip(MakeVessel("Eprouvette 250 mL (dentifrice)", "bottle_glassware_graduated_cylinder_medium_base", R(1, -.32f, .2f), .36f, 250f, 180f, true, true, graduated: true, label: "250 mL"), "elephant-eprouvette", "Grande eprouvette 250 mL");
        Vessel h2o2 = Equip(Bottle("H2O2 30 %", Sp.H2O2, R(1, -.05f, .2f), 250f, 200f, .19f), "elephant-h2o2", "Flacon d'eau oxygenee");
        GameObject jar = Obj("Pot de KI", R(1, .27f, .2f));
        GameObject jarModel = FitModel(jar, "bottle_plastic_bottle_medium", .13f, false);
        SourceMouth(jar, jarModel, Sp.KISolid, "KI");
        MakeGrabbable(jar, .2f); jar.AddComponent<Equipment>().Configure("elephant-ki", "Pot de KI");
        Vessel soap = Equip(DropperBottle("Liquide vaisselle", Sp.Soap, R(1, -.3f, -.2f)), "elephant-savon", "Liquide vaisselle");
        Vessel dye = Equip(DropperBottle("Colorant", Sp.Dye, R(1, -.12f, -.2f)), "elephant-colorant", "Colorant");
        Spatula spatula = Equip(BuildSpatula(R(1, .2f, -.22f)), "elephant-spatule", "Spatule");

        Slot(bay, "elephant-eprouvette", "Eprouvette 250 mL", "il faut la grande eprouvette : la mousse monte dedans", B(bay, .5f, .06f), new Vector2(.12f, .12f));
        Slot(bay, "elephant-h2o2", "Eau oxygenee", null, B(bay, -.78f, -.22f), new Vector2(.12f, .12f));
        Slot(bay, "elephant-savon", "Savon", null, B(bay, -.58f, -.25f), new Vector2(.09f, .09f));
        Slot(bay, "elephant-colorant", "Colorant", null, B(bay, -.42f, -.25f), new Vector2(.09f, .09f));
        Slot(bay, "elephant-ki", "Pot de KI", "le catalyseur, c'est le KI", B(bay, -.22f, -.23f), new Vector2(.11f, .11f));
        Slot(bay, "elephant-spatule", "Spatule", null, B(bay, .1f, -.28f), new Vector2(.22f, .06f));

        st.Configure(cyl, h2o2, soap, dye, hot, weigh, balance, spatula, jar.GetComponent<ReagentSource>(), temp);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.ElephantToothpaste,
            "L'eau oxygenee se decompose tres vite si on ajoute un catalyseur (KI) : le gaz forme fait mousser le savon.",
            "2 H2O2 -> 2 H2O + O2. Les ions iodure accelerent enormement la reaction ; l'oxygene libere est piege dans le savon et forme une colonne de mousse. La reaction degage de la chaleur : la mousse est chaude.");
    }

    private static Spatula BuildSpatula(Vector3 p)
    {
        GameObject tool = Obj("Spatule", p + Vector3.up * .006f);
        GameObject model = FitModel(tool, "misc_spatula", .2f, false, byLargest: true);
        Bounds b = WorldBounds(model);
        Vector3 axis = b.size.x >= b.size.z ? Vector3.right : Vector3.forward;
        Vector3 tipPos = b.center + axis * (Vector3.Dot(b.extents, axis) - .01f);
        GameObject tip = new GameObject("Pointe"); tip.transform.SetParent(tool.transform, false); tip.transform.position = tipPos;
        GameObject load = Visual(tip.transform, "Dose de poudre", PrimitiveType.Sphere, Vector3.zero, new Vector3(.018f, .008f, .018f), powder);
        BoxCollider col = tool.AddComponent<BoxCollider>();
        col.center = tool.transform.InverseTransformPoint(b.center - axis * Vector3.Dot(b.extents, axis) * .35f);
        Vector3 size = b.size; if (axis == Vector3.right) size.x *= .6f; else size.z *= .6f; size.y = Mathf.Max(size.y, .012f);
        col.size = size;
        MakeGrabbable(tool, .03f);
        Spatula s = tool.AddComponent<Spatula>();
        s.ConfigureTip(tip.transform);
        s.Configure(load.transform, 1f);
        return s;
    }

    // ================================================================== 3 - sodium dans l'eau
    private static void BuildSodium(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "3 - Sodium dans l'eau", "Un metal qui file sur l'eau\net la rend rose", out SodiumStation st);

        Vessel jug = MakeVessel("Becher d'eau 600 mL", "bottle_glassware_beaker_large", B(bay, -.62f, .18f), .17f, 600f, 180f, true, true, label: "Eau", fill: Sp.Water, fillMl: 500f);
        bay.Fixed.Add(jug.transform);
        GameObject jar = Obj("Bocal de sodium sous huile", B(bay, .55f, .22f));
        GameObject jarModel = FitModel(jar, "bottle_glassware_reagent_bottle_medium", .14f, true);
        SourceMouth(jar, jarModel, Sp.Na, "Sodium");
        Bounds jb = WorldBounds(jarModel);
        Visual(jar.transform, "Huile", PrimitiveType.Cylinder, Vector3.zero, new Vector3(jb.size.x * .78f, jb.size.y * .22f, jb.size.z * .78f), MatFor("Huile de paraffine", new Color(.95f, .85f, .45f, .45f), 0f, .8f, true))
            .transform.position = new Vector3(jb.center.x, jb.min.y + jb.size.y * .23f, jb.center.z);
        Visual(jar.transform, "Morceaux de sodium", PrimitiveType.Cube, Vector3.zero, new Vector3(.03f, .015f, .02f), metal).transform.position = new Vector3(jb.center.x, jb.min.y + .02f, jb.center.z);

        Vessel dish = Equip(MakeVessel("Cristallisoir", "bottle_glassware_beaker_large", R(2, -.2f, -.18f), .1f, 1500f, 400f, true, false, widen: 2.4f, label: "Cristallisoir"), "sodium-cristallisoir", "Cristallisoir");
        Vessel phenol = Equip(DropperBottle("Phenolphtaleine", Sp.Phenol, R(2, .15f, -.22f)), "sodium-phenol", "Phenolphtaleine");
        Tweezers tweezers = Equip(BuildTweezers(R(2, .33f, -.25f)), "sodium-pince", "Pince metallique");
        GameObject screen = Obj("Ecran de protection", R(2, 0f, .25f));
        Visual(screen.transform, "Plexiglas", PrimitiveType.Cube, new Vector3(0f, .19f, 0f), new Vector3(.5f, .34f, .006f), plexi);
        Visual(screen.transform, "Cadre bas", PrimitiveType.Cube, new Vector3(0f, .012f, 0f), new Vector3(.52f, .024f, .12f), panel);
        BoxCollider sc1 = screen.AddComponent<BoxCollider>(); sc1.center = new Vector3(0f, .19f, 0f); sc1.size = new Vector3(.5f, .34f, .02f);
        BoxCollider sc2 = screen.AddComponent<BoxCollider>(); sc2.center = new Vector3(0f, .012f, 0f); sc2.size = new Vector3(.52f, .024f, .12f);
        MakeGrabbable(screen, .8f); screen.AddComponent<Equipment>().Configure("sodium-ecran", "Ecran de protection");

        Slot(bay, "sodium-cristallisoir", "Cristallisoir", "le sodium se fait dans un grand recipient plat", B(bay, 0f, .08f), new Vector2(.28f, .28f));
        EquipmentSlot screenSlot = Slot(bay, "sodium-ecran", "Ecran de protection", "l'ecran protege des projections", B(bay, 0f, -.17f), new Vector2(.52f, .12f));
        Slot(bay, "sodium-phenol", "Phenolphtaleine", null, B(bay, -.42f, -.28f), new Vector2(.09f, .09f));
        Slot(bay, "sodium-pince", "Pince", "on ne touche jamais le sodium avec les doigts", B(bay, .42f, -.3f), new Vector2(.18f, .06f));

        st.Configure(dish, jug, phenol, screenSlot, tweezers, jar.GetComponent<ReagentSource>());
        Finish(st, bay, ChemistryRoomObjectives.Experiment.SodiumWater,
            "Le sodium est un metal qui reagit violemment avec l'eau. On travaille derriere un ecran, avec une pince.",
            "2 Na + 2 H2O -> 2 NaOH + H2. Le sodium fond, file sur l'eau en liberant du dihydrogene ; la soude formee rend l'eau basique, donc la phenolphtaleine devient rose.");
    }

    private static Tweezers BuildTweezers(Vector3 p)
    {
        GameObject tool = Obj("Pince metallique", p + Vector3.up * .006f);
        tool.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Quaternion lying = tool.transform.localRotation; tool.transform.localRotation = Quaternion.identity;
        GameObject tongs = PolyPart(tool, "chemistry_set", "clamp_tool", .15f, longAxisUp: true);   // pince du kit Poly Haven
        tool.transform.localRotation = lying;
        if (tongs == null)
        {
            GameObject a = Visual(tool.transform, "Branche", PrimitiveType.Cube, new Vector3(.004f, 0f, 0f), new Vector3(.004f, .15f, .008f), metal); a.transform.localRotation = Quaternion.Euler(0f, 0f, 2f);
            GameObject b = Visual(tool.transform, "Branche", PrimitiveType.Cube, new Vector3(-.004f, 0f, 0f), new Vector3(.004f, .15f, .008f), metal); b.transform.localRotation = Quaternion.Euler(0f, 0f, -2f);
        }
        GameObject tip = new GameObject("Pointe"); tip.transform.SetParent(tool.transform, false); tip.transform.localPosition = new Vector3(0f, .078f, 0f);
        GameObject piece = Visual(tool.transform, "Morceau de sodium", PrimitiveType.Sphere, Vector3.zero, new Vector3(.009f, .006f, .009f), metal);
        piece.SetActive(false);
        BoxCollider col = tool.AddComponent<BoxCollider>(); col.size = new Vector3(.016f, .1f, .01f); col.center = new Vector3(0f, -.025f, 0f);
        MakeGrabbable(tool, .03f);
        Tweezers t = tool.AddComponent<Tweezers>();
        t.ConfigureTip(tip.transform);
        t.Configure(piece);
        return t;
    }

    // ================================================================== 4 - horloge a iode
    private static void BuildIodineClock(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "4 - Horloge a iode", "Deux liquides incolores...\nqui deviennent noirs d'un coup", out IodineClockStation st);

        GameObject whiteTile = Obj("Carreau blanc", B(bay, -.1f, .05f));
        Visual(whiteTile.transform, "Carreau", PrimitiveType.Cube, new Vector3(0f, .004f, 0f), new Vector3(.22f, .008f, .22f), tile).AddComponent<BoxCollider>();
        GameObject watch = Obj("Chronometre", B(bay, .45f, .22f));
        Visual(watch.transform, "Boitier", PrimitiveType.Cube, new Vector3(0f, .04f, 0f), new Vector3(.16f, .08f, .05f), panel);
        TMPro.TextMeshPro screen = Text(watch.transform, "Affichage", "00:00.0", new Vector3(0f, .045f, -.027f), new Vector2(.14f, .05f), .5f, new Color(.6f, 1f, .85f));

        Vessel beaker = Equip(MakeVessel("Becher de melange", "bottle_glassware_beaker_medium", R(3, -.25f, -.2f), .12f, 150f, 80f, true, true, label: "Melange"), "horloge-becher", "Becher");
        Vessel a = Equip(Bottle("Solution A", Sp.KIO3, R(3, -.15f, .2f), 250f, 120f, .17f), "horloge-a", "Solution A");
        Vessel b = Equip(Bottle("Solution B", Sp.NaHSO3Starch, R(3, .15f, .2f), 250f, 120f, .17f), "horloge-b", "Solution B");

        Slot(bay, "horloge-becher", "Becher (sur le carreau)", "on melange dans le becher", B(bay, -.1f, .058f), new Vector2(.12f, .12f));
        Slot(bay, "horloge-a", "Solution A", null, B(bay, -.55f, -.25f), new Vector2(.11f, .11f));
        Slot(bay, "horloge-b", "Solution B", null, B(bay, -.35f, -.25f), new Vector2(.11f, .11f));

        st.Configure(a, b, beaker, screen);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.IodineClock,
            "On melange deux liquides incolores. Rien ne se passe... puis tout devient bleu-noir en une fraction de seconde.",
            "La solution B detruit le diiode des qu'il se forme. Quand B est epuise, le diiode s'accumule et forme avec l'amidon un complexe bleu-noir : le changement est brutal, comme une horloge.");
    }

    // ================================================================== 5 - precipites colores
    private static void BuildPrecipitates(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "5 - Precipites colores", "Une goutte de reactif\net un solide colore apparait", out PrecipitateStation st);

        Vessel[] tubes = Rack("Portoir des sels", R(4, 0f, .2f), new[] { ("CuSO4", Sp.CuSO4), ("FeCl3", Sp.FeCl3), ("Pb(NO3)2", Sp.PbNO3) }, .16f, "precip-portoir", "Portoir des 3 tubes");
        Vessel naoh = Equip(DropperBottle("NaOH (soude)", Sp.NaOH, R(4, -.25f, -.22f)), "precip-naoh", "Compte-gouttes de soude");
        Vessel ki = Equip(DropperBottle("KI", Sp.KI, R(4, .2f, -.22f)), "precip-ki", "Compte-gouttes de KI");

        Slot(bay, "precip-portoir", "Portoir des 3 tubes", "il faut les tubes de sels", B(bay, -.1f, .05f), new Vector2(.2f, .08f));
        Slot(bay, "precip-naoh", "Soude (NaOH)", null, B(bay, -.5f, -.25f), new Vector2(.09f, .09f));
        Slot(bay, "precip-ki", "Iodure (KI)", null, B(bay, .3f, -.25f), new Vector2(.09f, .09f));

        st.Configure(tubes[0], tubes[1], tubes[2], naoh, ki);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.Precipitates,
            "Deux liquides transparents se melangent... et un solide colore apparait : c'est un precipite.",
            "Les ions s'associent pour former un solide qui ne se dissout pas : Cu(OH)2 bleu, Fe(OH)3 rouille, PbI2 jaune d'or. La couleur du precipite permet de reconnaitre l'ion present.");
    }

    // ================================================================== 6 - chou rouge
    private static void BuildCabbage(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "6 - Arc-en-ciel au chou rouge", "Un jus de legume\nqui change de couleur selon le pH", out CabbageStation st);

        Vessel[] tubes = Rack("Portoir des produits", R(5, 0f, .2f), new[] { ("Citron", Sp.Lemon), ("Eau", Sp.Water), ("Bicarbonate", Sp.Bicarb), ("Lessive", Sp.Lessive) }, .16f, "chou-portoir", "Portoir des 4 tubes");
        Vessel juice = Equip(Bottle("Jus de chou rouge", Sp.Cabbage, R(5, 0f, -.2f), 100f, 90f, .15f), "chou-jus", "Jus de chou rouge");

        Slot(bay, "chou-portoir", "Portoir des 4 tubes", null, B(bay, -.05f, .05f), new Vector2(.24f, .08f));
        Slot(bay, "chou-jus", "Jus de chou rouge", "c'est le jus qui sert d'indicateur", B(bay, -.5f, -.25f), new Vector2(.11f, .11f));

        st.Configure(juice, tubes);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.Cabbage,
            "Le jus de chou rouge est un indicateur naturel : sa couleur depend de l'acidite (le pH).",
            "Les pigments du chou (anthocyanes) changent de forme selon le pH : rouge en milieu acide, violet neutre, bleu-vert basique, jaune tres basique. On obtient un arc-en-ciel du plus acide au plus basique.");
    }

    // ================================================================== 7 - feu tricolore
    private static void BuildTrafficLight(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "7 - Feu tricolore", "Vert, rouge, jaune...\non agite : de nouveau vert !", out TrafficLightStation st);

        Vessel flask = Equip(MakeVessel("Erlenmeyer 250 mL", "bottle_glassware_erlenmeyer_flask_medium", R(6, -.25f, -.2f), .16f, 250f, 110f, true, true, label: "Erlen"), "feu-erlen", "Erlenmeyer");
        Vessel solution = Equip(Bottle("Glucose + soude", Sp.GlucoseBase, R(6, -.05f, .2f), 250f, 150f, .17f), "feu-solution", "Solution glucose + soude");
        Vessel indigo = Equip(DropperBottle("Indigo carmin", Sp.Indigo, R(6, .22f, -.22f)), "feu-indigo", "Indigo carmin");

        Slot(bay, "feu-erlen", "Erlenmeyer", "il faut un erlenmeyer : on doit pouvoir l'agiter", B(bay, -.05f, .05f), new Vector2(.14f, .14f));
        Slot(bay, "feu-solution", "Glucose + soude", null, B(bay, -.5f, -.25f), new Vector2(.11f, .11f));
        Slot(bay, "feu-indigo", "Indigo carmin", null, B(bay, .32f, -.25f), new Vector2(.09f, .09f));

        st.Configure(flask, solution, indigo);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.TrafficLight,
            "Un liquide qui passe tout seul du vert au rouge puis au jaune... et redevient vert quand on l'agite.",
            "Le glucose reduit peu a peu l'indigo carmin (vert -> rouge -> jaune). En agitant, l'oxygene de l'air se dissout et re-oxyde l'indicateur : il redevient vert. On peut recommencer plusieurs fois.");
    }

    // ================================================================== 8 - electrolyse de l'eau
    private static void BuildElectrolysis(float cx, float cz)
    {
        Bay bay = NewBay(cx, cz, "8 - Electrolyse de l'eau", "L'electricite casse l'eau en deux gaz\nUne allumette : POP !", out ElectrolysisStation st);

        Vessel tank = MakeVessel("Cuve d'electrolyse", "bottle_glassware_beaker_large", B(bay, -.12f, .08f), .11f, 500f, 300f, false, false, widen: 1.9f, label: "Cuve");
        bay.Fixed.Add(tank.transform);
        Bounds tb = WorldBounds(tank.gameObject);
        float bottom = tb.min.y + .012f;
        Transform[] cols = new Transform[2], tops = new Transform[2], electrodes = new Transform[2];
        string[] gas = { "H2 (-)", "O2 (+)" };
        for (int k = 0; k < 2; k++)
        {
            Vector3 at = new Vector3(tb.center.x + (k == 0 ? -.045f : .045f), bottom, tb.center.z);
            GameObject tube = new GameObject("Tube retourne " + (k == 0 ? "H2" : "O2")); tube.transform.SetParent(tank.transform, true); tube.transform.position = at;
            GameObject model = new GameObject("Tube"); model.transform.SetParent(tube.transform, false);
            GameObject fm = FitModel(model, "bottle_glassware_test_tube_medium", .2f, true);
            model.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
            model.transform.localPosition = new Vector3(0f, .2f, 0f);
            Bounds fb = WorldBounds(fm);
            float w = Mathf.Min(fb.size.x, fb.size.z);
            GameObject pivot = new GameObject("Eau dans le tube"); pivot.transform.SetParent(tube.transform, false); pivot.transform.localPosition = Vector3.zero;
            Visual(pivot.transform, "Colonne", PrimitiveType.Cylinder, new Vector3(0f, .095f, 0f), new Vector3(w * .7f, .095f, w * .7f), MatFor("Eau electrolyse", new Color(.75f, .88f, 1f, .45f), 0f, .9f, true));
            pivot.transform.localScale = new Vector3(1f, .001f, 1f);
            GameObject top = new GameObject("Sommet du tube"); top.transform.SetParent(tube.transform, false); top.transform.localPosition = new Vector3(0f, .205f, 0f);
            GameObject el = Visual(tube.transform, "Electrode graphite", PrimitiveType.Cylinder, new Vector3(0f, .02f, 0f), new Vector3(.006f, .02f, .006f), graphite);
            SmallLabel(tube.transform, gas[k], new Vector3(k == 0 ? -.03f : .03f, .225f, -.02f));
            cols[k] = pivot.transform; tops[k] = top.transform; electrodes[k] = el.transform;
        }

        GameObject gen = Obj("Generateur 6 V", B(bay, .5f, .15f));
        GameObject gm = FitModel(gen, "machine_hot_plate", .2f, false, byLargest: true);
        Bounds gb = WorldBounds(gm);
        BoxCollider gcol = gen.AddComponent<BoxCollider>(); gcol.center = gen.transform.InverseTransformPoint(gb.center); gcol.size = gb.size;
        ChemLabBuilder.SetInteractableLayer(gen);
        GameObject led = Visual(gen.transform, "Voyant", PrimitiveType.Sphere, Vector3.zero, Vector3.one * .015f, MatFor("Voyant generateur", new Color(.25f, .05f, .05f), 0f, .8f));
        led.transform.position = new Vector3(gb.max.x - .03f, gb.max.y + .006f, gb.min.z + .03f);
        TMPro.TextMeshPro volts = Text(gen.transform, "Affichage tension", "0.0 V", Vector3.zero, new Vector2(.1f, .03f), .3f, new Color(.55f, 1f, .8f));
        volts.transform.position = new Vector3(gb.center.x, gb.min.y + gb.size.y * .6f, gb.min.z - .003f);
        SmallLabel(gen.transform, "Generateur (viser + gachette)", new Vector3(0f, .005f, -.16f));
        PowerSupply power = gen.AddComponent<PowerSupply>(); power.Configure(led.GetComponent<Renderer>(), volts);
        Wire("Fil rouge", gb.center + new Vector3(-.05f, gb.extents.y, -gb.extents.z), electrodes[0].position + Vector3.up * .25f, electrodes[0].position, new Color(.85f, .1f, .1f));
        Wire("Fil noir", gb.center + new Vector3(-.08f, gb.extents.y, -gb.extents.z), electrodes[1].position + Vector3.up * .25f, electrodes[1].position, new Color(.08f, .08f, .08f));

        HofmannCell cell = tank.gameObject.AddComponent<HofmannCell>();
        cell.Configure(tank, power, cols[0], cols[1], tops[0], tops[1], electrodes[0], electrodes[1]);
        bay.Fixed.Add(gen.transform);

        Vessel salted = Equip(Bottle("Eau salee (Na2SO4)", Sp.Na2SO4, R(7, 0f, .2f), 250f, 200f, .19f), "electro-eau", "Eau salee");
        Match match = Equip(BuildMatch(R(7, 0f, -.22f)), "electro-allumette", "Allumette");

        Slot(bay, "electro-eau", "Eau salee", "l'eau pure ne conduit pas : il faut de l'eau salee", B(bay, -.6f, -.25f), new Vector2(.12f, .12f));
        Slot(bay, "electro-allumette", "Allumette", null, B(bay, .25f, -.3f), new Vector2(.14f, .05f));

        st.Configure(cell, power, tank, salted, match);
        Finish(st, bay, ChemistryRoomObjectives.Experiment.Electrolysis,
            "Le courant electrique decompose l'eau en deux gaz. L'un des deux brule avec un petit POP.",
            "2 H2O -> 2 H2 + O2. Il se forme deux fois plus de dihydrogene (borne -) que de dioxygene (borne +), comme dans la formule H2O. Le H2 brule avec l'air : POP !");
    }

    private static void Wire(string name, Vector3 from, Vector3 mid, Vector3 to, Color c)
    {
        GameObject go = new GameObject(name); go.transform.SetParent(group, false);
        LineRenderer l = go.AddComponent<LineRenderer>();
        l.useWorldSpace = true; l.widthMultiplier = .005f; l.positionCount = 12;
        for (int i = 0; i < 12; i++) { float t = i / 11f; l.SetPosition(i, Vector3.Lerp(Vector3.Lerp(from, mid, t), Vector3.Lerp(mid, to, t), t)); }
        l.sharedMaterial = MatFor(name, c, 0f, .4f);
        l.shadowCastingMode = ShadowCastingMode.Off;
    }

    private static Match BuildMatch(Vector3 p)
    {
        GameObject tool = Obj("Allumette", p + Vector3.up * .004f);
        tool.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        Visual(tool.transform, "Baton", PrimitiveType.Cube, Vector3.zero, new Vector3(.004f, .1f, .004f), matchWood);
        GameObject head = Visual(tool.transform, "Tete", PrimitiveType.Sphere, new Vector3(0f, .052f, 0f), new Vector3(.007f, .01f, .007f), matchHead);
        GameObject tip = new GameObject("Pointe"); tip.transform.SetParent(tool.transform, false); tip.transform.localPosition = new Vector3(0f, .06f, 0f);
        BoxCollider col = tool.AddComponent<BoxCollider>(); col.size = new Vector3(.012f, .1f, .012f);
        MakeGrabbable(tool, .01f);
        Match m = tool.AddComponent<Match>();
        m.ConfigureTip(tip.transform);
        m.Configure(head.transform);
        return m;
    }

    /// <summary>Portoir apporte d'un bloc : les tubes (deja remplis et etiquetes) font partie du portoir.</summary>
    private static Vessel[] Rack(string name, Vector3 p, (string label, Sp sp)[] contents, float tubeHeight, string id, string display)
    {
        const float spacing = .05f;
        int count = contents.Length;
        GameObject rack = Obj(name, p);
        float w = count * spacing + .04f;
        // portoir en bois du kit Poly Haven (repli sur des planches si le modele manque)
        if (PolyPart(rack, "chemistry_set", "test_tube_stand_a", w) == null)
        {
            Visual(rack.transform, "Planche haute", PrimitiveType.Cube, new Vector3(0f, .07f, 0f), new Vector3(w, .012f, .05f), wood);
            Visual(rack.transform, "Planche basse", PrimitiveType.Cube, new Vector3(0f, .006f, 0f), new Vector3(w, .012f, .06f), wood);
        }
        BoxCollider c = rack.AddComponent<BoxCollider>(); c.center = new Vector3(0f, .04f, 0f); c.size = new Vector3(w, .08f, .06f);
        var tubes = new Vessel[count];
        for (int i = 0; i < count; i++)
        {
            float x = -((count - 1) * spacing) * .5f + i * spacing;
            tubes[i] = MakeVessel("Tube " + contents[i].label, "bottle_glassware_test_tube_medium", p + new Vector3(x, .013f, 0f), tubeHeight, 15f, 12f, false, false, label: contents[i].label, labelBelow: true, fill: contents[i].sp, fillMl: 5f);
            tubes[i].transform.SetParent(rack.transform, true);
            foreach (Collider col in tubes[i].GetComponents<Collider>()) Object.DestroyImmediate(col);
        }
        MakeGrabbable(rack, .3f);
        rack.AddComponent<Equipment>().Configure(id, display);
        return tubes;
    }

    // ================================================================== briques communes
    private static Transform Bench(string name, float cx, float cz, float width, string title, string subtitle)
    {
        GameObject cube = ChemLabBuilder.Cube("Paillasse " + name, new Vector3(cx, .86f, cz), new Vector3(width, .18f, 1f), new Color(.12f, .29f, .35f), true);
        Benches.Add(cube.transform);
        ChemLabBuilder.CreateStationSign(title, subtitle, new Vector3(cx, 2.55f, cz + .7f), Mathf.Min(width, 3.8f));
        GameObject spot = new GameObject("Spot " + name, typeof(Light)); spot.transform.SetParent(group, false);
        spot.transform.localPosition = new Vector3(cx, 3.4f, cz - .3f); spot.transform.localRotation = Quaternion.Euler(80f, 0f, 0f);
        Light l = spot.GetComponent<Light>(); l.type = LightType.Spot; l.spotAngle = 75f; l.range = 5f; l.intensity = 6f; l.color = new Color(1f, .97f, .92f); l.shadows = LightShadows.None;
        GameObject areaObj = Obj("Zone " + name, new Vector3(cx, 0f, cz - .9f));
        return areaObj.transform;
    }

    /// <summary>Fiche de protocole lumineuse posee debout au fond de la paillasse.</summary>
    private static TMPro.TextMeshPro Board(float x, float cz, float width)
    {
        GameObject b = Obj("Fiche de protocole", new Vector3(x, Top, cz + .42f));
        Visual(b.transform, "Pupitre", PrimitiveType.Cube, new Vector3(0f, .3f, .01f), new Vector3(width, .52f, .02f), panel);
        Visual(b.transform, "Pied", PrimitiveType.Cube, new Vector3(0f, .02f, .02f), new Vector3(width * .6f, .04f, .1f), panel);
        TMPro.TextMeshPro t = Text(b.transform, "Protocole", "", new Vector3(0f, .3f, -.012f), new Vector2(width - .06f, .48f), .32f, Color.white);
        t.alignment = TMPro.TextAlignmentOptions.TopLeft;
        t.fontSizeMax = .3f; t.fontSizeMin = .1f;
        return t;
    }

    private static Vessel Bottle(string name, Sp s, Vector3 p, float capacity = 100f, float fillMl = 80f, float height = .14f)
        => MakeVessel("Flacon " + name, "bottle_glassware_reagent_bottle_medium", p, height, capacity, 120f, true, true, label: name, fill: s, fillMl: fillMl);

    private static Vessel DropperBottle(string name, Sp s, Vector3 p)
    {
        Vessel v = MakeVessel("Flacon compte-gouttes " + name, "bottle_glassware_reagent_bottle_medium", p, .085f, 30f, 25f, true, true, drops: true, label: name, fill: s, fillMl: 25f);
        // pipette compte-gouttes plantee dans le col (decor)
        Transform mouth = v.transform.Find("Ouverture");
        GameObject dropper = new GameObject("Pipette compte-gouttes");
        dropper.transform.SetParent(v.transform, false);
        dropper.transform.position = mouth.position - Vector3.up * .025f;
        FitModel(dropper, "bottle_dropper", .07f, false);
        return v;
    }

    private static Vessel MakeVessel(string name, string file, Vector3 p, float height, float capacity, float emptyMass, bool grab, bool pour,
        bool drops = false, bool graduated = false, bool waste = false, float widen = 1f, string label = null, Sp? fill = null, float fillMl = 0f, bool glass = true, bool labelBelow = false)
    {
        GameObject go = Obj(name, p);
        GameObject model = FitModel(go, file, height, glass);
        if (widen != 1f)
        {
            // elargir en repere monde (les FBX sont tournes) via un parent intermediaire
            GameObject shape = new GameObject("Forme elargie"); shape.transform.SetParent(go.transform, false);
            model.transform.SetParent(shape.transform, true);
            shape.transform.localScale = new Vector3(widen, 1f, widen);
            Recenter(go, shape);
            model = shape;
        }
        Bounds b = WorldBounds(model);
        Shape sh = Shapes.TryGetValue(file, out Shape found) ? found : new Shape(.8f, .05f, .7f, .3f, .6f);
        float width = Mathf.Min(b.size.x, b.size.z), h = b.size.y;
        float baseY = b.min.y - p.y;

        // liquide : pivot au fond, echelle Y 0..1
        GameObject pivot = new GameObject("Niveau de liquide"); pivot.transform.SetParent(go.transform, false);
        pivot.transform.localPosition = new Vector3(0f, baseY + sh.B * h, 0f);
        float full = sh.H * h, d = sh.D * width;
        GameObject liq = Visual(pivot.transform, "Liquide", PrimitiveType.Cylinder, new Vector3(0f, full * .5f, 0f), new Vector3(d, full * .5f, d), liquid);
        pivot.transform.localScale = new Vector3(1f, .001f, 1f);
        // depot de precipite et poudre non dissoute
        GameObject layerPivot = new GameObject("Depot"); layerPivot.transform.SetParent(go.transform, false);
        layerPivot.transform.localPosition = pivot.transform.localPosition + Vector3.up * .0005f;
        GameObject layer = Visual(layerPivot.transform, "Precipite", PrimitiveType.Cylinder, new Vector3(0f, full * .5f, 0f), new Vector3(d * .98f, full * .5f, d * .98f), MatFor("Precipite", Color.white, 0f, .15f));
        layerPivot.transform.localScale = new Vector3(1f, .001f, 1f); layerPivot.SetActive(false);
        GameObject pile = Visual(go.transform, "Poudre au fond", PrimitiveType.Sphere, pivot.transform.localPosition + Vector3.up * .002f, new Vector3(d * .55f, d * .16f, d * .55f), powder);
        pile.SetActive(false);

        // ouverture
        GameObject mouth = new GameObject("Ouverture"); mouth.transform.SetParent(go.transform, false);
        mouth.transform.localPosition = new Vector3(0f, baseY + h - .004f, 0f);
        float mouthR = Mathf.Max(.006f, sh.M * width);
        mouth.AddComponent<Mouth>().Configure(mouthR, sh.Depth * h);

        // colliders : fond + parois (on peut plonger un outil dedans)
        OpenColliders(go, new Vector3(0f, baseY, 0f), width * .5f, h, drops || file.Contains("reagent") || file.Contains("wash") || file.Contains("plastic"));

        TMPro.TextMeshPro reading = null;
        if (graduated)
            reading = Text(go.transform, "Lecture du volume", "0.0 mL", new Vector3(0f, baseY + h * .55f, -width * .5f - .004f), new Vector2(.09f, .025f), .2f, new Color(.7f, 1f, .9f));
        if (!string.IsNullOrEmpty(label))
            SmallLabel(go.transform, label, new Vector3(0f, labelBelow ? baseY + h * .3f : baseY + h * (graduated ? .3f : .42f), -width * .5f - .004f), true);

        Vessel v = go.AddComponent<Vessel>();
        v.Configure(name, capacity, emptyMass, pivot.transform, liq.GetComponent<Renderer>(), pile.transform, layerPivot.transform, layer.GetComponent<Renderer>(), waste, graduated, reading);
        if (grab) MakeGrabbable(go, .05f + capacity / 1000f);
        if (pour) go.AddComponent<PourSpout>().Configure(mouthR * .95f, drops ? 1f : Mathf.Clamp(capacity / 4f, 6f, 60f), drops);
        if (fill.HasValue && fillMl > 0f) go.AddComponent<InitialContents>().Configure(fill.Value, fillMl);
        return v;
    }

    private static void OpenColliders(GameObject go, Vector3 baseLocal, float radius, float height, bool closed)
    {
        if (closed)
        {
            CapsuleCollider c = go.AddComponent<CapsuleCollider>(); c.direction = 1; c.radius = radius * .9f; c.height = Mathf.Max(height, radius * 2f); c.center = baseLocal + Vector3.up * height * .5f;
            return;
        }
        BoxCollider bottom = go.AddComponent<BoxCollider>(); bottom.center = baseLocal + Vector3.up * .005f; bottom.size = new Vector3(radius * 1.8f, .01f, radius * 1.8f);
        for (int i = 0; i < 8; i++)
        {
            GameObject wall = new GameObject("Paroi " + i); wall.transform.SetParent(go.transform, false);
            float a = i * 45f;
            wall.transform.localRotation = Quaternion.Euler(0f, a, 0f);
            wall.transform.localPosition = baseLocal + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, height * .5f, radius * .92f);
            BoxCollider w = wall.AddComponent<BoxCollider>(); w.size = new Vector3(radius * .85f, height, .004f);
        }
    }

    private static void MakeGrabbable(GameObject go, float mass)
    {
        Rigidbody rb = go.AddComponent<Rigidbody>();
        rb.mass = mass; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        XRGrabInteractable g = go.AddComponent<XRGrabInteractable>();
        g.movementType = XRBaseInteractable.MovementType.Instantaneous;
        g.useDynamicAttach = true;
        g.throwOnDetach = false;
    }

    private static void SourceMouth(GameObject holder, GameObject model, Sp s, string text)
    {
        Bounds b = WorldBounds(model);
        BoxCollider c = holder.AddComponent<BoxCollider>(); c.center = holder.transform.InverseTransformPoint(b.center); c.size = b.size;
        GameObject mouth = new GameObject("Ouverture"); mouth.transform.SetParent(holder.transform, false);
        mouth.transform.position = new Vector3(b.center.x, b.max.y + .01f, b.center.z);
        mouth.AddComponent<Mouth>().Configure(Mathf.Max(.03f, Mathf.Min(b.size.x, b.size.z) * .45f), b.size.y * .6f);
        holder.AddComponent<ReagentSource>().Configure(s, text);
        SmallLabel(holder.transform, text, new Vector3(0f, b.size.y * .45f, -Mathf.Min(b.size.x, b.size.z) * .5f - .004f), true);
    }

    // ------------------------------------------------------------------ objets, modeles, textes
    private static GameObject Obj(string name, Vector3 local)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(group, false);
        go.transform.localPosition = local;
        return go;
    }

    private static GameObject Visual(Transform parent, string name, PrimitiveType type, Vector3 local, Vector3 scale, Material m)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local; go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    /// <summary>Modele importe mis a la hauteur voulue, base posee sur le support, centre sur son axe.</summary>
    private static GameObject FitModel(GameObject holder, string file, float size, bool glassy, bool byLargest = false)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + file + ".fbx");
        if (prefab == null) { Debug.LogWarning("[Manip] modele introuvable " + file); return holder; }
        GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        m.name = "Modele - " + file;
        m.transform.SetParent(holder.transform, false);
        m.transform.localPosition = Vector3.zero; m.transform.localRotation = prefab.transform.localRotation; m.transform.localScale = prefab.transform.localScale;
        Bounds b = WorldBounds(m);
        float reference = byLargest ? Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z)) : b.size.y;
        if (reference > 1e-5f) m.transform.localScale *= size / reference;
        Recenter(holder, m);
        if (glassy) foreach (Renderer r in m.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = glass;
        foreach (Collider c in m.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return m;
    }

    private static GameObject PolyModel(GameObject holder, string id, float height)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PolyHaven + id + "/" + id + "_1k.fbx");
        if (prefab == null) { Debug.LogWarning("[Manip] Poly Haven introuvable " + id); return holder; }
        GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        m.transform.SetParent(holder.transform, false);
        Material mat = ChemLabDecor.PolyHavenMaterial(id);
        foreach (Renderer r in m.GetComponentsInChildren<Renderer>()) { var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = mat; r.sharedMaterials = mats; }
        foreach (Collider c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        Bounds b = WorldBounds(m);
        if (b.size.y > 1e-5f) m.transform.localScale *= height / b.size.y;
        Recenter(holder, m);
        return m;
    }

    /// <summary>
    /// Une seule piece d'un modele Poly Haven a plusieurs objets (ex. le portoir du "chemistry_set") :
    /// les autres pieces sont supprimees, la piece est couchee sur son axe long si demande puis mise a la taille.
    /// </summary>
    private static GameObject PolyPart(GameObject holder, string id, string part, float longSize, bool longAxisUp = false)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PolyHaven + id + "/" + id + "_1k.fbx");
        if (prefab == null) { Debug.LogWarning("[Manip] Poly Haven introuvable " + id); return null; }
        GameObject m = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PrefabUtility.UnpackPrefabInstance(m, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        Transform keep = null;
        foreach (Transform t in m.GetComponentsInChildren<Transform>(true)) if (t.name == id + "_" + part || t.name == part) { keep = t; break; }
        if (keep == null) { Debug.LogWarning("[Manip] piece introuvable " + part); Object.DestroyImmediate(m); return null; }
        keep.SetParent(null, true);
        Object.DestroyImmediate(m);
        foreach (Transform t in new List<Transform>(keep.GetComponentsInChildren<Transform>(true)))
            if (t != keep && t != null && t.GetComponent<Renderer>() == null && t.childCount == 0) Object.DestroyImmediate(t.gameObject);
        GameObject pivot = new GameObject("Modele " + part);
        pivot.transform.SetParent(holder.transform, false);
        keep.SetParent(pivot.transform, true);
        keep.localPosition = Vector3.zero;
        Material mat = ChemLabDecor.PolyHavenMaterial(id);
        foreach (Renderer r in keep.GetComponentsInChildren<Renderer>()) { var mats = r.sharedMaterials; for (int i = 0; i < mats.Length; i++) mats[i] = mat; r.sharedMaterials = mats; r.shadowCastingMode = ShadowCastingMode.Off; }
        foreach (Collider c in keep.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        // axe long : couche a l'horizontale le long de X (portoir) ou debout le long de Y (outil)
        Bounds b = LocalBounds(pivot.transform, keep.gameObject);
        Vector3 size = b.size;
        Vector3 axis = size.x >= size.y && size.x >= size.z ? Vector3.right : size.y >= size.z ? Vector3.up : Vector3.forward;
        if (!longAxisUp && axis == Vector3.forward) keep.RotateAround(pivot.transform.TransformPoint(b.center), pivot.transform.up, 90f);
        if (!longAxisUp && axis == Vector3.up) keep.RotateAround(pivot.transform.TransformPoint(b.center), pivot.transform.forward, 90f);
        if (longAxisUp && axis != Vector3.up) keep.RotateAround(pivot.transform.TransformPoint(b.center), axis == Vector3.right ? pivot.transform.forward : pivot.transform.right, 90f);
        b = LocalBounds(pivot.transform, keep.gameObject);
        float longest = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (longest > 1e-5f) keep.localScale *= longSize / longest;
        b = LocalBounds(pivot.transform, keep.gameObject);
        keep.localPosition -= longAxisUp ? b.center : new Vector3(b.center.x, b.min.y, b.center.z);
        return pivot;
    }

    private static Bounds LocalBounds(Transform space, GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        bool first = true; Bounds lb = new Bounds();
        foreach (Renderer r in rs)
        {
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 l = space.InverseTransformPoint(c);
                if (first) { lb = new Bounds(l, Vector3.zero); first = false; } else lb.Encapsulate(l);
            }
        }
        return lb;
    }

    private static void Recenter(GameObject holder, GameObject model)
    {
        Bounds b = WorldBounds(model);
        model.transform.position += holder.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    private static TMPro.TextMeshPro Text(Transform parent, string name, string text, Vector3 local, Vector2 size, float fontMax, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        TMPro.TextMeshPro t = go.AddComponent<TMPro.TextMeshPro>();
        if (TMPro.TMP_Settings.defaultFontAsset != null) t.font = TMPro.TMP_Settings.defaultFontAsset;
        t.rectTransform.sizeDelta = size;
        t.enableAutoSizing = true; t.fontSizeMin = .01f; t.fontSizeMax = fontMax;
        t.alignment = TMPro.TextAlignmentOptions.Center;
        t.richText = true; t.textWrappingMode = TMPro.TextWrappingModes.Normal;
        t.color = color; t.text = text;
        return t;
    }

    private static void SmallLabel(Transform parent, string text, Vector3 local, bool onObject = false)
    {
        TMPro.TextMeshPro t = Text(parent, "Etiquette " + text, text, local, onObject ? new Vector2(.08f, .022f) : new Vector2(.2f, .03f), onObject ? .16f : .2f, onObject ? new Color(.08f, .1f, .14f) : new Color(.85f, .95f, 1f));
        if (onObject)
        {
            GameObject bg = Visual(t.transform, "Papier", PrimitiveType.Quad, new Vector3(0f, 0f, .0008f), new Vector3(.084f, .024f, 1f), MatFor("Etiquette papier", new Color(.96f, .95f, .9f), 0f, .1f));
            bg.transform.localRotation = Quaternion.identity;
        }
    }

    // ------------------------------------------------------------------ maillages proceduraux
    private static Mesh TorusMesh(float radius, float tube)
    {
        const int seg = 20, side = 8;
        var v = new List<Vector3>(); var tris = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg; Vector3 c = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            for (int j = 0; j <= side; j++)
            {
                float b = j * Mathf.PI * 2f / side;
                v.Add(c + (c.normalized * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b)) * tube);
            }
        }
        for (int i = 0; i < seg; i++) for (int j = 0; j < side; j++)
        {
            int a = i * (side + 1) + j, b = a + side + 1;
            tris.AddRange(new[] { a, b, a + 1, b, b + 1, a + 1 });
        }
        return SaveMesh("Boucle anse", v, tris);
    }

    private static Mesh HelixMesh(float radius, float tube, float length, float turns)
    {
        const int side = 6; int seg = Mathf.CeilToInt(turns * 24);
        var v = new List<Vector3>(); var tris = new List<int>();
        for (int i = 0; i <= seg; i++)
        {
            float t = i / (float)seg, a = t * turns * Mathf.PI * 2f;
            Vector3 c = new Vector3(Mathf.Cos(a) * radius, t * length, Mathf.Sin(a) * radius);
            Vector3 tangent = new Vector3(-Mathf.Sin(a) * radius * turns * Mathf.PI * 2f, length, Mathf.Cos(a) * radius * turns * Mathf.PI * 2f).normalized;
            Vector3 n1 = Vector3.Cross(tangent, Vector3.up).normalized, n2 = Vector3.Cross(tangent, n1);
            for (int j = 0; j <= side; j++) { float b = j * Mathf.PI * 2f / side; v.Add(c + (n1 * Mathf.Cos(b) + n2 * Mathf.Sin(b)) * tube); }
        }
        for (int i = 0; i < seg; i++) for (int j = 0; j < side; j++)
        {
            int a = i * (side + 1) + j, b = a + side + 1;
            tris.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
        }
        return SaveMesh("Spirale cuivre", v, tris);
    }

    private static Mesh SaveMesh(string name, List<Vector3> v, List<int> t)
    {
        string path = MatDir + "/" + name + ".asset";
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); }
        m.Clear(); m.name = name; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ materiaux
    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/Materials", "Manip");
        glass = MatFor("Verre", new Color(.78f, .92f, 1f, .22f), 0f, .95f, true);
        liquid = MatFor("Liquide", new Color(.8f, .9f, 1f, .4f), 0f, .9f, true);
        powder = MatFor("Poudre blanche", new Color(.97f, .97f, .95f), 0f, .15f);
        metal = MatFor("Metal argente", new Color(.86f, .87f, .9f), 1f, .85f);
        copper = MatFor("Cuivre", new Color(.85f, .45f, .25f), 1f, .7f);
        bakelite = MatFor("Bakelite", new Color(.08f, .08f, .09f), 0f, .5f);
        plexi = MatFor("Plexiglas", new Color(.85f, .95f, 1f, .2f), 0f, .95f, true);
        wood = MatFor("Bois portoir", new Color(.62f, .45f, .28f), 0f, .35f);
        panel = MatFor("Pupitre sombre", new Color(.05f, .09f, .13f), .3f, .5f);
        tile = MatFor("Carreau blanc", new Color(.97f, .97f, .97f), 0f, .6f);
        tray = MatFor("Bac de retention", new Color(.82f, .84f, .86f), 0f, .4f);
        slotMat = MatFor("Emplacement materiel", new Color(1f, .85f, .25f, .5f), 0f, .3f, true);
        redButton = MatFor("Bouton rouge", new Color(.85f, .1f, .1f), 0f, .7f);
        matchWood = MatFor("Bois allumette", new Color(.86f, .72f, .5f), 0f, .2f);
        matchHead = MatFor("Tete allumette", new Color(.6f, .08f, .05f), 0f, .3f);
        graphite = MatFor("Graphite", new Color(.12f, .12f, .13f), .2f, .3f);
    }

    private static Material MatFor(string name, Color c, float metallic, float smooth, bool transparent = false)
    {
        string path = MatDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
        if (transparent)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.renderQueue = (int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D SoftDot()
    {
        string path = MatDir + "/Point doux.png";
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null)
        {
            const int n = 64; var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n * .5f, n * .5f)) / (n * .5f);
                float a = Mathf.Clamp01(1f - d); a = a * a * (3f - 2f * a);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path); imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material ParticleMat(string name, bool additive)
    {
        string path = MatDir + "/" + name + ".mat";
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", SoftDot());
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material ParticleLit()
    {
        string path = MatDir + "/Particules mousse.mat";
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Simple Lit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", SoftDot());
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material StreamMat()
    {
        string path = MatDir + "/Jet de liquide.mat";
        Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }
}
