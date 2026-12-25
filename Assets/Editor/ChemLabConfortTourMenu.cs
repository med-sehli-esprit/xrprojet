using ChemLab.Confort;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Lance la visite guidee du confort en mode Play (batchmode : ferme l'editeur a la fin, code 0 = terminee).</summary>
public static class ChemLabConfortTourMenu
{
    private static bool launched; private static double start; private static int errors;

    [MenuItem("Tools/Chemistry Lab/Visite guidee du confort (Play)")]
    public static void Run()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Station/Scenes/Station.unity", OpenSceneMode.Single);
        launched = false; errors = 0;
        Application.logMessageReceived -= OnLog; Application.logMessageReceived += OnLog;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    private static void OnLog(string m, string stack, LogType t) { if (t == LogType.Exception && stack.Contains("Confort")) errors++; }

    private static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        if (!launched)
        {
            launched = true; start = EditorApplication.timeSinceStartup;
            if (!Application.isBatchMode) { EditorApplication.ExecuteMenuItem("Window/General/Game"); if (EditorWindow.focusedWindow != null) EditorWindow.focusedWindow.maximized = true; }
            ConfortTour.Run(); return;
        }
        bool late = EditorApplication.timeSinceStartup - start > 200;
        if (!ConfortTour.Finished && !late && errors == 0) return;
        EditorApplication.update -= Tick; Application.logMessageReceived -= OnLog;
        if (!Application.isBatchMode) return;   // dans l'editeur : le jeu continue, on peut essayer soi-meme
        bool ok = ConfortTour.Finished && errors == 0;
        Debug.Log("[Visite] verification : " + (ok ? "OK" : "ECHEC") + $" ({errors} exceptions)");
        EditorApplication.ExitPlaymode(); EditorApplication.delayCall += () => EditorApplication.Exit(ok ? 0 : 1);
    }
}
