using System.Collections.Generic;
using System.Linq;
using ChemLab.Confort;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Interactions avec l'environnement de l'annexe chimie (retour du professeur apres le S13) :
/// chaises a roulettes, commande de l'eclairage et climatisation. Peut etre relance : remplace son propre groupe
/// et ne touche a aucun poste d'experience.
/// </summary>
public static class ChemLabConfortBuilder
{
    public const string GroupName = "Confort - commandes et mobilier";
    private const string ScenePath = "Assets/Station/Scenes/Station.unity";
    private const string Dir = "Assets/Materials/Confort";
    private const string ChairPrefab = "Assets/ScifiOfficeLite/Prefabs/Chairs and Stools/Office Chair.prefab";
    private const float ChairHeight = 1.22f;
    private static readonly Color Ink = new Color(.85f, .95f, 1f), Accent = new Color(.35f, .9f, 1f);
    private static Transform root, group;
    private static Material white, dark, chrome, screen, slot;

    /// <summary>Lancable en batchmode : ouvre la scene Station, construit et enregistre.</summary>
    public static void Run() { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); Build(); }

    [MenuItem("Tools/Chemistry Lab/Confort - Chaises, eclairage, climatisation")]
    public static void Build()
    {
        GameObject r = GameObject.Find("ChemLab_Generated");
        if (r == null) throw new System.InvalidOperationException("[Confort] ChemLab_Generated introuvable : ouvrez Station.unity.");
        root = r.transform;
        Transform old = root.Find(GroupName);
        if (old != null) Object.DestroyImmediate(old.gameObject);
        ChemLabBuilder.UseRoot(root);
        CreateMaterials();
        group = new GameObject(GroupName).transform; group.SetParent(root, false);

        BuildChairs();
        BuildControls();

        EditorSceneManager.MarkSceneDirty(r.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(r.scene);
        Debug.Log("[Confort] chaises, eclairage et climatisation installes.");
    }

    // ------------------------------------------------------------------ chaises
    private static void BuildChairs()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChairPrefab);
        if (prefab == null) throw new System.InvalidOperationException("[Confort] modele de chaise introuvable");
        // dans les allees entre les paillasses : jamais devant un poste ni sur un point de teleportation
        Vector3[] places = { new Vector3(-4.4f, 0f, 8.5f), new Vector3(0f, 0f, 8.5f), new Vector3(4.4f, 0f, 8.5f), new Vector3(-4.4f, 0f, 12.7f), new Vector3(0f, 0f, 12.7f), new Vector3(4.4f, 0f, 12.7f) };
        float[] yaws = { 15f, -20f, 35f, -10f, 160f, 20f };
        for (int i = 0; i < places.Length; i++) BuildChair(prefab, "Chaise " + (i + 1), places[i], yaws[i]);
    }

    private static void BuildChair(GameObject prefab, string name, Vector3 position, float yaw)
    {
        GameObject holder = new GameObject(name);
        holder.transform.SetParent(group, false);
        holder.transform.localPosition = position;
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.transform.SetParent(holder.transform, false);
        foreach (Transform t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = false;
        foreach (Collider c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);   // maillage concave : impossible sur un objet mobile

        // le modele du pack est trop grand (1,52 m) : ramene a une chaise de labo
        Bounds raw = BoundsOf(Vertices(holder.transform, model));
        model.transform.localScale *= ChairHeight / raw.size.y;

        // le dossier (sommets les plus hauts) est mis derriere : +Z de la chaise = sens du regard assis
        List<Vector3> v = Vertices(holder.transform, model);
        Bounds b = BoundsOf(v);
        Vector3 back = Vector3.zero; int n = 0;
        foreach (Vector3 p in v) if (p.y > b.min.y + b.size.y * .8f) { back += p - b.center; n++; }
        back /= Mathf.Max(1, n); back.y = 0f;
        model.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(-back.normalized)) * model.transform.localRotation;
        v = Vertices(holder.transform, model); b = BoundsOf(v);
        // pivot sous le centre du pietement
        Bounds feet = BoundsOf(v.Where(p => p.y < b.min.y + b.size.y * .15f).ToList());
        model.transform.localPosition -= new Vector3(feet.center.x, b.min.y, feet.center.z);
        v = Vertices(holder.transform, model); b = BoundsOf(v);
        Debug.Log($"[Confort] {name} : taille {b.size}, dossier z {BoundsOf(v.Where(p => p.y > b.size.y * .8f).ToList())}");

        float seatTop = b.size.y * .55f;
        AddBox(holder, v.Where(p => p.y < seatTop).ToList());
        AddBox(holder, v.Where(p => p.y >= seatTop).ToList());

        Rigidbody rb = holder.AddComponent<Rigidbody>();
        rb.mass = 9f; rb.linearDamping = 1.6f; rb.angularDamping = 2.5f; rb.useGravity = false;   // roulettes toujours au sol
        rb.interpolation = RigidbodyInterpolation.Interpolate; rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
        holder.AddComponent<RollingChair>().selectMode = InteractableSelectMode.Single;
        NavMeshObstacle obstacle = holder.AddComponent<NavMeshObstacle>();   // l'assistante contourne la chaise
        obstacle.shape = NavMeshObstacleShape.Capsule; obstacle.radius = .32f; obstacle.height = b.size.y; obstacle.center = Vector3.up * b.size.y * .5f;
        holder.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
    }

    private static void AddBox(GameObject go, List<Vector3> points)
    {
        Bounds b = BoundsOf(points);
        if (b.min.y < .03f) b.min += Vector3.up * .03f;   // ne frotte pas sur le sol
        BoxCollider c = go.AddComponent<BoxCollider>(); c.center = b.center; c.size = b.size;
    }

    private static List<Vector3> Vertices(Transform space, GameObject go)
    {
        var list = new List<Vector3>();
        foreach (MeshFilter f in go.GetComponentsInChildren<MeshFilter>())
            foreach (Vector3 p in f.sharedMesh.vertices) list.Add(space.InverseTransformPoint(f.transform.TransformPoint(p)));
        return list;
    }

    private static Bounds BoundsOf(List<Vector3> v)
    {
        Bounds b = new Bounds(v[0], Vector3.zero);
        foreach (Vector3 p in v) b.Encapsulate(p);
        return b;
    }

    // ------------------------------------------------------------------ pupitre mural pres de la porte
    private static void BuildControls()
    {
        int first = root.childCount;
        ChemLabBuilder.CreateStationSign("COMMANDES DU LABO", "Eclairage et climatisation", new Vector3(-.05f, 2f, -4.76f), 1.2f, 180f);
        var created = new List<Transform>();
        for (int i = first; i < root.childCount; i++) created.Add(root.GetChild(i));
        foreach (Transform t in created) t.SetParent(group, true);

        // repere mural : -Z local vers la salle, +X local vers la droite du joueur qui regarde le mur
        Transform panel = Node(group, "Pupitre mural", new Vector3(-.05f, 1.3f, -4.8f)); panel.localRotation = Quaternion.Euler(0f, 180f, 0f);
        GameObject plate = Part(panel, "Plaque", RoundedBox("Plaque murale", new Vector3(1.1f, .5f, .03f), .012f), dark, new Vector3(0f, 0f, -.015f));
        plate.AddComponent<BoxCollider>();
        Part(panel, "Separation", RoundedBox("Separation", new Vector3(.006f, .4f, .004f), .0018f), chrome, new Vector3(0f, 0f, -.031f));

        Label(panel, "ECLAIRAGE", new Vector3(-.28f, .195f, -.032f), new Vector2(.46f, .05f), .4f, Accent);
        Label(panel, "CLIMATISATION", new Vector3(.28f, .195f, -.032f), new Vector2(.46f, .05f), .4f, Accent);
        TMP_Text lightText = Screen(panel, new Vector3(-.28f, .115f, -.032f)), airText = Screen(panel, new Vector3(.28f, .115f, -.032f));

        WallSwitch lightSwitch = Switch(panel, "Interrupteur eclairage", new Vector3(-.45f, -.05f, -.03f), true, "l'eclairage");
        WristKnob dimmer = Knob(panel, "Molette intensite", new Vector3(-.29f, -.05f, -.03f), 1f, 18, "Tourne le poignet pour regler l'intensite");
        WristKnob warmth = Knob(panel, "Molette ambiance", new Vector3(-.12f, -.05f, -.03f), .5f, 10, "Tourne le poignet : blanc chaud a blanc froid");
        WallSwitch airSwitch = Switch(panel, "Interrupteur climatisation", new Vector3(.16f, -.05f, -.03f), false, "la climatisation");
        WristKnob thermostat = Knob(panel, "Molette thermostat", new Vector3(.38f, -.05f, -.03f), (22f - AirConditioning.Min) / (AirConditioning.Max - AirConditioning.Min), 28, "Tourne le poignet pour regler la consigne (16 a 30 °C)");
        Label(panel, "Marche", new Vector3(-.45f, -.165f, -.032f), new Vector2(.14f, .035f), .22f, Ink);
        Label(panel, "Intensite", new Vector3(-.29f, -.165f, -.032f), new Vector2(.14f, .035f), .22f, Ink);
        Label(panel, "Chaud / Froid", new Vector3(-.12f, -.165f, -.032f), new Vector2(.15f, .035f), .22f, Ink);
        Label(panel, "Marche", new Vector3(.16f, -.165f, -.032f), new Vector2(.14f, .035f), .22f, Ink);
        Label(panel, "Consigne 16 - 30 °C", new Vector3(.38f, -.165f, -.032f), new Vector2(.24f, .035f), .22f, Ink);

        // lampes de l'annexe : plafonniers + spots (pas la lueur du bec Bunsen, qui appartient a l'experience)
        Light[] lamps = root.GetComponentsInChildren<Light>(true).Where(l => l.name.StartsWith("Plafonnier chimie") || l.name.StartsWith("Spot ")).ToArray();
        Renderer[] ceiling = root.Cast<Transform>().Where(t => t.name == "Dalle lumineuse").Select(t => t.GetComponent<Renderer>()).Where(x => x != null).ToArray();
        foreach (Renderer x in ceiling) GameObjectUtility.SetStaticEditorFlags(x.gameObject, 0);   // leur emission change en jeu
        lightSwitch.transform.parent.gameObject.AddComponent<LabLighting>().Configure(lightSwitch, dimmer, warmth, lamps, ceiling, root.GetComponentInChildren<ReflectionProbe>(true), lightText);
        Debug.Log($"[Confort] eclairage : {lamps.Length} lampes, {ceiling.Length} dalles");

        // une unite au-dessus du pupitre (retour visible tout de suite) et une sur le mur ouest
        AirConditionerUnit[] units =
        {
            AirUnit("Climatiseur entree", new Vector3(-.05f, 3f, -4.8f), 180f),
            AirUnit("Climatiseur ouest", new Vector3(-10.9f, 3f, 2.5f), -90f),
        };
        panel.gameObject.AddComponent<AirConditioning>().Configure(airSwitch, thermostat, units, airText);
    }

    private static WallSwitch Switch(Transform panel, string name, Vector3 local, bool on, string what)
    {
        Transform t = Node(panel, name, local);
        Part(t, "Cadre", RoundedBox("Cadre interrupteur", new Vector3(.085f, .11f, .012f), .005f), white, new Vector3(0f, 0f, -.006f));
        Transform pivot = Node(t, "Bascule", new Vector3(0f, 0f, -.012f));
        Part(pivot, "Touche", RoundedBox("Touche interrupteur", new Vector3(.055f, .08f, .014f), .005f), white, Vector3.zero);
        Part(pivot, "Repere", RoundedBox("Repere interrupteur", new Vector3(.018f, .004f, .003f), .0012f), slot, new Vector3(0f, .024f, -.0075f));
        BoxCollider c = t.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0f, -.012f); c.size = new Vector3(.085f, .11f, .024f);
        WallSwitch s = t.gameObject.AddComponent<WallSwitch>(); s.Configure(pivot, on, what);
        return s;
    }

    private static WristKnob Knob(Transform panel, string name, Vector3 local, float value, int notches, string hint)
    {
        Transform t = Node(panel, name, local);
        Part(t, "Collerette", KnobMesh("Collerette molette", .046f, .006f, false), chrome, Vector3.zero);
        Transform dial = Node(t, "Molette", new Vector3(0f, 0f, -.006f));
        Part(dial, "Bouton", KnobMesh("Bouton molette", .037f, .03f, true), white, Vector3.zero);
        Part(dial, "Index", RoundedBox("Index molette", new Vector3(.005f, .02f, .003f), .0012f), slot, new Vector3(0f, .02f, -.031f));
        Label(t, "-", new Vector3(-.045f, -.05f, -.002f), new Vector2(.03f, .035f), .35f, Ink);
        Label(t, "+", new Vector3(.045f, -.05f, -.002f), new Vector2(.03f, .035f), .35f, Ink);
        SphereCollider c = t.gameObject.AddComponent<SphereCollider>(); c.center = new Vector3(0f, 0f, -.02f); c.radius = .045f;
        WristKnob k = t.gameObject.AddComponent<WristKnob>(); k.selectMode = InteractableSelectMode.Single; k.Configure(dial, value, notches, hint);
        return k;
    }

    private static AirConditionerUnit AirUnit(string name, Vector3 local, float yaw)
    {
        Transform t = Node(group, name, local); t.localRotation = Quaternion.Euler(0f, yaw, 0f);
        Part(t, "Coque", RoundedBox("Coque clim", new Vector3(1f, .3f, .2f), .035f), white, new Vector3(0f, 0f, -.1f));
        Part(t, "Facade", RoundedBox("Facade clim", new Vector3(.96f, .2f, .03f), .012f), white, new Vector3(0f, .03f, -.2f));
        Part(t, "Bouche d'air", RoundedBox("Bouche clim", new Vector3(.86f, .05f, .05f), .01f), slot, new Vector3(0f, -.115f, -.18f));
        for (int i = 0; i < 9; i++) Part(t, "Ailette", RoundedBox("Ailette clim", new Vector3(.004f, .045f, .03f), .0015f), dark, new Vector3(-.4f + i * .1f, -.115f, -.195f));
        for (int i = 0; i < 5; i++) Part(t, "Prise d'air", RoundedBox("Prise clim", new Vector3(.86f, .006f, .012f), .002f), slot, new Vector3(0f, .15f, -.04f - i * .026f));
        Transform pivot = Node(t, "Volet", new Vector3(0f, -.142f, -.2f));
        Part(pivot, "Lame", RoundedBox("Volet clim", new Vector3(.88f, .055f, .008f), .0035f), white, new Vector3(0f, .027f, -.008f));
        BoxCollider c = t.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(0f, 0f, -.11f); c.size = new Vector3(1f, .3f, .22f);

        TMP_Text led = Label(t, "", new Vector3(.38f, .03f, -.217f), new Vector2(.14f, .06f), .45f, Accent);

        GameObject air = new GameObject("Souffle"); air.transform.SetParent(t, false);
        air.transform.localPosition = new Vector3(0f, -.14f, -.23f); air.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -.75f, -1f));
        ParticleSystem ps = air.AddComponent<ParticleSystem>();
        var main = ps.main; main.playOnAwake = false; main.loop = true; main.startLifetime = new ParticleSystem.MinMaxCurve(.9f, 1.5f); main.startSpeed = 2f;
        main.startSize = new ParticleSystem.MinMaxCurve(.05f, .11f); main.maxParticles = 130; main.simulationSpace = ParticleSystemSimulationSpace.World;
        var emission = ps.emission; emission.rateOverTime = 0f;
        var shape = ps.shape; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(.8f, .02f, .01f);
        var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .5f, 1f, 1.8f));
        var fade = ps.colorOverLifetime; fade.enabled = true;
        Gradient g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var noise = ps.noise; noise.enabled = true; noise.strength = .15f; noise.frequency = .6f;
        ParticleSystemRenderer pr = air.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Manip/Particules alpha.mat");
        pr.renderMode = ParticleSystemRenderMode.Stretch; pr.velocityScale = .12f; pr.lengthScale = 1.5f;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        AudioSource sound = t.gameObject.AddComponent<AudioSource>();
        sound.playOnAwake = false; sound.spatialBlend = 1f; sound.minDistance = 1.5f; sound.maxDistance = 14f; sound.volume = 0f;
        AirConditionerUnit unit = t.gameObject.AddComponent<AirConditionerUnit>(); unit.Configure(pivot, ps, sound, led);
        return unit;
    }

    // ------------------------------------------------------------------ aides
    private static Transform Node(Transform parent, string name, Vector3 local)
    {
        Transform t = new GameObject(name).transform; t.SetParent(parent, false); t.localPosition = local; return t;
    }

    internal static GameObject Part(Transform parent, string name, Mesh mesh, Material m, Vector3 local)
    {
        GameObject go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(parent, false); go.transform.localPosition = local;
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go;
    }

    private static TMP_Text Screen(Transform panel, Vector3 local)
    {
        Part(panel, "Afficheur", RoundedBox("Afficheur", new Vector3(.47f, .062f, .008f), .003f), screen, local);
        return Label(panel, "", local + new Vector3(0f, 0f, -.006f), new Vector2(.45f, .05f), .3f, Accent);
    }

    internal static TMP_Text Label(Transform parent, string text, Vector3 local, Vector2 size, float max, Color color)
    {
        GameObject go = new GameObject("Texte " + text, typeof(RectTransform));
        go.transform.SetParent(parent, false); go.transform.localPosition = local;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        if (TMP_Settings.defaultFontAsset != null) t.font = TMP_Settings.defaultFontAsset;
        t.rectTransform.sizeDelta = size; t.enableAutoSizing = true; t.fontSizeMin = .01f; t.fontSizeMax = max;
        t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap; t.color = color; t.text = text;
        return t;
    }

    private static void CreateMaterials()
    {
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Materials", "Confort");
        white = Mat("Plastique blanc", new Color(.93f, .94f, .95f), 0f, .55f);
        dark = Mat("Plaque anthracite", new Color(.07f, .1f, .14f), .3f, .5f);
        chrome = Mat("Aluminium brosse", new Color(.72f, .75f, .78f), .9f, .6f);
        screen = Mat("Ecran afficheur", new Color(.01f, .02f, .03f), 0f, .85f);
        slot = Mat("Plastique noir", new Color(.03f, .03f, .035f), 0f, .4f);
    }

    internal static Material Mat(string name, Color c, float metallic, float smooth)
    {
        string path = Dir + "/" + name + ".mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ maillages (aretes arrondies : pas de cubes bruts)
    internal static Mesh RoundedBox(string name, Vector3 size, float radius)
    {
        const int k = 3;   // segments par arrondi
        Vector3 h = size * .5f, inner = h - Vector3.one * radius;
        var v = new List<Vector3>(); var nrm = new List<Vector3>(); var tris = new List<int>();
        float[] Samples(float half)
        {
            var s = new List<float>();
            for (int i = 0; i <= k; i++) s.Add(-half + radius - radius * Mathf.Tan((1f - i / (float)k) * Mathf.PI * .25f));
            for (int i = k; i >= 0; i--) s.Add(-s[i]);
            return s.ToArray();
        }
        for (int axis = 0; axis < 3; axis++) for (int sign = -1; sign <= 1; sign += 2)
        {
            int a = (axis + 1) % 3, b = (axis + 2) % 3;
            float[] sa = Samples(h[a]), sb = Samples(h[b]);
            int start = v.Count;
            foreach (float x in sa) foreach (float y in sb)
            {
                Vector3 p = Vector3.zero; p[axis] = sign * h[axis]; p[a] = x; p[b] = y;
                Vector3 q = Vector3.Max(-inner, Vector3.Min(inner, p));
                Vector3 n = (p - q).normalized;
                v.Add(q + n * radius); nrm.Add(n);
            }
            int w = sb.Length;
            for (int i = 0; i < sa.Length - 1; i++) for (int j = 0; j < w - 1; j++)
            {
                int c = start + i * w + j;
                if (sign > 0) tris.AddRange(new[] { c, c + w, c + 1, c + w, c + w + 1, c + 1 });
                else tris.AddRange(new[] { c, c + 1, c + w, c + w, c + 1, c + w + 1 });
            }
        }
        return Save(name, v, nrm, tris);
    }

    /// <summary>Bouton rotatif tourne autour de Z, vers -Z, avec stries de prise et arete chanfreinee.</summary>
    private static Mesh KnobMesh(string name, float radius, float depth, bool ridged)
    {
        const int sides = 96;
        float bevel = Mathf.Min(depth * .25f, .004f);
        (float r, float z)[] profile = { (1f, 0f), (1f, -(depth - bevel)), (1f - bevel / radius, -depth), (0f, -depth) };
        var v = new List<Vector3>(); var tris = new List<int>();
        // sommets dedoubles entre les anneaux : aretes nettes
        for (int ring = 0; ring < profile.Length - 1; ring++)
        {
            int start = v.Count;
            for (int e = 0; e < 2; e++) for (int i = 0; i <= sides; i++)
            {
                float ang = i * Mathf.PI * 2f / sides;
                float groove = ridged && ring + e <= 1 ? 1f - .05f * Mathf.Pow(Mathf.Sin(ang * 12f), 2f) : 1f;
                var (r, z) = profile[ring + e];
                v.Add(new Vector3(Mathf.Cos(ang) * radius * r * groove, Mathf.Sin(ang) * radius * r * groove, z));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = start + i, b = a + sides + 1;
                tris.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        }
        return Save(name, v, null, tris);
    }

    internal static Mesh Save(string name, List<Vector3> v, List<Vector3> normals, List<int> t)
    {
        // le produit mixte dit si les faces regardent dehors : on corrige l'ordre sinon
        float volume = 0f;
        for (int i = 0; i < t.Count; i += 3) volume += Vector3.Dot(v[t[i]], Vector3.Cross(v[t[i + 1]], v[t[i + 2]]));
        if (volume < 0f) for (int i = 0; i < t.Count; i += 3) (t[i], t[i + 1]) = (t[i + 1], t[i]);
        string path = Dir + "/" + name + ".asset";
        Mesh m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (m == null) { m = new Mesh(); AssetDatabase.CreateAsset(m, path); }
        m.Clear(); m.name = name; m.SetVertices(v); m.SetTriangles(t, 0);
        if (normals != null) m.SetNormals(normals); else m.RecalculateNormals();
        m.RecalculateBounds();
        EditorUtility.SetDirty(m);
        return m;
    }
}
