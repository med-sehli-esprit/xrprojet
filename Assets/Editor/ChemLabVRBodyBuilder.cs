using System.Collections.Generic;
using System.Linq;
using ChemLab.Manip;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Mains 3D et corps du joueur VR, decoupes dans la scientifique deja presente dans le projet (aucun modele ajoute),
/// origine de suivi au sol et saisie qui respecte les paillasses. Peut etre relance.
/// </summary>
public static class ChemLabVRBodyBuilder
{
    private const string ScenePath = "Assets/Station/Scenes/Station.unity";
    private const string Model = "Assets/Station/Personnages/Astra/Astra.fbx";
    private const string Actions = "Assets/Samples/XR Interaction Toolkit/3.7.0/Starter Assets/XRI Default Input Actions.inputactions";
    private const string Dir = "Assets/Prefabs/VR";
    private const string BodyMesh = "Ch48";

    /// <summary>Lancable en batchmode : ouvre la scene Station, construit et enregistre.</summary>
    public static void Run() { EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single); Build(); }

    [MenuItem("Tools/Chemistry Lab/VR - Mains 3D, corps et saisie solide")]
    public static void Build()
    {
        VRRig rig = Object.FindAnyObjectByType<VRRig>(FindObjectsInactive.Include);
        XROrigin origin = Object.FindAnyObjectByType<XROrigin>(FindObjectsInactive.Include);
        if (rig == null || origin == null) throw new System.InvalidOperationException("[VR] rig introuvable : ouvrez Station.unity.");
        if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Prefabs", "VR");

        GameObject source = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        try
        {
            SkinnedMeshRenderer skin = source.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.sharedMesh.name == BodyMesh);
            Animator human = source.GetComponent<Animator>();
            Material glove = GloveMaterial();
            GameObject left = BuildHand(human, skin, true, glove), right = BuildHand(human, skin, false, glove);
            rig.ConfigureBody(BuildBody(human, skin));
            Install(origin, "Left Controller", left); Install(origin, "Right Controller", right);
        }
        finally { Object.DestroyImmediate(source); }

        origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Floor;   // hauteur donnee par le casque (chapitre 5)
        PrefabUtility.RecordPrefabInstancePropertyModifications(origin);
        EditorUtility.SetDirty(rig);

        int solid = 0;
        foreach (XRGrabInteractable g in Object.FindObjectsByType<XRGrabInteractable>(FindObjectsInactive.Include))
            if (g.GetComponent<SolidGrabTransformer>() == null) { g.gameObject.AddComponent<SolidGrabTransformer>(); solid++; }

        EditorSceneManager.MarkSceneDirty(rig.gameObject.scene);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(rig.gameObject.scene);
        Debug.Log($"[VR] mains et corps installes, origine au sol, {solid} objets avec saisie solide.");
    }

    // ------------------------------------------------------------------ scene
    private static void Install(XROrigin origin, string controllerName, GameObject prefab)
    {
        Transform controller = origin.GetComponentsInChildren<Transform>(true).First(t => t.name == controllerName);
        foreach (VRHand old in controller.GetComponentsInChildren<VRHand>(true)) Object.DestroyImmediate(old.gameObject);
        GameObject hand = (GameObject)PrefabUtility.InstantiatePrefab(prefab, controller);
        hand.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        // on masque seulement le modele de la manette : interacteurs et actions restent en place
        Transform visual = controller.Find(controllerName + " Visual");
        if (visual == null) throw new System.InvalidOperationException("[VR] modele de manette introuvable sous " + controllerName);
        visual.gameObject.SetActive(false);
        PrefabUtility.RecordPrefabInstancePropertyModifications(visual.gameObject);
    }

    // ------------------------------------------------------------------ main
    private static GameObject BuildHand(Animator human, SkinnedMeshRenderer skin, bool left, Material glove)
    {
        string side = left ? "gauche" : "droite";
        Transform wrist = human.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Transform middle = human.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        // pose de reference du modele (bras en T) : doigts sur le cote, pouce devant, paume vers le bas
        Vector3 fingers = (middle.position - wrist.position).normalized, thumb = Vector3.ProjectOnPlane(Vector3.forward, fingers).normalized;
        Vector3 palm = Vector3.Cross(fingers, thumb).normalized; if (palm.y > 0f) palm = -palm;

        GameObject root = new GameObject("Main " + side, typeof(Animator));
        Transform bones = Object.Instantiate(wrist.gameObject, wrist.position, wrist.rotation, null).transform;
        bones.name = wrist.name;
        // dans la manette : doigts devant, pouce en haut, paume vers l'interieur, centre de la paume a l'origine
        Quaternion turn = Quaternion.LookRotation(Vector3.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(fingers, thumb));
        Vector3 grip = Vector3.Lerp(wrist.position, middle.position, .85f) + palm * .03f;
        bones.SetParent(root.transform, true);
        bones.SetPositionAndRotation(turn * (wrist.position - grip), turn * wrist.rotation);

        var sourceBones = wrist.GetComponentsInChildren<Transform>().ToList();
        Transform[] copy = bones.GetComponentsInChildren<Transform>();
        var map = new int[skin.bones.Length];
        for (int i = 0; i < map.Length; i++) map[i] = Mathf.Max(0, sourceBones.IndexOf(skin.bones[i]));   // l'avant-bras compte comme le poignet
        var bind = new Matrix4x4[copy.Length];
        for (int i = 0; i < copy.Length; i++)
        {
            int k = System.Array.IndexOf(skin.bones, sourceBones[i]);
            bind[i] = k >= 0 ? skin.sharedMesh.bindposes[k] : Matrix4x4.identity;
        }
        bool[] hand = Beyond(human, skin, left, -.035f);
        Mesh mesh = Cut(skin.sharedMesh, "Main " + side, (a, b, c) => Most(hand, a, b, c), true, out List<int> kept);
        mesh.boneWeights = mesh.boneWeights.Select(w => Remap(w, map)).ToArray();
        mesh.bindposes = bind;
        float inflate = .0018f / (wrist.localToWorldMatrix * skin.sharedMesh.bindposes[System.Array.IndexOf(skin.bones, wrist)]).MultiplyVector(Vector3.right).magnitude;
        Vector3[] v = mesh.vertices, n = mesh.normals; for (int i = 0; i < v.Length; i++) v[i] += n[i] * inflate;   // le gant recouvre la manche
        mesh.vertices = v; mesh.RecalculateBounds();
        mesh = SaveMesh(mesh);

        GameObject surface = new GameObject("Peau"); surface.transform.SetParent(root.transform, false);
        SkinnedMeshRenderer r = surface.AddComponent<SkinnedMeshRenderer>();
        r.sharedMesh = mesh; r.bones = copy; r.rootBone = bones; r.updateWhenOffscreen = true;
        r.sharedMaterials = kept.Select(i => skin.sharedMaterials[i]).ToArray();

        root.GetComponent<Animator>().runtimeAnimatorController = Fingers(root.transform, copy, left, turn * palm);
        root.GetComponent<Animator>().applyRootMotion = false;
        root.GetComponent<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
        root.AddComponent<VRHand>().Configure(left, Grip(left), bones, r, glove);
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Main {side}.prefab");
        Object.DestroyImmediate(root);
        Debug.Log($"[VR] main {side} : {mesh.vertexCount} sommets, {copy.Length} os, materiaux {kept.Count}");
        return prefab;
    }

    private static InputActionReference Grip(bool left)
    {
        string map = left ? "XRI Left Interaction" : "XRI Right Interaction";
        InputActionReference found = AssetDatabase.LoadAllAssetsAtPath(Actions).OfType<InputActionReference>()
            .FirstOrDefault(a => a.action != null && a.action.name == "Select Value" && a.action.actionMap.name == map);
        if (found == null) throw new System.InvalidOperationException("[VR] action introuvable : " + map + "/Select Value");
        return found;
    }

    /// <summary>Deux clips (ouverte, fermee) melanges par un Blend Tree 1D "Grip".</summary>
    private static AnimatorController Fingers(Transform root, Transform[] bones, bool left, Vector3 palm)
    {
        string side = left ? "gauche" : "droite";
        AnimationClip open = Clip(root, bones, palm, "Main " + side + " ouverte", new Vector3(12f, 14f, 8f), new Vector3(2f, 6f, 6f));
        AnimationClip closed = Clip(root, bones, palm, "Main " + side + " fermee", new Vector3(72f, 88f, 52f), new Vector3(16f, 28f, 42f));
        string path = $"{Dir}/Main {side}.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController c = AnimatorController.CreateAnimatorControllerAtPath(path);
        c.AddParameter("Grip", AnimatorControllerParameterType.Float);
        c.CreateBlendTreeInController("Doigts", out BlendTree tree);
        tree.blendType = BlendTreeType.Simple1D; tree.blendParameter = "Grip"; tree.useAutomaticThresholds = false;
        tree.AddChild(open, 0f); tree.AddChild(closed, 1f);
        EditorUtility.SetDirty(c);
        return c;
    }

    private static AnimationClip Clip(Transform root, Transform[] bones, Vector3 palm, string name, Vector3 finger, Vector3 thumb)
    {
        Quaternion[] rest = bones.Select(b => b.localRotation).ToArray();
        foreach (string f in new[] { "Index", "Middle", "Ring", "Pinky", "Thumb" })
        {
            Transform[] chain = Enumerable.Range(1, 4).Select(i => bones.First(b => b.name.EndsWith("Hand" + f + i))).ToArray();
            Vector3 along = (chain[2].position - chain[0].position).normalized;
            bool isThumb = f == "Thumb";
            // le pouce se rabat en travers de la paume, les doigts se replient vers elle
            Vector3 toward = isThumb ? (palm * .75f + Vector3.down * .65f + Vector3.forward * .1f).normalized : palm;
            Vector3 axis = Vector3.Cross(along, toward).normalized, angles = isThumb ? thumb : finger;
            for (int i = 0; i < 3; i++) chain[i].rotation = Quaternion.AngleAxis(angles[i], axis) * chain[i].rotation;
        }
        AnimationClip clip = new AnimationClip { name = name, frameRate = 30f };
        foreach (Transform b in bones)
        {
            if (b == bones[0]) continue;
            string at = AnimationUtility.CalculateTransformPath(b, root); Quaternion q = b.localRotation;
            void Set(string p, float v) => clip.SetCurve(at, typeof(Transform), p, AnimationCurve.Constant(0f, 1f, v));
            Set("localRotation.x", q.x); Set("localRotation.y", q.y); Set("localRotation.z", q.z); Set("localRotation.w", q.w);
        }
        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = rest[i];
        AnimationClipSettings s = AnimationUtility.GetAnimationClipSettings(clip); s.loopTime = true; AnimationUtility.SetAnimationClipSettings(clip, s);
        string path = $"{Dir}/{name}.anim";
        AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private static Material GloveMaterial()
    {
        string path = Dir + "/Gant nitrile.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", new Color(.16f, .38f, .78f)); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", .42f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------ corps
    private static Mesh BuildBody(Animator human, SkinnedMeshRenderer skin)
    {
        List<Transform> Under(HumanBodyBones b) => human.GetBoneTransform(b).GetComponentsInChildren<Transform>().ToList();
        bool[] l = Beyond(human, skin, true, -.005f), r = Beyond(human, skin, false, -.005f);   // passe 3 cm sous le gant : pas de fente au poignet
        Transform neck = human.GetBoneTransform(HumanBodyBones.Neck);
        float[] h = Weight(skin, neck != null ? Under(HumanBodyBones.Neck) : Under(HumanBodyBones.Head));
        Mesh mesh = Cut(skin.sharedMesh, BodyMesh + " corps VR", (a, b, c) => !Most(l, a, b, c) && !Most(r, a, b, c) && h[a] + h[b] + h[c] < 1.2f, false, out _);
        mesh.bindposes = skin.sharedMesh.bindposes;
        mesh = SaveMesh(mesh);
        Debug.Log($"[VR] corps : {mesh.vertexCount} sommets");
        return mesh;
    }

    // ------------------------------------------------------------------ maillages
    private static bool Most(bool[] side, int a, int b, int c) => (side[a] ? 1 : 0) + (side[b] ? 1 : 0) + (side[c] ? 1 : 0) >= 2;

    /// <summary>Sommets situes apres le poignet (bras en T) : coupe droite.</summary>
    private static bool[] Beyond(Animator human, SkinnedMeshRenderer skin, bool left, float from)
    {
        Transform wrist = human.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Transform middle = human.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
        Vector3 along = (middle.position - wrist.position).normalized;
        Matrix4x4 toWorld = wrist.localToWorldMatrix * skin.sharedMesh.bindposes[System.Array.IndexOf(skin.bones, wrist)];
        return skin.sharedMesh.vertices.Select(v => Vector3.Dot(toWorld.MultiplyPoint3x4(v) - wrist.position, along) > from).ToArray();
    }

    private static float[] Weight(SkinnedMeshRenderer skin, List<Transform> group)
    {
        bool[] inside = skin.bones.Select(b => group.Contains(b)).ToArray();
        return skin.sharedMesh.boneWeights.Select(w => (inside[w.boneIndex0] ? w.weight0 : 0f) + (inside[w.boneIndex1] ? w.weight1 : 0f) + (inside[w.boneIndex2] ? w.weight2 : 0f) + (inside[w.boneIndex3] ? w.weight3 : 0f)).ToArray();
    }

    private static BoneWeight Remap(BoneWeight w, int[] map)
    {
        w.boneIndex0 = map[w.boneIndex0]; w.boneIndex1 = map[w.boneIndex1]; w.boneIndex2 = map[w.boneIndex2]; w.boneIndex3 = map[w.boneIndex3];
        return w;
    }

    private static Mesh Cut(Mesh m, string name, System.Func<int, int, int, bool> keep, bool dropEmpty, out List<int> submeshes)
    {
        var index = new Dictionary<int, int>(); var from = new List<int>(); var parts = new List<List<int>>(); submeshes = new List<int>();
        for (int s = 0; s < m.subMeshCount; s++)
        {
            int[] t = m.GetTriangles(s); var part = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                if (!keep(t[i], t[i + 1], t[i + 2])) continue;
                for (int k = 0; k < 3; k++)
                {
                    if (!index.TryGetValue(t[i + k], out int n)) { n = from.Count; index[t[i + k]] = n; from.Add(t[i + k]); }
                    part.Add(n);
                }
            }
            if (part.Count == 0 && dropEmpty) continue;
            parts.Add(part); submeshes.Add(s);
        }
        Vector3[] v = m.vertices, n0 = m.normals; Vector4[] tan = m.tangents; Vector2[] uv = m.uv; BoneWeight[] w = m.boneWeights;
        Mesh cut = new Mesh { name = name };
        cut.vertices = from.Select(i => v[i]).ToArray(); cut.normals = from.Select(i => n0[i]).ToArray();
        if (tan.Length == v.Length) cut.tangents = from.Select(i => tan[i]).ToArray();
        if (uv.Length == v.Length) cut.uv = from.Select(i => uv[i]).ToArray();
        cut.boneWeights = from.Select(i => w[i]).ToArray();
        cut.subMeshCount = parts.Count;
        for (int s = 0; s < parts.Count; s++) cut.SetTriangles(parts[s], s);
        cut.RecalculateBounds();
        return cut;
    }

    private static Mesh SaveMesh(Mesh m)
    {
        string path = $"{Dir}/{m.name}.asset";
        Mesh old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (old == null) { AssetDatabase.CreateAsset(m, path); return m; }
        EditorUtility.CopySerialized(m, old); EditorUtility.SetDirty(old);   // garde l'identifiant : les references restent valides
        return old;
    }
}
