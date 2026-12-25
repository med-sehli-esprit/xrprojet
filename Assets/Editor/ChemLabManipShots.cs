using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>Photos de controle des postes a gestes (editeur, sans Play) dans Temp/manip_shots.</summary>
internal static class ChemLabManipShots
{
    [MenuItem("Tools/Chemistry Lab/Experiences a gestes - Photos")]
    private static void Shots()
    {
        string dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp/manip_shots");
        Directory.CreateDirectory(dir);
        GameObject g = GameObject.Find("ChemLab_Generated/Laboratoire - 8 experiences");
        if (g == null) { Debug.LogError("groupe introuvable"); return; }
        var cam = new GameObject("cam shots").AddComponent<Camera>();
        cam.fieldOfView = 55f; cam.nearClipPlane = .02f;
        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        int n = 0;
        foreach (Transform t in g.transform)
        {
            if (!t.name.StartsWith("Poste ")) continue;
            Vector3 p = t.position;
            Shot(cam, rt, p + new Vector3(0f, 1.75f, -1.5f), p + new Vector3(0f, .95f, 0f), Path.Combine(dir, t.name.Substring(6, 1) + "_wide.png"));
            Shot(cam, rt, p + new Vector3(0f, 1.4f, -.75f), p + new Vector3(0f, 1.0f, 0f), Path.Combine(dir, t.name.Substring(6, 1) + "_close.png"));
            n++;
        }
        Transform r = g.transform.parent;
        Shot(cam, rt, r.TransformPoint(new Vector3(0f, 5.5f, -3.5f)), r.TransformPoint(new Vector3(0f, .5f, 7f)), Path.Combine(dir, "overview.png"));
        Shot(cam, rt, r.TransformPoint(new Vector3(-1.5f, 1.7f, 2.6f)), r.TransformPoint(new Vector3(-1.5f, .95f, 4.4f)), Path.Combine(dir, "reserve_g.png"));
        Shot(cam, rt, r.TransformPoint(new Vector3(1.8f, 1.7f, 2.6f)), r.TransformPoint(new Vector3(1.8f, .95f, 4.4f)), Path.Combine(dir, "reserve_d.png"));
        Shot(cam, rt, r.TransformPoint(new Vector3(2.4f, 1.7f, -4.6f)), r.TransformPoint(new Vector3(2.4f, 1.2f, -3f)), Path.Combine(dir, "entree.png"));
        Shot(cam, rt, r.TransformPoint(new Vector3(4.6f, 1.6f, -4.5f)), r.TransformPoint(new Vector3(6.2f, 1.4f, -3f)), Path.Combine(dir, "accueil.png"));
        Shot(cam, rt, r.TransformPoint(new Vector3(.4f, 1.6f, -4.5f)), r.TransformPoint(new Vector3(-1.4f, 1f, -3.4f)), Path.Combine(dir, "epi.png"));
        cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(cam.gameObject);
        Debug.Log("[Manip] photos : " + n + " postes -> " + dir);
    }

    private static void Shot(Camera cam, RenderTexture rt, Vector3 from, Vector3 at, string file)
    {
        cam.transform.position = from; cam.transform.LookAt(at);
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(file, tex.EncodeToJPG(85));
        Object.DestroyImmediate(tex);
    }
}
