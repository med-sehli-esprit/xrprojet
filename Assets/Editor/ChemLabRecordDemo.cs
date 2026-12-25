using System.IO;
using System.Reflection;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Enregistre une video de demonstration sans casque : le joueur de demo (main XR, vrais gestes) fait
/// les postes choisis et chaque image de la camera du casque est ecrite dans Temp/DemoFrames (30 i/s, temps fixe).
/// Lancable en batchmode : -executeMethod ChemLabRecordDemo.Run [-demoStations 2,3,1]
/// Montage ensuite avec ffmpeg (voir Presentation_S13.md).
/// </summary>
public static class ChemLabRecordDemo
{
    private const string ScenePath = "Assets/Station/Scenes/Station.unity";
    private const int W = 1280, H = 720, Fps = 30, MaxFrames = Fps * 60 * 25;
    private static string[] stations = { "2", "3", "1" };
    private static int frame, warmup;
    private static bool started;
    private static Camera rec;
    private static RenderTexture rt;
    private static Texture2D tex;
    private static string dir, lastStatus;
    private static string Markers => dir + "_markers.txt";

    [MenuItem("Tools/Chemistry Lab/Enregistrer la video de demo (Play)")]
    public static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        string outDir = "Recordings/DemoFrames";
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-demoStations") stations = args[i + 1].Split(',');
            if (args[i] == "-demoOut") outDir = args[i + 1];   // autre dossier, pour garder un enregistrement precedent
        }
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        dir = Path.GetFullPath(outDir);   // hors de Temp : Unity efface Temp a la fermeture
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Markers, "");
        frame = 0; warmup = 0; started = false; rec = null;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (warmup++ < 60) return;   // laisse le rig, la teleportation et le guide s'installer
        if (!started)
        {
            started = true;
            Time.captureFramerate = Fps;   // temps de jeu fixe : 1 image enregistree = 1/30 s, quelle que soit la vitesse de rendu
            foreach (string s in stations) DemoPlayer.Run(s.Trim());
            return;
        }
        Capture();
        bool busy = DemoPlayer.Instance != null && (bool)typeof(DemoPlayer).GetField("busy", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(DemoPlayer.Instance);
        if ((!busy && frame > Fps * 5) || frame >= MaxFrames) Finish();
    }

    private static void Capture()
    {
        var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
        Camera head = origin != null ? origin.Camera : Camera.main;
        if (head == null) return;
        if (rec == null)
        {
            var go = new GameObject("Camera d'enregistrement");
            rec = go.AddComponent<Camera>();
            rec.CopyFrom(head);
            rec.stereoTargetEye = StereoTargetEyeMask.None;
            rec.fieldOfView = 70f; rec.nearClipPlane = .03f; rec.enabled = false;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            rec.targetTexture = rt;
        }
        rec.transform.SetPositionAndRotation(head.transform.position, head.transform.rotation);
        rec.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply(false);
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(dir, $"f{frame:00000}.jpg"), tex.EncodeToJPG(88));
        if (DemoPlayer.Status != lastStatus) { lastStatus = DemoPlayer.Status; File.AppendAllText(Markers, $"{frame}\t{frame / (float)Fps:0.0}\t{lastStatus}\n"); }
        if (frame % 300 == 0) Debug.Log($"[RecordDemo] {frame / Fps} s enregistrees - {DemoPlayer.Status}");
        frame++;
    }

    private static void Finish()
    {
        EditorApplication.update -= Tick;
        Time.captureFramerate = 0;
        Debug.Log($"[RecordDemo] termine : {frame} images ({frame / (float)Fps:0} s) dans {dir}. Dernier etat : {DemoPlayer.Status}");
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(0);
    }
}
