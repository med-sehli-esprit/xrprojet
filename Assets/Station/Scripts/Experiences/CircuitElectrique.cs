using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public enum Composant { Aucun = 0, Fil = 1, Lampe = 2, Pile = 3, Interrupteur = 4 }

// Expérience 5 : circuit électrique.
// La scientifique prend des composants (pile, lampes, interrupteur, fils) et les pose entre les bornes
// d'une plaque de montage. Le circuit est calculé avec la loi d'Ohm et les lois de Kirchhoff
// (méthode des nœuds) : les lampes brillent selon la puissance reçue, série et parallèle se comparent.
public class CircuitElectrique : Interactable
{
    // 6 bornes de la plaque (repère local) : rangée du fond 0-1-2, rangée de devant 3-4-5
    private static readonly Vector3[] Bornes =
    {
        new Vector3(-0.8f, 0f, 0.4f), new Vector3(0f, 0f, 0.4f), new Vector3(0.8f, 0f, 0.4f),
        new Vector3(-0.8f, 0f, -0.4f), new Vector3(0f, 0f, -0.4f), new Vector3(0.8f, 0f, -0.4f)
    };

    private struct Emplacement { public int a, b; public string nom; }
    private static readonly Emplacement[] Emplacements =
    {
        new Emplacement { a = 0, b = 1, nom = "fond gauche" },
        new Emplacement { a = 1, b = 2, nom = "fond droite" },
        new Emplacement { a = 3, b = 4, nom = "devant gauche" },
        new Emplacement { a = 4, b = 5, nom = "devant droite" },
        new Emplacement { a = 3, b = 0, nom = "côté gauche" },
        new Emplacement { a = 4, b = 1, nom = "milieu" },
        new Emplacement { a = 5, b = 2, nom = "côté droit" },
    };
    private const int N = 6, S = 7;
    private const float HauteurPose = 0.05f;   // dessus de la plaque

    [Header("Composants")]
    [SerializeField] private GameObject prefabFil;
    [SerializeField] private GameObject prefabLampe;
    [SerializeField] private GameObject prefabPile;
    [SerializeField] private GameObject prefabInterrupteur;
    [SerializeField] private Material materiauFantome;

    [Header("Valeurs physiques")]
    [SerializeField] private float tensionPile = 6f;        // V
    [SerializeField] private float resistanceInterne = 0.5f; // Ω
    [SerializeField] private float resistanceLampe = 12f;   // Ω
    [SerializeField] private float resistanceFil = 0.02f;   // Ω
    [SerializeField] private float courantCourtCircuit = 4f; // A : au-delà, la pile chauffe

    [Header("Affichage et sons")]
    [SerializeField] private UIDocument panneau;
    [SerializeField] private AudioSource sonPose;
    [SerializeField] private AudioSource sonClic;
    [SerializeField] private AudioSource sonGrille;

    private readonly Composant[] types = new Composant[S];
    private readonly GameObject[] objets = new GameObject[S];
    private readonly bool[] ferme = new bool[S];       // interrupteurs
    private readonly bool[] grillee = new bool[S];     // lampes grillées (trop de tension)
    private readonly float[] courant = new float[S];   // A, dans chaque composant
    private readonly float[] eclat = new float[S];     // 0..1 (puissance / puissance nominale)
    private readonly float[] angleOuvert = new float[S];

    private GameObject fantome, enMain;
    private Composant typeEnMain;
    private Camera cam;
    private int cible = -1;
    private bool courtCircuit, vuSerie, vuParallele;
    private float courantPile, tensionBornes;
    private string dernierEtat = "";
    private readonly List<string> carnet = new List<string>();
    private Label lTitre, lValeur, lMesure;

    public bool TientComposant => enMain != null;

    // ---------- Interaction ----------
    public override string Invite
    {
        get
        {
            if (cible < 0) return "";
            if (TientComposant) return $"E : poser {NomComposant(typeEnMain)} ({Emplacements[cible].nom})";
            if (types[cible] == Composant.Interrupteur) return ferme[cible] ? "E : ouvrir l'interrupteur" : "E : fermer l'interrupteur";
            return $"E : retirer {NomComposant(types[cible])}";
        }
    }

    public override bool Disponible => cible >= 0;

    void Start()
    {
        cam = Camera.main;
        VisualElement root = panneau.rootVisualElement;
        lTitre = root.Q<Label>("titre");
        lValeur = root.Q<Label>("valeur");
        lMesure = root.Q<Label>("mesure");
        fantome = Instantiate(prefabFil, transform);
        foreach (Renderer r in fantome.GetComponentsInChildren<Renderer>()) r.sharedMaterial = materiauFantome;
        fantome.transform.localScale = new Vector3(1f, 2.5f, 3f);
        fantome.SetActive(false);
        Calculer();
    }

    public void PrendreComposant(JoueurInteraction j, Composant c)
    {
        if (enMain != null) Destroy(enMain);
        typeEnMain = c;
        enMain = Instantiate(Prefab(c));
        enMain.transform.SetParent(j.Anim.MainDroite, false);
        enMain.transform.localPosition = Vector3.zero;
        enMain.transform.localRotation = Quaternion.identity;
        enMain.transform.localScale = Vector3.one * (c == Composant.Fil ? 0.35f : 0.6f);
        j.Anim.Ramasser();
    }

    public override void Interagir(JoueurInteraction j)
    {
        if (cible < 0) return;
        if (TientComposant)
        {
            Placer(cible, typeEnMain);
            Destroy(enMain);
            enMain = null;
            j.Anim.Ramasser();
        }
        else if (types[cible] == Composant.Interrupteur)
        {
            ferme[cible] = !ferme[cible];
            Levier(cible);
            if (sonClic != null) sonClic.Play();
        }
        else
        {
            Retirer(cible);
            j.Anim.Ramasser();
        }
        Calculer();
    }

    // ---------- Pose des composants ----------
    private void Placer(int i, Composant c)
    {
        Emplacement e = Emplacements[i];
        Vector3 a = Bornes[e.a], b = Bornes[e.b];
        var racine = new GameObject(NomComposant(c)).transform;
        racine.SetParent(transform, false);
        racine.localPosition = (a + b) / 2f + Vector3.up * HauteurPose;
        racine.localRotation = Quaternion.FromToRotation(Vector3.right, b - a);

        // Le fil relie toujours les deux bornes, le composant est posé au milieu
        GameObject fil = Instantiate(prefabFil, racine);
        fil.transform.localScale = new Vector3((b - a).magnitude, 1f, 1f);
        if (c != Composant.Fil)
        {
            GameObject g = Instantiate(Prefab(c), racine);
            g.name = "Composant";
            if (c == Composant.Pile) OrienterPile(g);
        }

        types[i] = c;
        objets[i] = racine.gameObject;
        grillee[i] = false;
        ferme[i] = false;    // un interrupteur arrive ouvert
        if (c == Composant.Interrupteur) { ChoisirSensLevier(i); Levier(i); }
        if (sonPose != null) sonPose.Play();
    }

    private void Retirer(int i)
    {
        if (objets[i] != null) Destroy(objets[i]);
        objets[i] = null;
        types[i] = Composant.Aucun;
    }

    public void Demonter()
    {
        for (int i = 0; i < S; i++) Retirer(i);
        courtCircuit = false;
        dernierEtat = "";
        Calculer();
    }

    // La borne + (capuchon rouge) doit être du côté de la borne b de l'emplacement
    private static void OrienterPile(GameObject pile)
    {
        Transform plus = Chercher(pile.transform, "Plus");
        if (plus == null) return;
        Renderer r = plus.GetComponent<Renderer>();
        Vector3 local = pile.transform.parent.InverseTransformPoint(r != null ? r.bounds.center : plus.position);
        if (local.x < 0f) pile.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * pile.transform.localRotation;
    }

    // Le levier tourne autour de sa charnière : on choisit le sens qui le relève
    private void ChoisirSensLevier(int i)
    {
        Transform levier = Chercher(objets[i].transform, "Levier");
        if (levier == null) return;
        Quaternion q0 = levier.localRotation;
        Vector3 axe = levier.parent.InverseTransformDirection(objets[i].transform.forward);
        float meilleur = float.MinValue;
        foreach (float angle in new[] { 55f, -55f })
        {
            levier.localRotation = Quaternion.AngleAxis(angle, axe) * q0;
            float y = BornesRendu(levier).max.y;
            if (y > meilleur) { meilleur = y; angleOuvert[i] = angle; }
        }
        levier.localRotation = q0;
        levierRepos[i] = q0;
        axeLevier[i] = axe;
    }

    private readonly Quaternion[] levierRepos = new Quaternion[S];
    private readonly Vector3[] axeLevier = new Vector3[S];

    private void Levier(int i)
    {
        Transform levier = Chercher(objets[i].transform, "Levier");
        if (levier == null) return;
        levier.localRotation = ferme[i] ? levierRepos[i] : Quaternion.AngleAxis(angleOuvert[i], axeLevier[i]) * levierRepos[i];
    }

    // ---------- Calcul du circuit (loi d'Ohm + loi des nœuds) ----------
    private void Calculer()
    {
        // Méthode des nœuds : G . V = I  (G = conductances, I = courants injectés par les piles)
        var G = new double[N, N];
        var I = new double[N];
        for (int n = 0; n < N; n++) G[n, n] += 1e-6;   // référence de potentiel
        for (int i = 0; i < S; i++)
        {
            double g = Conductance(i);
            if (g <= 0) continue;
            int a = Emplacements[i].a, b = Emplacements[i].b;
            G[a, a] += g; G[b, b] += g; G[a, b] -= g; G[b, a] -= g;
            if (types[i] == Composant.Pile)
            {
                // Pile réelle = source idéale + résistance interne (équivalent de Norton), borne + en b
                double icc = tensionPile / resistanceInterne;
                I[b] += icc; I[a] -= icc;
            }
        }
        double[] V = Resoudre(G, I);

        courantPile = 0f; tensionBornes = 0f;
        for (int i = 0; i < S; i++)
        {
            courant[i] = 0f; eclat[i] = 0f;
            int a = Emplacements[i].a, b = Emplacements[i].b;
            double u = V[b] - V[a];
            switch (types[i])
            {
                case Composant.Pile:
                    courant[i] = (float)((tensionPile - u) / resistanceInterne);
                    courantPile = Mathf.Max(courantPile, Mathf.Abs(courant[i]));
                    tensionBornes = Mathf.Max(tensionBornes, Mathf.Abs((float)u));
                    break;
                case Composant.Lampe:
                    if (grillee[i]) break;
                    courant[i] = Mathf.Abs((float)(u / resistanceLampe));
                    float p = courant[i] * courant[i] * resistanceLampe;
                    float pNominale = tensionPile * tensionPile / resistanceLampe;
                    eclat[i] = p / pNominale;
                    break;
            }
        }

        // Lampe soumise à trop de tension (2 piles en série) : le filament grille
        for (int i = 0; i < S; i++)
        {
            if (types[i] == Composant.Lampe && !grillee[i] && eclat[i] > 2.2f)
            {
                grillee[i] = true;
                if (sonGrille != null) sonGrille.Play();
                Ajouter("Une lampe a grillé : tension trop forte !");
                Calculer();
                return;
            }
        }

        bool cc = courantPile > courantCourtCircuit;
        if (cc && !courtCircuit)
        {
            if (sonGrille != null) sonGrille.Play();
            Ajouter($"Court-circuit ! I = {courantPile:F1} A : la pile chauffe");
        }
        courtCircuit = cc;

        Observer();
        MajAffichage();
        MajPanneau();
    }

    private double Conductance(int i)
    {
        switch (types[i])
        {
            case Composant.Fil: return 1.0 / resistanceFil;
            case Composant.Lampe: return grillee[i] ? 0.0 : 1.0 / resistanceLampe;
            case Composant.Interrupteur: return ferme[i] ? 1.0 / resistanceFil : 0.0;
            case Composant.Pile: return 1.0 / resistanceInterne;
            default: return 0.0;
        }
    }

    // Élimination de Gauss avec pivot partiel
    private static double[] Resoudre(double[,] A, double[] B)
    {
        int n = B.Length;
        var M = (double[,])A.Clone();
        var x = (double[])B.Clone();
        for (int c = 0; c < n; c++)
        {
            int p = c;
            for (int r = c + 1; r < n; r++) if (System.Math.Abs(M[r, c]) > System.Math.Abs(M[p, c])) p = r;
            for (int k = 0; k < n; k++) { double t = M[c, k]; M[c, k] = M[p, k]; M[p, k] = t; }
            { double t = x[c]; x[c] = x[p]; x[p] = t; }
            for (int r = c + 1; r < n; r++)
            {
                double f = M[r, c] / M[c, c];
                for (int k = c; k < n; k++) M[r, k] -= f * M[c, k];
                x[r] -= f * x[c];
            }
        }
        for (int r = n - 1; r >= 0; r--)
        {
            double s = x[r];
            for (int k = r + 1; k < n; k++) s -= M[r, k] * x[k];
            x[r] = s / M[r, r];
        }
        return x;
    }

    // Note les montages réussis dans le carnet ; l'expérience est validée après série ET parallèle
    private void Observer()
    {
        var allumees = new List<int>();
        for (int i = 0; i < S; i++) if (types[i] == Composant.Lampe && eclat[i] > 0.05f) allumees.Add(i);
        if (allumees.Count == 0 || courtCircuit) return;

        string montage = "1 lampe";
        if (allumees.Count >= 2)
        {
            bool serie = true;
            foreach (int i in allumees) if (eclat[i] > 0.5f) serie = false;
            montage = serie ? $"{allumees.Count} lampes en série" : $"{allumees.Count} lampes en parallèle";
            if (serie) vuSerie = true; else vuParallele = true;
        }
        string ligne = $"{montage} : I = {courantPile:F2} A, éclat {eclat[allumees[0]] * 100f:F0} %";
        if (ligne == dernierEtat) return;
        dernierEtat = ligne;
        Ajouter(ligne);

        if (vuSerie && vuParallele && !GestionLabo.Instance.EstTerminee(Experience.Circuit))
            GestionLabo.Instance.Terminer(Experience.Circuit);
    }

    private void Ajouter(string ligne)
    {
        carnet.Insert(0, ligne);
        if (carnet.Count > 4) carnet.RemoveAt(4);
    }

    // ---------- Affichage ----------
    private void MajAffichage()
    {
        for (int i = 0; i < S; i++)
        {
            if (objets[i] == null) continue;
            if (types[i] == Composant.Lampe)
            {
                float e = Mathf.Clamp01(eclat[i]);
                Color c = grillee[i] ? Color.black : new Color(1f, 0.75f, 0.35f) * (e * 6f);
                Emission(objets[i], "Verre", c * 0.5f);
                Emission(objets[i], "Filament", c);
                Light l = objets[i].GetComponentInChildren<Light>(true);
                if (l != null) { l.intensity = e * 2.5f; l.enabled = e > 0.01f; }
            }
            else if (types[i] == Composant.Pile)
            {
                Emission(objets[i], "Corps", courtCircuit ? new Color(2f, 0.2f, 0f) : Color.black);
            }
        }
    }

    private static void Emission(GameObject racine, string nom, Color c)
    {
        Transform t = Chercher(racine.transform, nom);
        if (t == null) return;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            var bloc = new MaterialPropertyBlock();
            r.GetPropertyBlock(bloc);
            bloc.SetColor("_EmissionColor", c);
            r.SetPropertyBlock(bloc);
        }
    }

    private void MajPanneau()
    {
        if (lTitre == null) return;
        lTitre.text = "CIRCUIT";
        lValeur.text = courtCircuit ? $"COURT-CIRCUIT : I = {courantPile:F1} A"
                                    : $"U = {tensionBornes:F1} V     I = {courantPile:F2} A";
        var lignes = new List<string>();
        int n = 0;
        for (int i = 0; i < S; i++)
            if (types[i] == Composant.Lampe)
                lignes.Add($"Lampe {++n} : " + (grillee[i] ? "grillée" : $"{courant[i]:F2} A — éclat {Mathf.Clamp01(eclat[i]) * 100f:F0} %"));
        if (n == 0) lignes.Add("Posez une pile, une lampe et des fils pour fermer le circuit");
        lMesure.text = string.Join("\n", lignes) + (carnet.Count > 0 ? "\n— " + string.Join("\n— ", carnet) : "");
    }

    // ---------- Visée ----------
    void Update()
    {
        cible = -1;
        if (cam != null && JoueurProche())
        {
            Ray r = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Plane plan = new Plane(transform.up, transform.TransformPoint(Vector3.up * HauteurPose));
            if (plan.Raycast(r, out float d))
            {
                Vector3 p = transform.InverseTransformPoint(r.GetPoint(d));
                float meilleur = 0.3f;
                for (int i = 0; i < S; i++)
                {
                    bool vide = types[i] == Composant.Aucun;
                    if (TientComposant != vide) continue;   // en main : emplacements vides ; mains libres : composants posés
                    float dist = DistanceSegment(p, Bornes[Emplacements[i].a], Bornes[Emplacements[i].b]);
                    if (dist < meilleur) { meilleur = dist; cible = i; }
                }
            }
        }
        bool montrer = cible >= 0 && TientComposant;
        fantome.SetActive(montrer);
        if (montrer)
        {
            Vector3 a = Bornes[Emplacements[cible].a], b = Bornes[Emplacements[cible].b];
            fantome.transform.localPosition = (a + b) / 2f + Vector3.up * HauteurPose;
            fantome.transform.localRotation = Quaternion.FromToRotation(Vector3.right, b - a);
            fantome.transform.localScale = new Vector3((b - a).magnitude, 2.5f, 3f);
        }
    }

    private bool JoueurProche()
    {
        Vector3 c = cam.transform.position - transform.position;
        c.y = 0f;
        return c.magnitude < 5f;
    }

    private static float DistanceSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        p.y = a.y = b.y = 0f;
        Vector3 ab = b - a;
        float t = Mathf.Clamp(Vector3.Dot(p - a, ab) / ab.sqrMagnitude, 0.1f, 0.9f);
        return Vector3.Distance(p, a + ab * t);
    }

    // ---------- Outils ----------
    private GameObject Prefab(Composant c)
    {
        switch (c)
        {
            case Composant.Lampe: return prefabLampe;
            case Composant.Pile: return prefabPile;
            case Composant.Interrupteur: return prefabInterrupteur;
            default: return prefabFil;
        }
    }

    public static string NomComposant(Composant c)
    {
        switch (c)
        {
            case Composant.Lampe: return "la lampe";
            case Composant.Pile: return "la pile";
            case Composant.Interrupteur: return "l'interrupteur";
            default: return "le fil";
        }
    }

    private static Transform Chercher(Transform t, string nom)
    {
        if (t.name == nom) return t;
        foreach (Transform e in t)
        {
            Transform r = Chercher(e, nom);
            if (r != null) return r;
        }
        return null;
    }

    private static Bounds BornesRendu(Transform t)
    {
        Renderer[] rs = t.GetComponentsInChildren<Renderer>();
        Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
