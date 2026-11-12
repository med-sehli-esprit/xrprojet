using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

// Outil d'éditeur TEMPORAIRE : prépare les modèles et construit la scène "Station".
// (Il sera supprimé une fois la scène construite, comme pour RooftopHeist.)
public static class ConstructeurStation
{
    const string R = "Assets/Station";
    const string MAT = R + "/Materiaux";
    const string PREF = R + "/Prefabs";
    const string ANIM = R + "/Animations";
    const string UIP = R + "/UI";
    const string SCENE = R + "/Scenes/Station.unity";

    static int layerPlayer, layerInteractable, layerObjets;
    static PanelSettings panneauMonde, panneauHud;
    static Shader lit, unlit, particules;

    // ------------------------------------------------------------------ 1. MODELES
    [MenuItem("Outils/1b - Animations fluides")]
    public static void AnimationsFluides()
    {
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(R + "/Personnages/Astra/Astra.fbx").OfType<Avatar>().First();
        Clip("Idle", true, avatar); Clip("Marche", true, avatar); Clip("Course", true, avatar);
        Clip("Saut", false, avatar); Clip("Ramasser", false, avatar); Clip("Lancer", false, avatar); Clip("Tirer", true, avatar);
        Debug.Log("Animations réimportées (Loop Pose).");
    }

    // Les matériaux du Sci-Fi Office Pack utilisent le shader Standard (Built-in) : on les passe en URP/Lit
    [MenuItem("Outils/0 - Convertir le pack en URP")]
    public static void ConvertirPack()
    {
        Shader litUrp = Shader.Find("Universal Render Pipeline/Lit");
        int n = 0;
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ScifiOfficeLite" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            if (m.shader == null || m.shader.name != "Standard") continue;
            Texture tex = m.GetTexture("_MainTex");
            Color col = m.GetColor("_Color");
            float glossiness = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.5f;
            float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            bool transparent = m.HasProperty("_Mode") && m.GetFloat("_Mode") >= 2f;
            Color emi = m.IsKeywordEnabled("_EMISSION") ? m.GetColor("_EmissionColor") : Color.black;
            m.shader = litUrp;
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", glossiness);
            m.SetFloat("_Metallic", metal);
            if (m.GetTexture("_BumpMap") != null) m.EnableKeyword("_NORMALMAP");
            if (m.GetTexture("_MetallicGlossMap") != null) m.EnableKeyword("_METALLICSPECGLOSSMAP");
            if (emi.maxColorComponent > 0.01f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emi); }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(m);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log("Pack converti en URP : " + n + " matériaux.");
    }

    [MenuItem("Outils/1 - Importer les modeles")]
    public static void ImporterModeles()
    {
        Dossier(R + "/Personnages/Astra/Textures");
        // Astra : Humanoid, avatar créé depuis ce modèle, textures extraites
        string astra = R + "/Personnages/Astra/Astra.fbx";
        var ia = (ModelImporter)AssetImporter.GetAtPath(astra);
        ia.animationType = ModelImporterAnimationType.Human;
        ia.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        ia.importCameras = false; ia.importLights = false;
        ia.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        ia.SaveAndReimport();
        ia.ExtractTextures(R + "/Personnages/Astra/Textures");
        AssetDatabase.Refresh();
        ia.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(astra).OfType<Avatar>().First();
        Clip("Idle", true, avatar);
        Clip("Marche", true, avatar);
        Clip("Course", true, avatar);
        Clip("Saut", false, avatar);
        Clip("Ramasser", false, avatar);
        Clip("Lancer", false, avatar);
        Clip("Tirer", true, avatar);

        // Robot : rig générique, son animation en boucle
        var ir = (ModelImporter)AssetImporter.GetAtPath(R + "/Modeles/Robot/Robot.fbx");
        ir.animationType = ModelImporterAnimationType.Generic;
        ir.importCameras = false; ir.importLights = false;
        var rc = ir.defaultClipAnimations;
        if (rc.Length > 0) { rc[0].name = "RobotMarche"; rc[0].loopTime = true; ir.clipAnimations = new[] { rc[0] }; }
        ir.SaveAndReimport();
        ir.ExtractTextures(R + "/Modeles/Robot");

        // Autres modèles : pas de caméras ni de lumières, textures extraites
        foreach (string m in new[] { "Chambre", "Joystick", "Manometre", "Navette", "Satellite", "Valve",
                                     "TrouNoir", "Plume", "Marteau", "StationExt", "Horloge", "Neptune", "PoutreBois", "PoutreAcier", "Masse" })
        {
            string p = $"{R}/Modeles/{m}/{m}.fbx";
            var imp = (ModelImporter)AssetImporter.GetAtPath(p);
            if (imp == null) { Debug.LogWarning("Modèle manquant : " + p); continue; }
            imp.importCameras = false; imp.importLights = false;
            imp.animationType = ModelImporterAnimationType.None;
            imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            imp.materialSearch = ModelImporterMaterialSearch.RecursiveUp;
            imp.SaveAndReimport();
            Dossier($"{R}/Modeles/{m}/Textures");
            imp.ExtractTextures($"{R}/Modeles/{m}/Textures");
        }
        AssetDatabase.Refresh();

        // Ciel : texture panoramique
        var it = (TextureImporter)AssetImporter.GetAtPath(R + "/Textures/Nebuleuse.png");
        it.wrapModeU = TextureWrapMode.Repeat; it.wrapModeV = TextureWrapMode.Clamp;
        it.mipmapEnabled = false; it.maxTextureSize = 4096;
        it.SaveAndReimport();
        Debug.Log("Modèles importés.");
    }

    static void Clip(string nom, bool boucle, Avatar avatar)
    {
        string p = $"{R}/Personnages/Animations/{nom}.fbx";
        var imp = (ModelImporter)AssetImporter.GetAtPath(p);
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
        imp.sourceAvatar = avatar;
        imp.importCameras = false; imp.importLights = false;
        imp.materialImportMode = ModelImporterMaterialImportMode.None;
        imp.SaveAndReimport();
        var c = imp.defaultClipAnimations[0];
        c.name = nom;
        c.loopTime = boucle;
        c.loopPose = boucle;          // boucle sans à-coup (Loop Pose)
        // "Bake Into Pose" : l'animation reste sur place, c'est le CharacterController qui déplace (chapitre 4)
        c.lockRootRotation = true; c.keepOriginalOrientation = true;
        c.lockRootHeightY = true; c.keepOriginalPositionY = true;
        c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
        imp.clipAnimations = new[] { c };
        imp.SaveAndReimport();
    }

    // ------------------------------------------------------------------ 2. SCENE
    [MenuItem("Outils/2 - Construire la station")]
    public static void Construire()
    {
        materiauxCrees.Clear();
        lit = Shader.Find("Universal Render Pipeline/Lit");
        unlit = Shader.Find("Universal Render Pipeline/Unlit");
        particules = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        foreach (var d in new[] { MAT, PREF, ANIM, R + "/Scenes", R + "/Textures" }) Dossier(d);
        Couches();
        PanneauxUI();

        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var labo = new GameObject("Labo").transform;          // géométrie statique (NavMesh)
        var dyn = new GameObject("Experiences").transform;   // objets interactifs et zones

        // ---------- Matériaux
        Texture2D texPanneau = TexturePanneau();
        Texture2D texGrille = TextureGrille();
        Material mSol = Mat("SolHall", new Color(0.34f, 0.36f, 0.4f), 0.45f, 0.78f, tex: texPanneau, tiling: new Vector2(18, 14));
        Material mMur = Mat("MurHall", new Color(0.72f, 0.74f, 0.77f), 0.25f, 0.55f, tex: texPanneau, tiling: new Vector2(6, 2));
        Material mMurSombre = Mat("MurSombre", new Color(0.12f, 0.13f, 0.15f), 0.6f, 0.6f, tex: texPanneau, tiling: new Vector2(3, 2));
        Material mPlafond = Mat("Plafond", new Color(0.3f, 0.31f, 0.33f), 0.4f, 0.4f, tex: texPanneau, tiling: new Vector2(12, 10));
        Material mCadre = Mat("Cadre", new Color(0.08f, 0.085f, 0.09f), 0.9f, 0.7f);
        Material mVerre = MatTransparent("Verre", new Color(0.6f, 0.75f, 0.9f, 0.08f), lit, 0.95f);
        Material mLumiere = Mat("BandeLumineuse", Color.white, 0f, 0.5f, emission: new Color(2.2f, 2.4f, 2.6f));
        Material mLumiereBleue = Mat("BandeBleue", Color.black, 0f, 0.5f, emission: new Color(0.3f, 1.2f, 2.6f));
        Material mMetal = Mat("MetalSombre", new Color(0.18f, 0.19f, 0.21f), 0.85f, 0.65f);
        Material mBlanc = Mat("PanneauBlanc", new Color(0.85f, 0.87f, 0.9f), 0.1f, 0.6f);
        Material mHoloSol = Mat("HoloSol", Color.black, 0f, 0.9f, emission: new Color(0.1f, 0.6f, 1.4f), tex: texGrille, tiling: new Vector2(3, 3));
        Material mHoloCone = MatTransparent("HoloCone", new Color(0.3f, 0.7f, 1f, 0.06f), unlit, 0f);
        Material mNoir = Mat("NoirAbsolu", Color.black, 0f, 0f);
        Material mRouge = Mat("VoyantRouge", Color.black, 0f, 0.5f, emission: new Color(3f, 0.2f, 0.1f));
        Material mVert = Mat("VoyantVert", Color.black, 0f, 0.5f, emission: new Color(0.2f, 3f, 0.6f));
        Material mBallon = Mat("Ballon", new Color(0.85f, 0.1f, 0.12f), 0f, 0.75f);
        Material mEau = MatTransparent("Eau", new Color(0.25f, 0.55f, 0.9f, 0.55f), lit, 0.9f);
        Material mTrajectoire = MatParticule("Trajectoire", new Color(0.4f, 1.6f, 3f, 1f));
        Material mTrainee = MatParticule("Trainee", new Color(0.5f, 1.2f, 2.5f, 0.8f));
        Material mBulles = MatParticule("Bulles", new Color(1f, 1f, 1f, 0.7f));

        // ---------- HALL (x -18..18, z -14..14, hauteur 7)
        // Sol : matériau "Epoxy" du Sci-Fi Office Pack (converti en URP)
        var epoxy = Charger<Material>("Assets/ScifiOfficeLite/Meshes/Materials/Ground Mats/Epoxy/Epoxy Ground 20m.mat");
        if (epoxy != null)
        {
            mSol = new Material(epoxy) { name = "SolHallEpoxy" };
            mSol.SetTextureScale("_BaseMap", new Vector2(3.6f, 2.8f));
            mSol = Sauver(mSol);
        }
        Boite("Sol", labo, new Vector3(0, -0.1f, 0), new Vector3(36, 0.2f, 28), mSol);
        Boite("Plafond", labo, new Vector3(0, 7.1f, 0), new Vector3(36, 0.2f, 28), mPlafond);
        for (int i = -2; i <= 2; i++)
            Boite("BandePlafond", labo, new Vector3(i * 6f, 6.95f, 0), new Vector3(0.25f, 0.06f, 24), mLumiere, false);
        // Mur nord avec la grande baie vitrée
        Boite("MurNord_Bas", labo, new Vector3(0, 0.5f, 14), new Vector3(36, 1, 0.4f), mMur);
        Boite("MurNord_Haut", labo, new Vector3(0, 6.5f, 14), new Vector3(36, 1, 0.4f), mMur);
        Boite("MurNord_G", labo, new Vector3(-15, 3.5f, 14), new Vector3(6, 5, 0.4f), mMur);
        Boite("MurNord_D", labo, new Vector3(15, 3.5f, 14), new Vector3(6, 5, 0.4f), mMur);
        Boite("BaieVitree", labo, new Vector3(0, 3.5f, 14), new Vector3(24, 5, 0.05f), mVerre);
        for (int i = -2; i <= 2; i++)
            Boite("Montant", labo, new Vector3(i * 4.8f, 3.5f, 14), new Vector3(0.22f, 5, 0.5f), mCadre);
        Boite("BandeBaie", labo, new Vector3(0, 1.02f, 13.75f), new Vector3(24, 0.05f, 0.1f), mLumiereBleue, false);
        // Mur sud
        Boite("MurSud", labo, new Vector3(0, 3.5f, -14), new Vector3(36, 7, 0.4f), mMur);
        Boite("BandeSud", labo, new Vector3(0, 0.15f, -13.75f), new Vector3(36, 0.06f, 0.1f), mLumiereBleue, false);

        // Mur ouest avec les 4 chambres de gravité
        float[] zb = { -9f, -3f, 3f, 9f };
        float[] segZ = { -14f, -11.5f, -6.5f, -5.5f, -0.5f, 0.5f, 5.5f, 6.5f, 11.5f, 14f };
        for (int i = 0; i < segZ.Length; i += 2)
        {
            float a = segZ[i], b = segZ[i + 1];
            Boite("MurOuest", labo, new Vector3(-18, 3.5f, (a + b) / 2), new Vector3(0.4f, 7, b - a), mMur);
        }
        Boite("MurOuest_Haut", labo, new Vector3(-18, 5.75f, 0), new Vector3(0.4f, 2.5f, 28), mMur);

        // Mur est avec la porte et la fenêtre du sas
        Boite("MurEst_S", labo, new Vector3(18, 3.5f, -11), new Vector3(0.4f, 7, 6), mMur);
        Boite("MurEst_DessusPorte", labo, new Vector3(18, 5f, -7), new Vector3(0.4f, 4, 2), mMur);
        Boite("MurEst_Valve", labo, new Vector3(18, 3.5f, -5.2f), new Vector3(0.4f, 7, 1.6f), mMurSombre);
        Boite("MurEst_SousFenetre", labo, new Vector3(18, 0.4f, -2.9f), new Vector3(0.4f, 0.8f, 3), mMur);
        Boite("MurEst_DessusFenetre", labo, new Vector3(18, 4.95f, -2.9f), new Vector3(0.4f, 4.1f, 3), mMur);
        Boite("FenetreSas", labo, new Vector3(18, 1.85f, -2.9f), new Vector3(0.05f, 2.1f, 3), MatTransparent("VerreSas", new Color(0.6f, 0.75f, 0.9f, 0.04f), lit, 0.1f));
        Boite("CadreFenetreSas", labo, new Vector3(17.78f, 2.92f, -2.9f), new Vector3(0.1f, 0.06f, 3.1f), mLumiereBleue, false);
        Boite("MurEst_N", labo, new Vector3(18, 3.5f, 6.3f), new Vector3(0.4f, 7, 15.4f), mMur);
        Boite("CadrePorte", labo, new Vector3(17.75f, 3.05f, -7), new Vector3(0.15f, 0.1f, 2.2f), mLumiereBleue, false);

        // ---------- SAS (x 18..24, z -10..-1, hauteur 4)
        Boite("SasSol", labo, new Vector3(21, -0.1f, -5.5f), new Vector3(6, 0.2f, 9), mMetal);
        Boite("SasPlafond", labo, new Vector3(21, 4.1f, -5.5f), new Vector3(6, 0.2f, 9), mPlafond);
        Boite("SasMurEst", labo, new Vector3(24, 2f, -5.5f), new Vector3(0.4f, 4, 9), mMurSombre);
        Boite("SasMurN", labo, new Vector3(21, 2f, -1), new Vector3(6, 4, 0.4f), mMurSombre);
        Boite("SasMurS", labo, new Vector3(21, 2f, -10), new Vector3(6, 4, 0.4f), mMurSombre);
        Boite("SasBande", labo, new Vector3(21, 3.95f, -5.5f), new Vector3(0.2f, 0.05f, 8), mLumiere, false);
        Boite("PorteExterieure", labo, new Vector3(23.75f, 1.5f, -5.5f), new Vector3(0.1f, 3, 2), mCadre);
        GameObject voyant = Boite("VoyantNavette", labo, new Vector3(23.68f, 3.2f, -5.5f), new Vector3(0.05f, 0.25f, 1.2f), mRouge, false);

        // ---------- Joueur, caméra, interface
        var joueur = CreerJoueur(mTrajectoire, out Camera camPrincipale, out JoueurInteraction ji, out LanceurObjet lanceur);

        var gestionGo = new GameObject("GestionLabo");
        var hudDoc = gestionGo.AddComponent<UIDocument>();
        hudDoc.panelSettings = panneauHud;
        hudDoc.visualTreeAsset = Charger<VisualTreeAsset>(UIP + "/Labo.uxml");
        var hud = gestionGo.AddComponent<InterfaceLabo>();
        var gestion = gestionGo.AddComponent<GestionLabo>();
        var sonSucces = Son(gestionGo, "Sons/succes.mp3", false, 0.7f, 0f, false);
        Lier(ji, "interfaceLabo", hud);
        Lier(lanceur, "interfaceLabo", hud);
        Lier(gestion, "interfaceLabo", hud);
        Lier(gestion, "sourceSucces", sonSucces);

        // ---------- Prefabs
        BalleLancer prefabBalle = CreerPrefabBalle(mTrainee);
        Rigidbody prefabPlume = CreerPrefabChute("Plume", R + "/Modeles/Plume/Plume.fbx", 1.0f, 0.02f, 9f);
        Rigidbody prefabMarteau = CreerPrefabChute("Marteau", R + "/Modeles/Marteau/Marteau.fbx", 1.0f, 1.2f, 0.01f);

        // ---------- EXPERIENCE 1 : chambres de gravité
        string[] noms = { "Terre", "Lune", "Mars", "Jupiter" };
        float[] g = { 9.81f, 1.62f, 3.71f, 24.79f };
        float[] air = { 1f, 0f, 0.01f, 1f };
        Color[] couleurs = { new Color(0.35f, 0.65f, 1f), new Color(0.85f, 0.88f, 0.95f), new Color(1f, 0.5f, 0.25f), new Color(1f, 0.75f, 0.4f) };
        string[] texPlanetes = { "Assets/Gravite/Textures/earth.jpg", R + "/Modeles/Lune/Textures/moon_color.png",
                                 R + "/Modeles/Mars/Textures/mars_color.png", "Assets/Gravite/Textures/jupiter.jpg" };
        Material mSolBaie = Mat("SolBaie", new Color(0.1f, 0.11f, 0.13f), 0.5f, 0.7f, tex: texGrille, tiling: new Vector2(6, 5),
                                emission: new Color(0.05f, 0.15f, 0.3f));
        Material mCapsule = MatTransparent("CapsuleVerre", new Color(0.85f, 0.95f, 1f, 0.14f), lit, 0.95f);
        mCapsule.SetTexture("_BaseMap", Charger<Texture2D>(R + "/Modeles/Chambre/Textures/Image_0.jpg"));
        var bac = Boite("BacBalles", labo, new Vector3(-14.6f, 0.35f, 0), new Vector3(0.8f, 0.7f, 0.8f), mMetal).transform;
        for (int i = 0; i < 4; i++)
        {
            float c = zb[i];
            Material mCouleur = Mat("Chambre" + noms[i], Color.black, 0f, 0.5f, emission: couleurs[i] * 2.2f);
            Material mChamp = MatTransparent("Champ" + noms[i], new Color(couleurs[i].r, couleurs[i].g, couleurs[i].b, 0.07f), unlit, 0f);
            Boite("SolChambre", labo, new Vector3(-21.2f, -0.1f, c), new Vector3(6.4f, 0.2f, 5f), mSolBaie);
            Boite("FondChambre", labo, new Vector3(-24.2f, 2.5f, c), new Vector3(0.4f, 5, 5), mMurSombre);
            Boite("CoteChambre", labo, new Vector3(-21.2f, 2.5f, c - 2.6f), new Vector3(6.4f, 5, 0.2f), mMurSombre);
            Boite("CoteChambre", labo, new Vector3(-21.2f, 2.5f, c + 2.6f), new Vector3(6.4f, 5, 0.2f), mMurSombre);
            Boite("PlafondChambre", labo, new Vector3(-21.2f, 4.6f, c), new Vector3(6.4f, 0.2f, 5.4f), mMurSombre);
            Boite("CadreChambre", labo, new Vector3(-17.75f, 4.52f, c), new Vector3(0.12f, 0.08f, 5f), mCouleur, false);
            Boite("CadreChambre", labo, new Vector3(-17.75f, 2.25f, c - 2.48f), new Vector3(0.12f, 4.5f, 0.06f), mCouleur, false);
            Boite("CadreChambre", labo, new Vector3(-17.75f, 2.25f, c + 2.48f), new Vector3(0.12f, 4.5f, 0.06f), mCouleur, false);
            Boite("ChampDeForce", dyn, new Vector3(-18f, 2.25f, c), new Vector3(0.02f, 4.5f, 4.9f), mChamp, false);
            Boite("LigneLancer", labo, new Vector3(-11.1f, 0.01f, c), new Vector3(0.08f, 0.02f, 5f), mCouleur, false);
            Lumiere("LumiereChambre", dyn, new Vector3(-21f, 4.1f, c), LightType.Point, couleurs[i], 10f, 16f);

            // Zone de gravité (Trigger) : de la ligne de lancer jusqu'au fond de la chambre
            var zoneGo = new GameObject("Chambre_" + noms[i]);
            zoneGo.transform.SetParent(dyn);
            zoneGo.transform.position = new Vector3(-17.75f, 2.75f, c);
            var bc = zoneGo.AddComponent<BoxCollider>();
            bc.isTrigger = true; bc.size = new Vector3(13.5f, 5.5f, 5f);
            zoneGo.layer = 2;   // Ignore Raycast
            var zone = zoneGo.AddComponent<ZoneGravite>();
            Lier(zone, "nomZone", noms[i]); Lier(zone, "gravite", g[i]); Lier(zone, "facteurAir", air[i]);
            var interieur = new GameObject("Interieur_" + noms[i]);
            interieur.transform.SetParent(dyn); interieur.transform.position = new Vector3(-21.2f, 2.3f, c);
            interieur.layer = 2;
            interieur.AddComponent<BoxCollider>().size = new Vector3(6.4f, 4.6f, 5f);
            interieur.AddComponent<ZoneChambre>();
            var baie = zoneGo.AddComponent<BaieGravite>();
            Lier(baie, "couleur", couleurs[i]);
            var panneau = PanneauMonde("Panneau_" + noms[i], dyn, UIP + "/PanneauMonde.uxml",
                new Vector3(-17.7f, 5.5f, c), Vector3.left, 1600, 700, 0.2f);
            Lier(baie, "panneau", panneau);

            // Capsule de verre avec la planète holographique
            var cap = Modele(R + "/Modeles/Chambre/Chambre.fbx", labo, new Vector3(-22.4f, 0f, c), 3.4f, Vector3.zero, true);
            foreach (var rc in cap.GetComponentsInChildren<Renderer>()) rc.sharedMaterial = mCapsule;
            var capCol = cap.AddComponent<CapsuleCollider>(); capCol.radius = 0.3f; capCol.height = 1f; capCol.center = new Vector3(0, 0.5f, 0);
            Material mPlanete = Mat("Planete" + noms[i], Color.white, 0f, 0.3f, tex: Charger<Texture2D>(texPlanetes[i]),
                                    emission: new Color(0.9f, 0.9f, 0.9f), emissionTex: true);
            var planete = Sphere("Planete" + noms[i], dyn, new Vector3(-22.4f, 1.75f, c), i == 3 ? 1.0f : 0.8f, mPlanete, false);
            planete.AddComponent<Tourner>();

            // Distributeur de balles
            var dist = Socle("Distributeur" + noms[i], dyn, new Vector3(-13.6f, 0, c - 1.7f), mMetal, mCouleur);
            var distrib = dist.AddComponent<DistributeurBalles>();
            Lier(distrib, "prefabBalle", prefabBalle);
            Lier(distrib, "sonDistributeur", Son(dist, "Sons/bip.mp3", false, 0.5f, 1f, false));
            Sphere("BalleExpo", dist.transform, dist.transform.position + Vector3.up * 1.15f, 0.22f, prefabBalle.GetComponent<Renderer>().sharedMaterial, false);

            // Plume et marteau (Apollo 15) dans la chambre de la Lune et celle de la Terre
            if (i == 0 || i == 1)
            {
                var apo = Socle("Apollo" + noms[i], dyn, new Vector3(-13.6f, 0, c + 1.7f), mMetal, mBlanc);
                var pm = apo.AddComponent<PlumeMarteau>();
                var pp = new GameObject("PointPlume").transform; pp.SetParent(apo.transform); pp.position = new Vector3(-19.6f, 3.6f, c - 0.7f);
                var pmar = new GameObject("PointMarteau").transform; pmar.SetParent(apo.transform); pmar.position = new Vector3(-19.6f, 3.6f, c + 0.7f);
                Lier(pm, "prefabPlume", prefabPlume); Lier(pm, "prefabMarteau", prefabMarteau);
                Lier(pm, "pointPlume", pp); Lier(pm, "pointMarteau", pmar);
                Lier(pm, "sonDeclic", Son(apo, "Sons/bip.mp3", false, 0.5f, 1f, false));
            }
        }

        Consigne("ConsigneGravite", dyn, new Vector3(-14.5f, 1.5f, 0), new Vector3(8f, 3f, 26f), "1 · GRAVITÉ ET LANCER",
            "But : comparer la chute d'une balle sur 4 planètes.\n" +
            "1. Approchez un distributeur, appuyez sur E.\n" +
            "2. Maintenez le clic : la puissance monte et la trajectoire s'affiche.\n" +
            "3. Relâchez pour lancer dans la chambre.\n" +
            "4. Lancez dans les 4 chambres et comparez.\n" +
            "Bonus : bouton blanc (Lune / Terre) = plume et marteau.");

        // ---------- EXPERIENCE 2 : orbites (table holographique)
        Vector3 tP = new Vector3(-7, 0, 6.5f);
        // Deux tables du Sci-Fi Office Pack de part et d'autre du vide
        var tableG = Pack("Tables/Metal/Table Metal Variant", labo, tP, 90f);
        var tableD = Pack("Tables/Metal/Table Metal Variant", labo, tP, 90f);
        Bounds bt = BornesMonde(tableG);
        float hautTable = bt.max.y;
        tableG.transform.position += new Vector3((tP.x - 1.15f - bt.extents.x) - bt.center.x, 0, 0);
        tableD.transform.position += new Vector3((tP.x + 1.15f + bt.extents.x) - bt.center.x, 0, 0);
        Material mAppui = Mat("AppuiPont", new Color(0.2f, 0.22f, 0.25f), 0.8f, 0.6f, emission: new Color(0.2f, 0.7f, 1.6f));
        Boite("AppuiGauche", labo, new Vector3(tP.x - 1.2f, hautTable + 0.03f, tP.z), new Vector3(0.25f, 0.06f, 1.1f), mAppui);
        Boite("AppuiDroit", labo, new Vector3(tP.x + 1.2f, hautTable + 0.03f, tP.z), new Vector3(0.25f, 0.06f, 1.1f), mAppui);

        GameObject prefabBois = CreerPrefabPoutre("PoutreBois", R + "/Modeles/PoutreBois/PoutreBois.fbx",
            Mat("PoutreBois", new Color(0.85f, 0.75f, 0.6f), 0f, 0.35f, emission: Color.black,
                tex: Charger<Texture2D>(R + "/Modeles/PoutreBois/Textures/Planks_D.png")), 3f);
        GameObject prefabAcier = CreerPrefabPoutre("PoutreAcier", R + "/Modeles/PoutreAcier/PoutreAcier.fbx",
            Mat("PoutreAcier", new Color(0.6f, 0.63f, 0.68f), 0.9f, 0.6f, emission: Color.black), 8f);
        Material mBronze = Mat("Masse", new Color(0.55f, 0.42f, 0.18f), 0.9f, 0.6f);
        Rigidbody m2 = CreerPrefabMasse("Masse2kg", 0.24f, 2f, mBronze);
        Rigidbody m5 = CreerPrefabMasse("Masse5kg", 0.32f, 5f, mBronze);
        Rigidbody m10 = CreerPrefabMasse("Masse10kg", 0.42f, 10f, mBronze);

        var pontGo = new GameObject("Pont");
        pontGo.transform.SetParent(dyn); pontGo.transform.position = new Vector3(tP.x, hautTable + 0.06f, tP.z);
        pontGo.layer = layerInteractable;
        var bcp = pontGo.AddComponent<BoxCollider>(); bcp.isTrigger = true; bcp.size = new Vector3(3.2f, 1.6f, 1.8f); bcp.center = new Vector3(0, 0.5f, 0);
        var zoneCharge = new GameObject("ZoneCharge");
        zoneCharge.transform.SetParent(pontGo.transform, false); zoneCharge.layer = 2;
        var zc = zoneCharge.AddComponent<BoxCollider>(); zc.isTrigger = true; zc.size = new Vector3(2.3f, 0.9f, 1.0f); zc.center = new Vector3(0, 0.4f, 0);
        var pont = pontGo.AddComponent<ExperiencePont>();
        Lier(pont, "prefabBois", prefabBois); Lier(pont, "prefabAcier", prefabAcier);
        Lier(pont, "materiauFantome", MatTransparent("FantomePoutre", new Color(0.3f, 1f, 0.5f, 0.35f), unlit, 0f));
        Lier(pont, "zoneCharge", zc);
        Lier(pont, "panneau", PanneauMonde("PanneauPont", dyn, UIP + "/PanneauMonde.uxml", tP + new Vector3(0, 3.6f, 2.4f), Vector3.forward, 2000, 900, 0.17f));
        Lier(pont, "sonPose", Son(pontGo, "Sons/amarrage.mp3", false, 0.5f, 1f, false));
        Lier(pont, "sonCraquementBois", Son(pontGo, "Sons/craquement_bois.mp3", false, 1f, 1f, false));
        Lier(pont, "sonCraquementAcier", Son(pontGo, "Sons/choc.mp3", false, 1f, 1f, false));

        // Supports devant le pont : poutres bois / acier, masses 2 / 5 / 10 kg, console de démontage
        Material mRougeSocle = Mat("SocleRouge", Color.black, 0f, 0.5f, emission: new Color(2.5f, 0.2f, 0.15f));
        var supBois = Socle("SupportBois", dyn, tP + new Vector3(-2.8f, 0, -2.3f), mMetal, mHoloSol);
        var supAcier = Socle("SupportAcier", dyn, tP + new Vector3(-1.6f, 0, -2.3f), mMetal, mHoloSol);
        var supM2 = Socle("SupportMasse2", dyn, tP + new Vector3(0.0f, 0, -2.3f), mMetal, mBlanc);
        var supM5 = Socle("SupportMasse5", dyn, tP + new Vector3(1.1f, 0, -2.3f), mMetal, mBlanc);
        var supM10 = Socle("SupportMasse10", dyn, tP + new Vector3(2.2f, 0, -2.3f), mMetal, mBlanc);
        var supDem = Socle("ConsoleDemonter", dyn, tP + new Vector3(3.4f, 0, -2.3f), mMetal, mRougeSocle);
        void Support(GameObject socle, SupportPont.Type type, Rigidbody masse)
        {
            var sp = socle.AddComponent<SupportPont>();
            Lier(sp, "pont", pont); Lier(sp, "type", (int)type);
            if (masse != null) Lier(sp, "prefabMasse", masse);
            Lier(sp, "son", Son(socle, "Sons/bip.mp3", false, 0.5f, 1f, false));
        }
        Support(supBois, SupportPont.Type.PoutreBois, null);
        Support(supAcier, SupportPont.Type.PoutreAcier, null);
        Support(supM2, SupportPont.Type.Masse, m2);
        Support(supM5, SupportPont.Type.Masse, m5);
        Support(supM10, SupportPont.Type.Masse, m10);
        Support(supDem, SupportPont.Type.Demonter, null);
        // Exemples posés sur les supports
        Expo(prefabBois, supBois.transform, 0.6f);
        Expo(prefabAcier, supAcier.transform, 0.6f);
        Expo(m2.gameObject, supM2.transform, 1f); Expo(m5.gameObject, supM5.transform, 1f); Expo(m10.gameObject, supM10.transform, 1f);
        Lumiere("SpotPont", dyn, tP + Vector3.up * 5.8f, LightType.Spot, new Color(0.9f, 0.95f, 1f), 25f, 35f, new Vector3(90, 0, 0));
        Consigne("ConsignePont", dyn, tP + new Vector3(0, 1.5f, -0.8f), new Vector3(9f, 3f, 8f), "2 · CONSTRUIRE UN PONT",
            "But : construire un pont et trouver la charge qu'il supporte.\n" +
            "1. E sur un support : prenez une poutre en bois ou en acier.\n" +
            "2. Visez un emplacement vert sur le pont, E : posez la poutre.\n" +
            "   (2 poutres de tablier = pont droit, + diagonales et montant = treillis)\n" +
            "3. E sur les supports blancs : ajoutez des masses de 2, 5 ou 10 kg.\n" +
            "4. Le pont cède ? Notez la charge, console rouge pour recommencer.");

        // ---------- EXPERIENCE 5 : circuit électrique (plaque de montage sur deux bureaux)
        Vector3 tC = new Vector3(10f, 0, -8.6f);
        var bureauA = Pack("Tables/White Wood/Drawer Table Long White Wood Variant", labo, tC, 0f);
        Bounds bb = BornesMonde(bureauA);
        var bureauB = Pack("Tables/White Wood/Drawer Table Long White Wood Variant", labo, tC, 180f);
        bureauA.transform.position += new Vector3(tC.x - bb.center.x, 0, (tC.z + bb.extents.z) - bb.center.z);
        Bounds bb2 = BornesMonde(bureauB);
        bureauB.transform.position += new Vector3(tC.x - bb2.center.x, 0, (tC.z - bb2.extents.z) - bb2.center.z);
        float hautBureau = bb.max.y;
        float kC = Mathf.Min(bb.size.x * 0.92f / 2f, bb.size.z * 2f * 0.92f / 1.2f, 1.25f);

        var mapCircuit = new Dictionary<string, Material> {
            { "Laiton", Mat("CircLaiton", new Color(0.8f, 0.62f, 0.28f), 1f, 0.7f) },
            { "PlastiqueNoir", Mat("CircPlastique", new Color(0.05f, 0.05f, 0.06f), 0f, 0.55f) },
            { "PileCorps", Mat("CircPileCorps", new Color(0.06f, 0.28f, 0.8f), 0.3f, 0.65f, emission: Color.black) },
            { "PilePlus", Mat("CircPilePlus", new Color(0.85f, 0.08f, 0.06f), 0.3f, 0.65f) },
            { "Acier", Mat("CircAcier", new Color(0.78f, 0.79f, 0.81f), 1f, 0.75f) },
            { "Verre", Mat("CircVerre", new Color(0.92f, 0.92f, 0.86f), 0f, 0.92f, emission: Color.black) },
            { "Filament", Mat("CircFilament", new Color(0.6f, 0.45f, 0.3f), 0.6f, 0.6f, emission: Color.black) },
            { "BoisSombre", Mat("CircBoisSombre", new Color(0.35f, 0.2f, 0.1f), 0f, 0.4f) },
            { "Cuivre", Mat("CircCuivre", new Color(0.88f, 0.48f, 0.28f), 1f, 0.7f) },
            { "PoigneeRouge", Mat("CircPoignee", new Color(0.8f, 0.05f, 0.05f), 0f, 0.6f) },
            { "GaineRouge", Mat("CircGaine", new Color(0.78f, 0.07f, 0.05f), 0f, 0.55f) },
            { "BoisClair", Mat("CircBoisClair", new Color(0.62f, 0.44f, 0.26f), 0f, 0.45f) },
            { "Cadre", Mat("CircCadre", new Color(0.12f, 0.13f, 0.15f), 0.7f, 0.6f) },
            { "BorneNoire", Mat("CircBorne", new Color(0.05f, 0.05f, 0.05f), 0.2f, 0.6f) } };
        string MC = R + "/Modeles/Circuit/";
        GameObject pFil = CreerPrefabComposant("CompFil", MC + "Fil.fbx", 1.0f, mapCircuit, false);
        GameObject pLampe = CreerPrefabComposant("CompLampe", MC + "Lampe.fbx", 0.52f, mapCircuit, true);
        GameObject pPile = CreerPrefabComposant("CompPile", MC + "Pile.fbx", 0.6f, mapCircuit, false);
        GameObject pInter = CreerPrefabComposant("CompInterrupteur", MC + "Interrupteur.fbx", 0.52f, mapCircuit, false);

        var circuitGo = new GameObject("Circuit");
        circuitGo.transform.SetParent(dyn); circuitGo.transform.position = new Vector3(tC.x, hautBureau, tC.z);
        var plaque = Modele(MC + "Plaque.fbx", circuitGo.transform, new Vector3(tC.x, hautBureau, tC.z), 2f, Vector3.zero, true);
        RemplacerMateriaux(plaque, mapCircuit);
        circuitGo.transform.localScale = Vector3.one * kC;   // plaque et composants à l'échelle des bureaux
        circuitGo.layer = layerInteractable;
        var bcc = circuitGo.AddComponent<BoxCollider>(); bcc.isTrigger = true; bcc.size = new Vector3(2.6f, 1.4f, 1.8f); bcc.center = new Vector3(0, 0.5f, 0);
        var circuit = circuitGo.AddComponent<CircuitElectrique>();
        Lier(circuit, "prefabFil", pFil); Lier(circuit, "prefabLampe", pLampe);
        Lier(circuit, "prefabPile", pPile); Lier(circuit, "prefabInterrupteur", pInter);
        Lier(circuit, "materiauFantome", MatTransparent("FantomeCircuit", new Color(0.3f, 1f, 0.5f, 0.45f), unlit, 0f));
        Lier(circuit, "panneau", PanneauMonde("PanneauCircuit", dyn, UIP + "/PanneauMonde.uxml", tC + new Vector3(0, 3.0f, -1.9f), Vector3.back, 2000, 900, 0.17f));
        Lier(circuit, "sonPose", Son(circuitGo, "Sons/bip.mp3", false, 0.5f, 1f, false));
        Lier(circuit, "sonClic", Son(circuitGo, "Sons/tic.wav", false, 1f, 1f, false));
        Lier(circuit, "sonGrille", Son(circuitGo, "Sons/choc.mp3", false, 0.8f, 1f, false));

        // Supports : pile, lampe, interrupteur, fil, console rouge de démontage
        (string, Composant, GameObject, Material)[] supportsC = {
            ("SupportPile", Composant.Pile, pPile, mHoloSol), ("SupportLampe", Composant.Lampe, pLampe, mHoloSol),
            ("SupportInterrupteur", Composant.Interrupteur, pInter, mHoloSol), ("SupportFil", Composant.Fil, pFil, mHoloSol),
            ("ConsoleCircuit", Composant.Aucun, null, mRougeSocle) };
        for (int k = 0; k < supportsC.Length; k++)
        {
            var (nomS, comp, prefabS, dessus) = supportsC[k];
            var soc = Socle(nomS, dyn, tC + new Vector3(2.4f - 1.2f * k, 0, 2.3f)   /* pile à gauche vue de la scientifique */, mMetal, dessus);
            var sc = soc.AddComponent<SupportCircuit>();
            Lier(sc, "circuit", circuit); Lier(sc, "composant", (int)comp);
            Lier(sc, "son", Son(soc, "Sons/bip.mp3", false, 0.5f, 1f, false));
            if (prefabS != null)
            {
                var ex = (GameObject)PrefabUtility.InstantiatePrefab(prefabS);
                ex.transform.SetParent(soc.transform, false);
                ex.transform.position = soc.transform.position + Vector3.up * 1.03f;
                ex.transform.localScale = Vector3.one * (comp == Composant.Fil ? 0.5f : 1f);
            }
        }
        Lumiere("SpotCircuit", dyn, tC + Vector3.up * 5.8f, LightType.Spot, new Color(0.95f, 0.95f, 1f), 25f, 30f, new Vector3(90, 0, 0));
        Consigne("ConsigneCircuit", dyn, tC + new Vector3(0, 1.5f, 1.2f), new Vector3(8f, 3f, 6f), "5 · CIRCUIT ÉLECTRIQUE",
            "But : allumer des lampes et comparer série et parallèle.\n" +
            "1. E sur un support : prenez une pile, une lampe, un interrupteur ou un fil.\n" +
            "2. Visez un emplacement vert entre deux bornes, E : posez-le.\n" +
            "3. Fermez la boucle, puis fermez l'interrupteur (E).\n" +
            "4. Deux lampes en série, puis en parallèle : comparez l'éclat et le courant.");

        // ---------- EXPERIENCE 4 : trou noir et dilatation du temps
        Vector3 tT = new Vector3(7, 0, 6.5f);
        var tableT = TableHolo("TableTrouNoir", dyn, tT, mMetal, mHoloSol, mHoloCone, 6.0f);
        Vector3 cTN = tT + Vector3.up * 1.45f;
        var trouNoir = Modele(R + "/Modeles/TrouNoir/TrouNoir.fbx", dyn, cTN, 2.4f, Vector3.zero, false);
        trouNoir.AddComponent<Tourner>();
        var horizon = Sphere("Horizon", dyn, cTN, 0.9f, mNoir, false);
        Lumiere("LumiereDisque", dyn, cTN, LightType.Point, new Color(1f, 0.6f, 0.3f), 8f, 6f);
        var anneauHorizon = new GameObject("CercleHorizon").AddComponent<LineRenderer>();
        anneauHorizon.transform.SetParent(dyn);
        Cercle(anneauHorizon, cTN + Vector3.down * 0.3f, 0.55f, MatParticule("CercleHorizon", new Color(2.5f, 0.3f, 0.2f, 0.8f)));
        Material mTerreTN = Mat("TerreTrouNoir", Color.white, 0f, 0.3f, tex: Charger<Texture2D>(texPlanetes[0]),
                                emission: new Color(0.35f, 0.35f, 0.35f), emissionTex: true);
        var terre = Sphere("Terre", dyn, tT + new Vector3(-1.2f, 1.45f, 2.3f), 0.7f, mTerreTN, false);
        terre.AddComponent<Tourner>();
        // Horloge de la Terre, sur un pied, lisible depuis le sud
        Cylindre("PiedHorlogeTerre", dyn, tT + new Vector3(-1.2f, 1.5f, 3.25f), new Vector3(0.08f, 0.6f, 0.08f), mMetal, false);
        var hTerre = Horloge("HorlogeTerre", dyn, tT + new Vector3(-1.2f, 2.55f, 3.25f), 1.0f, Vector3.forward);
        // La planète bleue que la scientifique déplace à la main
        var planeteBleue = new GameObject("PlaneteBleue");
        planeteBleue.transform.SetParent(dyn); planeteBleue.transform.position = tT + new Vector3(1.8f, 1.45f, -1.5f);
        planeteBleue.layer = layerInteractable;
        var scp = planeteBleue.AddComponent<SphereCollider>(); scp.radius = 0.6f; scp.isTrigger = true;
        Modele(R + "/Modeles/Neptune/Neptune.fbx", planeteBleue.transform, planeteBleue.transform.position, 0.7f, Vector3.zero, false);
        var halo = Sphere("Halo", planeteBleue.transform, planeteBleue.transform.position, 0.82f, MatParticule("HaloPlanete", new Color(0.3f, 0.8f, 2.5f, 0.18f)), false);
        var hPlanete = Horloge("HorlogePlanete", planeteBleue.transform, planeteBleue.transform.position + Vector3.up * 1.3f, 0.6f, Vector3.forward);
        hPlanete.transform.parent.gameObject.AddComponent<FaceCamera>();
        var tt = planeteBleue.AddComponent<TableTrouNoir>();
        Lier(tt, "trouNoir", horizon.transform); Lier(tt, "planete", planeteBleue.transform);
        Lier(tt, "rayonHorizon", 0.5f); Lier(tt, "rayonMax", 2.7f);
        Lier(tt, "horlogeTerre", hTerre); Lier(tt, "horlogePlanete", hPlanete);
        Lier(tt, "halo", halo.GetComponent<Renderer>());
        var horloges = PanneauMonde("PanneauTemps", dyn, UIP + "/Horloges.uxml", tT + new Vector3(1.2f, 4.2f, 3.4f), Vector3.forward, 2200, 1000, 0.2f);
        Lier(tt, "panneau", horloges);
        var graphe = new GameObject("Graphe").transform;
        graphe.SetParent(dyn); graphe.SetPositionAndRotation(tT + new Vector3(3.9f, 2.2f, -0.6f), Quaternion.LookRotation(new Vector3(0.6f, 0, 1f)));
        Boite("FondGraphe", graphe, graphe.position + graphe.forward * 0.03f, new Vector3(2.1f, 1.2f, 0.02f), mMurSombre, false).transform.rotation = graphe.rotation;
        var courbe = graphe.gameObject.AddComponent<LineRenderer>();
        courbe.material = MatParticule("Courbe", new Color(3f, 1.6f, 0.5f, 1f)); courbe.widthMultiplier = 0.03f;
        Material mMarq = Mat("Marqueur", Color.white, 0.2f, 0.6f, emission: new Color(0.3f, 1.4f, 3f));
        var marqueur = Sphere("MarqueurCourbe", graphe, graphe.position, 0.1f, mMarq, false).transform;
        Lier(tt, "courbe", courbe); Lier(tt, "marqueurCourbe", marqueur);
        Lier(tt, "sonTic", Son(planeteBleue, "Sons/tic.wav", false, 1f, 0.7f, false));
        // Musique "Tick-Tock" : on ne l'entend qu'autour de la table (son 3D)
        var musTic = Son(tableT, "Musique/TickTock.mp3", true, 0.75f, 1f, true);
        musTic.minDistance = 4f; musTic.maxDistance = 11f; musTic.rolloffMode = AudioRolloffMode.Linear;
        Lumiere("SpotTrouNoir", dyn, tT + Vector3.up * 5.8f, LightType.Spot, new Color(1f, 0.75f, 0.5f), 25f, 30f, new Vector3(90, 0, 0));
        Consigne("ConsigneTemps", dyn, tT + new Vector3(0, 1.5f, -0.5f), new Vector3(9f, 3f, 9f), "4 · DILATATION DU TEMPS",
            "But : voir le temps ralentir près d'un trou noir.\n" +
            "• L'horloge de la Terre donne le temps normal.\n" +
            "1. Approchez la planète bleue, appuyez sur E : vous la tenez.\n" +
            "2. Visez la table avec la souris : la planète suit votre main.\n" +
            "3. Rapprochez-la du trou noir : son horloge et son tic-tac ralentissent.\n" +
            "4. E : posez la planète.");

        // ---------- EXPERIENCE 3a : module rotatif, navette et poste de pilotage
        var module = new GameObject("ModuleRotatif");
        module.transform.position = new Vector3(0, 9, 80);
        var rbm = module.AddComponent<Rigidbody>(); rbm.isKinematic = true; rbm.useGravity = false;
        Lier(module.AddComponent<ModuleRotatif>(), "omega", 15f);
        var station = Modele(R + "/Modeles/StationExt/StationExt.fbx", module.transform, module.transform.position, 46f, Vector3.zero, false);
        Bounds bs = BornesMonde(station);
        float avant = bs.min.z;
        var anneau = Cylindre("AnneauAmarrage", module.transform, new Vector3(0, 9, avant - 0.3f), new Vector3(3.2f, 0.3f, 3.2f), mLumiereBleue);
        anneau.transform.rotation = Quaternion.Euler(90, 0, 0);
        Cylindre("CoeurAmarrage", module.transform, new Vector3(0, 9, avant - 0.1f), new Vector3(2.6f, 0.5f, 2.6f), mMetal).transform.rotation = Quaternion.Euler(90, 0, 0);
        for (int k = 0; k < 4; k++)
        {
            float ang = k * 90f * Mathf.Deg2Rad;
            Boite("RepereAmarrage", module.transform, new Vector3(Mathf.Cos(ang) * 1.9f, 9 + Mathf.Sin(ang) * 1.9f, avant - 0.45f),
                  new Vector3(0.3f, 0.3f, 0.3f), k == 0 ? mRouge : mVert, false);
        }
        var portModule = new GameObject("PortModule").transform;
        portModule.SetParent(module.transform); portModule.position = new Vector3(0, 9, avant - 0.45f);
        Lumiere("LumiereModule", module.transform, new Vector3(0, 9, avant - 6f), LightType.Point, new Color(0.6f, 0.85f, 1f), 30f, 6f);

        var navette = new GameObject("Navette");
        navette.transform.position = new Vector3(0, 9, avant - 15f);
        var navModele = Modele(R + "/Modeles/Navette/Navette.fbx", navette.transform, navette.transform.position, 5f, new Vector3(90, 0, 0), false);
        Bounds bn = BornesMonde(navModele);
        var portNav = new GameObject("PortNavette").transform;
        portNav.SetParent(navette.transform); portNav.position = new Vector3(0, 9, bn.max.z + 0.05f);
        var camCockpit = new GameObject("CameraCockpit").AddComponent<Camera>();
        camCockpit.transform.SetParent(navette.transform);
        camCockpit.transform.SetPositionAndRotation(new Vector3(0, 9.15f, bn.max.z + 0.25f), Quaternion.identity);
        camCockpit.fieldOfView = 68f; camCockpit.nearClipPlane = 0.05f; camCockpit.farClipPlane = 5000f;
        camCockpit.gameObject.AddComponent<AudioListener>();
        camCockpit.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var rbn = navette.AddComponent<Rigidbody>(); rbn.useGravity = false; rbn.interpolation = RigidbodyInterpolation.Interpolate;
        var nc = navette.AddComponent<NavetteControle>();
        Lier(nc, "module", module.GetComponent<ModuleRotatif>());
        Lier(nc, "portNavette", portNav); Lier(nc, "portModule", portModule);
        Lier(nc, "cameraCockpit", camCockpit); Lier(nc, "cameraPrincipale", camPrincipale);
        Lier(nc, "interfaceLabo", hud);
        Lier(nc, "consignes", Consigne("ConsigneNavette", navette.transform, navette.transform.position + Vector3.down * 30f, Vector3.one * 0.1f, "3 · AMARRAGE",
            "But : amarrer la navette au module qui tourne.\n" +
            "1. Q / D : faites tourner la navette comme le module\n    (le curseur blanc dans la zone verte).\n" +
            "2. Lâchez Q / D : la rotation se verrouille.\n" +
            "3. Z : avancez doucement (barre verte), S : freinez.\n" +
            "4. Touchez l'anneau bleu : amarrage !\n" +
            "E : quitter le cockpit."));
        Lier(nc, "sonMoteur", Son(navette, "Sons/moteur.mp3", true, 0.5f, 0f, false));
        Lier(nc, "sonAlarme", Son(navette, "Sons/alarme.mp3", true, 0.5f, 0f, false));
        Lier(nc, "sonChoc", Son(navette, "Sons/choc.mp3", false, 1f, 0f, false));
        Lier(nc, "sonAmarrage", Son(navette, "Sons/amarrage.mp3", false, 1f, 0f, false));
        Lier(nc, "musique", Son(navette, "Musique/NoTimeForCaution.mp3", false, 0f, 0f, false));
        Lumiere("PhareNavette", navette.transform, new Vector3(0, 9, bn.max.z + 0.5f), LightType.Spot, Color.white, 60f, 3f, Vector3.zero);

        var poste = new GameObject("PostePilotage");
        poste.transform.SetParent(dyn); poste.transform.position = new Vector3(12, 0, 10.6f);
        poste.layer = layerInteractable;
        Boite("Pupitre", poste.transform, new Vector3(12, 0.5f, 11), new Vector3(3.2f, 1f, 1f), mMetal).layer = layerInteractable;
        var ecran = Boite("EcranPilotage", poste.transform, new Vector3(12, 1.35f, 11.35f), new Vector3(2.6f, 0.9f, 0.05f), mLumiereBleue, false);
        ecran.transform.rotation = Quaternion.Euler(-20, 0, 0);
        Manche(poste.transform, new Vector3(12.9f, 1f, 10.8f), 0.3f);
        Manche(poste.transform, new Vector3(11.1f, 1f, 10.8f), 0.3f);
        var poBox = poste.AddComponent<BoxCollider>(); poBox.isTrigger = true; poBox.size = new Vector3(3.4f, 2f, 2f); poBox.center = new Vector3(0, 1, 0.3f);
        var pp2 = poste.AddComponent<PostePilotage>();
        Consigne("ConsignePoste", dyn, new Vector3(13, 1.5f, 9f), new Vector3(6f, 3f, 5f), "3 · AMARRAGE ET SAS",
            "1. Appuyez sur E au poste de pilotage.\n" +
            "2. Dans le cockpit, faites tourner la navette comme le module (Q / D).\n" +
            "3. Avancez doucement (Z) et touchez l'anneau.\n" +
            "4. Ensuite : allez au sas (porte à droite).");
        Lier(pp2, "navette", nc);
        Lumiere("SpotPoste", dyn, new Vector3(12, 5.5f, 10), LightType.Spot, new Color(0.6f, 0.85f, 1f), 30f, 25f, new Vector3(90, 0, 0));

        // ---------- EXPERIENCE 3b : le sas
        var sasGo = new GameObject("Sas");
        sasGo.transform.SetParent(dyn); sasGo.transform.position = new Vector3(21, 2, -5.5f);
        sasGo.layer = 2;
        var sbc = sasGo.AddComponent<BoxCollider>(); sbc.isTrigger = true; sbc.size = new Vector3(5.6f, 4, 8.6f);
        var zoneSas = sasGo.AddComponent<ZoneGravite>();
        Lier(zoneSas, "nomZone", "Sas"); Lier(zoneSas, "gravite", 9.81f); Lier(zoneSas, "facteurAir", 0f);
        var sas = sasGo.AddComponent<Sas>();
        Cylindre("PiedBallon", dyn, new Vector3(20.0f, 0.65f, -4.1f), new Vector3(0.08f, 0.65f, 0.08f), mMetal);
        var ballon = Sphere("Ballon", dyn, new Vector3(20.0f, 1.75f, -4.1f), 0.45f, mBallon, false);
        Boite("TableSas", labo, new Vector3(19.6f, 0.45f, -1.8f), new Vector3(1.0f, 0.9f, 0.7f), mMetal);
        var becher = Cylindre("Becher", dyn, new Vector3(19.6f, 1.12f, -1.8f), new Vector3(0.36f, 0.22f, 0.36f), mVerre, false);
        Cylindre("Eau", dyn, new Vector3(19.6f, 1.08f, -1.8f), new Vector3(0.33f, 0.17f, 0.33f), mEau, false);
        var bulles = Bulles(dyn, new Vector3(19.6f, 0.95f, -1.8f), mBulles);
        // Manomètre (cadran + aiguille) sur le mur du labo, au-dessus de la valve
        var cadran = Cylindre("Cadran", dyn, new Vector3(17.77f, 2.3f, -5.25f), new Vector3(0.42f, 0.02f, 0.42f), mBlanc, false);
        cadran.transform.rotation = Quaternion.Euler(0, 0, 90);
        var pivot = new GameObject("Aiguille").transform; pivot.SetParent(dyn);
        pivot.SetPositionAndRotation(new Vector3(17.74f, 2.3f, -5.25f), Quaternion.LookRotation(Vector3.right));
        var aiguilleRot = new GameObject("AiguilleRotation").transform; aiguilleRot.SetParent(pivot, false);
        var aig = Boite("AiguilleCorps", aiguilleRot, Vector3.zero, new Vector3(0.015f, 0.17f, 0.01f), mRouge, false);
        aig.transform.localPosition = new Vector3(0, 0.07f, 0); aig.transform.localRotation = Quaternion.identity;
        var jauge = Modele(R + "/Modeles/Manometre/Manometre.fbx", dyn, new Vector3(17.7f, 3.0f, -5.25f), 0.3f, new Vector3(0, -90, 0), false);
        // Porte intérieure animée (Animator, Bool IsOpen)
        var porte = new GameObject("PorteSas");
        porte.transform.SetParent(dyn); porte.transform.position = new Vector3(18, 1.5f, -7);
        // Porte vitrée : on voit l'expérience du sas avant d'entrer
        var panneauPorte = Boite("Panneau", porte.transform, porte.transform.position, new Vector3(0.08f, 3f, 2f),
                                 MatTransparent("VerrePorte", new Color(0.55f, 0.75f, 0.95f, 0.12f), lit, 0.3f));
        Boite("CadrePorteHaut", panneauPorte.transform, porte.transform.position + new Vector3(0, 1.45f, 0), new Vector3(0.12f, 0.1f, 2f), mCadre, false);
        Boite("CadrePorteBas", panneauPorte.transform, porte.transform.position + new Vector3(0, -1.45f, 0), new Vector3(0.12f, 0.1f, 2f), mCadre, false);
        Boite("CadrePorteG", panneauPorte.transform, porte.transform.position + new Vector3(0, 0, -0.97f), new Vector3(0.12f, 3f, 0.08f), mCadre, false);
        Boite("CadrePorteD", panneauPorte.transform, porte.transform.position + new Vector3(0, 0, 0.97f), new Vector3(0.12f, 3f, 0.08f), mCadre, false);
        panneauPorte.transform.localPosition = Vector3.zero;
        Boite("BandePorte", panneauPorte.transform, porte.transform.position + new Vector3(-0.11f, 0, 0), new Vector3(0.02f, 0.1f, 1.8f), mLumiereBleue, false);
        var animPorte = porte.AddComponent<Animator>();
        animPorte.runtimeAnimatorController = ControleurPorte();
        var panSas = PanneauMonde("PanneauSas", dyn, UIP + "/PanneauSas.uxml", new Vector3(17.75f, 4.2f, -2.9f), Vector3.right, 1800, 1000, 0.15f);
        Lier(sas, "ballon", ballon.transform); Lier(sas, "bulles", bulles);
        Lier(sas, "aiguilleManometre", aiguilleRot); Lier(sas, "porte", animPorte);
        Lier(sas, "panneau", panSas); Lier(sas, "voyantNavette", voyant.GetComponent<Renderer>());
        Lier(sas, "materiauVoyantRouge", mRouge); Lier(sas, "materiauVoyantVert", mVert);
        Lier(sas, "sonPorte", Son(porte, "Sons/porte.mp3", false, 1f, 1f, false));
        Lier(sas, "sonAir", Son(sasGo, "Sons/air.mp3", true, 0f, 0.5f, false));
        var lumiereSas = Lumiere("LumiereSas", dyn, new Vector3(21.5f, 3.6f, -4.5f), LightType.Point, new Color(1f, 0.3f, 0.2f), 8f, 4f);
        Lier(sas, "lumiereSas", lumiereSas);
        // Valve
        var valveGo = new GameObject("Valve");
        valveGo.transform.SetParent(dyn); valveGo.transform.position = new Vector3(17.6f, 1.35f, -5.25f);
        valveGo.layer = layerInteractable;
        var roue = new GameObject("Roue").transform; roue.SetParent(valveGo.transform);
        roue.SetPositionAndRotation(valveGo.transform.position, Quaternion.LookRotation(Vector3.left));
        var modValve = Modele(R + "/Modeles/Valve/Valve.fbx", null, valveGo.transform.position, 0.6f, Vector3.zero, false);
        AlignerAxeFin(modValve, roue);
        Material mValve = Mat("Valve", Color.white, 0.8f, 0.45f, tex: Charger<Texture2D>(R + "/Modeles/Valve/Textures/Valve_diffuse.png"));
        foreach (var rr in modValve.GetComponentsInChildren<Renderer>()) rr.sharedMaterial = mValve;
        var vcol = valveGo.AddComponent<SphereCollider>(); vcol.radius = 0.5f; vcol.isTrigger = true;
        var pjV = new GameObject("PointJoueur").transform; pjV.SetParent(valveGo.transform);
        pjV.SetPositionAndRotation(new Vector3(16.85f, 0, -5.25f), Quaternion.LookRotation(Vector3.right));
        var valve = valveGo.AddComponent<Valve>();
        Lier(valve, "sas", sas); Lier(valve, "roue", roue); Lier(valve, "pointJoueur", pjV);
        Lier(valve, "sonGrincement", Son(valveGo, "Sons/valve.mp3", true, 0.7f, 1f, false));
        Consigne("ConsigneSas", dyn, new Vector3(15.5f, 1.5f, -4.5f), new Vector3(5f, 3f, 7f), "3 · LE SAS (VIDE D'AIR)",
            "Le sas est presque vide d'air : regardez par la fenêtre.\n" +
            "• le ballon est énorme   • l'eau bout à 20 °C   • la porte est bloquée\n" +
            "1. Appuyez sur E devant la valve.\n" +
            "2. Maintenez le clic pour la tourner : l'air entre.\n" +
            "3. À 101 kPa la porte s'ouvre : entrez dans le sas.\n" +
            "Bonus : bouton blanc = plume et marteau dans le sas.");
        // Plume et marteau dans le sas (console côté labo)
        var apoSas = Socle("ApolloSas", dyn, new Vector3(16.9f, 0, -1.9f), mMetal, mBlanc);
        var pmS = apoSas.AddComponent<PlumeMarteau>();
        var ppS = new GameObject("PointPlume").transform; ppS.SetParent(apoSas.transform); ppS.position = new Vector3(21.0f, 3.4f, -3.4f);
        var pmS2 = new GameObject("PointMarteau").transform; pmS2.SetParent(apoSas.transform); pmS2.position = new Vector3(21.0f, 3.4f, -2.5f);
        Lier(pmS, "prefabPlume", prefabPlume); Lier(pmS, "prefabMarteau", prefabMarteau);
        Lier(pmS, "pointPlume", ppS); Lier(pmS, "pointMarteau", pmS2);
        Lier(pmS, "sonDeclic", Son(apoSas, "Sons/bip.mp3", false, 0.5f, 1f, false));

        // ---------- ROBOT
        var robot = CreerRobot(joueur.transform, bac, out RobotAssistant ra);

        // ---------- Points de guidage
        Transform Pt(string n, Vector3 p) { var t = new GameObject(n).transform; t.SetParent(dyn); t.position = p; return t; }
        Lier(gestion, "pointsExperiences", new Object[] {
            Pt("PointGravite", new Vector3(-12.5f, 0, 0)), Pt("PointOrbites", new Vector3(-7, 0, 3.4f)),
            Pt("PointAmarrage", new Vector3(12, 0, 8.6f)), Pt("PointTemps", new Vector3(8.5f, 0, 2.8f)),
            Pt("PointCircuit", new Vector3(10f, 0, -5.6f)) });
        Lier(gestion, "pointSas", Pt("PointSas", new Vector3(16.2f, 0, -3.6f)));

        // ---------- Décor du laboratoire
        Decor(labo, dyn, mMetal, mCadre, mMurSombre, mLumiere, mLumiereBleue, mHoloSol);

        // ---------- Décor extérieur : planète géante et lumière du soleil
        Material mGeante = Mat("PlaneteGeante", Color.white, 0f, 0.2f, tex: Charger<Texture2D>(texPlanetes[3]));
        var geante = Sphere("PlaneteGeante", null, new Vector3(-260, -60, 520), 300f, mGeante, false);
        geante.transform.rotation = Quaternion.Euler(10, 0, 25);
        Lumiere("Soleil", null, new Vector3(0, 30, 0), LightType.Directional, new Color(0.95f, 0.96f, 1f), 0f, 1.3f, new Vector3(28, 200, 0));
        for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                Lumiere("Plafonnier", dyn, new Vector3(i * 11f, 6.5f, j * 8f), LightType.Point, new Color(0.85f, 0.9f, 1f), 16f, 9f);

        // ---------- Ambiance, ciel, post-traitement
        var ciel = new Material(Shader.Find("Skybox/Panoramic"));
        ciel.SetTexture("_MainTex", Charger<Texture2D>(R + "/Textures/Nebuleuse.png"));
        ciel.SetFloat("_Exposure", 0.9f);
        AssetDatabase.CreateAsset(ciel, MAT + "/Ciel.mat");
        RenderSettings.skybox = ciel;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.36f, 0.42f, 0.55f);
        RenderSettings.ambientEquatorColor = new Color(0.24f, 0.26f, 0.3f);
        RenderSettings.ambientGroundColor = new Color(0.1f, 0.1f, 0.12f);
        var ambiance = new GameObject("Ambiance");
        Son(ambiance, "Sons/ambiance_station.mp3", true, 0.35f, 0f, true);
        PostTraitement();
        var es = new GameObject("EventSystem");
        es.AddComponent<UnityEngine.EventSystems.EventSystem>();
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

        // ---------- NavMesh (chapitre 3) : uniquement la géométrie statique du labo
        var surface = labo.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.All;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = (1 << 0) | (1 << layerInteractable);
        surface.BuildNavMesh();
        AssetDatabase.CreateAsset(surface.navMeshData, R + "/Scenes/NavMesh_Station.asset");

        EditorSceneManager.SaveScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene(), SCENE);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(SCENE, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Station construite : " + SCENE);
    }

    // ------------------------------------------------------------------ JOUEUR
    static GameObject CreerJoueur(Material mTraj, out Camera cam, out JoueurInteraction ji, out LanceurObjet lanceur)
    {
        var j = new GameObject("Scientifique");
        j.tag = "Player"; j.layer = layerPlayer;
        j.transform.SetPositionAndRotation(new Vector3(0, 0.05f, -10), Quaternion.identity);
        var cc = j.AddComponent<CharacterController>();
        cc.height = 1.75f; cc.center = new Vector3(0, 0.9f, 0); cc.radius = 0.3f; cc.stepOffset = 0.35f;
        var motor = j.AddComponent<PlayerMotor>();
        ji = j.AddComponent<JoueurInteraction>();
        lanceur = j.AddComponent<LanceurObjet>();

        var modele = (GameObject)PrefabUtility.InstantiatePrefab(Charger<GameObject>(R + "/Personnages/Astra/Astra.fbx"));
        modele.name = "Modele";
        modele.transform.SetParent(j.transform, false);
        foreach (var t in modele.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layerPlayer;
        var animator = modele.GetComponent<Animator>();
        if (animator == null) animator = modele.AddComponent<Animator>();
        animator.runtimeAnimatorController = ControleurAstra();
        animator.applyRootMotion = false;
        animator.avatar = AssetDatabase.LoadAllAssetsAtPath(R + "/Personnages/Astra/Astra.fbx").OfType<Avatar>().First();
        var pa = modele.AddComponent<PlayerAnimator>();
        Lier(pa, "motor", motor);

        var cible = new GameObject("CameraTarget").transform;
        cible.SetParent(j.transform, false); cible.localPosition = new Vector3(0, 1.55f, 0);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 5000f; cam.fieldOfView = 60f;
        camGo.AddComponent<AudioListener>();
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        camGo.transform.SetPositionAndRotation(new Vector3(0, 2.6f, -14), Quaternion.Euler(12, 0, 0));
        var tpc = camGo.AddComponent<ThirdPersonCamera>();
        Lier(tpc, "target", cible);
        Lier(tpc, "collisionMask", (LayerMask)((1 << 0) | (1 << layerInteractable)));

        // Trajectoire prédite et point d'impact
        var traj = new GameObject("Trajectoire").AddComponent<LineRenderer>();
        traj.transform.SetParent(j.transform, false);
        traj.material = mTraj; traj.widthMultiplier = 0.035f; traj.numCapVertices = 4;
        traj.shadowCastingMode = ShadowCastingMode.Off;
        var impact = Cylindre("Impact", j.transform, j.transform.position, new Vector3(0.35f, 0.01f, 0.35f), mTraj, false);
        impact.transform.SetParent(null, true);

        Lier(motor, "cameraTransform", camGo.transform);
        Lier(ji, "masqueInteraction", (LayerMask)(1 << layerInteractable));
        Lier(ji, "motor", motor); Lier(ji, "anim", pa); Lier(ji, "cam", tpc); Lier(ji, "lanceur", lanceur);
        Lier(lanceur, "motor", motor); Lier(lanceur, "anim", pa); Lier(lanceur, "cam", tpc);
        Lier(lanceur, "cameraTransform", camGo.transform);
        Lier(lanceur, "trajectoire", traj); Lier(lanceur, "marqueurImpact", impact.transform);
        Lier(lanceur, "sonLancer", Son(j, "Sons/lancer.mp3", false, 0.8f, 0f, false));
        return j;
    }

    static RuntimeAnimatorController ControleurAstra()
    {
        string p = ANIM + "/Astra.controller";
        AssetDatabase.DeleteAsset(p);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(p);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("VerticalSpeed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Ramasser", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Lancer", AnimatorControllerParameterType.Trigger);
        ctrl.AddParameter("Tourne", AnimatorControllerParameterType.Bool);
        var sm = ctrl.layers[0].stateMachine;

        // Blend Tree 1D : seuils = vitesses réelles du PlayerMotor (chapitre 4, partie 5)
        var loco = ctrl.CreateBlendTreeInController("Locomotion", out BlendTree tree, 0);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(ClipDe("Idle"), 0f);
        tree.AddChild(ClipDe("Marche"), 1.6f);
        tree.AddChild(ClipDe("Course"), 3.6f);
        sm.defaultState = loco;

        var saut = sm.AddState("Saut"); saut.motion = ClipDe("Saut");
        var ram = sm.AddState("Ramasser"); ram.motion = ClipDe("Ramasser");
        var lan = sm.AddState("Lancer"); lan.motion = ClipDe("Lancer"); lan.speed = 1.3f;
        var tir = sm.AddState("Tirer"); tir.motion = ClipDe("Tirer");

        var t1 = sm.AddAnyStateTransition(saut); t1.AddCondition(AnimatorConditionMode.If, 0, "Jump"); t1.duration = 0.1f; t1.canTransitionToSelf = false;
        var t2 = saut.AddTransition(loco); t2.hasExitTime = true; t2.exitTime = 0.75f; t2.duration = 0.2f;
        var t3 = loco.AddTransition(ram); t3.AddCondition(AnimatorConditionMode.If, 0, "Ramasser"); t3.duration = 0.1f;
        var t4 = ram.AddTransition(loco); t4.hasExitTime = true; t4.exitTime = 0.6f; t4.duration = 0.25f;
        var t5 = sm.AddAnyStateTransition(lan); t5.AddCondition(AnimatorConditionMode.If, 0, "Lancer"); t5.duration = 0.08f; t5.canTransitionToSelf = false;
        var t6 = lan.AddTransition(loco); t6.hasExitTime = true; t6.exitTime = 0.7f; t6.duration = 0.25f;
        var t7 = loco.AddTransition(tir); t7.AddCondition(AnimatorConditionMode.If, 0, "Tourne"); t7.duration = 0.2f;
        var t8 = tir.AddTransition(loco); t8.AddCondition(AnimatorConditionMode.IfNot, 0, "Tourne"); t8.duration = 0.25f;
        return ctrl;
    }

    static AnimationClip ClipDe(string nom)
    {
        return AssetDatabase.LoadAllAssetsAtPath($"{R}/Personnages/Animations/{nom}.fbx")
            .OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
    }

    static RuntimeAnimatorController ControleurPorte()
    {
        // Équivalent du mode Record : deux clips qui animent la position du panneau
        var fermee = new AnimationClip { name = "Porte_Fermee" };
        AnimationUtility.SetEditorCurve(fermee, EditorCurveBinding.FloatCurve("Panneau", typeof(Transform), "m_LocalPosition.z"),
                                        AnimationCurve.Constant(0, 0.1f, 0f));
        var ouverte = new AnimationClip { name = "Porte_Ouverte" };
        AnimationUtility.SetEditorCurve(ouverte, EditorCurveBinding.FloatCurve("Panneau", typeof(Transform), "m_LocalPosition.z"),
                                        AnimationCurve.EaseInOut(0, 0f, 1.4f, -2.05f));
        AssetDatabase.DeleteAsset(ANIM + "/Porte_Fermee.anim"); AssetDatabase.DeleteAsset(ANIM + "/Porte_Ouverte.anim");
        AssetDatabase.CreateAsset(fermee, ANIM + "/Porte_Fermee.anim");
        AssetDatabase.CreateAsset(ouverte, ANIM + "/Porte_Ouverte.anim");

        string p = ANIM + "/PorteSas.controller";
        AssetDatabase.DeleteAsset(p);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(p);
        ctrl.AddParameter("IsOpen", AnimatorControllerParameterType.Bool);
        var sm = ctrl.layers[0].stateMachine;
        var sF = sm.AddState("Fermee"); sF.motion = fermee;
        var sO = sm.AddState("Ouverte"); sO.motion = ouverte;
        sm.defaultState = sF;
        var a = sF.AddTransition(sO); a.AddCondition(AnimatorConditionMode.If, 0, "IsOpen"); a.duration = 0f;
        var b = sO.AddTransition(sF); b.AddCondition(AnimatorConditionMode.IfNot, 0, "IsOpen"); b.duration = 0f;
        return ctrl;
    }

    // ------------------------------------------------------------------ ROBOT
    static GameObject CreerRobot(Transform joueur, Transform bac, out RobotAssistant ra)
    {
        var robot = new GameObject("Robot_ARC7");
        robot.transform.position = new Vector3(2, 0, -9);
        var modele = Modele(R + "/Modeles/Robot/Robot.fbx", robot.transform, robot.transform.position, 1.15f, Vector3.zero, true);
        var animator = modele.GetComponent<Animator>();
        if (animator == null) animator = modele.AddComponent<Animator>();
        string p = ANIM + "/Robot.controller";
        AssetDatabase.DeleteAsset(p);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(p);
        var clip = AssetDatabase.LoadAllAssetsAtPath(R + "/Modeles/Robot/Robot.fbx").OfType<AnimationClip>()
                   .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip != null) ctrl.layers[0].stateMachine.AddState("Marche").motion = clip;
        animator.runtimeAnimatorController = ctrl;
        animator.applyRootMotion = false;

        var agent = robot.AddComponent<NavMeshAgent>();
        agent.radius = 0.35f; agent.height = 1.15f; agent.speed = 3.2f; agent.acceleration = 10f; agent.angularSpeed = 360f;
        agent.stoppingDistance = 0.3f;
        var pince = new GameObject("Pince").transform; pince.SetParent(robot.transform, false); pince.localPosition = new Vector3(0, 0.8f, 0.35f);
        var bulle = PanneauMonde("Bulle", robot.transform, UIP + "/Bulle.uxml", robot.transform.position + Vector3.up * 1.85f, Vector3.forward, 1300, 420, 0.13f);
        ra = robot.AddComponent<RobotAssistant>();
        Lier(ra, "joueur", joueur); Lier(ra, "pince", pince); Lier(ra, "bacBalles", bac);
        Lier(ra, "animator", animator); Lier(ra, "bulle", bulle);
        Lier(ra, "sonBip", Son(robot, "Sons/bip.mp3", false, 0.6f, 1f, false));
        return robot;
    }

    // ------------------------------------------------------------------ PREFABS
    static BalleLancer CreerPrefabBalle(Material mTrainee)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "Balle"; go.layer = layerObjets;
        go.transform.localScale = Vector3.one * 0.22f;
        go.GetComponent<Renderer>().sharedMaterial = Mat("Balle", new Color(0.9f, 0.95f, 1f), 0.1f, 0.85f, emission: new Color(0.4f, 0.9f, 1.6f));
        var pm = new PhysicsMaterial("Rebond") { bounciness = 0.45f, dynamicFriction = 0.4f, staticFriction = 0.4f, bounceCombine = PhysicsMaterialCombine.Maximum };
        AssetDatabase.CreateAsset(pm, MAT + "/Rebond.asset");
        go.GetComponent<SphereCollider>().sharedMaterial = pm;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.4f; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = 1.4f; tr.widthMultiplier = 0.08f; tr.material = mTrainee; tr.shadowCastingMode = ShadowCastingMode.Off;
        tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0);
        var cg = go.AddComponent<ChampGravite>();
        Lier(cg, "dragDansAir", 0f);
        var b = go.AddComponent<BalleLancer>();
        Lier(b, "masqueCollision", (LayerMask)((1 << 0) | (1 << layerInteractable)));
        var src = Son(go, "Sons/choc.mp3", false, 0.3f, 1f, false); src.pitch = 2.2f;
        Lier(b, "sonImpact", src);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PREF + "/BalleLancer.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<BalleLancer>();
    }

    static Rigidbody CreerPrefabChute(string nom, string modele, float taille, float masse, float drag)
    {
        var go = new GameObject(nom); go.layer = layerObjets;
        var m = Modele(modele, go.transform, Vector3.zero, taille, Vector3.zero, false);
        Bounds b = BornesMonde(m);
        var bc = go.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = Vector3.Max(b.size, Vector3.one * 0.02f);
        var rb = go.AddComponent<Rigidbody>(); rb.mass = masse; rb.angularDamping = 1f; rb.interpolation = RigidbodyInterpolation.Interpolate;
        var cg = go.AddComponent<ChampGravite>(); Lier(cg, "dragDansAir", drag);
        go.AddComponent<ObjetChute>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PREF}/{nom}.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Rigidbody>();
    }

    static Satellite CreerPrefabSatellite(Material mTrainee)
    {
        var go = new GameObject("Satellite"); go.layer = layerObjets;
        Modele(R + "/Modeles/Satellite/Satellite.fbx", go.transform, Vector3.zero, 0.38f, Vector3.zero, false);
        var sc = go.AddComponent<SphereCollider>(); sc.radius = 0.1f;
        var rb = go.AddComponent<Rigidbody>(); rb.useGravity = false; rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        var tr = go.AddComponent<TrailRenderer>();
        tr.time = 8f; tr.widthMultiplier = 0.045f; tr.material = mTrainee; tr.shadowCastingMode = ShadowCastingMode.Off;
        go.AddComponent<Satellite>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, PREF + "/Satellite.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Satellite>();
    }


    // ------------------------------------------------------------------ DECOR
    static void Decor(Transform labo, Transform dyn, Material mMetal, Material mCadre, Material mSombre,
                      Material mLum, Material mBleu, Material mHolo)
    {
        // Piliers avec bande lumineuse (murs sud, nord, est)
        foreach (float x in new[] { -15f, -9f, -3f, 3f, 9f, 15f })
        {
            Pilier(labo, new Vector3(x, 3.5f, -13.45f), Vector3.forward, mCadre, mBleu);
        }
        Pilier(labo, new Vector3(-15f, 3.5f, 13.45f), Vector3.back, mCadre, mBleu);
        Pilier(labo, new Vector3(15f, 3.5f, 13.45f), Vector3.back, mCadre, mBleu);
        foreach (float z in new[] { 1f, 7f, 12.5f })
            Pilier(labo, new Vector3(17.45f, 3.5f, z), Vector3.left, mCadre, mBleu);

        // Plinthes sombres et bande lumineuse le long des murs
        Boite("Plinthe", labo, new Vector3(0, 0.6f, -13.72f), new Vector3(36, 1.2f, 0.12f), mSombre, false);
        Boite("BandeMurSud", labo, new Vector3(0, 1.25f, -13.68f), new Vector3(36, 0.05f, 0.08f), mBleu, false);
        Boite("PlintheEst", labo, new Vector3(17.72f, 0.6f, 5.75f), new Vector3(0.12f, 1.2f, 16.5f), mSombre, false);
        Boite("BandeMurEst", labo, new Vector3(17.68f, 1.25f, 5.75f), new Vector3(0.08f, 0.05f, 16.5f), mBleu, false);
        Boite("BandeHauteSud", labo, new Vector3(0, 6.2f, -13.68f), new Vector3(36, 0.04f, 0.08f), mLum, false);

        // Poutres du plafond
        for (int i = -3; i <= 3; i++)
            Boite("Poutre", labo, new Vector3(i * 5f, 6.65f, 0), new Vector3(0.45f, 0.6f, 28f), mCadre, false);
        for (int j = -2; j <= 2; j++)
            Boite("Traverse", labo, new Vector3(0, 6.75f, j * 6f), new Vector3(36f, 0.35f, 0.3f), mCadre, false);

        // Plateforme centrale avec l'hologramme de la station
        Vector3 centre = new Vector3(0, 0, -2.5f);
        Cylindre("Plateforme", labo, centre + Vector3.up * 0.04f, new Vector3(7f, 0.04f, 7f), mHolo, true);
        Cylindre("BordPlateforme", labo, centre + Vector3.up * 0.06f, new Vector3(7.3f, 0.02f, 7.3f), mBleu, false);
        Cylindre("Socle", labo, centre + Vector3.up * 0.4f, new Vector3(1.2f, 0.4f, 1.2f), mMetal, true);
        var holo = Modele(R + "/Modeles/StationExt/StationExt.fbx", dyn, centre + Vector3.up * 2.4f, 3.2f, new Vector3(0, 40, 0), false);
        Material mHoloStation = MatParticule("HoloStation", new Color(0.25f, 0.7f, 1.4f, 0.3f));
        foreach (var r in holo.GetComponentsInChildren<Renderer>())
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int k = 0; k < mats.Length; k++) mats[k] = mHoloStation;
            r.sharedMaterials = mats;
            r.shadowCastingMode = ShadowCastingMode.Off;
        }
        var pivotHolo = new GameObject("HologrammeStation").transform;
        pivotHolo.SetParent(dyn); pivotHolo.position = centre + Vector3.up * 2.4f;
        holo.transform.SetParent(pivotHolo, true);
        Lier(pivotHolo.gameObject.AddComponent<Tourner>(), "vitesse", new Vector3(0, 12f, 0));
        Lumiere("LumiereHolo", dyn, centre + Vector3.up * 2.2f, LightType.Point, new Color(0.4f, 0.75f, 1f), 7f, 6f);
        // Anneau lumineux suspendu au-dessus de la plateforme
        for (int k = 0; k < 24; k++)
        {
            float a = k / 24f * Mathf.PI * 2f;
            var seg = Boite("AnneauPlafond", labo, centre + new Vector3(Mathf.Cos(a) * 3.6f, 6.3f, Mathf.Sin(a) * 3.6f),
                            new Vector3(0.15f, 0.08f, 1.0f), mLum, false);
            seg.transform.rotation = Quaternion.LookRotation(new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)));
        }

        // Lignes lumineuses au sol vers chaque expérience
        Ligne(labo, centre, new Vector3(-13f, 0, -2.5f), mBleu);
        Ligne(labo, centre, new Vector3(-7f, 0, 4f), mBleu);
        Ligne(labo, centre, new Vector3(7f, 0, 4f), mBleu);
        Ligne(labo, centre, new Vector3(12f, 0, 8.5f), mBleu);
        Ligne(labo, centre, new Vector3(16.5f, 0, -4.5f), mBleu);
        Ligne(labo, centre, new Vector3(0, 0, -10f), mBleu);

        // Consoles le long du mur sud avec leurs écrans
        string[,] ecrans = {
            { "SYSTÈMES", "Gravité artificielle : 1,00 g", "" },
            { "NAVIGATION", "Rotation de l'anneau : 4 tr/min", "" },
            { "MISSION", "Laboratoire scientifique virtuel", "" },
            { "COMMUNICATIONS", "Terre : signal reçu", "Délai : 2 h 14 min" } };
        float[] xs = { -10.5f, -4.5f, 4.5f, 10.5f };
        for (int k = 0; k < 4; k++)
        {
            var bureau = Pack("Tables/White Wood/Drawer Table Long White Wood Variant", labo, new Vector3(xs[k], 0, -12.85f), 180f);
            float haut = BornesMonde(bureau).max.y;
            Pack("Tech Accessories/PC 2", labo, new Vector3(xs[k] - 0.7f, haut, -13.0f), 180f);
            Pack("TVs/Tv 32 Inch", labo, new Vector3(xs[k] + 0.6f, haut, -13.1f), 180f);
            Pack("Chairs and Stools/Office Chair", labo, new Vector3(xs[k], 0, -11.9f), 160f + k * 15f);
            var ecran = PanneauMonde("Ecran", dyn, UIP + "/Ecran.uxml", new Vector3(xs[k], 2.6f, -13.3f), Vector3.back, 1500, 650, 0.18f);
            var et = ecran.gameObject.AddComponent<EcranTexte>();
            Lier(et, "titre", ecrans[k, 0]); Lier(et, "ligne1", ecrans[k, 1]); Lier(et, "ligne2", ecrans[k, 2]);
            Lier(et, "horloge", k == 2);
        }
        var nom = PanneauMonde("NomLabo", dyn, UIP + "/Ecran.uxml", new Vector3(0, 4.6f, -13.6f), Vector3.back, 3000, 600, 0.3f);
        var etNom = nom.gameObject.AddComponent<EcranTexte>();
        Lier(etNom, "titre", "LABORATOIRE SCIENTIFIQUE VIRTUEL");
        Lier(etNom, "ligne1", "Station spatiale — 5 expériences de physique");

        // Les chaises du pack sont trop lumineuses en URP : on coupe leur émission
        foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ScifiOfficeLite/Meshes/Materials/Chair set" }))
        {
            var mc = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
            mc.DisableKeyword("_EMISSION"); mc.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(mc);
        }
        // Mobilier du Sci-Fi Office Pack (étagères, serveurs, bras robotisés)
        Pack("Shelf with Crates", labo, new Vector3(15.6f, 0, 12.9f), 180f);
        Pack("Shelf with Crates", labo, new Vector3(-15.6f, 0, -12.9f), 0f);
        Pack("Shelf with Crates", labo, new Vector3(16.6f, 0, -12.9f), 0f);
        for (int k = 0; k < 4; k++)
            Pack("Tech Accessories/Server Rack", labo, new Vector3(17.1f, 0, 1.2f + k * 1.3f), -90f);
        Pack("Tech Accessories/Mechanical arm 1", labo, new Vector3(-15.8f, 0, -6f), 90f);
        Pack("Tech Accessories/Mechanical arm 2", labo, new Vector3(-15.8f, 0, 6f), 90f);
        Pack("Tech Accessories/Mechanical arm 1 Variant", labo, new Vector3(14.2f, 0, 12.6f), 200f);
        Pack("Drawers/Drawer 2", labo, new Vector3(-16.9f, 0, 12.6f), 90f);
        Pack("Drawers/Drawer 2 Oak Variant", labo, new Vector3(-16.9f, 0, 11.4f), 90f);
    }

    static void Pilier(Transform parent, Vector3 pos, Vector3 face, Material corps, Material lum)
    {
        Boite("Pilier", parent, pos, new Vector3(0.8f, 7f, 0.8f), corps);
        Boite("BandePilier", parent, pos + face * 0.41f, new Vector3(0.1f, 5.5f, 0.1f), lum, false);
    }

    static void Ligne(Transform parent, Vector3 a, Vector3 b, Material m)
    {
        Vector3 d = b - a; d.y = 0;
        var go = Boite("LigneSol", parent, (a + b) / 2f + Vector3.up * 0.012f, new Vector3(0.07f, 0.01f, d.magnitude), m, false);
        go.transform.rotation = Quaternion.LookRotation(d);
    }

    // Zone (Trigger) qui affiche les consignes d'une expérience
    static ZoneConsigne Consigne(string nom, Transform parent, Vector3 pos, Vector3 taille, string titre, string etapes)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent, true); go.transform.position = pos;
        go.layer = 2;
        var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = taille;
        var z = go.AddComponent<ZoneConsigne>();
        Lier(z, "titre", titre); Lier(z, "etapes", etapes);
        return z;
    }

    // Joystick dans le bon sens : un pivot (qui s'incline) avec le modèle retourné dedans
    static Transform Manche(Transform parent, Vector3 pos, float taille)
    {
        var pivot = new GameObject("Manche").transform;
        pivot.SetParent(parent, true); pivot.position = pos;
        Modele(R + "/Modeles/Joystick/Joystick.fbx", pivot, pos, taille, new Vector3(180, 0, 0), true);
        return pivot;
    }


    // Prefab du Sci-Fi Office Pack, posé au sol à sa taille d'origine
    static GameObject Pack(string chemin, Transform parent, Vector3 pos, float rotY)
    {
        var src = Charger<GameObject>("Assets/ScifiOfficeLite/Prefabs/" + chemin + ".prefab");
        if (src == null) { Debug.LogWarning("Prefab introuvable : " + chemin); return new GameObject("Manquant_" + chemin); }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, rotY, 0));
        Bounds b = BornesMonde(go);
        go.transform.position += new Vector3(0, pos.y - b.min.y, 0);
        if (parent != null) go.transform.SetParent(parent, true);
        return go;
    }

    // Horloge murale (math clock) : pivot dont l'axe Z regarde dans la direction "vue" du lecteur,
    // cadran tourné vers le lecteur, aiguilles reliées à HorlogeAnalogique
    static HorlogeAnalogique Horloge(string nom, Transform parent, Vector3 pos, float taille, Vector3 vue)
    {
        var pivot = new GameObject(nom);
        pivot.transform.SetParent(parent, true);
        pivot.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(vue));
        var modele = Modele(R + "/Modeles/Horloge/Horloge.fbx", null, pos, taille, Vector3.zero, false);

        Material mCadran = Mat("HorlogeCadran", Color.white, 0f, 0.4f, tex: Charger<Texture2D>(R + "/Modeles/Horloge/Horloge_Cadran.png"),
                               emission: new Color(0.25f, 0.25f, 0.25f), emissionTex: true);
        Material mAig = Mat("HorlogeAiguilles", new Color(0.9f, 0.9f, 0.92f), 0.6f, 0.7f, emission: new Color(0.3f, 0.3f, 0.35f));
        Material mCorps = Mat("HorlogeCorps", new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.5f);
        Material mOr = Mat("HorlogeOr", new Color(0.9f, 0.7f, 0.3f), 1f, 0.8f);
        Material mVitre = MatTransparent("HorlogeVitre", new Color(0.8f, 0.9f, 1f, 0.08f), lit, 0.95f);
        MeshFilter cadran = null;
        foreach (var r in modele.GetComponentsInChildren<MeshRenderer>())
        {
            string m = r.sharedMaterial != null ? r.sharedMaterial.name : "";
            if (m.Contains("Clock_face")) { r.sharedMaterial = mCadran; cadran = r.GetComponent<MeshFilter>(); }
            else if (m.Contains("Clock_hands")) r.sharedMaterial = mAig;
            else if (m.Contains("Gold")) r.sharedMaterial = mOr;
            else if (m.Contains("Glass")) r.sharedMaterial = mVitre;
            else r.sharedMaterial = mCorps;
        }
        // Cadran tourné vers le lecteur (direction -vue)
        Vector3 t = cadran.sharedMesh.bounds.size;
        Vector3 axe = t.x <= t.y && t.x <= t.z ? Vector3.right : (t.y <= t.z ? Vector3.up : Vector3.forward);
        Vector3 normale = cadran.transform.TransformDirection(axe);
        Quaternion q = Quaternion.FromToRotation(normale, -vue.normalized);
        modele.transform.rotation = q * modele.transform.rotation;
        Bounds bb = BornesMonde(modele);
        modele.transform.position += pos - bb.center;
        modele.transform.SetParent(pivot.transform, true);

        var h = modele.AddComponent<HorlogeAnalogique>();
        Lier(h, "aiguilleHeures", Aiguille(modele.transform, "Hour hand"));
        Lier(h, "aiguilleMinutes", Aiguille(modele.transform, "Minute hand"));
        Lier(h, "aiguilleSecondes", Aiguille(modele.transform, "Second hand"));
        Lier(h, "cadran", cadran);
        return h;
    }

    static Transform Aiguille(Transform racine, string debut)
    {
        foreach (var t in racine.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith(debut) && (t.parent == null || !t.parent.name.StartsWith(debut))) return t;
        Debug.LogWarning("Aiguille introuvable : " + debut);
        return racine;
    }


    // Poutre normalisée : un cube de 1 m de côté, axe long = Z. On l'étire ensuite à la bonne taille.
    static GameObject CreerPrefabPoutre(string nom, string modele, Material m, float masse)
    {
        var go = new GameObject(nom); go.layer = layerObjets;
        var src = (GameObject)PrefabUtility.InstantiatePrefab(Charger<GameObject>(modele));
        src.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        src.transform.localScale = Vector3.one;
        Bounds b = BornesMonde(src);
        Vector3 t = b.size;
        Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
        float[] v = { t.x, t.y, t.z };
        int iLong = 0, iCourt = 0;
        for (int k = 1; k < 3; k++) { if (v[k] > v[iLong]) iLong = k; if (v[k] < v[iCourt]) iCourt = k; }
        Quaternion R = Quaternion.Inverse(Quaternion.LookRotation(axes[iLong], axes[iCourt]));
        Vector3 echelle = new Vector3(1f / Mathf.Max(t.x, 0.001f), 1f / Mathf.Max(t.y, 0.001f), 1f / Mathf.Max(t.z, 0.001f));
        var enfant = new GameObject("Modele").transform;
        enfant.SetParent(go.transform, false);
        src.transform.SetParent(enfant, false);
        src.transform.localPosition = -b.center;
        enfant.localScale = echelle;
        enfant.localRotation = R;
        foreach (var r in src.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
        go.AddComponent<BoxCollider>().size = Vector3.one;
        var rb = go.AddComponent<Rigidbody>(); rb.mass = masse; rb.isKinematic = true;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PREF}/{nom}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // Composant du circuit : modèle posé à l'origine (taille réelle), matériaux remplacés par nom
    static GameObject CreerPrefabComposant(string nom, string modele, float taille, Dictionary<string, Material> map, bool lumiere)
    {
        var go = new GameObject(nom);
        var mod = Modele(modele, go.transform, Vector3.zero, taille, Vector3.zero, true);
        RemplacerMateriaux(mod, map);
        if (lumiere)
        {
            Bounds b = BornesMonde(mod);
            var l = Lumiere("Lumiere", go.transform, new Vector3(0, b.max.y - 0.12f, 0), LightType.Point, new Color(1f, 0.8f, 0.5f), 3f, 0f);
            l.enabled = false;
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PREF}/{nom}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    static void RemplacerMateriaux(GameObject go, Dictionary<string, Material> map)
    {
        foreach (var r in go.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;
                string n = mats[i].name.Replace(" (Instance)", "");
                int point = n.IndexOf('.');
                if (point > 0) n = n.Substring(0, point);   // "Laiton.001" -> "Laiton"
                if (map.TryGetValue(n, out Material m)) mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    static Rigidbody CreerPrefabMasse(string nom, float taille, float masse, Material m)
    {
        var go = new GameObject(nom); go.layer = layerObjets;
        var mod = Modele(R + "/Modeles/Masse/Masse.fbx", go.transform, Vector3.zero, taille, Vector3.zero, false);
        foreach (var r in mod.GetComponentsInChildren<Renderer>()) r.sharedMaterial = m;
        Bounds b = BornesMonde(mod);
        var bc = go.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size;
        var rb = go.AddComponent<Rigidbody>(); rb.mass = masse; rb.interpolation = RigidbodyInterpolation.Interpolate;
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PREF}/{nom}.prefab");
        Object.DestroyImmediate(go);
        return prefab.GetComponent<Rigidbody>();
    }

    // Exemplaire décoratif (sans physique) posé sur un support
    static void Expo(GameObject prefab, Transform socle, float longueur)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        foreach (var c in go.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        Object.DestroyImmediate(go.GetComponent<Rigidbody>());
        go.transform.SetParent(socle, true);
        if (prefab.name.StartsWith("Poutre")) go.transform.localScale = new Vector3(0.14f, 0.1f, longueur);
        go.transform.position = socle.position + Vector3.up * 1.12f;
        go.transform.rotation = Quaternion.Euler(0, 90, 0);
    }

    // ------------------------------------------------------------------ AIDES : géométrie
    static GameObject Boite(string nom, Transform parent, Vector3 pos, Vector3 taille, Material m, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nom;
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = pos; go.transform.localScale = taille;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        go.isStatic = collider;
        return go;
    }

    static GameObject Sphere(string nom, Transform parent, Vector3 pos, float diametre, Material m, bool collider)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = nom;
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = pos; go.transform.localScale = Vector3.one * diametre;
        go.GetComponent<Renderer>().sharedMaterial = m;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Cylindre(string nom, Transform parent, Vector3 pos, Vector3 echelle, Material m, bool collider = true)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = nom;
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = pos; go.transform.localScale = echelle;
        go.GetComponent<Renderer>().sharedMaterial = m;
        // Le collider par défaut d'un cylindre est une capsule (fausse quand il est aplati) : on prend sa vraie forme
        Object.DestroyImmediate(go.GetComponent<Collider>());
        if (collider) go.AddComponent<MeshCollider>();
        return go;
    }

    // Socle interactif (layer Interactable) avec un dessus lumineux
    static GameObject Socle(string nom, Transform parent, Vector3 pos, Material corps, Material dessus)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent); go.transform.position = pos;
        go.layer = layerInteractable;
        var b = Cylindre("Corps", go.transform, pos + Vector3.up * 0.5f, new Vector3(0.55f, 0.5f, 0.55f), corps);
        b.layer = layerInteractable;
        Cylindre("Dessus", go.transform, pos + Vector3.up * 1.01f, new Vector3(0.5f, 0.02f, 0.5f), dessus, false);
        return go;
    }

    static GameObject TableHolo(string nom, Transform parent, Vector3 pos, Material corps, Material holo, Material cone, float d = 4.6f)
    {
        var go = new GameObject(nom);
        go.transform.SetParent(parent); go.transform.position = pos;
        go.layer = layerInteractable;
        Cylindre("Base", go.transform, pos + Vector3.up * 0.45f, new Vector3(d, 0.45f, d), corps).layer = layerInteractable;
        Cylindre("Plateau", go.transform, pos + Vector3.up * 0.91f, new Vector3(d - 0.1f, 0.02f, d - 0.1f), holo, false);
        Cylindre("Anneau", go.transform, pos + Vector3.up * 0.93f, new Vector3(d + 0.1f, 0.01f, d + 0.1f), holo, false);
        Cylindre("Cone", go.transform, pos + Vector3.up * 2.2f, new Vector3(d - 0.2f, 1.3f, d - 0.2f), cone, false);
        return go;
    }

    static void Cercle(LineRenderer lr, Vector3 centre, float rayon, Material m)
    {
        lr.material = m; lr.widthMultiplier = 0.012f; lr.loop = true; lr.positionCount = 64;
        lr.shadowCastingMode = ShadowCastingMode.Off;
        for (int i = 0; i < 64; i++)
        {
            float a = i / 64f * Mathf.PI * 2f;
            lr.SetPosition(i, centre + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * rayon);
        }
    }

    static ParticleSystem Bulles(Transform parent, Vector3 pos, Material m)
    {
        var go = new GameObject("Bulles");
        go.transform.SetParent(parent); go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(-90, 0, 0);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 0.5f; main.startSpeed = 0.5f; main.startSize = 0.03f; main.maxParticles = 200;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.rateOverTime = 70f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.11f;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        return ps;
    }

    static Light Lumiere(string nom, Transform parent, Vector3 pos, LightType type, Color c, float portee, float intensite, Vector3? rot = null)
    {
        var go = new GameObject(nom);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.position = pos;
        if (rot.HasValue) go.transform.rotation = Quaternion.Euler(rot.Value);
        var l = go.AddComponent<Light>();
        l.type = type; l.color = c; l.intensity = intensite;
        if (type != LightType.Directional) l.range = portee;
        if (type == LightType.Spot) { l.spotAngle = 60f; l.innerSpotAngle = 30f; }
        l.shadows = type == LightType.Directional ? LightShadows.Soft : LightShadows.None;
        return l;
    }

    // Modèle FBX ajusté : taille maximale = taille, posé au point (au sol si "auSol")
    static GameObject Modele(string chemin, Transform parent, Vector3 pos, float taille, Vector3 rotation, bool auSol)
    {
        var src = Charger<GameObject>(chemin);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(rotation));
        go.transform.localScale = Vector3.one;
        Bounds b = BornesMonde(go);
        float max = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (max > 0.0001f) go.transform.localScale = Vector3.one * (taille / max);
        b = BornesMonde(go);
        Vector3 ancre = auSol ? new Vector3(b.center.x, b.min.y, b.center.z) : b.center;
        go.transform.position += pos - ancre;
        if (parent != null) go.transform.SetParent(parent, true);
        return go;
    }

    // Aligne l'axe le plus fin du modèle (l'axe d'une roue) sur l'axe Z du parent
    static void AlignerAxeFin(GameObject modele, Transform parent)
    {
        Bounds b = BornesMonde(modele);
        Vector3 s = b.size;
        Quaternion corr = Quaternion.identity;
        if (s.x <= s.y && s.x <= s.z) corr = Quaternion.Euler(0, 90, 0);
        else if (s.y <= s.x && s.y <= s.z) corr = Quaternion.Euler(90, 0, 0);
        modele.transform.SetParent(parent, true);
        modele.transform.localRotation = corr * Quaternion.identity;
        Bounds b2 = BornesMonde(modele);
        modele.transform.position += parent.position - b2.center;
    }

    static Bounds BornesMonde(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ------------------------------------------------------------------ AIDES : UI
    static void PanneauxUI()
    {
        var theme = Charger<ThemeStyleSheet>(UIP + "/Theme.tss");
        panneauHud = Charger<PanelSettings>(UIP + "/PanneauHUD.asset");
        if (panneauHud == null)
        {
            panneauHud = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panneauHud, UIP + "/PanneauHUD.asset");
        }
        panneauHud.themeStyleSheet = theme;
        panneauHud.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panneauHud.referenceResolution = new Vector2Int(1920, 1080);
        panneauHud.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panneauHud.match = 0.5f;
        panneauHud.sortingOrder = 10;
        EditorUtility.SetDirty(panneauHud);

        panneauMonde = Charger<PanelSettings>(UIP + "/PanneauMonde.asset");
        if (panneauMonde == null)
        {
            panneauMonde = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(panneauMonde, UIP + "/PanneauMonde.asset");
        }
        panneauMonde.themeStyleSheet = theme;
        var so = new SerializedObject(panneauMonde);
        so.FindProperty("m_RenderMode").intValue = 1;         // World Space
        so.FindProperty("m_PixelsPerUnit").floatValue = 100f;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(panneauMonde);
        AssetDatabase.SaveAssets();
    }

    // Panneau UI Toolkit en espace monde ; "vue" = direction dans laquelle regarde le joueur qui le lit
    static UIDocument PanneauMonde(string nom, Transform parent, string uxml, Vector3 pos, Vector3 vue, int l, int h, float echelle)
    {
        var go = new GameObject(nom);
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(vue));
        go.transform.localScale = Vector3.one * echelle;
        var doc = go.AddComponent<UIDocument>();
        doc.panelSettings = panneauMonde;
        doc.visualTreeAsset = Charger<VisualTreeAsset>(uxml);
        var so = new SerializedObject(doc);
        so.FindProperty("m_WorldSpaceSizeMode").intValue = 1;
        so.FindProperty("m_WorldSpaceWidth").floatValue = l;
        so.FindProperty("m_WorldSpaceHeight").floatValue = h;
        var piv = so.FindProperty("m_Pivot"); if (piv != null) piv.intValue = 0;
        so.ApplyModifiedPropertiesWithoutUndo();
        return doc;
    }

    // ------------------------------------------------------------------ AIDES : matériaux / textures
    static Material Mat(string nom, Color c, float metal, float lisse, Color? emission = null, Texture2D tex = null,
                        Vector2? tiling = null, bool emissionTex = false)
    {
        var m = new Material(lit) { name = nom };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metal);
        m.SetFloat("_Smoothness", lisse);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            if (emissionTex && tex != null) m.SetTexture("_EmissionMap", tex);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        return Sauver(m);
    }

    static Material MatTransparent(string nom, Color c, Shader s, float lisse)
    {
        var m = new Material(s) { name = nom };
        m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", lisse);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        return Sauver(m);
    }

    static Material MatParticule(string nom, Color c)
    {
        var m = new Material(particules) { name = nom };
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 2f);   // additif
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.One);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        return Sauver(m);
    }

    static readonly System.Collections.Generic.Dictionary<string, Material> materiauxCrees =
        new System.Collections.Generic.Dictionary<string, Material>();

    static Material Sauver(Material m)
    {
        // Un même matériau demandé deux fois pendant la construction : on réutilise le premier
        if (materiauxCrees.TryGetValue(m.name, out Material existant) && existant != null) return existant;
        materiauxCrees[m.name] = m;
        string p = $"{MAT}/{m.name}.mat";
        AssetDatabase.DeleteAsset(p);
        AssetDatabase.CreateAsset(m, p);
        return m;
    }

    static Texture2D TexturePanneau()
    {
        return TextureProcedurale("Panneaux", (x, y) =>
        {
            bool joint = x % 256 < 3 || y % 128 < 3;
            bool petit = (x % 256 > 20 && x % 256 < 24 && y % 128 > 20 && y % 128 < 108);
            float n = 0.92f + 0.08f * Mathf.PerlinNoise(x * 0.02f, y * 0.02f);
            float v = joint ? 0.45f : (petit ? 0.8f : n);
            return new Color(v, v, v);
        });
    }

    static Texture2D TextureGrille()
    {
        return TextureProcedurale("Grille", (x, y) =>
        {
            bool ligne = x % 128 < 4 || y % 128 < 4;
            float v = ligne ? 1f : 0.06f;
            return new Color(v, v, v);
        });
    }

    static Texture2D TextureProcedurale(string nom, System.Func<int, int, Color> f)
    {
        string p = $"{R}/Textures/{nom}.png";
        var t = new Texture2D(512, 512, TextureFormat.RGB24, true);
        for (int y = 0; y < 512; y++)
            for (int x = 0; x < 512; x++)
                t.SetPixel(x, y, f(x, y));
        t.Apply();
        File.WriteAllBytes(p, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(p);
        var ti = (TextureImporter)AssetImporter.GetAtPath(p);
        ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8;
        ti.SaveAndReimport();
        return Charger<Texture2D>(p);
    }

    static void PostTraitement()
    {
        string p = R + "/Scenes/PostTraitement.asset";
        AssetDatabase.DeleteAsset(p);
        var profil = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profil, p);
        var bloom = profil.Add<Bloom>(true); bloom.intensity.Override(0.9f); bloom.threshold.Override(1f); bloom.scatter.Override(0.75f);
        var tone = profil.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
        var vig = profil.Add<Vignette>(true); vig.intensity.Override(0.32f); vig.smoothness.Override(0.5f);
        var col = profil.Add<ColorAdjustments>(true); col.postExposure.Override(0.35f); col.contrast.Override(12f); col.saturation.Override(-6f);
        var grain = profil.Add<FilmGrain>(true); grain.intensity.Override(0.15f);
        foreach (var comp in profil.components) AssetDatabase.AddObjectToAsset(comp, profil);
        EditorUtility.SetDirty(profil);
        AssetDatabase.SaveAssets();
        var go = new GameObject("PostTraitement");
        var v = go.AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = profil;
    }

    // ------------------------------------------------------------------ AIDES : divers
    static AudioSource Son(GameObject go, string clip, bool boucle, float volume, float spatial, bool auDemarrage)
    {
        var s = go.AddComponent<AudioSource>();
        s.clip = Charger<AudioClip>($"{R}/{clip}");
        s.loop = boucle; s.volume = volume; s.spatialBlend = spatial; s.playOnAwake = auDemarrage;
        s.minDistance = 2f; s.maxDistance = 25f; s.rolloffMode = AudioRolloffMode.Linear;
        return s;
    }

    static void Couches()
    {
        var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tm.FindProperty("layers");
        layers.GetArrayElementAtIndex(8).stringValue = "Player";
        layers.GetArrayElementAtIndex(9).stringValue = "Interactable";
        layers.GetArrayElementAtIndex(10).stringValue = "Objets";
        tm.ApplyModifiedPropertiesWithoutUndo();
        layerPlayer = 8; layerInteractable = 9; layerObjets = 10;
    }

    static void Dossier(string chemin)
    {
        if (!AssetDatabase.IsValidFolder(chemin))
        {
            string parent = Path.GetDirectoryName(chemin).Replace('\\', '/');
            Dossier(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(chemin));
        }
    }

    static T Charger<T>(string p) where T : Object => AssetDatabase.LoadAssetAtPath<T>(p);

    // Remplit un champ [SerializeField] privé (comme un glisser-déposer dans l'Inspector)
    static void Lier(Object cible, string champ, object valeur)
    {
        var so = new SerializedObject(cible);
        var p = so.FindProperty(champ);
        if (p == null) { Debug.LogError($"Champ introuvable : {cible.GetType().Name}.{champ}"); return; }
        switch (valeur)
        {
            case Object o: p.objectReferenceValue = o; break;
            case float f: p.floatValue = f; break;
            case int i: p.intValue = i; break;
            case bool b: p.boolValue = b; break;
            case string s: p.stringValue = s; break;
            case Color c: p.colorValue = c; break;
            case Vector2 v2: p.vector2Value = v2; break;
            case Vector3 v3: p.vector3Value = v3; break;
            case LayerMask lm: p.intValue = lm.value; break;
            case Object[] arr:
                p.arraySize = arr.Length;
                for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
                break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
