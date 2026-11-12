using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public enum MateriauPoutre { Bois = 0, Acier = 1 }

// Expérience 2 : construire un pont puis le tester avec des masses.
// La scientifique prend des poutres (bois ou acier), les pose sur les emplacements du pont
// (tablier, diagonales, montant), puis ajoute des masses jusqu'à ce que le pont cède.
// Un treillis (triangles) répartit la force : il supporte beaucoup plus qu'un pont droit.
public class ExperiencePont : Interactable
{
    // Les 4 nœuds du pont (repère local) : A et B sont les appuis fixes, M le milieu, T le sommet
    private static readonly Vector3[] Noeuds =
    {
        new Vector3(-1.2f, 0f, 0f), new Vector3(1.2f, 0f, 0f), new Vector3(0f, 0f, 0f), new Vector3(0f, 0.85f, 0f)
    };

    // Les 5 emplacements : deux nœuds, est-ce un morceau de tablier, et son nom
    private struct Emplacement { public int a, b; public bool tablier; public string nom; }
    private static readonly Emplacement[] Emplacements =
    {
        new Emplacement { a = 0, b = 2, tablier = true,  nom = "tablier gauche" },
        new Emplacement { a = 2, b = 1, tablier = true,  nom = "tablier droit" },
        new Emplacement { a = 0, b = 3, tablier = false, nom = "diagonale gauche" },
        new Emplacement { a = 3, b = 1, tablier = false, nom = "diagonale droite" },
        new Emplacement { a = 2, b = 3, tablier = false, nom = "montant central" },
    };

    [SerializeField] private GameObject prefabBois;
    [SerializeField] private GameObject prefabAcier;
    [SerializeField] private Material materiauFantome;
    [SerializeField] private float chargeMaxBois = 6f;      // kg supportés par un pont droit en bois
    [SerializeField] private float chargeMaxAcier = 15f;    // kg supportés par un pont droit en acier
    [SerializeField] private BoxCollider zoneCharge;        // Trigger au-dessus du tablier
    [SerializeField] private UIDocument panneau;
    [SerializeField] private AudioSource sonPose;
    [SerializeField] private AudioSource sonCraquementBois;
    [SerializeField] private AudioSource sonCraquementAcier;

    public static readonly List<Rigidbody> Masses = new List<Rigidbody>();

    private const float Bord = 0.46f;       // les treillis sont doublés sur les deux bords du tablier
    private readonly GameObject[] poutres = new GameObject[5];
    private readonly GameObject[] jumelles = new GameObject[5];   // treillis du bord arrière
    private readonly MateriauPoutre[] materiaux = new MateriauPoutre[5];
    private GameObject fantome;
    private GameObject enMain;              // poutre visible dans la main de la scientifique
    private MateriauPoutre materiauEnMain;
    private JoueurInteraction joueur;
    private Camera cam;
    private bool effondre;
    private float charge, chargeMax, chargeRecord;
    private int cible = -1;
    private readonly List<string> carnet = new List<string>();
    private readonly List<GameObject> debris = new List<GameObject>();
    private Label lTitre, lValeur, lMesure;

    public bool TientPoutre => enMain != null;

    public override string Invite
    {
        get
        {
            if (effondre) return "Le pont s'est effondré : console rouge = démonter";
            if (!TientPoutre) return "Prenez une poutre sur un support (bois ou acier)";
            return cible >= 0 ? $"E : poser la poutre ({Emplacements[cible].nom})" : "Tous les emplacements sont pris";
        }
    }

    public override bool Disponible => TientPoutre && cible >= 0 && !effondre;

    void Start()
    {
        cam = Camera.main;
        VisualElement root = panneau.rootVisualElement;
        lTitre = root.Q<Label>("titre");
        lValeur = root.Q<Label>("valeur");
        lMesure = root.Q<Label>("mesure");
        fantome = Instantiate(prefabBois, transform);
        foreach (Collider c in fantome.GetComponentsInChildren<Collider>()) Destroy(c);
        foreach (Renderer r in fantome.GetComponentsInChildren<Renderer>()) r.sharedMaterial = materiauFantome;
        fantome.SetActive(false);
        MajPanneau();
    }

    // ---------- Poutres ----------
    public void PrendrePoutre(JoueurInteraction j, MateriauPoutre m)
    {
        joueur = j;
        if (enMain != null) Destroy(enMain);
        materiauEnMain = m;
        enMain = Instantiate(m == MateriauPoutre.Bois ? prefabBois : prefabAcier);
        foreach (Collider c in enMain.GetComponentsInChildren<Collider>()) Destroy(c);
        Destroy(enMain.GetComponent<Rigidbody>());
        enMain.transform.SetParent(j.Anim.MainDroite, false);
        enMain.transform.localPosition = Vector3.zero;
        enMain.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        enMain.transform.localScale = new Vector3(0.12f, 0.08f, 1.0f);
        j.Anim.Ramasser();
    }

    public override void Interagir(JoueurInteraction j)
    {
        if (cible < 0 || enMain == null) return;
        Placer(cible, materiauEnMain);
        Destroy(enMain);
        enMain = null;
        fantome.SetActive(false);
        j.Anim.Ramasser();
    }

    private void Placer(int i, MateriauPoutre m)
    {
        GameObject p = Instantiate(m == MateriauPoutre.Bois ? prefabBois : prefabAcier, transform);
        p.GetComponent<Rigidbody>().isKinematic = true;   // tant que le pont tient, il est fixe
        poutres[i] = p;
        materiaux[i] = m;
        Aligner(p.transform, i, 0f);
        if (!Emplacements[i].tablier)
        {
            GameObject q = Instantiate(p, transform);
            q.GetComponent<Rigidbody>().isKinematic = true;
            jumelles[i] = q;
            Aligner(q.transform, i, 0f, true);
        }
        if (sonPose != null) sonPose.Play();
        CalculerChargeMax();
    }

    // Place une poutre entre ses deux nœuds (le milieu du pont descend avec la flèche)
    private void Aligner(Transform t, int i, float fleche, bool arriere = false)
    {
        Emplacement e = Emplacements[i];
        Vector3 a = Noeud(e.a, fleche), b = Noeud(e.b, fleche);
        if (!e.tablier) { float z = arriere ? Bord : -Bord; a.z = z; b.z = z; }
        t.localPosition = (a + b) / 2f;
        t.localRotation = Quaternion.LookRotation(b - a, Vector3.up);
        t.localScale = e.tablier ? new Vector3(1.0f, 0.07f, (b - a).magnitude)
                                 : new Vector3(0.12f, 0.12f, (b - a).magnitude);
    }

    private Vector3 Noeud(int n, float fleche)
    {
        Vector3 p = Noeuds[n];
        if (n >= 2) p.y -= fleche;   // M et T descendent
        return p;
    }

    // Charge maximale : matériau le plus faible x nombre de triangles complets
    private void CalculerChargeMax()
    {
        if (poutres[0] == null || poutres[1] == null) { chargeMax = 0f; return; }
        bool bois = false;
        for (int i = 0; i < 5; i++) if (poutres[i] != null && materiaux[i] == MateriauPoutre.Bois) bois = true;
        float base_ = bois ? chargeMaxBois : chargeMaxAcier;
        bool triangleGauche = poutres[0] && poutres[2] && poutres[4];
        bool triangleDroit = poutres[1] && poutres[3] && poutres[4];
        chargeMax = base_ * (1f + (triangleGauche ? 1f : 0f) + (triangleDroit ? 1f : 0f));
    }

    private string Structure()
    {
        bool g = poutres[0] && poutres[2] && poutres[4];
        bool d = poutres[1] && poutres[3] && poutres[4];
        if (g && d) return "Treillis complet";
        if (g || d) return "Treillis (1 triangle)";
        return "Pont droit";
    }

    private string Materiaux()
    {
        bool b = false, a = false;
        for (int i = 0; i < 5; i++)
        {
            if (poutres[i] == null) continue;
            if (materiaux[i] == MateriauPoutre.Bois) b = true; else a = true;
        }
        return b && a ? "Bois + acier" : (b ? "Bois" : "Acier");
    }

    // ---------- Masses ----------
    public void AjouterMasse(Rigidbody prefab)
    {
        if (effondre) return;
        // Lâchée juste au-dessus du milieu du tablier, entre les deux treillis
        Vector3 p = transform.TransformPoint(new Vector3(Random.Range(-0.5f, 0.5f), 0.7f, Random.Range(-0.05f, 0.05f)));
        Rigidbody m = Instantiate(prefab, p, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        m.gameObject.AddComponent<ObjetARanger>();   // si elle tombe par terre, le robot la range
        Masses.Add(m);
    }

    // ---------- Démontage ----------
    public void Demonter()
    {
        for (int i = 0; i < 5; i++)
        {
            if (poutres[i] != null) Destroy(poutres[i]);
            if (jumelles[i] != null) Destroy(jumelles[i]);
            poutres[i] = null; jumelles[i] = null;
        }
        foreach (GameObject d in debris) if (d != null) Destroy(d);
        debris.Clear();
        foreach (Rigidbody m in Masses) if (m != null) Destroy(m.gameObject);
        Masses.Clear();
        effondre = false;
        chargeRecord = 0f;
        CalculerChargeMax();
        MajPanneau();
    }

    void Update()
    {
        // Tout a été rangé par le robot : le pont est prêt pour un nouvel essai
        if (effondre && ToutRange()) Demonter();

        // Emplacement visé : le plus proche du centre de l'écran, parmi les vides
        cible = -1;
        if (TientPoutre && !effondre)
        {
            Ray r = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            float meilleur = 0.9f;   // distance max entre le rayon et le milieu de l'emplacement
            for (int i = 0; i < 5; i++)
            {
                if (poutres[i] != null) continue;
                Vector3 m = (Noeuds[Emplacements[i].a] + Noeuds[Emplacements[i].b]) / 2f;
                if (!Emplacements[i].tablier) m.z = -Bord;
                Vector3 milieu = transform.TransformPoint(m);
                float d = Vector3.Cross(r.direction, milieu - r.origin).magnitude;
                if (d < meilleur) { meilleur = d; cible = i; }
            }
        }
        fantome.SetActive(cible >= 0);
        if (cible >= 0) Aligner(fantome.transform, cible, 0f);
    }

    void FixedUpdate()
    {
        if (effondre) return;

        // Charge = masses posées sur le tablier (dans le Trigger, presque immobiles)
        charge = 0f;
        Bounds zone = zoneCharge.bounds;
        foreach (Rigidbody m in Masses)
            if (m != null && zone.Contains(m.position) && m.linearVelocity.magnitude < 0.5f) charge += m.mass;
        chargeRecord = Mathf.Max(chargeRecord, charge);

        // Le pont fléchit proportionnellement à la charge (exagéré x10 pour être visible)
        float ratio = chargeMax > 0f ? charge / chargeMax : 0f;
        float fleche = Mathf.Clamp01(ratio) * 0.12f;
        Color couleur = Color.Lerp(new Color(0.3f, 1f, 0.4f), new Color(1f, 0.15f, 0.1f), ratio);
        for (int i = 0; i < 5; i++)
        {
            if (poutres[i] == null) continue;
            Aligner(poutres[i].transform, i, fleche);
            Colorer(poutres[i], couleur * (0.2f + ratio));
            if (jumelles[i] != null)
            {
                Aligner(jumelles[i].transform, i, fleche, true);
                Colorer(jumelles[i], couleur * (0.2f + ratio));
            }
        }

        // Sans tablier complet, les masses tombent : rien à porter
        if (chargeMax > 0f && charge > chargeMax) Effondrer();
        MajPanneau();
    }

    private bool ToutRange()
    {
        foreach (GameObject d in debris) if (d != null) return false;
        foreach (Rigidbody m in Masses) if (m != null) return false;
        return true;
    }

    private static void Colorer(GameObject g, Color c)
    {
        foreach (Renderer r in g.GetComponentsInChildren<Renderer>())
        {
            var bloc = new MaterialPropertyBlock();
            r.GetPropertyBlock(bloc);
            bloc.SetColor("_EmissionColor", c);
            r.SetPropertyBlock(bloc);
        }
    }

    // Rend une poutre libre : la physique (Rigidbody) la fait tomber
    private static void Liberer(GameObject g)
    {
        Rigidbody rb = g.GetComponent<Rigidbody>();
        g.transform.SetParent(null, true);
        rb.isKinematic = false;
        rb.AddForce(Random.insideUnitSphere * 2f + Vector3.down * 2f, ForceMode.Impulse);
        rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.Impulse);
    }

    private void Effondrer()
    {
        effondre = true;
        bool bois = Materiaux() != "Acier";
        (bois ? sonCraquementBois : sonCraquementAcier).Play();
        // Les poutres deviennent libres : la physique (Rigidbody) les fait tomber
        for (int i = 0; i < 5; i++)
        {
            if (poutres[i] != null) Liberer(poutres[i]);
            if (jumelles[i] != null) Liberer(jumelles[i]);
        }
        string ligne = $"{Structure()} — {Materiaux()} : a cédé à {charge:F0} kg";
        carnet.Insert(0, ligne);
        if (carnet.Count > 4) carnet.RemoveAt(4);
        GestionLabo.Instance.Interface.AfficherResultat("Le pont a cédé",
            $"{Structure()} en {Materiaux().ToLower()} : {charge:F0} kg ({charge * 9.81f:F0} N).\n" +
            "Un treillis répartit la force dans les triangles : il porte beaucoup plus qu'un pont droit.");
        GestionLabo.Instance.Terminer(Experience.Orbites);
        for (int i = 0; i < 5; i++)
        {
            if (poutres[i] != null) debris.Add(poutres[i]);
            if (jumelles[i] != null) debris.Add(jumelles[i]);
            poutres[i] = null; jumelles[i] = null;
        }
        // Le robot ARC-7 vient nettoyer les morceaux et les masses
        foreach (GameObject d in debris) d.AddComponent<ObjetARanger>().Forcer = true;
        foreach (Rigidbody m in Masses)
            if (m != null && m.TryGetComponent(out ObjetARanger o)) o.Forcer = true;
        MajPanneau();
    }

    private void MajPanneau()
    {
        if (lTitre == null) return;
        lTitre.text = "PONT";
        string s = chargeMax > 0f ? $"{Structure()} — {Materiaux()}" : "Posez au moins le tablier (2 poutres)";
        lValeur.text = effondre ? "EFFONDRÉ" : $"Charge : {charge:F0} kg  /  max {chargeMax:F0} kg";
        string lignes = string.Join("\n", carnet);
        lMesure.text = s + (lignes.Length > 0 ? "\n" + lignes : "");
    }
}
