using System.Linq;
using System.Reflection;
using ChemLab.Manip;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Les 8 experiences jouees par la main de demo (vrais gestes), sans enregistrer d'images : temps simule a 30 i/s,
/// donc plus rapide que le temps reel. -gestureStations 1,2 pour en choisir. Code 0 = toutes terminees.
/// </summary>
public static class ChemLabGestureTest
{
    private static bool started;
    private static string[] stations;

    public static void Run()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int at = System.Array.IndexOf(args, "-gestureStations");
        stations = (at >= 0 ? args[at + 1] : "1,2,3,4,5,6,7,8").Split(',');
        started = false;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying || Time.time < 2f) return;
        if (!started) { started = true; Time.captureDeltaTime = 1f / 30f; foreach (string s in stations) DemoPlayer.Run(s); return; }
        if ((bool)typeof(DemoPlayer).GetField("busy", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(DemoPlayer.Instance)) return;
        EditorApplication.update -= Tick;
        Time.captureDeltaTime = 0f;
        int failed = 0;
        foreach (ManipStation st in ManipStation.All.Where(m => stations.Any(m.Title.StartsWith)).OrderBy(m => m.Title)) { if (!st.Completed) failed++; Debug.Log($"[Gestes] {st.Title} : {(st.Completed ? "TERMINEE" : "BLOQUEE")}"); }
        EditorApplication.ExitPlaymode();
        if (Application.isBatchMode) EditorApplication.delayCall += () => EditorApplication.Exit(failed == 0 ? 0 : 1);
    }
}
