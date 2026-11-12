using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Expérience 4 : dilatation gravitationnelle du temps.
// Au centre de la table : un trou noir. Au bord : la Terre et son horloge (temps normal).
// La scientifique prend la planète bleue à la main (E) et la rapproche ou l'éloigne du trou noir :
// l'horloge de la planète ralentit selon  dt' = dt · √(1 - rs/r).
public class TableTrouNoir : Interactable, ICommande
{
    [SerializeField] private Transform trouNoir;
    [SerializeField] private Transform planete;             // la planète que l'on déplace
    [SerializeField] private float rayonHorizon = 0.45f;    // rs à l'échelle de la table (m)
    [SerializeField] private float rayonMax = 2.6f;
    [SerializeField] private float vitesseSuivi = 3f;       // m/s : la planète suit la main en douceur
    [SerializeField] private HorlogeAnalogique horlogeTerre;
    [SerializeField] private HorlogeAnalogique horlogePlanete;
    [SerializeField] private Renderer halo;                 // lueur autour de la planète (bleue → rouge)
    [SerializeField] private UIDocument panneau;
    [SerializeField] private LineRenderer courbe;
    [SerializeField] private Transform marqueurCourbe;
    [SerializeField] private Vector2 tailleCourbe = new Vector2(1.8f, 1.0f);
    [SerializeField] private AudioSource sonTic;            // un tic par seconde de la PLANÈTE

    private JoueurInteraction joueur;
    private Camera cam;
    private bool tenue;
    private double tempsTerre, tempsPlanete;
    private int dernierTic;
    private float tempsSousMoitie;
    private Label lTerre, lPlanete, lRapport, lDistance;
    private MaterialPropertyBlock bloc;

    public override string Invite => "E : prendre la planète bleue";
    public string InviteCommande => "Bougez la souris : rapprochez ou éloignez la planète du trou noir     E : la poser";

    // Distance planète - trou noir en multiples de rs
    private float X => Mathf.Max(1.0001f, Distance() / rayonHorizon);

    void Start()
    {
        VisualElement root = panneau.rootVisualElement;
        lTerre = root.Q<Label>("horloge-labo");
        lPlanete = root.Q<Label>("horloge-sonde");
        lRapport = root.Q<Label>("rapport");
        lDistance = root.Q<Label>("facteur");
        bloc = new MaterialPropertyBlock();
        DessinerCourbe();
    }

    private float Distance()
    {
        Vector3 d = planete.position - trouNoir.position;
        d.y = 0f;
        return d.magnitude;
    }

    public override void Interagir(JoueurInteraction j)
    {
        joueur = j;
        cam = Camera.main;
        tenue = true;
        j.CommencerCommande(this);
        j.Cam.Regarder(j.Cam.Yaw, 30f);   // on regarde la table
        j.Anim.Ramasser();
    }

    public void MajCommande()
    {
        // Le centre de l'écran vise un point sur la table : la planète s'y rend (gardée hors de l'horizon)
        Ray rayon = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Plane plan = new Plane(Vector3.up, trouNoir.position);
        if (!plan.Raycast(rayon, out float t)) return;
        Vector3 cible = rayon.GetPoint(t);

        Vector3 d = cible - trouNoir.position;
        d.y = 0f;
        float r = Mathf.Clamp(d.magnitude, rayonHorizon * 1.08f, rayonMax);
        cible = trouNoir.position + d.normalized * r;
        planete.position = Vector3.MoveTowards(planete.position, cible, vitesseSuivi * Time.deltaTime);
    }

    public void Quitter()
    {
        tenue = false;
        joueur.TerminerCommande();
    }

    void Update()
    {
        // Facteur de dilatation : f = √(1 - rs/r)
        float x = X;
        float f = Mathf.Sqrt(1f - 1f / x);
        tempsTerre += Time.deltaTime;
        tempsPlanete += Time.deltaTime * f;
        horlogeTerre.Temps = tempsTerre;
        horlogePlanete.Temps = tempsPlanete;

        // Le tic de la planète : on entend son temps ralentir
        int tic = (int)tempsPlanete;
        if (tic != dernierTic)
        {
            dernierTic = tic;
            sonTic.Play();
        }

        planete.Rotate(0f, 25f * f * Time.deltaTime, 0f, Space.World);

        // Près de l'horizon, la lumière de la planète est décalée vers le rouge
        Color c = Color.Lerp(new Color(3f, 0.3f, 0.1f), new Color(0.3f, 0.8f, 2.5f), f);
        bloc.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.35f));
        halo.SetPropertyBlock(bloc);

        lTerre.text = "TERRE   " + Format(tempsTerre);
        lPlanete.text = "PLANÈTE   " + Format(tempsPlanete);
        lRapport.text = f > 0.97f ? "Le temps passe presque pareil" : $"1 heure sur la planète = {1f / f:F1} heures sur Terre";
        lDistance.text = $"Distance au trou noir : {x:F1} × rs";
        marqueurCourbe.localPosition = PointCourbe(x);

        // Mesure validée : temps de la planète 2 fois plus lent pendant 3 s
        if (f < 0.5f) tempsSousMoitie += Time.deltaTime; else tempsSousMoitie = 0f;
        if (tempsSousMoitie > 3f && !GestionLabo.Instance.EstTerminee(Experience.Temps))
        {
            GestionLabo.Instance.Terminer(Experience.Temps);
            GestionLabo.Instance.Interface.AfficherResultat("Dilatation du temps",
                $"À {x:F1} rs du trou noir, 1 seconde de la planète = {1f / f:F1} s sur Terre.\n" +
                "Plus la gravité est forte, plus le temps passe lentement : t' = t · √(1 − rs/r).");
        }
    }

    private static string Format(double secondes)
    {
        int h = (int)(secondes / 3600.0);
        int m = (int)(secondes / 60.0) % 60;
        int s = (int)secondes % 60;
        return $"{h:00}:{m:00}:{s:00}";
    }

    // Courbe f(x) = √(1 - 1/x) dans le plan local du graphe
    private Vector3 PointCourbe(float x)
    {
        float xMax = rayonMax / rayonHorizon;
        float u = Mathf.Clamp01((x - 1f) / (xMax - 1f));
        float f = Mathf.Sqrt(1f - 1f / Mathf.Max(x, 1.0001f));
        return new Vector3((u - 0.5f) * tailleCourbe.x, (f - 0.5f) * tailleCourbe.y, 0f);
    }

    private void DessinerCourbe()
    {
        const int n = 60;
        float xMax = rayonMax / rayonHorizon;
        courbe.useWorldSpace = false;
        courbe.positionCount = n;
        for (int i = 0; i < n; i++)
            courbe.SetPosition(i, PointCourbe(Mathf.Lerp(1f, xMax, Mathf.Pow(i / (n - 1f), 2f))));
    }
}
