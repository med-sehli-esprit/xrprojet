using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Habillage visuel de l'annexe chimie, applique a la fin de ChemLabBuilder.AddToStationScene.
/// Ne touche pas a la logique : il remplace l'apparence des surfaces, des paillasses, des boutons
/// et de l'eclairage, et ajoute les modeles importes (Poly Haven, CC0) comme mobilier de laboratoire.
/// Les coordonnees sont locales a la racine ChemLab_Generated (salle : x -11..11, z -5..15, hauteur 6,5).
/// </summary>
internal static class ChemLabDecor
{
    private const string PolyHaven = "Assets/Imported/PolyHaven/";
    private const string MaterialDir = "Assets/Materials/ChemLabDecor";
    private const float Ceiling = 6.45f;

    private static Transform root;
    private static Material floorMat, wallMat, hallWallMat, ceilingMat, topMat, carcassMat, plinthMat, grooveMat, handleMat,
                            lightPanelMat, blueStripMat, cableMat, buttonBaseMat, shelfMat, glassShelfMat;

    private static readonly Dictionary<string, string> ActionLabels = new Dictionary<string, string>
    {
        { "Action verser HCl", "Verser HCl" },
        { "Action indicateur", "Indicateur" },
        { "Action remplir burette", "Remplir burette" },
        { "Action montage titrage", "Valider montage" },
        { "Action confirmer virage", "Confirmer virage" },
        { "Action recommencer titrage", "Reprendre" },
        { "Action exporter CSV", "Exporter CSV" },
        { "Action reinitialiser chimie", "Reinitialiser" },
        { "Action test indicateur", "Tester" },
        { "Action dilution HCl", "Diluer" },
        { "Action echelle pH", "Comparer" },
        { "Aide chimie", "Aide" },
    };

    private static readonly string[] TitrationRow =
    {
        "Action verser HCl", "Action indicateur", "Action remplir burette", "Action montage titrage",
        "Action confirmer virage", "Action recommencer titrage", "Action exporter CSV",
    };

    public static void Apply(Transform chemRoot)
    {
        root = chemRoot;
        CreateMaterials();
        DressSurfaces();
        RemoveOldDecor();
        DressBenches();
        DressButtons();
        DressMisc();
        HangFloatingPanels();
        BuildGlasswareCorner();
        PlacePolyHavenProps();
        BuildLighting();
        AssetDatabase.SaveAssets();
    }

    // ------------------------------------------------------------------ materiaux
    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder(MaterialDir)) AssetDatabase.CreateFolder("Assets/Materials", "ChemLabDecor");

        Texture2D tileDiff = Tex(PolyHaven + "interior_tiles/interior_tiles_diff_1k.jpg", false);
        Texture2D tileNor = Tex(PolyHaven + "interior_tiles/interior_tiles_nor_gl_1k.jpg", true);
        floorMat = Lit("Sol carrelage labo", new Color(.92f, .92f, .9f), 0f, .62f, tileDiff, tileNor, new Vector2(11f, 10f));

        // Murs : meme materiau a panneaux que la salle de physique, avec une densite adaptee a l'annexe.
        Material hall = AssetDatabase.LoadAssetAtPath<Material>("Assets/Station/Materiaux/MurHall.mat");
        hallWallMat = hall != null ? hall : Lit("Mur hall secours", new Color(.72f, .74f, .77f), .25f, .55f);
        wallMat = Copy(hall, "Mur annexe chimie", new Vector2(4f, 2f)) ?? Lit("Mur annexe chimie", new Color(.86f, .88f, .9f), .1f, .5f);
        if (wallMat.HasProperty("_BaseColor")) wallMat.SetColor("_BaseColor", new Color(.86f, .88f, .9f));
        Material ceiling = AssetDatabase.LoadAssetAtPath<Material>("Assets/Station/Materiaux/Plafond.mat");
        ceilingMat = ceiling != null ? ceiling : Lit("Plafond secours", new Color(.3f, .31f, .33f), .4f, .4f);

        topMat = Lit("Plan de travail epoxy", new Color(.06f, .065f, .075f), 0f, .78f);
        carcassMat = Lit("Meuble paillasse blanc", new Color(.9f, .91f, .92f), 0f, .45f);
        plinthMat = Lit("Socle paillasse", new Color(.16f, .17f, .19f), .3f, .4f);
        grooveMat = Lit("Joint de porte", new Color(.55f, .57f, .6f), 0f, .3f);
        handleMat = Lit("Poignee inox", new Color(.75f, .77f, .8f), .9f, .75f);
        shelfMat = Lit("Etagere metal", new Color(.2f, .22f, .25f), .8f, .6f);
        cableMat = Lit("Cable de suspension", new Color(.12f, .12f, .13f), .8f, .5f);
        buttonBaseMat = Lit("Socle bouton", new Color(.1f, .11f, .13f), .6f, .7f);
        lightPanelMat = Emissive("Dalle lumineuse", new Color(2.6f, 2.55f, 2.4f));
        blueStripMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Station/Materiaux/BandeBleue.mat") ?? Emissive("Bande bleue secours", new Color(.3f, 1.2f, 2.6f));
        glassShelfMat = ChemLabBuilder.MaterialFor(new Color(.75f, .9f, 1f, .18f), true);
    }

    private static Texture2D Tex(string path, bool normal)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        bool changed = false;
        if (normal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
        if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; changed = true; }
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Material Lit(string name, Color color, float metal, float smooth, Texture2D baseMap = null, Texture2D normal = null, Vector2? tiling = null)
    {
        string path = MaterialDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", smooth);
        if (baseMap != null) { m.SetTexture("_BaseMap", baseMap); if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value); }
        if (normal != null) { m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", .6f); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Emissive(string name, Color emission)
    {
        Material m = Lit(name, Color.white, 0f, .5f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", emission);
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Copy(Material source, string name, Vector2 tiling)
    {
        if (source == null) return null;
        string path = MaterialDir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(source); AssetDatabase.CreateAsset(m, path); }
        else m.CopyPropertiesFromMaterial(source);
        m.SetTextureScale("_BaseMap", tiling);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ sol, murs, plafond
    private static void DressSurfaces()
    {
        SetMat("Sol annexe chimie", floorMat);
        SetMat("Joint de sol porte chimie", plinthMat);
        foreach (string w in new[] { "Mur fond annexe chimie", "Mur ouest annexe chimie", "Mur est annexe chimie" }) SetMat(w, wallMat);
        foreach (string w in new[] { "Mur nord gauche - ouverture chimie", "Mur nord droit - ouverture chimie", "Linteau ouverture chimie" }) SetMat(w, hallWallMat);
        SetMat("Plafond annexe chimie", ceilingMat);

        // Plinthes lumineuses comme dans le hall de physique
        Box("Plinthe lumineuse fond", new Vector3(0f, .15f, 14.86f), new Vector3(21.6f, .06f, .04f), blueStripMat);
        Box("Plinthe lumineuse ouest", new Vector3(-10.86f, .15f, 5f), new Vector3(.04f, .06f, 19.6f), blueStripMat);
        Box("Plinthe lumineuse est", new Vector3(10.86f, .15f, 5f), new Vector3(.04f, .06f, 19.6f), blueStripMat);
        // Soubassement sombre (protection des murs), comme les labos reels
        Box("Soubassement fond", new Vector3(0f, .55f, 14.85f), new Vector3(21.7f, .7f, .05f), plinthMat);
        Box("Soubassement ouest", new Vector3(-10.85f, .55f, 5f), new Vector3(.05f, .7f, 19.7f), plinthMat);
        Box("Soubassement est", new Vector3(10.85f, .55f, 5f), new Vector3(.05f, .7f, 19.7f), plinthMat);
    }

    private static void RemoveOldDecor()
    {
        // Bandes "neon" posees sur les paillasses et anciens eclairages : remplaces par l'eclairage ci-dessous.
        var doomed = new List<GameObject>();
        foreach (Transform t in root)
            if (t.name.StartsWith("Bande lumineuse") || t.name.StartsWith("Eclairage annexe")) doomed.Add(t.gameObject);
        foreach (GameObject go in doomed) Object.DestroyImmediate(go);
        foreach (Transform t in root)
            if (t.name.StartsWith("Pied") || t.name.StartsWith("Etagere basse table stockage") || t.name.StartsWith("Rebord arriere table stockage"))
                HideRenderer(t.gameObject);
    }

    // ------------------------------------------------------------------ paillasses
    private static void DressBenches()
    {
        var benches = new List<Transform>();
        foreach (Transform t in root)
            if (t.name.StartsWith("Paillasse") || t.name.StartsWith("Table longue") || t.name == "Poste EPI chimie") benches.Add(t);

        foreach (Transform t in benches) DressOne(t, root);
    }

    /// <summary>Meuble de paillasse (plan epoxy, caissons, portes, poignees) a la place d'un bloc nomme "Paillasse ...".</summary>
    private static void DressOne(Transform t, Transform parent)
    {
        var r = t.GetComponent<Renderer>();
        if (r == null) return;
        Bounds b = r.bounds;
        Vector3 c = root.InverseTransformPoint(b.center);
        float top = root.InverseTransformPoint(b.max).y;
        Vector3 s = b.size;
        r.enabled = false;

        var bench = new GameObject("Meuble - " + t.name).transform;
        bench.SetParent(parent, false);
        bench.localPosition = new Vector3(c.x, 0f, c.z);

        Box("Plan epoxy", new Vector3(0f, top - .025f, 0f), new Vector3(s.x + .04f, .05f, s.z + .04f), topMat, bench, false);
        float carcassH = top - .05f - .1f;
        var carcass = Box("Caisson", new Vector3(0f, .1f + carcassH * .5f, 0f), new Vector3(s.x - .08f, carcassH, s.z - .08f), carcassMat, bench, true);
        carcass.isStatic = true;
        Box("Socle", new Vector3(0f, .05f, 0f), new Vector3(s.x - .2f, .1f, s.z - .2f), plinthMat, bench, false);

        // Portes et tiroirs sur les deux grandes faces
        bool alongX = s.x >= s.z;
        float length = alongX ? s.x - .08f : s.z - .08f;
        float depth = alongX ? s.z - .08f : s.x - .08f;
        int doors = Mathf.Max(1, Mathf.RoundToInt(length / .6f));
        float w = length / doors;
        for (int side = -1; side <= 1; side += 2)
        {
            for (int i = 0; i <= doors; i++)
            {
                float u = -length * .5f + i * w;
                Vector3 pos = alongX ? new Vector3(u, .1f + carcassH * .5f, side * (depth * .5f + .002f)) : new Vector3(side * (depth * .5f + .002f), .1f + carcassH * .5f, u);
                Vector3 size = alongX ? new Vector3(.012f, carcassH - .04f, .006f) : new Vector3(.006f, carcassH - .04f, .012f);
                Box("Joint", pos, size, grooveMat, bench, false);
            }
            // ligne des tiroirs
            Vector3 dp = alongX ? new Vector3(0f, top - .05f - .18f, side * (depth * .5f + .002f)) : new Vector3(side * (depth * .5f + .002f), top - .05f - .18f, 0f);
            Vector3 ds = alongX ? new Vector3(length, .01f, .006f) : new Vector3(.006f, .01f, length);
            Box("Ligne tiroirs", dp, ds, grooveMat, bench, false);
            for (int i = 0; i < doors; i++)
            {
                float u = -length * .5f + (i + .5f) * w;
                Vector3 hp = alongX ? new Vector3(u, top - .05f - .09f, side * (depth * .5f + .015f)) : new Vector3(side * (depth * .5f + .015f), top - .05f - .09f, u);
                Vector3 hs = alongX ? new Vector3(.18f, .015f, .015f) : new Vector3(.015f, .015f, .18f);
                Box("Poignee", hp, hs, handleMat, bench, false);
            }
        }
    }

    /// <summary>Habille des paillasses ajoutees apres coup (postes a gestes) avec le meme mobilier.</summary>
    internal static void DressExtraBenches(Transform chemRoot, IEnumerable<Transform> cubes, Transform parent)
    {
        root = chemRoot;
        CreateMaterials();
        foreach (Transform t in cubes) DressOne(t, parent);
    }

    internal static Material PolyHavenMaterial(string id) { CreateMaterials(); return PolyMaterial(id, false); }

    // ------------------------------------------------------------------ boutons d'action
    private static void DressButtons()
    {
        foreach (Transform t in root)
        {
            if (!ActionLabels.TryGetValue(t.name, out string label)) continue;
            Vector3 p = t.localPosition;
            // commandes du titrage alignees en rangee sur le bord avant de la paillasse 02
            int row = System.Array.IndexOf(TitrationRow, t.name);
            if (row >= 0) p = new Vector3(-.15f + row * .52f, p.y, -.2f);
            // action destructive : sur sa propre console, loin des socles (sinon E la declenche par erreur)
            if (t.name == "Action reinitialiser chimie") p = new Vector3(6.3f, p.y, -4.0f);
            float top = SurfaceBelow(ref p, label);
            // bouton plat pose sur la paillasse ; le collider et le composant d'interaction restent sur l'objet
            t.localScale = new Vector3(.13f, .018f, .13f);
            t.localPosition = new Vector3(p.x, top + .03f, p.z);
            var r = t.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null)
            {
                Material m = new Material(r.sharedMaterial) { name = "Bouton - " + label };
                Color col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", col * 1.6f);
                string path = MaterialDir + "/Bouton " + label + ".mat";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(m, path);
                r.sharedMaterial = m;
            }
            var bc = t.GetComponent<SphereCollider>();
            if (bc != null) bc.radius = 2.4f;   // le trigger est mis a l'echelle avec le bouton
            Cylinder("Socle - " + label, new Vector3(p.x, top + .01f, p.z), new Vector3(.2f, .01f, .2f), buttonBaseMat);
            ChemLabBuilder.CreatePanelText(label.ToUpperInvariant(), string.Empty, new Vector3(p.x, top + .17f, p.z), .48f, .16f);
        }
        // Distributeur HCl : un vrai flacon de reactif plutot qu'un cylindre bleu
        Transform dispenser = root.Find("Distributeur HCl chimie");
        if (dispenser != null)
        {
            Vector3 p = dispenser.localPosition;
            float top = SurfaceBelow(ref p, "Distributeur HCl");
            HideRenderer(dispenser.gameObject);
            LabModel("Flacon HCl (distributeur)", "bottle_glassware_reagent_bottle_medium", new Vector3(p.x, top, p.z), .3f, false);
            ChemLabBuilder.CreatePanelText("HCl 0,10 mol/L", string.Empty, new Vector3(p.x, top + .45f, p.z), .7f, .2f, 180f);   // lisible depuis l'allee (cote paillasse 01)
        }
    }

    /// <summary>Hauteur du plan de travail sous la position. Un bouton au bord d'une paillasse y est ramene ;
    /// un bouton loin de toute paillasse recoit une petite console sur pied.</summary>
    /// <summary>Poubelle, zones invisibles et emplacements de transfert : apparence sobre.</summary>
    private static void DressMisc()
    {
        Material slate = Lit("Emplacement ardoise", new Color(.22f, .25f, .29f), .2f, .55f);
        Material bin = Lit("Poubelle inox", new Color(.55f, .57f, .6f), .85f, .6f);
        Material hazard = Lit("Bande jaune", new Color(.95f, .75f, .1f), 0f, .4f);
        foreach (Transform t in root)
        {
            if (t.name.StartsWith("Zone ")) HideRenderer(t.gameObject);
            else if (t.name.StartsWith("Socle chimie - "))
            {
                // nom de l'objet attendu devant chaque socle : on voit de loin ce qu'il faut apporter
                string what = t.name.Substring("Socle chimie - ".Length);
                Vector3 sp = t.localPosition;
                ChemLabBuilder.CreatePanelText(what, string.Empty, new Vector3(sp.x, sp.y + .05f, sp.z - .27f), .56f, .09f);   // petite etiquette au bord avant du socle
            }
            else if (t.name.StartsWith("Emplacement transfert") || t.name.StartsWith("Plateau materiel")) { var r = t.GetComponent<Renderer>(); if (r != null) r.sharedMaterial = slate; }
        }
        Transform trash = root.Find("Poubelle chimie");
        if (trash != null)
        {
            HideRenderer(trash.gameObject);
            Vector3 p = trash.localPosition;
            Cylinder("Poubelle - cuve", new Vector3(p.x, .33f, p.z), new Vector3(.46f, .33f, .46f), bin);
            Cylinder("Poubelle - bande", new Vector3(p.x, .5f, p.z), new Vector3(.465f, .04f, .465f), hazard);
            Cylinder("Poubelle - couvercle", new Vector3(p.x, .68f, p.z), new Vector3(.48f, .02f, .48f), buttonBaseMat);
            ChemLabBuilder.CreatePanelText("DECHETS", "verrerie et produits", new Vector3(p.x, .98f, p.z), .5f, .2f);
        }
    }

    private static float SurfaceBelow(Vector3 local) => SurfaceBelow(ref local, null);

    private static float SurfaceBelow(ref Vector3 local, string pedestalName)
    {
        const float margin = .25f, inset = .1f;
        foreach (Transform t in root)
        {
            if (!t.name.StartsWith("Meuble - ")) continue;
            Transform plan = t.Find("Plan epoxy");
            if (plan == null) continue;
            Bounds b = plan.GetComponent<Renderer>().bounds;
            Vector3 min = root.InverseTransformPoint(b.min), max = root.InverseTransformPoint(b.max);
            if (local.x < min.x - margin || local.x > max.x + margin || local.z < min.z - margin || local.z > max.z + margin) continue;
            local.x = Mathf.Clamp(local.x, min.x + inset, max.x - inset);
            local.z = Mathf.Clamp(local.z, min.z + inset, max.z - inset);
            return max.y;
        }
        if (pedestalName == null) return .95f;
        Box("Console - " + pedestalName, new Vector3(local.x, .47f, local.z), new Vector3(.3f, .94f, .3f), carcassMat, null, true);
        Box("Plateau console - " + pedestalName, new Vector3(local.x, .955f, local.z), new Vector3(.36f, .03f, .36f), topMat);
        return .97f;
    }

    // ------------------------------------------------------------------ panneaux suspendus
    private static void HangFloatingPanels()
    {
        var plaques = new List<Transform>();
        foreach (Transform t in root)
            if (t.name.StartsWith("Panneau - ") || t.name.StartsWith("Panneau de suivi - ") || t.name.StartsWith("Panneau rayon - ")) plaques.Add(t);
        foreach (Transform t in plaques)
        {
            Vector3 p = t.localPosition;
            bool onWall = Mathf.Abs(p.x) > 10.3f || p.z > 14.3f || p.z < -4.6f;
            if (onWall || p.y < 2.2f) continue;   // panneaux muraux ou etiquettes posees : pas de suspension
            float halfW = t.localScale.x * .5f - .15f;
            float topY = p.y + t.localScale.y * .5f;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 anchor = p + t.localRotation * new Vector3(side * halfW, 0f, 0f);
                float len = Ceiling - topY;
                Cylinder("Cable - " + t.name, new Vector3(anchor.x, topY + len * .5f, anchor.z), new Vector3(.012f, len * .5f, .012f), cableMat);
            }
        }
    }

    // ------------------------------------------------------------------ coin verrerie (mur du fond, cote est)
    private static void BuildGlasswareCorner()
    {
        // paillasse murale (meme habillage que les autres), sans interaction : reserve de verrerie
        var bench = ChemLabBuilder.Cube("Paillasse murale reserve", new Vector3(5.6f, .86f, 14.25f), new Vector3(8.4f, .18f, .9f), Color.gray, true);
        Transform t = bench.transform;
        var r = t.GetComponent<Renderer>();
        Bounds b = r.bounds; Vector3 c = root.InverseTransformPoint(b.center); float top = root.InverseTransformPoint(b.max).y; Vector3 s = b.size;
        r.enabled = false;
        var meuble = new GameObject("Meuble - Paillasse murale reserve").transform;
        meuble.SetParent(root, false); meuble.localPosition = new Vector3(c.x, 0f, c.z);
        Box("Plan epoxy", new Vector3(0f, top - .025f, 0f), new Vector3(s.x + .04f, .05f, s.z + .04f), topMat, meuble, false);
        Box("Caisson", new Vector3(0f, .1f + (top - .15f) * .5f, 0f), new Vector3(s.x - .08f, top - .15f, s.z - .08f), carcassMat, meuble, true).isStatic = true;
        Box("Socle", new Vector3(0f, .05f, 0f), new Vector3(s.x - .2f, .1f, s.z - .2f), plinthMat, meuble, false);
        int doors = 14; float w = (s.x - .08f) / doors;
        for (int i = 0; i <= doors; i++) Box("Joint", new Vector3(-(s.x - .08f) * .5f + i * w, .1f + (top - .15f) * .5f, -(s.z - .08f) * .5f - .002f), new Vector3(.012f, top - .19f, .006f), grooveMat, meuble, false);
        for (int i = 0; i < doors; i++) Box("Poignee", new Vector3(-(s.x - .08f) * .5f + (i + .5f) * w, top - .14f, -(s.z - .08f) * .5f - .015f), new Vector3(.18f, .015f, .015f), handleMat, meuble, false);

        // deux etageres murales en verre au-dessus
        for (int k = 0; k < 2; k++)
        {
            float y = 1.75f + k * .5f;
            Box("Etagere verre " + k, new Vector3(5.6f, y, 14.6f), new Vector3(8f, .025f, .38f), glassShelfMat);
            for (int i = 0; i < 5; i++) Box("Console etagere", new Vector3(1.8f + i * 1.9f, y - .05f, 14.7f), new Vector3(.03f, .1f, .3f), shelfMat);
        }
        string[] shelfModels = { "bottle_glassware_reagent_bottle_medium", "bottle_glassware_beaker_large", "bottle_glassware_erlenmeyer_flask_medium", "bottle_glassware_volumetric_flask_medium", "bottle_plastic_bottle_medium", "bottle_glassware_beaker_medium" };
        for (int k = 0; k < 2; k++)
            for (int i = 0; i < 12; i++)
            {
                string f = shelfModels[(i + k * 3) % shelfModels.Length];
                bool glass = f.Contains("glassware");
                LabModel("Reserve " + f, f, new Vector3(2.05f + i * .64f, 1.775f + k * .5f, 14.6f), f.Contains("reagent") || f.Contains("plastic") ? .2f : .16f, glass);
            }
        ChemLabBuilder.CreateStationSign("RESERVE DE VERRERIE", "Materiel de rechange - hors manipulation", new Vector3(5.6f, 3.15f, 14.78f), 3.4f);
    }

    private static void LabModel(string name, string file, Vector3 basePos, float size, bool glass)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imported/ChemLabModels/Lab Assets/FBX/All/" + file + ".fbx");
        if (prefab == null) return;
        var holder = new GameObject(name); holder.transform.SetParent(root, false); holder.transform.localPosition = basePos;
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(holder.transform, false);
        Fit(model, holder.transform.position, size, false);
        if (glass) foreach (var r in model.GetComponentsInChildren<Renderer>()) r.sharedMaterial = ChemLabBuilder.MaterialFor(new Color(.72f, .9f, 1f, .28f), true);
        foreach (var col in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
    }

    // ------------------------------------------------------------------ modeles Poly Haven (CC0)
    private static void PlacePolyHavenProps()
    {
        Material chemSet = PolyMaterial("chemistry_set", true);
        Material bunsen = PolyMaterial("bunsen_burner", false);
        Material scope = PolyMaterial("industrial_microscope", false);
        Material stool = PolyMaterial("metal_stool_01", false);

        float reserveTop = .95f;
        PolyProp("Kit de chimie (reserve)", "chemistry_set", chemSet, new Vector3(3.0f, reserveTop, 14.25f), 1.1f, 180f, true);
        PolyProp("Microscope (reserve)", "industrial_microscope", scope, new Vector3(5.6f, reserveTop, 14.2f), .42f, 200f, true);
        PolyProp("Bec Bunsen (reserve)", "bunsen_burner", bunsen, new Vector3(7.4f, reserveTop, 14.25f), .2f, 0f, true);
        PolyProp("Kit de chimie 2 (reserve)", "chemistry_set", chemSet, new Vector3(8.4f, reserveTop, 14.25f), 1.1f, 180f, true);

        // tabourets de laboratoire autour des paillasses centrales (sans collider : ne genent pas le deplacement)
        Vector3[] stools =
        {
            new Vector3(-7.6f, 0f, 4.6f), new Vector3(-5.4f, 0f, 4.6f),
            new Vector3(-1.6f, 0f, 4.6f), new Vector3(.6f, 0f, 4.6f),
            new Vector3(-2.5f, 0f, 8.5f), new Vector3(2.5f, 0f, 8.5f),
        };
        for (int i = 0; i < stools.Length; i++) PolyProp("Tabouret " + (i + 1), "metal_stool_01", stool, stools[i], .68f, i * 37f, false);
    }

    private static Material PolyMaterial(string id, bool withAlpha)
    {
        string dir = PolyHaven + id + "/textures/";
        Texture2D diff = Tex(dir + id + "_diff_1k.jpg", false);
        Texture2D nor = Tex(dir + id + "_nor_gl_1k.exr", true);
        if (withAlpha)
        {
            Texture2D combined = CombineAlpha(dir + id + "_diff_1k.jpg", dir + id + "_alpha_1k.png", dir + id + "_diff_alpha_1k.png");
            if (combined != null) diff = combined;
        }
        Material m = Lit("PolyHaven " + id, Color.white, id.Contains("stool") || id.Contains("bunsen") ? .6f : .2f, .5f, diff, nor, Vector2.one);
        if (withAlpha)
        {
            // verrerie du kit : decoupe alpha (les parties en verre restent visibles via la couleur)
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", .35f); m.EnableKeyword("_ALPHATEST_ON");
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Texture2D CombineAlpha(string diffPath, string alphaPath, string outPath)
    {
        if (AssetDatabase.LoadAssetAtPath<Texture2D>(outPath) != null) return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
        if (!File.Exists(diffPath) || !File.Exists(alphaPath)) return null;
        var d = new Texture2D(2, 2); d.LoadImage(File.ReadAllBytes(diffPath));
        var a = new Texture2D(2, 2); a.LoadImage(File.ReadAllBytes(alphaPath));
        if (a.width != d.width || a.height != d.height) return null;
        var outTex = new Texture2D(d.width, d.height, TextureFormat.RGBA32, false);
        Color32[] dc = d.GetPixels32(), ac = a.GetPixels32();
        for (int i = 0; i < dc.Length; i++) dc[i].a = ac[i].r;
        outTex.SetPixels32(dc); outTex.Apply();
        File.WriteAllBytes(outPath, outTex.EncodeToPNG());
        AssetDatabase.ImportAsset(outPath);
        var imp = (TextureImporter)AssetImporter.GetAtPath(outPath);
        imp.alphaIsTransparency = true; imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(outPath);
    }

    private static void PolyProp(string name, string id, Material mat, Vector3 basePos, float height, float yaw, bool fitLargest)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PolyHaven + id + "/" + id + "_1k.fbx");
        if (prefab == null) { Debug.LogWarning("Modele Poly Haven introuvable : " + id); return; }
        var holder = new GameObject(name); holder.transform.SetParent(root, false);
        holder.transform.localPosition = basePos; holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "Modele Poly Haven - " + id;
        model.transform.SetParent(holder.transform, false);
        foreach (var r in model.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }
        foreach (var col in model.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(col);
        Fit(model, holder.transform.position, height, !fitLargest);
    }

    /// <summary>Met le modele a l'echelle (hauteur ou plus grande dimension) et pose sa base au point donne.</summary>
    private static void Fit(GameObject model, Vector3 worldBase, float size, bool byHeight)
    {
        model.transform.localPosition = Vector3.zero; model.transform.localScale = Vector3.one;
        if (!Bounds(model, out Bounds b)) return;
        float reference = byHeight ? b.size.y : Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
        if (reference > 1e-5f) model.transform.localScale = Vector3.one * (size / reference);
        Bounds(model, out b);
        model.transform.position += worldBase - new Vector3(b.center.x, b.min.y, b.center.z);
    }

    private static bool Bounds(GameObject go, out Bounds bounds)
    {
        bounds = new Bounds(go.transform.position, Vector3.zero);
        bool found = false;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            if (!found) { bounds = r.bounds; found = true; } else bounds.Encapsulate(r.bounds);
        }
        return found;
    }

    // ------------------------------------------------------------------ eclairage
    private static void BuildLighting()
    {
        // dalles lumineuses au plafond + lumieres ponctuelles douces
        for (int ix = -1; ix <= 1; ix++)
            for (int iz = 0; iz < 4; iz++)
            {
                Vector3 p = new Vector3(ix * 6.5f, Ceiling - .02f, -2.5f + iz * 5f);
                Box("Dalle lumineuse", p, new Vector3(2.4f, .03f, .6f), lightPanelMat);
                Box("Cadre dalle", p + Vector3.up * .005f, new Vector3(2.5f, .02f, .7f), shelfMat);
            }
        for (int ix = -1; ix <= 1; ix += 2)
            for (int iz = 0; iz < 3; iz++)
                Light("Plafonnier chimie", new Vector3(ix * 5f, 5.9f, -1f + iz * 6.5f), LightType.Point, new Color(1f, .97f, .92f), 6f, 12f, 0f, false);

        // un spot par poste, pour que chaque paillasse soit lisible
        Vector3[] spots =
        {
            new Vector3(-2.15f, 0f, .5f), new Vector3(2.5f, 0f, .5f), new Vector3(-3.5f, 0f, -2.75f),
            new Vector3(-6.5f, 0f, 6.2f), new Vector3(-.5f, 0f, 6.2f), new Vector3(4.4f, 0f, 6.2f), new Vector3(0f, 0f, 10.2f),
            new Vector3(9.3f, 0f, -2f), new Vector3(9.3f, 0f, 2f), new Vector3(9.3f, 0f, 6f),
            new Vector3(5.6f, 0f, 14f),
        };
        foreach (Vector3 s in spots)
            Light("Spot paillasse", new Vector3(s.x, 6.1f, s.z), LightType.Spot, new Color(1f, .98f, .95f), 14f, 9f, 75f, s.z < 3f && Mathf.Abs(s.x) < 6f);

        var probeGo = new GameObject("Sonde de reflexion chimie");
        probeGo.transform.SetParent(root, false);
        probeGo.transform.localPosition = new Vector3(0f, 2.5f, 5f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
        probe.size = new Vector3(22f, 6.6f, 20f);
        probe.boxProjection = true;
        probe.intensity = .8f;
    }

    private static Light Light(string name, Vector3 pos, LightType type, Color color, float intensity, float range, float angle, bool shadows)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.localPosition = pos;
        if (type == LightType.Spot) go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var l = go.AddComponent<Light>();
        l.type = type; l.color = color; l.intensity = intensity; l.range = range;
        if (type == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = angle * .55f; }
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    // ------------------------------------------------------------------ aides
    private static void SetMat(string name, Material m)
    {
        Transform t = root.Find(name);
        if (t == null || m == null) return;
        var r = t.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = m;
    }

    private static void HideRenderer(GameObject go)
    {
        var r = go.GetComponent<Renderer>();
        if (r != null) r.enabled = false;
    }

    private static GameObject Box(string name, Vector3 local, Vector3 size, Material m, Transform parent = null, bool collider = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent != null ? parent : root, false);
        go.transform.localPosition = local; go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }

    private static GameObject Cylinder(string name, Vector3 local, Vector3 scale, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(root, false);
        go.transform.localPosition = local; go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = m;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = true;
        return go;
    }
}
