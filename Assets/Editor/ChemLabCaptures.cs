using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Outil de verification : en mode Play, enregistre des vues fixes de l'annexe chimie dans Temp/ChemCaptures.</summary>
internal static class ChemLabCaptures
{
    private static readonly (string name, Vector3 pos, Vector3 target)[] Views =
    {
        ("01_entree", new Vector3(2.4f, 1.7f, -4.3f), new Vector3(0f, 1f, 8f)),
        ("02_fond_gauche", new Vector3(-10f, 4.6f, 14.2f), new Vector3(2f, .6f, 2f)),
        ("03_fond_droit", new Vector3(10f, 4.6f, 14.2f), new Vector3(-2f, .6f, 2f)),
        ("04_titrage", new Vector3(2.2f, 1.75f, -2.4f), new Vector3(2.2f, 1.05f, .8f)),
        ("05_preparation", new Vector3(-3.2f, 1.75f, -2.6f), new Vector3(-3.2f, 1f, .6f)),
        ("06_mur_est", new Vector3(5.8f, 1.8f, 0f), new Vector3(9.8f, 1.3f, 0f)),
        ("07_mur_ouest", new Vector3(-5.8f, 1.8f, 0f), new Vector3(-9.8f, 1.3f, 0f)),
        ("08_ilots", new Vector3(0f, 1.8f, 2.6f), new Vector3(0f, 1.2f, 9f)),
        ("09_reserve", new Vector3(5.6f, 1.75f, 10.8f), new Vector3(5.6f, 1.5f, 14.6f)),
        ("10_stockage", new Vector3(-3.5f, 1.8f, .4f), new Vector3(-3.5f, 1.1f, -3.6f)),
        ("00_vue_dessus", new Vector3(0f, 6.15f, -4.7f), new Vector3(0f, 0f, 5.5f)),
        ("11_fiche", new Vector3(-6.4f, 1.8f, 9.2f), new Vector3(-10.8f, 2.3f, 9.2f)),
    };

    [MenuItem("Tools/Chemistry Lab/Captures (Play)")]
    public static void Capture()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Captures : lancer le mode Play d'abord."); return; }
        GameObject root = GameObject.Find("ChemLab_Generated");
        Vector3 origin = root != null ? root.transform.position : new Vector3(0f, 0f, 19f);
        string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/ChemCaptures"));
        Directory.CreateDirectory(dir);

        var go = new GameObject("Camera captures");
        var cam = go.AddComponent<Camera>();
        Camera main = Camera.main;
        if (main != null) cam.CopyFrom(main);
        cam.fieldOfView = 62f; cam.nearClipPlane = .05f; cam.enabled = false;
        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        cam.targetTexture = rt;
        foreach (var v in Views)
        {
            go.transform.position = origin + v.pos;
            go.transform.LookAt(origin + v.target);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(dir, v.name + ".png"), tex.EncodeToPNG());
        }
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.Destroy(rt); Object.Destroy(tex); Object.Destroy(go);
        Debug.Log("Captures chimie enregistrees dans " + dir);
    }
}
