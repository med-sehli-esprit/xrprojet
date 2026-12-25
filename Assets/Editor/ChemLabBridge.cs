using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Passerelle de pilotage de l'editeur par fichiers (outil de dev) :
/// ecrire des lignes dans Temp/bridge/cmd.txt -> executees ; journal dans Temp/bridge/log.txt.
/// Commandes : refresh | menu Chemin/Du/Menu | play | stop | auto Prefixe [n] | demo Prefixe|all | clearlog
/// </summary>
[InitializeOnLoad]
internal static class ChemLabBridge
{
    private static readonly string Dir = Path.Combine(Directory.GetCurrentDirectory(), "Temp/bridge");
    private static readonly string Cmd = Path.Combine(Dir, "cmd.txt");
    private static readonly string Log = Path.Combine(Dir, "log.txt");
    private static double next;
    private static readonly object Gate = new object();

    static ChemLabBridge()
    {
        Directory.CreateDirectory(Dir);
        Application.logMessageReceivedThreaded -= OnLog;
        Application.logMessageReceivedThreaded += OnLog;
        EditorApplication.update -= Poll;
        EditorApplication.update += Poll;
        Write("[bridge] pret " + DateTime.Now.ToString("HH:mm:ss") + (EditorApplication.isPlaying ? " (play)" : ""));
    }

    private static void OnLog(string msg, string stack, LogType type)
    {
        if (msg.Contains("shadow atlas")) return;
        string head = type == LogType.Log ? "" : "[" + type + "] ";
        string extra = (type == LogType.Error || type == LogType.Exception) && !string.IsNullOrEmpty(stack) ? "\n    " + stack.Split('\n')[0] : "";
        Write(head + msg + extra);
    }

    private static void Write(string line)
    {
        lock (Gate) { try { File.AppendAllText(Log, DateTime.Now.ToString("HH:mm:ss ") + line + "\n"); } catch { } }
    }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < next) return;
        next = EditorApplication.timeSinceStartup + .4;
        if (!File.Exists(Cmd)) return;
        string[] lines;
        try { lines = File.ReadAllLines(Cmd); File.Delete(Cmd); } catch { return; }
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            Write("> " + line);
            try { Run(line); } catch (Exception e) { Write("[bridge erreur] " + e.Message); }
        }
    }

    private static void Run(string line)
    {
        int sp = line.IndexOf(' ');
        string verb = sp < 0 ? line : line.Substring(0, sp);
        string arg = sp < 0 ? "" : line.Substring(sp + 1).Trim();
        switch (verb)
        {
            case "refresh": AssetDatabase.Refresh(); if (!EditorApplication.isCompiling) Write("[bridge] refresh fait"); break;
            case "menu": Write(EditorApplication.ExecuteMenuItem(arg) ? "[bridge] menu ok" : "[bridge] menu introuvable : " + arg); break;
            case "play": EditorApplication.isPlaying = true; break;
            case "stop": EditorApplication.isPlaying = false; break;
            case "clearlog": lock (Gate) File.WriteAllText(Log, ""); break;
            case "auto":
            {
                string[] p = arg.Split(' ');
                int n = p.Length > 1 && int.TryParse(p[p.Length - 1], out int k) ? k : 1;
                string prefix = n > 1 || (p.Length > 1 && int.TryParse(p[p.Length - 1], out _)) ? string.Join(" ", p, 0, p.Length - 1) : arg;
                AutoSteps(prefix, n);
                break;
            }
            case "shot": ScreenCapture.CaptureScreenshot(System.IO.Path.GetFullPath("Temp/bridge/shot.png")); Write("[bridge] shot"); break;
            case "demo": if (EditorApplication.isPlaying) { ChemLab.Manip.DemoPlayer.Run(arg == "" ? "all" : arg); Write("[bridge] demo lancee : " + arg); } else Write("[bridge] demo : pas en Play"); break;
            default: Write("[bridge] commande inconnue : " + verb); break;
        }
    }

    // etapes auto espacees (les gestes ont besoin de quelques images pour se faire)
    private static void AutoSteps(string prefix, int count)
    {
        var station = FindStation(prefix);
        if (station == null) { Write("[bridge] poste introuvable : " + prefix); return; }
        int left = count; double at = 0;
        EditorApplication.CallbackFunction tick = null;
        tick = () =>
        {
            if (!EditorApplication.isPlaying || station == null) { EditorApplication.update -= tick; return; }
            if (EditorApplication.timeSinceStartup < at) return;
            if (left-- <= 0 || station.Completed) { Write($"[bridge] {station.Title} : {(station.Completed ? "termine" : "etape " + (station.CurrentStep + 1))}"); EditorApplication.update -= tick; return; }
            station.AutoStep();
            at = EditorApplication.timeSinceStartup + 2.2;
        };
        EditorApplication.update += tick;
    }

    private static ChemLab.Manip.ManipStation FindStation(string prefix)
    {
        foreach (var s in UnityEngine.Object.FindObjectsByType<ChemLab.Manip.ManipStation>(FindObjectsInactive.Exclude))
            if (s.Title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return s;
        return null;
    }
}
