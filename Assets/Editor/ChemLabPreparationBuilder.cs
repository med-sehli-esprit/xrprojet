using ChemLab;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Construit les postes de preparation (06 solution NaOH, 07 burette, 08 pH-metre)
/// et l'experience de calorimetrie (09) dans l'annexe chimie de Station.unity.
/// Les modeles viennent du pack CC0 "Lab Assets" (MilkAndBanana) importe dans Assets/Imported.
/// </summary>
public static class ChemLabPreparationBuilder
{
    private const string Models = "Assets/Imported/ChemLabModels/Lab Assets/FBX/All/";
    private const float BenchTop = .95f;
    private const float EastYaw = 90f;    // panneaux lisibles depuis l'interieur (cote -X)
    private const float WestYaw = -90f;   // panneaux lisibles depuis l'interieur (cote +X)

    public sealed class Context
    {
        public readonly Transform Root;
        public readonly PreparationManager Manager;
        public readonly ChemistryRoomObjectives Objectives;
        public Context(Transform root, PreparationManager manager, ChemistryRoomObjectives objectives) { Root = root; Manager = manager; Objectives = objectives; }
    }

    private static Context ctx;

    public static SolutionRecord BuildSolutionPreparation(Context context)
    {
        ctx = context;
        GameObject recordObject = Holder("Fiche de preparation (SolutionRecord)", new Vector3(8.6f, 0f, 0f));
        SolutionRecord record = recordObject.AddComponent<SolutionRecord>();
        if (ctx.Manager != null) ctx.Manager.ConfigureSolutions(record);
        BuildNaOHStation(record);
        BuildBuretteStation(record);
        // 08 construit contre le mur ouest puis deplace a cote du 07 (mur est) : les trois postes de preparation
        // des solutions se suivent, a deux pas de la paillasse de titrage.
        int first08 = ChemLabBuilder.ChildCount;
        BuildPhMeterStation(record);
        ChemLabBuilder.MoveNewChildren(first08, new Vector3(-9.3f, 0f, -2f), 180f, new Vector3(9.3f, 0f, 6f));
        return record;
    }

    // ---------- Poste 06 : solution de NaOH ----------
    private static void BuildNaOHStation(SolutionRecord record)
    {
        Bench("Paillasse preparation NaOH", new Vector3(9.3f, .86f, -2f));
        ChemLabBuilder.CreateStationSign("06 - SOLUTION DE NaOH", "Pesee 0,400 g, fiole jaugee 100 mL\nAjuster au trait, homogeneiser, etiqueter", new Vector3(10.8f, 2.55f, -2f), 3.3f, EastYaw);
        ChemistryReadout readout = ChemLabBuilder.CreateReadoutPanel("Balance et fiole jaugee", new Vector3(10.8f, 3.55f, -2f), 3.3f, .85f, EastYaw);

        GameObject stationObject = Holder("Poste 06 - NaOHSolutionStation", new Vector3(9.3f, BenchTop, -2f));
        NaOHSolutionStation station = stationObject.AddComponent<NaOHSolutionStation>();
        station.ConfigureBase(record, readout, ctx.Objectives, ctx.Manager);

        // Rangee arriere : verre de montre, balance, fiole, etiquettes
        Action(Model("Verres de montre", "dish_watch_glass", new Vector3(9.8f, BenchTop, -3.4f), .14f), station, (int)NaOHSolutionStation.Step.PlaceWatchGlass, "Verre de montre");
        GameObject balance = Model("Balance de precision", "machine_electronic_scale", new Vector3(9.75f, BenchTop, -2.65f), .42f);
        Action(balance, station, (int)NaOHSolutionStation.Step.Tare, "Balance");
        float plateY = TopOf(balance);
        GameObject glassOnPlate = Model("Verre de montre sur la balance", "dish_watch_glass", new Vector3(9.75f, plateY, -2.65f), .14f);
        GameObject pile = ChemLabBuilder.Primitive("Pastilles NaOH pesees", new Vector3(9.75f, plateY + .015f, -2.65f), new Vector3(.07f, .012f, .07f), new Color(.96f, .96f, .93f), false);
        RemoveCollider(pile); pile.transform.SetParent(glassOnPlate.transform, true);

        GameObject flipPivot = Holder("Fiole jaugee 100 mL (pivot)", new Vector3(9.75f, BenchTop + .2f, -1.6f));
        GameObject flaskBase = new GameObject("Fiole jaugee - base");
        flaskBase.transform.SetParent(flipPivot.transform, false); flaskBase.transform.localPosition = new Vector3(0f, -.2f, 0f);
        FitModel(flaskBase, "bottle_glassware_volumetric_flask_medium", .4f, true);
        Transform liquid = LiquidPivot(flaskBase.transform, new Vector3(0f, .012f, 0f), .13f, .09f, new Color(.75f, .9f, 1f, .45f));
        Action(flipPivot, station, (int)NaOHSolutionStation.Step.Homogenize, null);
        ChemistryReadout flaskLabel = ChemLabBuilder.CreateReadoutPanel("Etiquette de la fiole", new Vector3(9.45f, 1.62f, -1.6f), .75f, .34f, EastYaw);
        Action(Model("Rouleau d'etiquettes", "misc_tape", new Vector3(9.8f, BenchTop, -.7f), .1f), station, (int)NaOHSolutionStation.Step.LabelFlask, "Etiquettes");

        // Rangee avant (cote joueur) : NaOH, spatule, recuperation, entonnoir, pissette, compte-gouttes
        Action(Model("Flacon NaOH en pastilles", "bottle_plastic_bottle_medium", new Vector3(8.65f, BenchTop, -3.4f), .22f), station, (int)NaOHSolutionStation.Step.AddNaOH, "NaOH pastilles");
        Action(Model("Spatule", "misc_spatula", new Vector3(8.65f, BenchTop, -2.95f), .2f), station, (int)NaOHSolutionStation.Step.RemoveNaOH, "Spatule");
        Action(Model("Becher de recuperation NaOH", "bottle_glassware_beaker_large", new Vector3(8.65f, BenchTop, -2.45f), .2f, true), station, (int)NaOHSolutionStation.Step.Restart, "Recuperation");
        Action(Model("Entonnoir", "funnel_buret", new Vector3(8.65f, BenchTop, -1.9f), .16f), station, (int)NaOHSolutionStation.Step.Transfer, "Entonnoir");
        Action(Model("Pissette eau distillee", "misc_wash_bottle", new Vector3(8.65f, BenchTop, -1.3f), .24f), station, (int)NaOHSolutionStation.Step.AddWater, "Eau distillee");
        Action(Model("Compte-gouttes eau distillee", "bottle_dropper", new Vector3(8.65f, BenchTop, -.7f), .16f), station, (int)NaOHSolutionStation.Step.AdjustToMark, "Compte-gouttes");

        glassOnPlate.SetActive(false);
        station.ConfigureVisuals(glassOnPlate, pile.transform, flipPivot.transform, liquid, flaskLabel);
        EditorUtility.SetDirty(station);
    }

    // ---------- Poste 07 : burette ----------
    private static void BuildBuretteStation(SolutionRecord record)
    {
        Bench("Paillasse preparation burette", new Vector3(9.3f, .86f, 2f));
        ChemLabBuilder.CreateStationSign("07 - BURETTE", "Rincer eau puis solution, remplir\nChasser la bulle, ajuster le zero", new Vector3(10.8f, 2.55f, 2f), 3.3f, EastYaw);
        ChemistryReadout readout = ChemLabBuilder.CreateReadoutPanel("Etat de la burette", new Vector3(10.8f, 3.55f, 2f), 3.3f, .85f, EastYaw);

        GameObject stationObject = Holder("Poste 07 - BuretteSetupStation", new Vector3(9.3f, BenchTop, 2f));
        BuretteSetupStation station = stationObject.AddComponent<BuretteSetupStation>();
        station.ConfigureBase(record, readout, ctx.Objectives, ctx.Manager);

        Model("Support de burette", "heating_equipment_iron_stand", new Vector3(9.95f, BenchTop, 2.2f), 1.05f);
        // pince a mi-hauteur : le haut du tube (trait du zero) reste degage pour la lecture du menisque
        Model("Pince a burette", "clamp_titration_clamp_dual", new Vector3(9.75f, 1.45f, 2.2f), .22f);
        Model("Becher sous la burette", "bottle_glassware_beaker_small", new Vector3(9.6f, BenchTop, 2.2f), .13f, true);

        // Burette construite dans un repere non mis a l'echelle : 50 mL sur 60 cm sous le trait du zero
        GameObject burette = Holder("Burette de preparation", new Vector3(9.6f, 0f, 2.2f));
        Part(burette, "Tube gradue", PrimitiveType.Cylinder, new Vector3(0f, 1.555f, 0f), new Vector3(.06f, .375f, .06f), new Color(.8f, .92f, 1f, .22f), true);
        GameObject zero = Part(burette, "Trait du zero", PrimitiveType.Cube, new Vector3(0f, 1.85f, 0f), new Vector3(.075f, .004f, .075f), new Color(.05f, .05f, .08f), false);
        zero.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);   // avant du trait vers le mur : la camera se place cote joueur
        for (int ml = 5; ml <= 50; ml += 5)
            Part(burette, "Graduation " + ml + " mL", PrimitiveType.Cube, new Vector3(0f, 1.85f - ml * BuretteSetupStation.MetresPerMl, 0f), new Vector3(.068f, .002f, .068f), new Color(.25f, .25f, .3f), false);
        GameObject column = Part(burette, "Colonne de NaOH", PrimitiveType.Cylinder, new Vector3(0f, 1.55f, 0f), new Vector3(.045f, .3f, .045f), new Color(.45f, .68f, .92f, .78f), true);   // teinte marquee : le menisque se detache du tube
        Part(burette, "Pointe de la burette", PrimitiveType.Cylinder, new Vector3(0f, 1.13f, 0f), new Vector3(.015f, .03f, .015f), new Color(.8f, .92f, 1f, .3f), true);
        GameObject bubble = Part(burette, "Bulle d'air", PrimitiveType.Sphere, new Vector3(0f, 1.17f, 0f), new Vector3(.02f, .02f, .02f), Color.white, false);

        GameObject tap = Holder("Robinet de la burette", new Vector3(9.6f, 1.2f, 2.2f));
        Part(tap, "Cle du robinet", PrimitiveType.Cube, Vector3.zero, new Vector3(.1f, .025f, .025f), new Color(.15f, .2f, .25f), false);
        Action(tap, station, (int)BuretteSetupStation.Step.PurgeBubble, null, .12f);

        Action(Model("Pissette eau distillee (burette)", "misc_wash_bottle", new Vector3(8.65f, BenchTop, .9f), .24f), station, (int)BuretteSetupStation.Step.RinseWater, "Eau distillee");
        Action(Model("Fiole de NaOH preparee", "bottle_glassware_reagent_bottle_medium", new Vector3(8.65f, BenchTop, 1.5f), .22f), station, (int)BuretteSetupStation.Step.RinseSolution, "NaOH preparee");
        Action(Model("Entonnoir a burette", "funnel_buret", new Vector3(8.65f, BenchTop, 2.1f), .16f), station, (int)BuretteSetupStation.Step.Fill, "Remplissage");
        GameObject magnifier = Model("Loupe de lecture", "misc_magnifying_glass", new Vector3(8.65f, BenchTop, 2.7f), .16f);
        Action(magnifier, station, (int)BuretteSetupStation.Step.AdjustZero, "Lecture du zero");
        Action(Model("Becher de vidange", "bottle_glassware_beaker_large", new Vector3(8.65f, BenchTop, 3.35f), .2f, true), station, (int)BuretteSetupStation.Step.Empty, "Vidange");

        GameObject cameraObject = Holder("Camera lecture du menisque", new Vector3(9.28f, 1.85f, 2.2f));
        Camera readingCamera = cameraObject.AddComponent<Camera>();
        readingCamera.fieldOfView = 28f; readingCamera.nearClipPlane = .02f; readingCamera.depth = 5f; readingCamera.enabled = false;
        BuretteZeroCommand command = stationObject.AddComponent<BuretteZeroCommand>();
        command.Configure(readingCamera);

        station.ConfigureVisuals(column.transform, zero.transform, bubble, command);
        EditorUtility.SetDirty(station); EditorUtility.SetDirty(command);
    }

    // ---------- Poste 08 : etalonnage du pH-metre ----------
    private static void BuildPhMeterStation(SolutionRecord record)
    {
        Bench("Paillasse etalonnage pH-metre", new Vector3(-9.3f, .86f, -2f));
        ChemLabBuilder.CreateStationSign("08 - ETALONNAGE DU pH-METRE", "Rincer l'electrode entre chaque solution\nTampon pH 7 puis tampon pH 4", new Vector3(-10.8f, 2.55f, -2f), 3.3f, WestYaw);
        ChemistryReadout readout = ChemLabBuilder.CreateReadoutPanel("pH-metre", new Vector3(-10.8f, 3.55f, -2f), 3.3f, .85f, WestYaw);

        GameObject stationObject = Holder("Poste 08 - PhMeterCalibrationStation", new Vector3(-9.3f, BenchTop, -2f));
        PhMeterCalibrationStation station = stationObject.AddComponent<PhMeterCalibrationStation>();
        station.ConfigureBase(record, readout, ctx.Objectives, ctx.Manager);

        ChemLabBuilder.Cube("Boitier pH-metre", new Vector3(-9.85f, 1.02f, -2f), new Vector3(.3f, .14f, .4f), new Color(.12f, .16f, .2f), false);
        ChemLabBuilder.Cube("Ecran pH-metre", new Vector3(-9.69f, 1.06f, -2f), new Vector3(.01f, .07f, .22f), new Color(.3f, .9f, .75f), false);
        Model("Support d'electrode", "heating_equipment_iron_stand", new Vector3(-9.9f, BenchTop, -1.3f), .6f);
        GameObject probe = ChemLabBuilder.Primitive("Electrode de pH", new Vector3(-9.55f, 1.32f, -2f), new Vector3(.025f, .09f, .025f), new Color(.08f, .08f, .1f), false);
        RemoveCollider(probe);

        GameObject rinseBeaker = Model("Becher de rincage", "bottle_glassware_beaker_small", new Vector3(-9.25f, BenchTop, -3.2f), .14f, true);
        Point rinse = new Point(rinseBeaker, .2f);
        Action(Model("Pissette eau distillee (electrode)", "misc_wash_bottle", new Vector3(-8.65f, BenchTop, -3.2f), .24f), station, (int)PhMeterCalibrationStation.Step.RinseElectrode, "Eau distillee", 0f, WestYaw);
        GameObject buffer7 = Model("Tampon pH 7", "bottle_glassware_beaker_small", new Vector3(-8.65f, BenchTop, -2.3f), .14f, true);
        Tint(buffer7, new Color(.4f, .85f, .35f, .6f));
        Action(buffer7, station, (int)PhMeterCalibrationStation.Step.Buffer7, "Tampon pH 7", 0f, WestYaw);
        GameObject buffer4 = Model("Tampon pH 4", "bottle_glassware_beaker_small", new Vector3(-8.65f, BenchTop, -1.3f), .14f, true);
        Tint(buffer4, new Color(.95f, .35f, .3f, .6f));
        Action(buffer4, station, (int)PhMeterCalibrationStation.Step.Buffer4, "Tampon pH 4", 0f, WestYaw);

        station.ConfigureVisuals(probe.transform, rinse.Transform, new Point(buffer7, .2f).Transform, new Point(buffer4, .2f).Transform);
        EditorUtility.SetDirty(station);
    }

    // ---------- Experience 09 : calorimetrie (reaction, utilise la solution preparee) ----------
    public static void BuildCalorimetry(Context context, SolutionRecord record)
    {
        ctx = context;
        int first09 = ChemLabBuilder.ChildCount;
        Bench("Paillasse calorimetrie", new Vector3(-9.3f, .86f, 2f));
        ChemLabBuilder.CreateStationSign("09 - CALORIMETRIE", "50 mL HCl + 50 mL NaOH preparee\nMesurer l'elevation de temperature", new Vector3(-10.8f, 2.55f, 2f), 3.3f, WestYaw);
        ChemistryReadout readout = ChemLabBuilder.CreateReadoutPanel("Calorimetre", new Vector3(-10.8f, 3.55f, 2f), 3.3f, .85f, WestYaw);

        GameObject calorimeter = Holder("Calorimetre", new Vector3(-9.4f, BenchTop, 2f));
        Part(calorimeter, "Enveloppe isolante", PrimitiveType.Cube, new Vector3(0f, .15f, 0f), new Vector3(.34f, .3f, .34f), new Color(.92f, .93f, .9f), false);
        GameObject cell = Part(calorimeter, "Cuve du calorimetre", PrimitiveType.Cylinder, new Vector3(0f, .16f, 0f), new Vector3(.25f, .15f, .25f), new Color(.8f, .92f, 1f, .25f), true);
        GameObject liquid = Part(cell, "Liquide calorimetre", PrimitiveType.Cylinder, new Vector3(0f, -.9f, 0f), new Vector3(.9f, .02f, .9f), Color.clear, true);
        LiquidContainer container = calorimeter.AddComponent<LiquidContainer>();
        container.ConfigureVisual(liquid.transform, liquid.GetComponent<Renderer>());
        GameObject rod = Model("Agitateur en verre", "heating_equipment_stirring_stick", new Vector3(-9.33f, BenchTop + .05f, 1.95f), .32f);
        Model("Thermometre electronique", "heating_equipment_electronic_thermometer", new Vector3(-9.5f, BenchTop + .05f, 2.1f), .32f);
        Model("Flacon HCl 0,10 mol/L", "bottle_glassware_reagent_bottle_medium", new Vector3(-8.65f, BenchTop, 1.4f), .22f);
        Label("HCl 0,10 mol/L", new Vector3(-8.65f, 1.4f, 1.4f), WestYaw);
        Model("Fiole NaOH preparee (calorimetrie)", "bottle_glassware_reagent_bottle_medium", new Vector3(-8.65f, BenchTop, 2.6f), .22f);
        Label("NaOH preparee", new Vector3(-8.65f, 1.4f, 2.6f), WestYaw);

        BoxCollider zone = calorimeter.AddComponent<BoxCollider>(); zone.isTrigger = true; zone.center = new Vector3(0f, .2f, 0f); zone.size = new Vector3(.6f, .5f, .6f);
        ChemLabBuilder.SetInteractableLayer(calorimeter);
        CalorimetryStation station = calorimeter.AddComponent<CalorimetryStation>();
        station.Configure(record, readout, context.Objectives, container, rod.transform);
        EditorUtility.SetDirty(station);
        // construit face au mur ouest, puis place dans la rangee des experiences (03, 04, 09), face a l'entree
        ChemLabBuilder.MoveNewChildren(first09, new Vector3(-9.3f, 0f, 2f), 90f, new Vector3(4.4f, 0f, 6.2f));
    }

    // ---------- Aides ----------
    private sealed class Point
    {
        public readonly Transform Transform;
        public Point(GameObject above, float height)
        {
            GameObject p = new GameObject("Point electrode - " + above.name);
            p.transform.SetParent(above.transform, false);
            p.transform.position = above.transform.position + Vector3.up * height;
            Transform = p.transform;
        }
    }

    private static void Bench(string name, Vector3 center)
    {
        ChemLabBuilder.Cube(name, center, new Vector3(2.4f, .18f, 3.4f), new Color(.12f, .29f, .35f), true);
        ChemLabBuilder.Cube("Bande lumineuse - " + name, center + new Vector3(0f, .105f, 0f), new Vector3(2.25f, .035f, 3.25f), new Color(.12f, .68f, .78f), false);
        for (int i = 0; i < 4; i++)
        {
            float x = center.x + (i < 2 ? -1.05f : 1.05f);
            float z = center.z + (i % 2 == 0 ? -1.55f : 1.55f);
            ChemLabBuilder.Cube("Pied - " + name + " " + i, new Vector3(x, .39f, z), new Vector3(.12f, .78f, .12f), new Color(.14f, .2f, .25f), true);
        }
    }

    private static GameObject Holder(string name, Vector3 localPosition)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(ctx.Root, false);
        go.transform.localPosition = localPosition;
        return go;
    }

    /// <summary>Modele importe pose sur sa base, mis a l'echelle pour que sa plus grande dimension vaille "size".</summary>
    private static GameObject Model(string name, string file, Vector3 basePosition, float size, bool glass = false)
    {
        GameObject holder = Holder(name, basePosition);
        if (FitModel(holder, file, size, glass) == null)
        {
            GameObject fallback = Part(holder, "Substitut " + file, PrimitiveType.Cylinder, new Vector3(0f, size * .5f, 0f), new Vector3(size * .6f, size * .5f, size * .6f), new Color(.7f, .75f, .8f), glass);
            RemoveCollider(fallback);
        }
        return holder;
    }

    private static GameObject FitModel(GameObject holder, string file, float size, bool glass)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Models + file + ".fbx");
        if (prefab == null) { Debug.LogWarning("Modele introuvable : " + Models + file + ".fbx"); return null; }
        GameObject model = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (model == null) return null;
        model.name = "Modele importe - " + file;
        model.transform.SetParent(holder.transform, false);
        model.transform.localPosition = Vector3.zero; model.transform.localRotation = prefab.transform.localRotation; model.transform.localScale = Vector3.one;
        if (!TryBounds(model, out Bounds bounds)) return model;
        float largest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
        if (largest > 1e-5f) model.transform.localScale = Vector3.one * (size / largest);
        TryBounds(model, out bounds);
        // pose : base du modele sur le support, centre sur l'axe vertical du support
        Vector3 offset = holder.transform.position - new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        model.transform.position += offset;
        if (glass)
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = ChemLabBuilder.MaterialFor(new Color(.72f, .9f, 1f, .28f), true);
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        return model;
    }

    private static bool TryBounds(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds(go.transform.position, Vector3.zero);
        bool found = false;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            if (!found) { bounds = r.bounds; found = true; } else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    private static float TopOf(GameObject go) => TryBounds(go, out Bounds b) ? b.max.y - ctx.Root.position.y : go.transform.localPosition.y;

    /// <summary>Rend l'objet utilisable avec E : trigger autour du modele + PreparationAction.</summary>
    private static void Action(GameObject holder, PreparationStation station, int step, string label, float radius = 0f, float labelYaw = EastYaw)
    {
        if (radius > 0f)
        {
            SphereCollider sphere = holder.AddComponent<SphereCollider>(); sphere.isTrigger = true; sphere.radius = radius;
        }
        else
        {
            BoxCollider box = holder.AddComponent<BoxCollider>(); box.isTrigger = true;
            if (TryBounds(holder, out Bounds b))
            {
                box.center = holder.transform.InverseTransformPoint(b.center);
                box.size = b.size + Vector3.one * .06f;
            }
            else box.size = Vector3.one * .25f;
        }
        ChemLabBuilder.SetInteractableLayer(holder);
        PreparationAction action = holder.AddComponent<PreparationAction>();
        action.Configure(station, step);
        if (!string.IsNullOrEmpty(label))
        {
            float top = TopOf(holder);
            Vector3 p = holder.transform.localPosition; p.y = top + .12f;
            Label(label, p, labelYaw);
        }
        EditorUtility.SetDirty(action);
    }

    private static bool labelToggle;

    private static void Label(string text, Vector3 localPosition, float yaw = EastYaw)
    {
        // etiquettes alternativement hautes et basses pour ne pas se chevaucher entre objets voisins
        labelToggle = !labelToggle;
        if (labelToggle) localPosition.y += .14f;
        ChemLabBuilder.CreatePanelText(text, string.Empty, localPosition, .5f, .16f, yaw);
    }

    private static GameObject Part(GameObject parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Color color, bool transparent)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPosition; go.transform.localScale = localScale;
        go.GetComponent<Renderer>().sharedMaterial = ChemLabBuilder.MaterialFor(color, transparent);
        RemoveCollider(go);
        return go;
    }

    private static Transform LiquidPivot(Transform parent, Vector3 localPosition, float diameter, float fullHeight, Color color)
    {
        GameObject pivot = new GameObject("Niveau de liquide");
        pivot.transform.SetParent(parent, false);
        pivot.transform.localPosition = localPosition;
        pivot.transform.localScale = new Vector3(1f, fullHeight * .5f, 1f);   // le cylindre enfant mesure 2 unites
        Part(pivot, "Liquide", PrimitiveType.Cylinder, new Vector3(0f, 1f, 0f), new Vector3(diameter, 1f, diameter), color, true);
        return pivot.transform;
    }

    private static void Tint(GameObject beaker, Color color)
    {
        Part(beaker, "Solution tampon", PrimitiveType.Cylinder, new Vector3(0f, .035f, 0f), new Vector3(.1f, .03f, .1f), color, true);
    }

    private static void RemoveCollider(GameObject go)
    {
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.DestroyImmediate(c);
    }
}
