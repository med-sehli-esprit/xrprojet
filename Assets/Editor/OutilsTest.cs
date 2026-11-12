using UnityEditor;
using UnityEngine;

// Outil TEMPORAIRE de test (supprimé à la fin) : téléporte la scientifique et fait des captures.
public static class OutilsTest
{
    static void Aller(Vector3 p, float yaw, float pitch)
    {
        var m = Object.FindAnyObjectByType<PlayerMotor>();
        var c = Object.FindAnyObjectByType<ThirdPersonCamera>();
        m.Teleport(p, Quaternion.Euler(0, yaw, 0));
        c.Regarder(yaw, pitch);
    }

    [MenuItem("Outils/Test/Lune")] static void Lune() => Aller(new Vector3(-12.5f, 0.05f, -3.8f), -90, 8);
    [MenuItem("Outils/Test/Jupiter")] static void Jupiter() => Aller(new Vector3(-12.5f, 0.05f, 8.2f), -90, 8);
    [MenuItem("Outils/Test/Terre")] static void Terre() => Aller(new Vector3(-12.5f, 0.05f, -9.8f), -90, 8);
    [MenuItem("Outils/Test/Mars")] static void Mars() => Aller(new Vector3(-12.5f, 0.05f, 2.2f), -90, 8);
    [MenuItem("Outils/Test/Orbite")] static void Orbite() => Aller(new Vector3(-7f, 0.05f, 3.3f), 0, 12);
    [MenuItem("Outils/Test/TrouNoir")] static void TrouNoir() => Aller(new Vector3(7f, 0.05f, 2.8f), 0, 12);
    [MenuItem("Outils/Test/Poste")] static void Poste() => Aller(new Vector3(12f, 0.05f, 8.8f), 0, 10);
    [MenuItem("Outils/Test/Sas")] static void Sas() => Aller(new Vector3(16.3f, 0.05f, -4.2f), 90, 8);
    [MenuItem("Outils/Test/Vue generale")] static void Vue() => Aller(new Vector3(0f, 0.05f, -10f), 0, 12);
    [MenuItem("Outils/Test/Yaw +30")] static void YawP() { var c = Object.FindAnyObjectByType<ThirdPersonCamera>(); c.Regarder(c.Yaw + 30, 10); }
    [MenuItem("Outils/Test/Yaw -30")] static void YawM() { var c = Object.FindAnyObjectByType<ThirdPersonCamera>(); c.Regarder(c.Yaw - 30, 10); }

    [MenuItem("Outils/Test/Amarrer (test sas)")]
    static void Amarrer() => GestionLabo.Instance.SignalerAmarrage();

    [MenuItem("Outils/Test/Capture")]
    static void Capture()
    {
        System.IO.Directory.CreateDirectory("Captures");
        ScreenCapture.CaptureScreenshot("Captures/jeu.png");
    }

    [MenuItem("Outils/Test/Utiliser (E)")]
    static void Utiliser()
    {
        var ji = Object.FindAnyObjectByType<JoueurInteraction>();
        Interactable best = null; float d = 99f;
        foreach (var it in Object.FindObjectsByType<Interactable>(FindObjectsSortMode.None))
        {
            float dd = Vector3.Distance(it.transform.position, ji.transform.position);
            if (dd < d && it.Disponible) { d = dd; best = it; }
        }
        if (best != null) { best.Interagir(ji); Debug.Log("TEST utilise " + best.name); }
    }

    static void Lancer(float p)
    {
        var l = Object.FindAnyObjectByType<LanceurObjet>();
        var f = typeof(LanceurObjet).GetField("tenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        var tenu = (ILancable)f.GetValue(l);
        if (tenu == null) { Debug.Log("TEST rien en main"); return; }
        var v = tenu.VitesseLancer(p, Camera.main.transform);
        Debug.Log("TEST lancer " + v + " | " + tenu.InfoLancer(v));
        tenu.Lancer(v);
        typeof(LanceurObjet).GetMethod("Relacher", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(l, null);
    }
    [MenuItem("Outils/Test/Lancer 30%")] static void L30() => Lancer(0.3f);
    [MenuItem("Outils/Test/Lancer 55%")] static void L55() => Lancer(0.55f);
    [MenuItem("Outils/Test/Lancer 80%")] static void L80() => Lancer(0.8f);
    [MenuItem("Outils/Test/Pitch haut")] static void PH() { var c = Object.FindAnyObjectByType<ThirdPersonCamera>(); c.Regarder(c.Yaw, -5); }

    [MenuItem("Outils/Test/Remplir sas")]
    static void Remplir() { var sas = Object.FindAnyObjectByType<Sas>(); for (int i = 0; i < 30; i++) sas.AjouterAir(5f); }

    [MenuItem("Outils/Test/Sonde proche")]
    static void SondeProche()
    {
        var t = Object.FindAnyObjectByType<TableTrouNoir>();
        typeof(TableTrouNoir).GetField("x", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(t, 1.15f);
    }

    // --- Pont ---
    static void PlacerPont(int i, MateriauPoutre m)
    {
        var p = Object.FindAnyObjectByType<ExperiencePont>();
        typeof(ExperiencePont).GetMethod("Placer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(p, new object[] { i, m });
        Debug.Log("TEST pont place " + i + " " + m);
    }
    [MenuItem("Outils/Test/Pont tablier bois")] static void PontBois() { PlacerPont(0, MateriauPoutre.Bois); PlacerPont(1, MateriauPoutre.Bois); }
    [MenuItem("Outils/Test/Pont treillis bois")] static void PontTreillis() { for (int i = 2; i < 5; i++) PlacerPont(i, MateriauPoutre.Bois); }
    [MenuItem("Outils/Test/Pont vue")] static void PontVue() => Aller(new Vector3(-11.5f, 0.05f, 5.2f), 75, 22);
    [MenuItem("Outils/Test/Pont masse 10")]
    static void PontMasse()
    {
        foreach (var s in Object.FindObjectsByType<SupportPont>(FindObjectsSortMode.None))
            if (s.Invite.Contains("10 kg")) { s.Interagir(Object.FindAnyObjectByType<JoueurInteraction>()); Debug.Log("TEST masse 10"); return; }
    }

    [MenuItem("Outils/Test/Pont diag")]
    static void PontDiag()
    {
        var p = Object.FindAnyObjectByType<ExperiencePont>();
        var sb = new System.Text.StringBuilder("TEST DIAG pont pos=" + p.transform.position + " rot=" + p.transform.eulerAngles + "\n");
        foreach (Transform t in p.transform)
        {
            var c = t.GetComponent<Collider>();
            sb.Append("  " + t.name + " pos=" + t.position + " rot=" + t.eulerAngles + " sc=" + t.localScale + " col=" + (c ? c.bounds.ToString() + " en=" + c.enabled + " trig=" + c.isTrigger : "none") + "\n");
        }
        foreach (var m in ExperiencePont.Masses)
            if (m) { var c = m.GetComponentInChildren<Collider>(); sb.Append("  MASSE " + m.name + " pos=" + m.position + " v=" + m.linearVelocity + " col=" + (c ? c.GetType().Name + c.bounds : "none") + " layer=" + m.gameObject.layer + "\n"); }
        Debug.Log(sb.ToString());
    }

    // --- Circuit ---
    [MenuItem("Outils/Test/Circuit vue")] static void CircuitVue() => Aller(new Vector3(10f, 0.05f, -6.6f), 180, 35);
    static void PoserC(CircuitElectrique c, int i, Composant t)
    {
        typeof(CircuitElectrique).GetMethod("Placer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, new object[] { i, t });
    }
    static void FermerTout(CircuitElectrique c)
    {
        var f = (bool[])typeof(CircuitElectrique).GetField("ferme", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(c);
        for (int i = 0; i < f.Length; i++) f[i] = true;
        var lev = typeof(CircuitElectrique).GetMethod("Levier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
        for (int i = 0; i < f.Length; i++) { try { lev.Invoke(c, new object[] { i }); } catch { } }
        typeof(CircuitElectrique).GetMethod("Calculer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, null);
        Debug.Log("TEST circuit " + typeof(CircuitElectrique).GetField("dernierEtat", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(c));
    }
    [MenuItem("Outils/Test/Circuit serie")]
    static void CircuitSerie()
    {
        var c = Object.FindAnyObjectByType<CircuitElectrique>(); c.Demonter();
        PoserC(c, 4, Composant.Pile); PoserC(c, 0, Composant.Lampe); PoserC(c, 1, Composant.Lampe);
        PoserC(c, 6, Composant.Fil); PoserC(c, 3, Composant.Fil); PoserC(c, 2, Composant.Interrupteur);
        FermerTout(c);
    }
    [MenuItem("Outils/Test/Circuit parallele")]
    static void CircuitParallele()
    {
        var c = Object.FindAnyObjectByType<CircuitElectrique>(); c.Demonter();
        PoserC(c, 4, Composant.Pile); PoserC(c, 0, Composant.Fil); PoserC(c, 1, Composant.Fil);
        PoserC(c, 5, Composant.Lampe); PoserC(c, 6, Composant.Lampe); PoserC(c, 2, Composant.Interrupteur); PoserC(c, 3, Composant.Fil);
        FermerTout(c);
    }
    [MenuItem("Outils/Test/Circuit ouvrir")]
    static void CircuitOuvrir()
    {
        var c = Object.FindAnyObjectByType<CircuitElectrique>();
        var f = (bool[])typeof(CircuitElectrique).GetField("ferme", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(c);
        f[2] = false;
        typeof(CircuitElectrique).GetMethod("Levier", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, new object[] { 2 });
        typeof(CircuitElectrique).GetMethod("Calculer", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(c, null);
    }
}
