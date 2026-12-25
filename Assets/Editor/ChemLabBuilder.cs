using System.Collections.Generic;
using System.IO;
using ChemLab;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.Rendering;
using Button = UnityEngine.UI.Button;
using UIDocument = UnityEngine.UIElements.UIDocument;
using PanelSettings = UnityEngine.UIElements.PanelSettings;
using VisualTreeAsset = UnityEngine.UIElements.VisualTreeAsset;

/// <summary>Construit les elements placeholder du laboratoire de chimie.</summary>
public static class ChemLabBuilder
{
    private const string ImportedLabModels = "Assets/Imported/ChemLabModels/Lab Assets/FBX/All/";
    private const string RootName = "ChemLab_Generated";
    private const string StationScenePath = "Assets/Station/Scenes/Station.unity";
    // La blouse est le dernier prerequis : elle reste au poste EPI et n'est pas transferee sur la paillasse de titrage.
    private static readonly ItemId[] RequiredIds = { ItemId.Goggles, ItemId.Gloves, ItemId.Erlenmeyer, ItemId.Burette, ItemId.Pipette, ItemId.Stirrer, ItemId.HCl, ItemId.NaOH, ItemId.Phenolphthalein, ItemId.LabCoat };
    private static readonly string[] RequiredNames = { "Lunettes", "Gants", "Erlenmeyer 100 mL", "Burette", "Pipette 20 mL", "Agitateur magnetique", "Flacon HCl", "Flacon NaOH 0,10 mol/L", "Phenolphtaleine", "Blouse" };
    private const int StagedRequirementCount = 9;
    private static readonly Color[] Palette = { new Color(.16f,.2f,.26f), new Color(.2f,.55f,.58f), new Color(.8f,.8f,.84f), new Color(.3f,.65f,.8f), new Color(.75f,.85f,.9f), new Color(.25f,.3f,.35f), new Color(.7f,.9f,1f), new Color(.9f,.8f,.3f), new Color(.9f,.35f,.6f) };
    private static Transform root;
    private static Font font;
    private static readonly List<GameObject> InitialPrefabs = new List<GameObject>();
    private static readonly List<Vector3> InitialPositions = new List<Vector3>();
    private static readonly Dictionary<string, Material> Materials = new Dictionary<string, Material>();
    private static PreparationManager preparationManager;
    private static Texture2D labTexture;

    [MenuItem("Tools/Chemistry Lab/Add to Station Scene")]
    public static void AddToStationScene()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(StationScenePath, OpenSceneMode.Single);
        GameObject oldRoot = GameObject.Find(RootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);
        root = new GameObject(RootName).transform;
        root.position = new Vector3(0f, 0f, 19f);
        InitialPrefabs.Clear(); InitialPositions.Clear(); Materials.Clear();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureTags();
        labTexture = CreateLabTexture();
        BoxCollider chemistryRoomTrigger = root.gameObject.AddComponent<BoxCollider>();
        chemistryRoomTrigger.isTrigger = true;
        chemistryRoomTrigger.center = new Vector3(0f,3f,5f);
        chemistryRoomTrigger.size = new Vector3(21f,6f,19f);
        ChemistryRoomObjectives roomObjectives = root.gameObject.AddComponent<ChemistryRoomObjectives>();
        BuildStationAnnex();
        Canvas canvas = BuildStationCanvas();
        BuildStationPreparation(canvas);
        SolutionRecord solutionRecord = ChemLabPreparationBuilder.BuildSolutionPreparation(new ChemLabPreparationBuilder.Context(root, preparationManager, roomObjectives));
        BuildStationExperiment(canvas,roomObjectives);
        BuildStationHelp();
        BuildAdditionalExperiments(canvas,roomObjectives);
        ChemLabPreparationBuilder.BuildCalorimetry(new ChemLabPreparationBuilder.Context(root, preparationManager, roomObjectives), solutionRecord);
        ChemLabDecor.Apply(root);
        // indicateur anime sur la prochaine chose a faire
        ChemistryGuide guide = root.gameObject.AddComponent<ChemistryGuide>();
        guide.Configure(CreateHintMaterial());
        EditorUtility.SetDirty(guide);
        RebuildStationNavMesh();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), StationScenePath);
        Debug.Log("Laboratoire de chimie ajoute a Station.unity. Le joueur, les controles et les experiences physiques sont conserves.");
    }

    /// <summary>Materiau du triangle du guide (asset : garde le shader dans les builds).</summary>
    private static Material CreateHintMaterial()
    {
        Shader shader = Shader.Find("ChemLab/HintOverlay");
        if (shader == null) { Debug.LogWarning("Shader ChemLab/HintOverlay introuvable : le guide utilisera un materiau de secours."); return null; }
        const string path = "Assets/Materials/ChemLabDecor/Indicateur guide.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null) { material = new Material(shader) { name = "Indicateur guide" }; AssetDatabase.CreateAsset(material, path); }
        else material.shader = shader;
        material.SetColor("_Color", new Color(.2f, .9f, 1f, 1f));
        EditorUtility.SetDirty(material);
        return material;
    }

    /// <summary>Ouvre le mur nord et construit une annexe accessible a pied.</summary>
    private static void BuildStationAnnex()
    {
        GameObject lowerWall = FindSceneObject("MurNord_Bas");
        GameObject window = FindSceneObject("BaieVitree");
        if (lowerWall == null || window == null)
        {
            Debug.LogError("Annexe chimie impossible : MurNord_Bas ou BaieVitree introuvable dans Station.unity.");
            return;
        }

        lowerWall.SetActive(false);
        window.SetActive(false);
        // montants et bande lumineuse de l'ancienne baie vitree : ils traverseraient le nouveau mur
        foreach (Transform t in window.transform.parent != null ? window.transform.parent : window.transform)
            if (t.name == "Montant" || t.name == "BandeBaie") t.gameObject.SetActive(false);
        WorldCube("Mur nord gauche - ouverture chimie", new Vector3(-5.65f, 3.25f, 14f), new Vector3(12.7f, 6.5f, .35f), new Color(.76f, .8f, .82f));
        WorldCube("Mur nord droit - ouverture chimie", new Vector3(8.05f, 3.25f, 14f), new Vector3(7.9f, 6.5f, .35f), new Color(.76f, .8f, .82f));
        WorldCube("Linteau ouverture chimie", new Vector3(2.4f, 5.15f, 14f), new Vector3(3.4f, 2.7f, .35f), new Color(.76f, .8f, .82f));
        WorldCube("Joint de sol porte chimie", new Vector3(2.4f, .01f, 14f), new Vector3(3.4f, .02f, .6f), new Color(.32f,.36f,.39f));

        WorldCube("Sol annexe chimie", new Vector3(0f, -.15f, 24f), new Vector3(22f, .3f, 20f), new Color(.32f,.36f,.39f));
        WorldCube("Mur fond annexe chimie", new Vector3(0f, 3.25f, 34f), new Vector3(22f, 6.5f, .25f), new Color(.76f,.8f,.82f));
        WorldCube("Mur ouest annexe chimie", new Vector3(-11f, 3.25f, 24f), new Vector3(.25f, 6.5f, 20f), new Color(.76f,.8f,.82f));
        WorldCube("Mur est annexe chimie", new Vector3(11f, 3.25f, 24f), new Vector3(.25f, 6.5f, 20f), new Color(.76f,.8f,.82f));
        WorldCube("Plafond annexe chimie", new Vector3(0f, 6.55f, 24f), new Vector3(22f, .2f, 20f), new Color(.88f,.9f,.9f));
        AddAnnexLight("Eclairage annexe avant", new Vector3(0f,5.9f,0f));
        AddAnnexLight("Eclairage annexe milieu", new Vector3(0f,5.9f,6f));
        AddAnnexLight("Eclairage annexe fond", new Vector3(0f,5.9f,12f));
        WorldCube("Cadre gauche porte chimie", new Vector3(.65f, 1.55f, 14f), new Vector3(.12f, 3.1f, .4f), new Color(.2f,.55f,.58f));
        WorldCube("Cadre droit porte chimie", new Vector3(4.15f, 1.55f, 14f), new Vector3(.12f, 3.1f, .4f), new Color(.2f,.55f,.58f));
        WorldCube("Enseigne annexe chimie", new Vector3(2.4f, 4.15f, 13.72f), new Vector3(3.15f, .68f, .08f), new Color(.08f,.14f,.2f));
        CreatePanelText("LABORATOIRE CHIMIQUE", "EXPERIENCES DE CHIMIE", new Vector3(2.4f,4.15f,-5.34f), 3.15f,.68f);
    }

    private static void AddAnnexLight(string name, Vector3 position)
    {
        GameObject lightObject = new GameObject(name, typeof(Light));
        lightObject.transform.SetParent(root, false);
        lightObject.transform.localPosition = position;
        Light light = lightObject.GetComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(.82f,.9f,1f);
        light.intensity = 7f;
        light.range = 10f;
    }

    internal static void RebuildStationNavMesh()
    {
        NavMeshSurface surface = Object.FindFirstObjectByType<NavMeshSurface>();
        if (surface == null)
        {
            Debug.LogError("NavMeshSurface introuvable : le joueur ne pourra pas naviguer vers l'annexe.");
            return;
        }
        UnityEngine.AI.NavMeshData existingData = surface.navMeshData;
        string dataPath = existingData != null ? AssetDatabase.GetAssetPath(existingData) : string.Empty;
        surface.collectObjects = CollectObjects.All;
        surface.BuildNavMesh();
        UnityEngine.AI.NavMeshData generatedData = surface.navMeshData;
        if (existingData != null && generatedData != null && !string.IsNullOrEmpty(dataPath))
        {
            EditorUtility.CopySerialized(generatedData, existingData);
            surface.navMeshData = existingData;
            EditorUtility.SetDirty(existingData);
        }
        EditorUtility.SetDirty(surface);
    }

    [MenuItem("Tools/Chemistry Lab/Build Scene")]
    public static void BuildScene()
    {
        if (EditorSceneManager.GetActiveScene().path == StationScenePath) { AddToStationScene(); return; }
        GameObject oldRoot = GameObject.Find(RootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);
        root = new GameObject(RootName).transform;
        InitialPrefabs.Clear(); InitialPositions.Clear();
        Materials.Clear();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        EnsureTags();
        labTexture = CreateLabTexture();
        DisableTemplateDecor();
        BuildRoom();
        Canvas canvas = BuildCanvas();
        BuildPreparation(canvas);
        BuildExperiment(canvas);
        BuildRobot(canvas);
        NavMeshSurface surface = root.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Debug.Log("ChemLab : scene placeholder construite. Le projet ne contient pas XRI/OpenXR/TMP : interactions XR absentes.");
        if (Object.FindFirstObjectByType<Camera>() == null) Debug.LogError("Aucune camera detectee dans la scene.");
        if (GameObject.Find("XR Origin") == null && GameObject.Find("XR Origin (XR Rig)") == null && GameObject.Find("XR Origin (VR)") == null)
            Debug.LogError("Ajoute GameObject > XR > XR Origin (VR) pour utiliser le simulateur XR.");
    }

    private static void BuildRoom()
    {
        Cube("Sol", new Vector3(0,-.15f,3), new Vector3(14,.3f,16), new Color(.32f,.36f,.39f), true);
        Cube("Mur fond", new Vector3(0,2,10.8f), new Vector3(14,4,.2f), new Color(.78f,.82f,.84f), true);
        Cube("Mur gauche", new Vector3(-7,2,3), new Vector3(.2f,4,16), new Color(.78f,.82f,.84f), true);
        Cube("Etagere stockage", new Vector3(-4.8f,1.2f,2), new Vector3(2,.12f,2.8f), new Color(.38f,.28f,.2f), true);
        Cube("Paillasse preparation", new Vector3(-1.8f,.9f,2), new Vector3(2.8f,.18f,1.3f), new Color(.27f,.42f,.48f), true);
        Cube("Paillasse experience", new Vector3(2.5f,.9f,3), new Vector3(3.2f,.18f,1.6f), new Color(.27f,.42f,.48f), true);
        Cube("Poste EPI", new Vector3(-4.7f,.75f,5), new Vector3(1.4f,.12f,.9f), new Color(.2f,.55f,.4f), true);
        Cube("Poubelle", new Vector3(5.5f,.35f,1), new Vector3(.7f,.7f,.7f), new Color(.25f,.25f,.27f), false);
        GameObject trash = Cube("Zone poubelle", new Vector3(5.5f,.5f,1), new Vector3(.9f,1f,.9f), Color.clear, false);
        BoxCollider tc = trash.AddComponent<BoxCollider>(); tc.isTrigger = true; trash.AddComponent<TrashZone>();
        for (int i = 0; i < RequiredIds.Length; i++)
        {
            Vector3 p = new Vector3(-5.3f + (i % 3) * .45f, 1.45f + (i / 3) * .45f, 1.5f);
            CreateItem(RequiredIds[i], RequiredNames[i], p, Palette[i % Palette.Length], true);
        }
        CreateItem(ItemId.DistilledWater,"Eau distillee",new Vector3(-5,1.1f,2.2f),Color.cyan,false);
        CreateItem(ItemId.EmptyBeaker,"Becher vide",new Vector3(-4.5f,1.1f,2.2f),Color.gray,false);
        CreateItem(ItemId.Ethanol,"Ethanol",new Vector3(-4,1.1f,2.2f),Color.green,false);
        CreateItem(ItemId.ConcentratedSulfuricAcid,"H2SO4 concentre",new Vector3(-3.5f,1.1f,2.2f),Color.red,false);
    }

    private static Canvas BuildStationCanvas()
    {
        // Tableau de suivi place dans un angle du mur du fond, hors du champ des paillasses.
        // Fiche de suivi sur le mur ouest (zone libre entre le poste 09 et le stockage), lisible depuis la salle.
        Vector3 boardPosition = new Vector3(-10.78f,2.5f,9.2f);
        Quaternion boardRotation = Quaternion.Euler(0,-90,0);
        GameObject board = Cube("Panneau chimie", boardPosition, new Vector3(3.15f,2.05f,.08f), new Color(.08f,.14f,.2f), false);
        board.transform.localRotation = boardRotation;
        Collider boardCollider=board.GetComponent<Collider>(); if(boardCollider!=null)boardCollider.enabled=false;
        GameObject canvasObject = new GameObject("Panneau chimie UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(root,false); canvasObject.transform.localPosition=boardPosition+boardRotation*new Vector3(0f,0f,-.05f); canvasObject.transform.localRotation=boardRotation; canvasObject.transform.localScale=Vector3.one*.0025f;
        Canvas canvas=canvasObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace;
        canvasObject.AddComponent<OneSidedWorldPanel>();
        RectTransform rect=canvasObject.GetComponent<RectTransform>(); rect.sizeDelta=new Vector2(1260,820);
        CanvasScaler scaler=canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ConstantPixelSize;
        Text title=CreateText(canvas.transform,"Titre chimie",new Vector2(0,330),new Vector2(1120,90),42);
        title.text="LABORATOIRE DE CHIMIE - TITRAGE HCl / NaOH"; title.color=new Color(.46f,.9f,1f); title.fontStyle=FontStyle.Bold;
        return canvas;
    }

    private static void BuildStationPreparation(Canvas canvas)
    {
        BuildChemicalCabinet();
        Cube("Poste EPI chimie",new Vector3(-4.75f,.72f,.5f),new Vector3(1.5f,.14f,.8f),new Color(.18f,.48f,.36f),true);
        Cube("Paillasse preparation chimie",new Vector3(-2.15f,.86f,.5f),new Vector3(2.6f,.18f,1.7f),new Color(.12f,.29f,.35f),true);
        Cube("Bande lumineuse preparation",new Vector3(-2.15f,.965f,.5f),new Vector3(2.45f,.035f,1.55f),new Color(.12f,.68f,.78f),false);
        Cube("Paillasse titrage chimie",new Vector3(2.5f,.86f,.5f),new Vector3(5.9f,.18f,1.8f),new Color(.12f,.29f,.35f),true);
        Cube("Bande lumineuse titrage",new Vector3(2.5f,.965f,.5f),new Vector3(5.75f,.035f,1.65f),new Color(.74f,.26f,.62f),false);
        CreateStationSign("01 - PREPARATION", "Lunettes, gants, verrerie\nHCl, NaOH 0,10 mol/L, indicateur", new Vector3(-2.15f,3.25f,1.75f),3.5f);
        CreateStationSign("02 - TITRAGE ACIDE / BASE", "Pipette 20 mL, erlenmeyer\nBurette, NaOH, agitateur", new Vector3(2.5f,3.25f,1.75f),3.7f);
        CreateStationSign("POSTE EPI", "Blouse, lunettes de protection\nGants de laboratoire", new Vector3(-4.75f,2.3f,.9f),1.7f);
        Cube("Poubelle chimie",new Vector3(4.35f,.36f,-1.15f),new Vector3(.72f,.72f,.72f),new Color(.2f,.22f,.23f),false);
        GameObject trash=Cube("Zone poubelle chimie",new Vector3(4.35f,.55f,-1.15f),new Vector3(.9f,1f,.9f),Color.clear,false);
        BoxCollider trashTrigger=trash.AddComponent<BoxCollider>(); trashTrigger.isTrigger=true;
        GameObject managerObject=Child("PreparationManager chimie"); managerObject.transform.localPosition=new Vector3(-.25f,1f,.5f); SetInteractableLayer(managerObject);
        SphereCollider managerTrigger=managerObject.AddComponent<SphereCollider>(); managerTrigger.isTrigger=true; managerTrigger.radius=.55f;
        PreparationManager manager=managerObject.AddComponent<PreparationManager>(); preparationManager=manager;
        managerObject.AddComponent<LabInventory>();
        RequirementSocket[] sockets=new RequirementSocket[RequiredIds.Length];
        for(int i=0;i<RequiredIds.Length;i++)
        {
            Vector3 position=RequiredIds[i]==ItemId.LabCoat?new Vector3(-4.75f,.83f,.5f):new Vector3(-3.05f+(i%3)*.82f,1.02f,.05f+(i/3)*.45f);
            GameObject slot=Cube("Socle chimie - "+RequiredNames[i],position,new Vector3(.58f,.08f,.36f),Color.gray,false); SetInteractableLayer(slot);
            slot.GetComponent<Renderer>().sharedMaterial=MaterialFor(new Color(.18f,.22f,.27f),false);
            BoxCollider trigger=slot.AddComponent<BoxCollider>(); trigger.isTrigger=true;
            RequirementSocket socket=slot.AddComponent<RequirementSocket>(); socket.Configure(RequiredIds[i],RequiredNames[i],slot.GetComponent<Renderer>(),slot.transform,manager); sockets[i]=socket;
        }
        for(int i=0;i<RequiredIds.Length;i++)
        {
            Vector3 position=CabinetItemPosition(i);
            CreateItem(RequiredIds[i],RequiredNames[i],position,Palette[i%Palette.Length],true);
        }
        CreateItem(ItemId.DistilledWater,"Eau distillee",CabinetItemPosition(10),Color.cyan,false);
        CreateItem(ItemId.EmptyBeaker,"Becher vide",CabinetItemPosition(11),Color.gray,false);
        CreateItem(ItemId.Ethanol,"Ethanol",CabinetItemPosition(12),Color.green,false);
        CreateItem(ItemId.ConcentratedSulfuricAcid,"H2SO4 concentre",CabinetItemPosition(13),Color.red,false);
        manager.ConfigureStartingItems(InitialPrefabs.ToArray(),InitialPositions.ToArray());
        Cube("Plateau materiel a preparer",new Vector3(4.35f,1.01f,.5f),new Vector3(2.35f,.08f,1.65f),new Color(.2f,.25f,.3f),false);
        Vector3[] stagingPositions=new Vector3[StagedRequirementCount];
        for(int i=0;i<StagedRequirementCount;i++)
        {
            int column=i%3; int row=i/3;
            float y=RequiredIds[i]==ItemId.Burette||RequiredIds[i]==ItemId.Pipette?1.43f:
                RequiredIds[i]==ItemId.HCl||RequiredIds[i]==ItemId.NaOH||RequiredIds[i]==ItemId.Phenolphthalein?1.31f:1.23f;
            Vector3 localPosition=new Vector3(3.55f+column*.8f,y,-.12f+row*.62f);
            stagingPositions[i]=root.TransformPoint(localPosition);
            GameObject pad=Cube("Emplacement transfert materiel "+RequiredNames[i],new Vector3(localPosition.x,1.07f,localPosition.z),new Vector3(.68f,.025f,.5f),new Color(.15f,.7f,.78f),false);
            Collider padCollider=pad.GetComponent<Collider>(); if(padCollider!=null)padCollider.enabled=false;
        }
        manager.ConfigureExperimentStagingPositions(stagingPositions);
        CreatePanelText("MATERIEL VALIDE", "pret pour le titrage", new Vector3(4.35f,1.3f,1.38f),1.1f,.22f);
        Text checklistText=CreateText(canvas.transform,"Fiche chimie",new Vector2(-350,25),new Vector2(520,470),28);
        checklistText.color=new Color(170f/255f,230f/255f,200f/255f);
        PreparationChecklist checklist=managerObject.AddComponent<PreparationChecklist>(); checklist.Configure(checklistText,sockets);
        Text statusText=CreateText(canvas.transform,"Etat preparation chimie",new Vector2(-350,-300),new Vector2(520,190),24);
        statusText.color=new Color(170f/255f,230f/255f,200f/255f);
        manager.Configure(sockets,checklist,null,statusText);
        GameObject trashReceiver=trash; TrashZone trashZone=trashReceiver.AddComponent<TrashZone>(); trashZone.Configure(manager);
        GameObject dispenserObject=Primitive("Distributeur HCl chimie",new Vector3(-.95f,1.22f,-2.75f),new Vector3(.32f,.55f,.32f),Palette[6],false); SetInteractableLayer(dispenserObject);
        ItemDispenser dispenser=dispenserObject.AddComponent<ItemDispenser>(); dispenser.Configure(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Chem/HCl.prefab"),dispenserObject.transform,3);
    }

    /// <summary>Table de stockage juste devant la paillasse 01 : le joueur prend un objet et se retourne pour le poser
    /// (allee de 1,8 m entre les deux), au lieu de traverser toute la salle a chaque objet.</summary>
    private static void BuildChemicalCabinet()
    {
        Color frameColor=new Color(.14f,.2f,.25f);
        Color shelfColor=new Color(.23f,.34f,.39f);
        float tableX=-3.5f;
        float tableZ=-2.75f;
        Cube("Table longue - stockage chimie",new Vector3(tableX,.88f,tableZ),new Vector3(5.8f,.16f,1.1f),new Color(.18f,.28f,.32f),true);
        Cube("Rebord arriere table stockage",new Vector3(tableX,1.04f,tableZ-.5f),new Vector3(5.8f,.16f,.08f),frameColor,true);
        Cube("Etagere basse table stockage",new Vector3(tableX,.35f,tableZ),new Vector3(5.4f,.1f,.8f),shelfColor,true);
        for(int i=0;i<4;i++)
        {
            float x=i<2?tableX-2.75f:tableX+2.75f;
            float z=i%2==0?tableZ-.42f:tableZ+.42f;
            Cube("Pied table stockage "+i,new Vector3(x,.45f,z),new Vector3(.14f,.78f,.14f),frameColor,true);
        }
        // panneaux sur le mur d'entree, lisibles depuis la salle
        CreateStationSign("STOCKAGE DU MATERIEL", "Prenez un objet, retournez-vous et posez-le sur la paillasse 01", new Vector3(tableX,2.45f,-4.78f),4.2f,180f);
        CreateCategoryPanel("EPI",new Vector3(-5.6f,1.72f,-4.8f),1.3f,180f);
        CreateCategoryPanel("VERRERIE",new Vector3(-3.85f,1.72f,-4.8f),1.8f,180f);
        CreateCategoryPanel("REACTIFS",new Vector3(-2.1f,1.72f,-4.8f),1.4f,180f);
    }

    /// <summary>Rangee avant : les 10 objets requis, groupes EPI / verrerie / reactifs. Rangee arriere : les leurres.</summary>
    private static Vector3 CabinetItemPosition(int index)
    {
        if(index<10)
        {
            // ordre sur la table : lunettes, gants, blouse, puis verrerie, puis reactifs
            int slot=index<=1?index:index==9?2:index+1;
            return new Vector3(-6.1f+slot*.5f,1.25f,-2.45f);
        }
        return new Vector3(-5.6f+(index-10)*1.2f,1.25f,-3.05f);
    }

    /// <summary>Deplace (et tourne autour de pivot) tous les enfants de root crees depuis firstIndex :
    /// sert a regrouper un poste deja construit sans reecrire toutes ses coordonnees.</summary>
    internal static void MoveNewChildren(int firstIndex,Vector3 pivot,float yaw,Vector3 newPivot)
    {
        Quaternion r=Quaternion.Euler(0f,yaw,0f);
        var moved=new List<Transform>();
        for(int i=firstIndex;i<root.childCount;i++) moved.Add(root.GetChild(i));
        foreach(Transform t in moved)
        {
            t.localPosition=newPivot+r*(t.localPosition-pivot);
            t.localRotation=r*t.localRotation;
        }
    }
    internal static int ChildCount => root.childCount;
    /// <summary>Pour les constructeurs ajoutes apres coup : travaille dans l'annexe existante.</summary>
    internal static void UseRoot(Transform existing) { root = existing; if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); }

    /// <summary>Panneau de poste ; yaw tourne le panneau (0 : lisible depuis -Z, 90 : depuis -X, -90 : depuis +X).</summary>
    internal static void CreateStationSign(string title,string requirements,Vector3 position,float width,float yaw=0f)
    {
        width=Mathf.Min(width,4.2f);
        Quaternion rotation=Quaternion.Euler(0f,yaw,0f);
        GameObject plaque=Cube("Panneau - "+title,position,new Vector3(width,.58f,.06f),new Color(.07f,.13f,.2f),false);
        plaque.transform.localRotation=rotation;
        Collider collider=plaque.GetComponent<Collider>(); if(collider!=null)collider.enabled=false;
        CreatePanelText(title,requirements,position+rotation*new Vector3(0f,0f,-.041f),width,.58f,yaw);
        GameObject border=Cube("Liseré panneau - "+title,position+new Vector3(0f,-.3f,0f),new Vector3(width,.025f,.07f),new Color(.15f,.7f,.78f),false);
        border.transform.localRotation=rotation;
    }
    private static void CreateCategoryPanel(string title,Vector3 position,float width,float yaw=0f)
    {
        Quaternion rotation=Quaternion.Euler(0f,yaw,0f);
        GameObject panel=Cube("Panneau rayon - "+title,position,new Vector3(width,.6f,.06f),new Color(.07f,.13f,.2f),false);
        panel.transform.localRotation=rotation;
        Collider collider=panel.GetComponent<Collider>(); if(collider!=null)collider.enabled=false;
        CreatePanelText(title,string.Empty,position+rotation*new Vector3(0f,0f,-.04f),width,.6f,yaw);
    }

    internal static void CreatePanelText(string title,string details,Vector3 localPosition,float width,float height,float yaw=0f)
    {
        float panelScale=height<=.25f?.1f:(height<=.62f?.25f:.3f);
        GameObject panelText=new GameObject("Ecran - "+title,typeof(UIDocument),typeof(EcranTexte));
        panelText.transform.SetParent(root,false);
        panelText.transform.localPosition=localPosition;
        panelText.transform.localRotation=Quaternion.Euler(0f,yaw,0f);
        panelText.transform.localScale=Vector3.one*panelScale;
        UIDocument document=panelText.GetComponent<UIDocument>();
        panelText.AddComponent<OneSidedWorldPanel>();
        ConfigureWorldDocument(document,width,height,panelScale);
        EcranTexte display=panelText.GetComponent<EcranTexte>();
        SerializedObject displayData=new SerializedObject(display);
        SerializedProperty titleProperty=displayData.FindProperty("titre");
        SerializedProperty lineOneProperty=displayData.FindProperty("ligne1");
        SerializedProperty lineTwoProperty=displayData.FindProperty("ligne2");
        if(titleProperty!=null)titleProperty.stringValue=title;
        if(lineOneProperty!=null)lineOneProperty.stringValue=details;
        if(lineTwoProperty!=null)lineTwoProperty.stringValue=string.Empty;
        displayData.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(document); EditorUtility.SetDirty(display);
    }

    private static void ConfigureWorldDocument(UIDocument document,float width,float height,float panelScale)
    {
        if(document==null)return;
        SerializedObject documentData=new SerializedObject(document);
        SerializedProperty panelSettings=documentData.FindProperty("m_PanelSettings");
        SerializedProperty visualTree=documentData.FindProperty("sourceAsset");
        SerializedProperty worldWidth=documentData.FindProperty("m_WorldSpaceWidth");
        SerializedProperty worldHeight=documentData.FindProperty("m_WorldSpaceHeight");
        SerializedProperty sizeMode=documentData.FindProperty("m_WorldSpaceSizeMode");
        PanelSettings settings=AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/Station/UI/PanneauMonde.asset");
        VisualTreeAsset screen=AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/Station/UI/Ecran.uxml");
        if(panelSettings!=null)panelSettings.objectReferenceValue=settings;
        if(visualTree!=null)visualTree.objectReferenceValue=screen;
        if(worldWidth!=null)worldWidth.floatValue=width*100f/panelScale;
        if(worldHeight!=null)worldHeight.floatValue=height*100f/panelScale;
        SerializedProperty pivot=documentData.FindProperty("m_Pivot"); if(pivot!=null)pivot.intValue=0;
        if(sizeMode!=null)sizeMode.intValue=1;
        documentData.ApplyModifiedPropertiesWithoutUndo();
        if(settings==null || screen==null)Debug.LogError("Ecran chimie non configure : PanneauMonde.asset ou Ecran.uxml introuvable.");
    }

    private static void BuildStationExperiment(Canvas canvas,ChemistryRoomObjectives roomObjectives)
    {
        GameObject flaskObject=Primitive("Erlenmeyer titrage chimie",new Vector3(2.15f,1.28f,.5f),new Vector3(.52f,.66f,.52f),new Color(.45f,.68f,.82f,.3f),false);
        SitOn(AddImportedModelVisual(flaskObject,"bottle_glassware_erlenmeyer_flask_medium",true,.42f),1.05f);   // erlenmeyer pose sur l'agitateur, pointe de burette dans le col
        LiquidContainer liquid=flaskObject.AddComponent<LiquidContainer>();
        ReactionAnimation reaction=flaskObject.AddComponent<ReactionAnimation>();
        SphereCollider fillTrigger=flaskObject.AddComponent<SphereCollider>(); fillTrigger.isTrigger=true; fillTrigger.radius=.55f;
        GameObject liquidVisual=Primitive("Liquide titrage chimie",new Vector3(2.15f,1.08f,.5f),new Vector3(.36f,.02f,.36f),Color.clear,false);
        liquidVisual.transform.SetParent(flaskObject.transform,false); liquidVisual.transform.localPosition=new Vector3(0,-.34f,0); liquidVisual.GetComponent<Collider>().enabled=false;
        liquid.ConfigureVisual(liquidVisual.transform,liquidVisual.GetComponent<Renderer>());
        reaction.Configure(flaskObject.transform,liquidVisual.GetComponent<Renderer>());
        Cube("Socle agitateur chimie",new Vector3(2.15f,.98f,.5f),new Vector3(1.25f,.14f,.85f),new Color(.08f,.13f,.18f),false);
        GameObject stirrerObject=Cube("Agitateur magnetique chimie",new Vector3(2.15f,.99f,.5f),new Vector3(1.1f,.12f,.72f),new Color(.18f,.25f,.32f),false); SetInteractableLayer(stirrerObject);
        MagneticStirrer stirrer=stirrerObject.AddComponent<MagneticStirrer>();
        GameObject bar=Cube("Barreau magnetique chimie",new Vector3(2.15f,1.2f,.5f),new Vector3(.28f,.035f,.06f),Color.white,false); stirrer.ConfigureBar(bar.transform);
        Cube("Pied support burette",new Vector3(1.55f,1.005f,.5f),new Vector3(.72f,.1f,.5f),new Color(.22f,.27f,.31f),false);
        Primitive("Tige support burette",new Vector3(1.55f,1.81f,.5f),new Vector3(.035f,.75f,.035f),new Color(.62f,.69f,.73f),false);
        Cube("Pince support burette",new Vector3(1.87f,2.48f,.5f),new Vector3(.72f,.07f,.12f),new Color(.62f,.69f,.73f),false);
        GameObject controllerObject=Child("ExperimentController chimie");
        Text instructions=CreateText(canvas.transform,"Etapes titrage",new Vector2(350,175),new Vector2(520,250),28);
        instructions.color=new Color(170f/255f,230f/255f,200f/255f);
        Text resultText=CreateText(canvas.transform,"Resultats titrage",new Vector2(350,-155),new Vector2(520,280),23);
        resultText.color=new Color(235f/255f,242f/255f,250f/255f);
        ResultsPanel results=Child("Resultats chimie").AddComponent<ResultsPanel>(); results.Configure(resultText); results.Hide();
        GameObject graphObject=Child("Graphe titrage chimie"); LineRenderer line=graphObject.AddComponent<LineRenderer>(); line.startWidth=.025f; line.endWidth=.025f; line.useWorldSpace=false;
        TitrationGraph graph=graphObject.AddComponent<TitrationGraph>(); graph.Configure(liquid);
        CsvExporter exporter=controllerObject.AddComponent<CsvExporter>();
        ExperimentController controller=controllerObject.AddComponent<ExperimentController>();
        controller.Configure(liquid,instructions,results,exporter,graph,preparationManager);
        controller.ConfigureRoomObjectives(roomObjectives);
        GameObject dropObject=Primitive("Prefab goutte NaOH chimie",Vector3.zero,Vector3.one*.06f,Color.cyan,false); dropObject.tag="Droplet";
        Collider primitive=dropObject.GetComponent<Collider>(); if(primitive!=null)primitive.enabled=false;
        SphereCollider dropCollider=dropObject.GetComponent<SphereCollider>(); if(dropCollider==null)dropCollider=dropObject.AddComponent<SphereCollider>();
        Rigidbody dropBody=dropObject.AddComponent<Rigidbody>(); dropBody.useGravity=true;
        Droplet droplet=dropObject.AddComponent<Droplet>(); dropObject.SetActive(false);
        GameObject buretteObject=Primitive("Burette titrage chimie",new Vector3(2.15f,2.05f,.5f),new Vector3(.12f,.7f,.12f),new Color(.7f,.85f,.95f),false);
        // pas de burette dans le pack : tube de verre gradue (meme rendu que le poste 07)
        Renderer buretteGlass=buretteObject.GetComponent<Renderer>(); if(buretteGlass!=null)buretteGlass.sharedMaterial=MaterialFor(new Color(.8f,.92f,1f,.3f),true);
        GameObject buretteLevel=Primitive("Liquide NaOH burette chimie",new Vector3(2.15f,2.1f,.5f),new Vector3(.085f,.6f,.085f),new Color(.45f,.68f,.92f,.6f),false);
        buretteLevel.GetComponent<Collider>().enabled=false;
        for(int g=0;g<=10;g++)
        {
            GameObject mark=Cube("Graduation burette chimie "+g*5+" mL",new Vector3(2.15f,2.7f-g*.12f,.5f),new Vector3(.125f,g%2==0?.006f:.003f,.125f),new Color(.1f,.12f,.16f),false);
            Collider mc=mark.GetComponent<Collider>(); if(mc!=null)mc.enabled=false;
        }
        Transform tip=Child("Pointe burette chimie").transform; tip.position=new Vector3(2.15f,1.27f,.5f);
        GameObject outlet=new GameObject("Sortie burette chimie"); outlet.transform.SetParent(buretteObject.transform,false); outlet.transform.localPosition=new Vector3(0,-.78f,0);
        Burette burette=buretteObject.AddComponent<Burette>(); burette.Configure(outlet.transform,droplet,liquid); burette.ConfigureLevel(buretteLevel.transform,2.7f,1.5f); dropObject.SetActive(false);
        GameObject valveObject=Cube("Robinet burette chimie",new Vector3(2.15f,1.27f,.5f),new Vector3(.36f,.08f,.08f),Color.gray,false); SetInteractableLayer(valveObject);
        BuretteValve valve=valveObject.AddComponent<BuretteValve>(); valve.Configure(burette,valveObject.GetComponent<Renderer>()); controller.ConfigureBurette(valve);
        Text phText=CreateText(canvas.transform,"pH titrage",new Vector2(350,-345),new Vector2(520,90),28);
        phText.color=new Color(120f/255f,200f/255f,1f);
        PhMeter meter=controllerObject.AddComponent<PhMeter>(); meter.Configure(liquid,stirrer,phText);
        CreateStationAction("Action verser HCl",ChemistryStationAction.ActionType.AddAcid,controller,stirrer,new Vector3(1.15f,1.05f,-.2f),new Color(.65f,.82f,1f));
        CreateStationAction("Action indicateur",ChemistryStationAction.ActionType.AddIndicator,controller,stirrer,new Vector3(1.55f,1.05f,.85f),new Color(.95f,.35f,.65f));
        CreateStationAction("Action remplir burette",ChemistryStationAction.ActionType.FillBurette,controller,stirrer,new Vector3(3.15f,1.05f,.75f),new Color(.9f,.75f,.25f));
        CreateStationAction("Action montage titrage",ChemistryStationAction.ActionType.ValidateSetup,controller,stirrer,new Vector3(3.15f,1.05f,-.25f),new Color(.25f,.8f,.45f));
        CreateStationAction("Action confirmer virage",ChemistryStationAction.ActionType.ConfirmVirage,controller,stirrer,new Vector3(3.55f,1.05f,.3f),new Color(.9f,.3f,.55f));
        CreateStationAction("Action recommencer titrage",ChemistryStationAction.ActionType.Restart,controller,stirrer,new Vector3(3.9f,1.05f,-.35f),new Color(.45f,.55f,.85f));
        CreateStationAction("Action exporter CSV",ChemistryStationAction.ActionType.ExportCsv,controller,stirrer,new Vector3(3.9f,1.05f,.95f),new Color(.25f,.65f,.75f));
        CreateStationAction("Action reinitialiser chimie",ChemistryStationAction.ActionType.ResetPreparation,controller,stirrer,new Vector3(-.25f,1.05f,-.55f),new Color(.75f,.35f,.25f));
    }

    /// <summary>Ajoute deux manipulations courtes dans l'annexe chimie.</summary>
    private static void BuildAdditionalExperiments(Canvas canvas,ChemistryRoomObjectives roomObjectives)
    {
        // 03 et 04 cote a cote au centre de la salle (rangee 2), le 09 et le 08 a leur droite
        int first03=root.childCount;
        Cube("Paillasse test indicateur", new Vector3(-5f,.86f,6.2f), new Vector3(5f,.18f,2.2f), new Color(.24f,.4f,.46f), true);
        CreateStationSign("03 - INDICATEUR COLORE", "HCl + phenolphtaleine\nNaOH ajoute goutte a goutte", new Vector3(-5f,2.8f,7.55f),3.8f);
        ChemistryReadout indicatorText = CreateReadoutPanel("Suivi du virage",new Vector3(-5f,3.62f,7.55f),3.8f,.9f);

        LiquidContainer indicatorTube=CreateEmptyTube("Tube vide - indicateur",new Vector3(-5f,1.28f,6.2f),new Vector3(.18f,.33f,.18f));
        GameObject indicatorAcid=Primitive("Flacon HCl - poste indicateur",new Vector3(-6.6f,1.22f,6.35f),new Vector3(.19f,.28f,.19f),new Color(.4f,.75f,1f,.65f),false);
        AddImportedModelVisual(indicatorAcid,"bottle_glassware_reagent_bottle_medium");
        GameObject indicatorBase=Primitive("Flacon NaOH - poste indicateur",new Vector3(-3.5f,1.22f,6.35f),new Vector3(.19f,.28f,.19f),new Color(.98f,.72f,.24f),false);
        AddImportedModelVisual(indicatorBase,"bottle_glassware_reagent_bottle_medium");
        GameObject indicatorDropper=Primitive("Compte-gouttes indicateur",new Vector3(-4.1f,1.25f,5.75f),new Vector3(.07f,.34f,.07f),new Color(.95f,.35f,.65f,.65f),false);
        AddImportedModelVisual(indicatorDropper,"bottle_dropper");
        CreatePanelText("HCl",string.Empty,new Vector3(-6.6f,1.62f,6.0f),.45f,.16f);
        CreatePanelText("NaOH",string.Empty,new Vector3(-3.5f,1.62f,6.0f),.45f,.16f);
        GameObject indicatorAction = Primitive("Action test indicateur", new Vector3(-5f,1.15f,5.2f), new Vector3(.28f,.28f,.28f), new Color(.9f,.35f,.6f), false);
        SetInteractableLayer(indicatorAction);
        indicatorAction.AddComponent<ChemistryDemoStation>().Configure(ChemistryDemoStation.DemoType.Indicator, indicatorText, indicatorTube, roomObjectives);
        MoveNewChildren(first03,Vector3.zero,0f,new Vector3(-1.5f,0f,0f));

        int first04=root.childCount;
        Cube("Paillasse dilution", new Vector3(5f,.86f,6.2f), new Vector3(5f,.18f,2.2f), new Color(.24f,.4f,.46f), true);
        CreateStationSign("04 - DILUTION DE HCl", "HCl + eau distillee\nPipette 10 mL et fiole 100 mL", new Vector3(5f,2.8f,7.55f),3.8f);
        ChemistryReadout dilutionText = CreateReadoutPanel("Suivi de la dilution",new Vector3(5f,3.62f,7.55f),3.8f,.9f);
        LiquidContainer dilutionTube=CreateEmptyTube("Tube vide - dilution",new Vector3(5f,1.28f,6.2f),new Vector3(.18f,.33f,.18f));
        GameObject dilutionAcid=Primitive("Flacon HCl - poste dilution",new Vector3(3.35f,1.22f,6.35f),new Vector3(.19f,.28f,.19f),new Color(.4f,.75f,1f,.65f),false);
        AddImportedModelVisual(dilutionAcid,"bottle_glassware_reagent_bottle_medium");
        GameObject dilutionWater=Primitive("Flacon eau distillee - poste dilution",new Vector3(6.65f,1.22f,6.35f),new Vector3(.19f,.28f,.19f),new Color(.35f,.82f,1f,.55f),false);
        AddImportedModelVisual(dilutionWater,"bottle_glassware_reagent_bottle_medium");
        GameObject volumetricFlask=Primitive("Fiole jaugee 100 mL",new Vector3(5f,1.32f,6.75f),new Vector3(.17f,.42f,.17f),new Color(.75f,.9f,1f,.5f),false);
        AddImportedModelVisual(volumetricFlask,"bottle_glassware_volumetric_flask_medium");
        CreatePanelText("HCl",string.Empty,new Vector3(3.35f,1.62f,6.0f),.45f,.16f);
        CreatePanelText("H2O",string.Empty,new Vector3(6.65f,1.62f,6.0f),.45f,.16f);
        GameObject dilutionAction = Primitive("Action dilution HCl", new Vector3(5f,1.15f,5.2f), new Vector3(.28f,.28f,.28f), new Color(.3f,.7f,.9f), false);
        SetInteractableLayer(dilutionAction);
        dilutionAction.AddComponent<ChemistryDemoStation>().Configure(ChemistryDemoStation.DemoType.Dilution, dilutionText, dilutionTube, roomObjectives);
        MoveNewChildren(first04,Vector3.zero,0f,new Vector3(-5.5f,0f,0f));

        Cube("Paillasse echelle pH", new Vector3(0f,.86f,10.2f), new Vector3(8f,.18f,2f), new Color(.12f,.29f,.35f), true);
        CreateStationSign("05 - ECHELLE DE pH", "Solutions acide, neutre et basique\nComparer les couleurs et les valeurs", new Vector3(0f,2.8f,11.35f),3.8f);
        LiquidContainer[] phSamples=new LiquidContainer[3];
        phSamples[0]=CreateEmptyTube("Tube vide - echantillon acide",new Vector3(-1.8f,1.28f,10.2f),new Vector3(.16f,.3f,.16f));
        phSamples[1]=CreateEmptyTube("Tube vide - echantillon neutre",new Vector3(0f,1.28f,10.95f),new Vector3(.16f,.3f,.16f));
        phSamples[2]=CreateEmptyTube("Tube vide - echantillon basique",new Vector3(1.8f,1.28f,10.2f),new Vector3(.16f,.3f,.16f));
        GameObject phAction = Primitive("Action echelle pH", new Vector3(0f,1.15f,9.1f), new Vector3(.3f,.3f,.3f), new Color(.46f,.45f,.95f), false);
        SetInteractableLayer(phAction);
        ChemistryReadout phScaleText = CreateReadoutPanel("Comparaison des solutions",new Vector3(0f,3.62f,11.35f),3.8f,.9f);
        phAction.AddComponent<ChemistryDemoStation>().Configure(ChemistryDemoStation.DemoType.PhScale,phScaleText,null,roomObjectives,phSamples);
    }

    internal static ChemistryReadout CreateReadoutPanel(string title,Vector3 localPosition,float width,float height,float yaw=0f)
    {
        float panelScale=height<.5f?.12f:.3f;
        Quaternion rotation=Quaternion.Euler(0f,yaw,0f);
        GameObject backing=Cube("Panneau de suivi - "+title,localPosition,new Vector3(width,height,.07f),new Color(.02f,.1f,.18f),false);
        backing.transform.localRotation=rotation;
        Collider collider=backing.GetComponent<Collider>(); if(collider!=null)collider.enabled=false;
        GameObject panel=new GameObject("Affichage - "+title,typeof(UIDocument),typeof(ChemistryReadout),typeof(OneSidedWorldPanel));
        panel.transform.SetParent(root,false); panel.transform.localPosition=localPosition+rotation*new Vector3(0f,0f,-.041f);
        panel.transform.localRotation=rotation; panel.transform.localScale=Vector3.one*panelScale;
        ConfigureWorldDocument(panel.GetComponent<UIDocument>(),width,height,panelScale);
        ChemistryReadout readout=panel.GetComponent<ChemistryReadout>(); readout.Configure(title);
        EditorUtility.SetDirty(readout);
        return readout;
    }

    private static LiquidContainer CreateEmptyTube(string name,Vector3 position,Vector3 scale)
    {
        GameObject vessel=Primitive(name,position,scale,new Color(.65f,.84f,.93f,.2f),false);
        Collider shell=vessel.GetComponent<Collider>(); if(shell!=null)shell.enabled=false;
        AddImportedModelVisual(vessel,"bottle_glassware_test_tube_medium",true);
        SphereCollider fillZone=vessel.AddComponent<SphereCollider>(); fillZone.isTrigger=true; fillZone.radius=1f;
        LiquidContainer container=vessel.AddComponent<LiquidContainer>();
        ReactionAnimation reaction=vessel.AddComponent<ReactionAnimation>();
        GameObject liquid=Primitive("Liquide vide - "+name,Vector3.zero,new Vector3(.72f,.02f,.72f),Color.clear,false);
        liquid.transform.SetParent(vessel.transform,false); liquid.transform.localPosition=new Vector3(0f,-.28f,0f);
        Collider liquidCollider=liquid.GetComponent<Collider>(); if(liquidCollider!=null)liquidCollider.enabled=false;
        container.ConfigureVisual(liquid.transform,liquid.GetComponent<Renderer>());
        reaction.Configure(vessel.transform,liquid.GetComponent<Renderer>());
        return container;
    }

    private static void BuildStationHelp()
    {
        GameObject helpObject=Primitive("Aide chimie",new Vector3(-6.1f,1.05f,.5f),new Vector3(.3f,.3f,.3f),new Color(.25f,.65f,.9f),false); SetInteractableLayer(helpObject);
        HelpButton help=helpObject.AddComponent<HelpButton>();
        RobotAssistant robot=GameObject.Find("Robot_ARC7")!=null?GameObject.Find("Robot_ARC7").GetComponent<RobotAssistant>():null;
        help.ConfigureStation(root.GetComponentsInChildren<RequirementSocket>(),robot);
    }

    private static void CreateStationAction(string name,ChemistryStationAction.ActionType action,ExperimentController controller,MagneticStirrer stirrer,Vector3 position,Color color)
    {
        GameObject go=Primitive(name,position,new Vector3(.24f,.24f,.24f),color,false); SetInteractableLayer(go);
        SphereCollider trigger=go.AddComponent<SphereCollider>(); trigger.isTrigger=true; trigger.radius=.3f;
        ChemistryStationAction interaction=go.AddComponent<ChemistryStationAction>(); interaction.Configure(action,controller,preparationManager,stirrer);
    }

    internal static void SetInteractableLayer(GameObject go)
    {
        int layer=LayerMask.NameToLayer("Interactable"); if(layer>=0)go.layer=layer;
    }

    private static void BuildPreparation(Canvas canvas)
    {
        GameObject managerObject = Child("PreparationManager");
        PreparationManager manager = managerObject.AddComponent<PreparationManager>();
        preparationManager = manager;
        managerObject.AddComponent<LabInventory>();
        GameObject trashObject=GameObject.Find("Zone poubelle"); if(trashObject!=null){TrashZone trash=trashObject.GetComponent<TrashZone>();if(trash!=null)trash.Configure(manager);}
        manager.ConfigureStartingItems(InitialPrefabs.ToArray(), InitialPositions.ToArray());
        RequirementSocket[] sockets = new RequirementSocket[RequiredIds.Length];
        for (int i = 0; i < sockets.Length; i++)
        {
            Vector3 p = new Vector3(-2.6f + (i % 3) * .8f, 1.02f, 2f + (i / 3) * .5f);
            GameObject slot = Cube("Emplacement " + RequiredNames[i], p, new Vector3(.62f,.08f,.4f), Color.gray, false);
            BoxCollider collider = slot.AddComponent<BoxCollider>(); collider.isTrigger = true;
            RequirementSocket socket = slot.AddComponent<RequirementSocket>();
            socket.Configure(RequiredIds[i], RequiredNames[i], slot.GetComponent<Renderer>(), slot.transform);
            sockets[i] = socket;
        }
        Text checklistText = CreateText(canvas.transform, "Checklist", new Vector2(230, -100), new Vector2(360, 290), 18);
        PreparationChecklist checklist = managerObject.AddComponent<PreparationChecklist>(); checklist.Configure(checklistText, sockets);
        Text status = CreateText(canvas.transform, "Status", new Vector2(-260, -100), new Vector2(300, 80), 18);
        Button start = CreateButton(canvas.transform, "Lancer l'experience", new Vector2(0,-230), new Vector2(250,54)); start.interactable = false;
        start.onClick.AddListener(manager.StartExperiment);
        Button reset = CreateButton(canvas.transform, "Reinitialiser", new Vector2(0,-292), new Vector2(200,48)); reset.onClick.AddListener(manager.ResetPreparation);
        manager.Configure(sockets, checklist, start, status);
        Button place = CreateButton(canvas.transform, "Placer le prochain prerequis", new Vector2(-240,292), new Vector2(270,44)); place.onClick.AddListener(() => manager.PlaceNextRequired());
        Button decoy = CreateButton(canvas.transform, "Tester H2SO4 (leurre)", new Vector2(260,292), new Vector2(260,44)); decoy.onClick.AddListener(() => manager.TestDecoy());
        GameObject dispenserObject=Child("Distributeur HCl"); dispenserObject.transform.localPosition=new Vector3(-4.6f,1.05f,2.6f);
        ItemDispenser dispenser=dispenserObject.AddComponent<ItemDispenser>(); dispenser.Configure(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Chem/HCl.prefab"),dispenserObject.transform,3);
        Button dispense=CreateButton(canvas.transform,"Distributeur HCl",new Vector2(-240,-350),new Vector2(220,44)); dispense.onClick.AddListener(() => dispenser.Dispense());
    }

    private static void BuildExperiment(Canvas canvas)
    {
        GameObject flaskObject = Primitive("Erlenmeyer titrage", new Vector3(2.5f,1.25f,3), new Vector3(.55f,.7f,.55f), new Color(.72f,.84f,.9f), false);
        LiquidContainer liquid = flaskObject.AddComponent<LiquidContainer>();
        ReactionAnimation reaction = flaskObject.AddComponent<ReactionAnimation>();
        SphereCollider trigger = flaskObject.AddComponent<SphereCollider>(); trigger.isTrigger = true; trigger.radius = .55f;
        GameObject liquidVisual = Primitive("Liquid", new Vector3(2.5f,1.05f,3f), new Vector3(.38f,.02f,.38f), Color.clear, false);
        liquidVisual.transform.SetParent(flaskObject.transform,false); liquidVisual.transform.localPosition = new Vector3(0,-.35f,0);
        liquidVisual.GetComponent<Collider>().enabled = false;
        liquid.ConfigureVisual(liquidVisual.transform, liquidVisual.GetComponent<Renderer>());
        reaction.Configure(flaskObject.transform, liquidVisual.GetComponent<Renderer>());
        GameObject stirrerObject = Cube("Agitateur magnetique", new Vector3(2.5f,.98f,3), new Vector3(1.3f,.12f,.8f), new Color(.2f,.23f,.27f), false);
        MagneticStirrer stirrer = stirrerObject.AddComponent<MagneticStirrer>();
        GameObject bar = Cube("Barreau magnetique", new Vector3(2.5f,1.2f,3), new Vector3(.3f,.04f,.07f), Color.white, false); stirrer.ConfigureBar(bar.transform);
        GameObject controllerObject = Child("ExperimentController");
        Text instruction = CreateText(canvas.transform, "Instructions", new Vector2(0,175), new Vector2(720,85), 20);
        ExperimentController controller = controllerObject.AddComponent<ExperimentController>();
        ResultsPanel results = Child("ResultsPanel").AddComponent<ResultsPanel>();
        Text resultText = CreateText(canvas.transform,"Results",new Vector2(0,-35),new Vector2(400,190),18); results.Configure(resultText); results.Hide();
        LineRenderer line = Child("TitrationGraph").AddComponent<LineRenderer>(); line.startWidth=.025f; line.endWidth=.025f; line.positionCount=0;
        TitrationGraph graph = line.gameObject.AddComponent<TitrationGraph>(); graph.Configure(liquid);
        CsvExporter exporter = controllerObject.AddComponent<CsvExporter>();
        controller.Configure(liquid, instruction, results, exporter, graph, preparationManager);
        Button acid=CreateButton(canvas.transform,"Verser 20 mL HCl",new Vector2(-260,175),new Vector2(210,46)); acid.onClick.AddListener(controller.AddAcidSample);
        Button indicator=CreateButton(canvas.transform,"Ajouter indicateur",new Vector2(0,175),new Vector2(210,46)); indicator.onClick.AddListener(controller.AddIndicatorSample);
        Button fill=CreateButton(canvas.transform,"Remplir burette 40 mL",new Vector2(260,175),new Vector2(220,46)); fill.onClick.AddListener(()=>controller.FillBuretteForDemonstration(40f));
        Button montage=CreateButton(canvas.transform,"Valider montage",new Vector2(0,115),new Vector2(200,44)); montage.onClick.AddListener(()=>{stirrer.SetOn(true);controller.NotifyPlacedAndStirring(true,stirrer.IsOn);});
        Button stirButton = CreateButton(canvas.transform,"Agitateur ON/OFF",new Vector2(-240,235),new Vector2(210,46)); stirButton.onClick.AddListener(stirrer.Toggle);
        Button confirm = CreateButton(canvas.transform,"J'ai observe le virage",new Vector2(250,235),new Vector2(250,46)); confirm.onClick.AddListener(controller.ConfirmColorChange);
        Text ph = CreateText(canvas.transform,"pH",new Vector2(0,95),new Vector2(220,45),24);
        PhMeter meter = controllerObject.AddComponent<PhMeter>(); meter.Configure(liquid,stirrer,ph);
        BuretteValve valve = CreateValve(liquid, new Vector3(2.5f,2.1f,3));
        controller.ConfigureBurette(valve);
        Button valveButton=CreateButton(canvas.transform,"Robinet",new Vector2(0,235),new Vector2(150,46)); valveButton.onClick.AddListener(valve.Toggle);
        Button fine=CreateButton(canvas.transform,"Goutte fine",new Vector2(-200,235),new Vector2(145,46)); fine.onClick.AddListener(valve.ToggleFineDrops);
        Button export=CreateButton(canvas.transform,"Exporter CSV",new Vector2(0,292),new Vector2(180,44)); export.onClick.AddListener(() => Debug.Log("CSV : " + controller.ExportCsv()));
        Button restart=CreateButton(canvas.transform,"Recommencer",new Vector2(240,292),new Vector2(180,44)); restart.onClick.AddListener(controller.Restart);
    }

    private static BuretteValve CreateValve(LiquidContainer target, Vector3 position)
    {
        GameObject buretteObject = Primitive("Burette", position, new Vector3(.12f,.75f,.12f), new Color(.7f,.85f,.95f), false);
        GameObject tip = Child("BuretteTip"); tip.transform.position = position + Vector3.down * .8f;
        GameObject dropObject = Primitive("DropletPrefab", Vector3.zero, Vector3.one * .06f, Color.cyan, false);
        dropObject.tag = "Droplet";
        Collider primitiveCollider = dropObject.GetComponent<Collider>(); if (primitiveCollider != null) primitiveCollider.enabled = false;
        SphereCollider collider = dropObject.GetComponent<SphereCollider>(); if(collider==null)collider=dropObject.AddComponent<SphereCollider>(); collider.isTrigger = false;
        Rigidbody body=dropObject.AddComponent<Rigidbody>(); body.useGravity=true;
        Droplet drop=dropObject.AddComponent<Droplet>(); dropObject.SetActive(false);
        // La goutte est reactive par son composant, le prefab est active par Instantiate.
        SerializedObject ds = new SerializedObject(drop); ds.FindProperty("reagent").enumValueIndex=(int)ItemId.NaOH; ds.ApplyModifiedProperties();
        GameObject outlet = new GameObject("BuretteOutlet"); outlet.transform.SetParent(buretteObject.transform); outlet.transform.position=tip.transform.position;
        Burette burette=buretteObject.AddComponent<Burette>(); burette.Configure(outlet.transform,drop,target); dropObject.SetActive(false);
        GameObject valveObject=Cube("BuretteValve",position+Vector3.down*.75f,new Vector3(.35f,.08f,.08f),Color.gray,false);
        BuretteValve valve=valveObject.AddComponent<BuretteValve>(); valve.Configure(burette,valveObject.GetComponent<Renderer>()); return valve;
    }

    private static void BuildRobot(Canvas canvas)
    {
        GameObject robot=GameObject.CreatePrimitive(PrimitiveType.Capsule); robot.name="LAB-1"; robot.transform.SetParent(root,false); robot.transform.localPosition=new Vector3(4,0,5);
        Collider robotCollider=robot.GetComponent<Collider>(); if(robotCollider!=null)robotCollider.enabled=false;
        UnityEngine.AI.NavMeshAgent agent=robot.AddComponent<UnityEngine.AI.NavMeshAgent>(); agent.speed=1.8f;
        Text bubble=CreateText(canvas.transform,"RobotBubble",new Vector2(0,330),new Vector2(650,45),18);
        Transform[] route=new Transform[4];
        Vector3[] positions={new Vector3(-4.8f,0,2),new Vector3(-4.7f,0,5),new Vector3(-1.8f,0,2),new Vector3(2.5f,0,3)};
        for(int i=0;i<route.Length;i++){GameObject point=Child("Patrol " + i);point.transform.localPosition=positions[i];route[i]=point.transform;}
        RobotGuide guide=robot.AddComponent<RobotGuide>(); guide.Configure(route,bubble);
        Button help=CreateButton(canvas.transform,"Aide",new Vector2(-300,235),new Vector2(150,46));
        GameObject helpObject=Child("HelpButton"); HelpButton helper=helpObject.AddComponent<HelpButton>();
        helper.Configure(root.GetComponentsInChildren<RequirementSocket>(),guide); help.onClick.AddListener(helper.ShowHelp);
    }

    private static Canvas BuildCanvas()
    {
        GameObject canvasObject=new GameObject("ChemLab UI",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster)); canvasObject.transform.SetParent(root);
        Canvas canvas=canvasObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler=canvasObject.GetComponent<CanvasScaler>(); scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        if (Object.FindFirstObjectByType<EventSystem>()==null) Debug.LogError("EventSystem absent : ajoute un EventSystem avec XR UI Input Module pour utiliser l'interface en VR.");
        return canvas;
    }

    private static GameObject CreateItem(ItemId id,string label,Vector3 position,Color color,bool required)
    {
        GameObject item=Primitive(label,position,new Vector3(.28f,.45f,.28f),color,false);
        ConfigureItemShape(item,id,color,label);
        LabItem labItem=item.AddComponent<LabItem>(); labItem.Configure(id,label,required? (PreparationManager.IsSafetyItem(id)?ItemCategory.Safety:(id==ItemId.HCl||id==ItemId.NaOH||id==ItemId.Phenolphthalein?ItemCategory.Reagent:ItemCategory.Equipment)):ItemCategory.Decoy,required);
        item.tag="LabItem"; SetInteractableLayer(item); Rigidbody body=item.AddComponent<Rigidbody>(); body.mass=.3f;
        string directory="Assets/Prefabs/Chem"; if(!AssetDatabase.IsValidFolder("Assets/Prefabs"))AssetDatabase.CreateFolder("Assets","Prefabs"); if(!AssetDatabase.IsValidFolder(directory))AssetDatabase.CreateFolder("Assets/Prefabs","Chem");
        GameObject prefab=PrefabUtility.SaveAsPrefabAsset(item,directory+"/"+id+".prefab");
        if(prefab!=null){InitialPrefabs.Add(prefab);InitialPositions.Add(item.transform.position);}
        return item;
    }
    private static void ConfigureItemShape(GameObject item,ItemId id,Color color,string label)
    {
        switch(id)
        {
            case ItemId.Goggles:
                item.transform.localScale=new Vector3(.42f,.12f,.3f);
                AddImportedModelVisual(item,"ppe_safety_glasses");
                break;
            case ItemId.Gloves:
                item.transform.localScale=new Vector3(.3f,.2f,.34f);
                AddImportedModelVisual(item,"ppe_rubber_gloves");
                break;
            case ItemId.Erlenmeyer:
                item.transform.localScale=new Vector3(.32f,.3f,.32f);
                AddImportedModelVisual(item,"bottle_glassware_erlenmeyer_flask_medium",true);
                break;
            case ItemId.Burette:
                item.transform.localScale=new Vector3(.12f,.38f,.12f);
                AddImportedModelVisual(item,"bottle_glassware_graduated_cylinder_medium_base",true);
                break;
            case ItemId.Pipette:
                item.transform.localScale=new Vector3(.1f,.38f,.1f);
                AddImportedModelVisual(item,"bottle_pipet");
                break;
            case ItemId.Stirrer:
                item.transform.localScale=new Vector3(.52f,.16f,.42f);
                AddImportedModelVisual(item,"machine_hot_plate");
                break;
            case ItemId.LabCoat:
                item.transform.localScale=new Vector3(.42f,.14f,.34f);
                AddImportedModelVisual(item,"ppe_lab_gown_folded");
                break;
            case ItemId.EmptyBeaker:
                item.transform.localScale=new Vector3(.25f,.28f,.25f);
                AddImportedModelVisual(item,"bottle_glassware_beaker_medium",true);
                break;
            default:
                item.transform.localScale=new Vector3(.3f,.36f,.3f);
                AddImportedModelVisual(item,"bottle_glassware_reagent_bottle_medium");
                break;
        }
        AddItemLabel(item,label);
    }

    internal static GameObject AddImportedModelVisual(GameObject target,string modelFileName,bool transparentGlass=false,float targetHeight=0f)
    {
        if(target==null || string.IsNullOrEmpty(modelFileName))return null;
        string assetPath=ImportedLabModels+modelFileName+".fbx";
        GameObject modelPrefab=AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
        if(modelPrefab==null)
        {
            Debug.LogWarning("Modele de laboratoire introuvable : "+assetPath);
            return null;
        }

        GameObject model=PrefabUtility.InstantiatePrefab(modelPrefab) as GameObject;
        if(model==null)return null;
        model.name="Modele importe - "+modelFileName;
        // Le support (primitive) a une echelle non uniforme : un porteur l'annule pour que le modele ne soit ni ecrase ni deforme.
        Renderer placeholder=target.GetComponent<Renderer>();
        Bounds wanted=placeholder!=null?placeholder.bounds:new Bounds(target.transform.position,Vector3.one*.3f);
        GameObject holder=new GameObject("Visuel importe");
        holder.transform.SetParent(target.transform,false);
        Vector3 ls=target.transform.lossyScale;
        holder.transform.localScale=new Vector3(1f/Mathf.Max(ls.x,1e-4f),1f/Mathf.Max(ls.y,1e-4f),1f/Mathf.Max(ls.z,1e-4f));
        model.transform.SetParent(holder.transform,false);
        model.transform.localPosition=Vector3.zero;
        model.transform.localRotation=modelPrefab.transform.localRotation;   // garde la correction d'axe du FBX (Blender : Z vers le haut)
        model.transform.localScale=modelPrefab.transform.localScale;
        // mise a la taille du support : hauteur imposee, sinon le plus grand modele qui tient dans la boite du support
        Bounds got=WorldBounds(model);
        if(got.size.y>1e-5f)
        {
            float k=targetHeight>0f?targetHeight/got.size.y:
                Mathf.Min(wanted.size.y/got.size.y,Mathf.Min(wanted.size.x/Mathf.Max(got.size.x,1e-5f),wanted.size.z/Mathf.Max(got.size.z,1e-5f)));
            model.transform.localScale*=k;
            got=WorldBounds(model);
            model.transform.position+=wanted.center-got.center;
        }
        if(transparentGlass)
        {
            Material glassMaterial=MaterialFor(new Color(.72f,.9f,1f,.28f),true);
            Renderer[] modelRenderers=model.GetComponentsInChildren<Renderer>(true);
            for(int i=0;i<modelRenderers.Length;i++)
                if(modelRenderers[i]!=null)modelRenderers[i].sharedMaterial=glassMaterial;
        }
        Renderer placeholderRenderer=target.GetComponent<Renderer>();
        if(placeholderRenderer!=null)placeholderRenderer.enabled=false;
        return model;
    }
    internal static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs=go.GetComponentsInChildren<Renderer>(true);
        if(rs.Length==0)return new Bounds(go.transform.position,Vector3.zero);
        Bounds b=rs[0].bounds; for(int i=1;i<rs.Length;i++)b.Encapsulate(rs[i].bounds); return b;
    }
    /// <summary>Pose le bas du modele a la hauteur locale donnee (repere de la salle).</summary>
    private static void SitOn(GameObject model,float localY)
    {
        if(model==null)return;
        float worldY=root.TransformPoint(new Vector3(0,localY,0)).y;
        model.transform.position+=Vector3.up*(worldY-WorldBounds(model).min.y);
    }
    private static void AddItemDetail(GameObject parent,PrimitiveType type,string name,Vector3 position,Vector3 scale,Color color)
    {
        GameObject detail=GameObject.CreatePrimitive(type); detail.name=name; detail.transform.SetParent(parent.transform,false); detail.transform.localPosition=position; detail.transform.localScale=scale;
        Collider collider=detail.GetComponent<Collider>(); if(collider!=null)Object.DestroyImmediate(collider);
        Renderer renderer=detail.GetComponent<Renderer>(); if(renderer!=null)renderer.sharedMaterial=MaterialFor(color,color.a<.99f);
    }
    internal static void AddItemLabel(GameObject parent,string label)
    {
        GameObject labelObject=new GameObject("Etiquette materiel",typeof(RectTransform),typeof(Canvas));
        labelObject.transform.SetParent(parent.transform,false);
        labelObject.transform.localPosition=new Vector3(0f,.3f,-.2f);
        labelObject.transform.localRotation=Quaternion.Euler(0f,180f,0f);
        labelObject.transform.localScale=Vector3.one*.002f;
        Canvas canvas=labelObject.GetComponent<Canvas>(); canvas.renderMode=RenderMode.WorldSpace;
        labelObject.AddComponent<OneSidedWorldPanel>();
        canvas.worldCamera=Object.FindFirstObjectByType<Camera>();
        RectTransform canvasRect=labelObject.GetComponent<RectTransform>(); canvasRect.sizeDelta=new Vector2(240f,48f);
        GameObject background=new GameObject("Fond etiquette",typeof(RectTransform),typeof(Image));
        background.transform.SetParent(canvas.transform,false);
        RectTransform backgroundRect=background.GetComponent<RectTransform>();
        backgroundRect.anchorMin=Vector2.zero; backgroundRect.anchorMax=Vector2.one; backgroundRect.offsetMin=Vector2.zero; backgroundRect.offsetMax=Vector2.zero;
        background.GetComponent<Image>().color=new Color(.04f,.1f,.15f,.92f);
        Text text=CreateText(canvas.transform,"Nom materiel",Vector2.zero,new Vector2(224f,42f),17);
        RectTransform textRect=text.GetComponent<RectTransform>(); textRect.anchorMin=Vector2.zero; textRect.anchorMax=Vector2.one; textRect.offsetMin=new Vector2(4f,2f); textRect.offsetMax=new Vector2(-4f,-2f);
        text.text=label; text.fontStyle=FontStyle.Bold; text.color=new Color(.86f,.96f,1f);
    }
    internal static GameObject Primitive(string name,Vector3 position,Vector3 scale,Color color,bool isStatic)
    { GameObject value=GameObject.CreatePrimitive(PrimitiveType.Cylinder); value.name=name; value.transform.SetParent(root,false); value.transform.localPosition=position; value.transform.localScale=scale; value.isStatic=isStatic; bool transparent=name.Contains("Erlenmeyer")||name=="Liquid"||name.Contains("Liquide")||name=="Burette"||name.Contains("Droplet")||name.Contains("Tube vide")||name.Contains("Fiole jaugee")||name.Contains("Flacon"); value.GetComponent<Renderer>().sharedMaterial=MaterialFor(color,transparent); return value; }
    internal static GameObject Cube(string name,Vector3 position,Vector3 scale,Color color,bool isStatic)
    { GameObject value=GameObject.CreatePrimitive(PrimitiveType.Cube); value.name=name; value.transform.SetParent(root,false); value.transform.localPosition=position; value.transform.localScale=scale; value.isStatic=isStatic; value.GetComponent<Renderer>().sharedMaterial=MaterialFor(color,false); return value; }
    private static GameObject WorldCube(string name,Vector3 position,Vector3 scale,Color color)
    { GameObject value=GameObject.CreatePrimitive(PrimitiveType.Cube); value.name=name; value.transform.position=position; value.transform.localScale=scale; value.isStatic=true; value.GetComponent<Renderer>().sharedMaterial=MaterialFor(color,false); value.transform.SetParent(root,true); return value; }
    internal static Material MaterialFor(Color color,bool transparent)
    {
        string key=ColorUtility.ToHtmlStringRGBA(color)+(transparent?"_T":"_O");
        if(Materials.TryGetValue(key,out Material cached)&&cached!=null)return cached;
        string directory="Assets/Materials/Chem";
        if(!AssetDatabase.IsValidFolder("Assets/Materials"))AssetDatabase.CreateFolder("Assets","Materials");
        if(!AssetDatabase.IsValidFolder(directory))AssetDatabase.CreateFolder("Assets/Materials","Chem");
        string path=directory+"/Chem_"+key+".mat";
        Material material=AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader=Shader.Find("Universal Render Pipeline/Lit"); if(shader==null)shader=Shader.Find("Standard");
        if(material==null)
        {
            material=new Material(shader); material.name="Chem_"+key; AssetDatabase.CreateAsset(material,path);
        }
        if (!transparent && labTexture != null)
        {
            string textureProperty = material.HasProperty("_BaseMap") ? "_BaseMap" : "_MainTex";
            if (material.HasProperty(textureProperty)) material.SetTexture(textureProperty,labTexture);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness",.38f);
        }
        if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color); else material.color=color;
        if(transparent)
        {
            if(color.a>=0.99f){color.a=0.25f;if(material.HasProperty("_BaseColor"))material.SetColor("_BaseColor",color);else material.color=color;}
            if(shader.name=="Standard"){material.SetFloat("_Mode",3f);material.SetInt("_SrcBlend",(int)BlendMode.SrcAlpha);material.SetInt("_DstBlend",(int)BlendMode.OneMinusSrcAlpha);material.SetInt("_ZWrite",0);material.EnableKeyword("_ALPHABLEND_ON");}
            else{material.SetFloat("_Surface",1f);material.SetFloat("_Blend",0f);material.SetFloat("_SrcBlend",(float)BlendMode.SrcAlpha);material.SetFloat("_DstBlend",(float)BlendMode.OneMinusSrcAlpha);material.SetFloat("_ZWrite",0f);material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");}
            material.renderQueue=(int)RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(material); Materials[key]=material; return material;
    }
    private static Texture2D CreateLabTexture()
    {
        const string texturePath="Assets/Materials/Chem/LabMicroCeramic.png";
        string directory="Assets/Materials/Chem";
        if(!AssetDatabase.IsValidFolder("Assets/Materials"))AssetDatabase.CreateFolder("Assets","Materials");
        if(!AssetDatabase.IsValidFolder(directory))AssetDatabase.CreateFolder("Assets/Materials","Chem");
        Texture2D texture=new Texture2D(64,64,TextureFormat.RGBA32,false);
        texture.name="LabMicroCeramic"; texture.wrapMode=TextureWrapMode.Repeat; texture.filterMode=FilterMode.Bilinear;
        Color[] pixels=new Color[64*64];
        for(int y=0;y<64;y++) for(int x=0;x<64;x++)
        {
            float grain=(Mathf.PerlinNoise(x*.19f,y*.19f)-.5f)*.08f;
            float seam=(x%16==0 || y%16==0) ? -.055f : 0f;
            float value=Mathf.Clamp(.96f+grain+seam,.82f,1f);
            pixels[y*64+x]=new Color(value,value,value,1f);
        }
        texture.SetPixels(pixels); texture.Apply();
        File.WriteAllBytes(texturePath,texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(texturePath,ImportAssetOptions.ForceSynchronousImport);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
    }
    internal static GameObject Child(string name) { GameObject value=new GameObject(name); value.transform.SetParent(root,false); return value; }
    private static GameObject FindSceneObject(string name)
    { foreach(GameObject go in Resources.FindObjectsOfTypeAll<GameObject>()) if(go.scene.IsValid() && go.name==name) return go; return null; }
    internal static Text CreateText(Transform parent,string name,Vector2 position,Vector2 size,int fontSize)
    {
        GameObject go=new GameObject(name,typeof(RectTransform),typeof(Text)); go.transform.SetParent(parent,false); RectTransform rect=go.GetComponent<RectTransform>(); rect.anchoredPosition=position; rect.sizeDelta=size;
        Text text=go.GetComponent<Text>(); text.font=font; text.fontSize=fontSize; text.color=Color.white; text.alignment=TextAnchor.MiddleCenter; text.horizontalOverflow=HorizontalWrapMode.Wrap; return text;
    }
    private static Button CreateButton(Transform parent,string label,Vector2 position,Vector2 size)
    {
        GameObject go=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button)); go.transform.SetParent(parent,false); RectTransform rect=go.GetComponent<RectTransform>(); rect.anchoredPosition=position; rect.sizeDelta=size;
        Image image=go.GetComponent<Image>(); image.color=new Color(.08f,.25f,.32f,.95f); Button button=go.GetComponent<Button>();
        Text text=CreateText(go.transform,"Label",Vector2.zero,size,16); text.text=label; RectTransform tr=text.GetComponent<RectTransform>(); tr.anchorMin=Vector2.zero; tr.anchorMax=Vector2.one; tr.offsetMin=Vector2.zero; tr.offsetMax=Vector2.zero; return button;
    }
    private static void DisableTemplateDecor()
    {
        foreach(GameObject go in Resources.FindObjectsOfTypeAll<GameObject>())
        {
            if(!go.scene.IsValid() || go.name=="Main Camera" || go.name=="Directional Light" || go.name=="Global Volume") continue;
            if(go.name.Contains("Interactable") || go.name.Contains("Demo UI")) go.SetActive(false);
        }
    }
    private static void EnsureTags()
    {
        SerializedObject manager=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags=manager.FindProperty("tags");
        foreach(string tag in new[]{"LabItem","Droplet"})
        {
            bool found=false; for(int i=0;i<tags.arraySize;i++) if(tags.GetArrayElementAtIndex(i).stringValue==tag) found=true;
            if(!found){tags.InsertArrayElementAtIndex(tags.arraySize); tags.GetArrayElementAtIndex(tags.arraySize-1).stringValue=tag;}
        }
        manager.ApplyModifiedProperties();
    }
}
