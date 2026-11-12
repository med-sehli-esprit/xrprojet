using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Expérience 2 : mettre un satellite en orbite autour d'une planète holographique.
// Trop lent → il s'écrase, trop rapide → il s'échappe, juste ce qu'il faut → orbite.
public class TableOrbite : Interactable
{
    [SerializeField] private Transform planete;
    [SerializeField] private float rayonPlanete = 0.32f;
    [SerializeField] private float rayonLancement = 0.9f;     // distance planète - satellite au lancer
    [SerializeField] private float vitesseOrbitaleLancement = 0.9f;
    [SerializeField] private float rayonMax = 2.6f;           // au-delà : le satellite s'est échappé
    [SerializeField] private Satellite prefabSatellite;
    [SerializeField] private int maxSatellitesEnOrbite = 3;
    [SerializeField] private UIDocument panneau;
    [SerializeField] private AudioSource sonSucces;
    [SerializeField] private AudioSource sonChoc;

    public Vector3 Centre => planete.position;
    public float RayonPlanete => rayonPlanete;
    public float RayonMax => rayonMax;
    public float GM { get; private set; }                       // G x M (unités de la simulation)
    public float VitesseMax => VitesseLiberation(rayonLancement) * 1.25f;

    private Satellite enMain;
    private readonly List<Satellite> enOrbite = new List<Satellite>();
    private Label labelResultat;
    private float vitesseDernierLancer;

    public override string Invite => "E : prendre un satellite";
    public override bool Disponible => enMain == null;

    void Awake()
    {
        // v = √(GM/r)  =>  GM = v².r
        GM = vitesseOrbitaleLancement * vitesseOrbitaleLancement * rayonLancement;
    }

    void Start()
    {
        if (panneau == null) return;
        VisualElement root = panneau.rootVisualElement;
        root.Q<Label>("titre").text = "ORBITES";
        root.Q<Label>("valeur").text = "F = G·M·m / r²      v = √(GM/r)";
        labelResultat = root.Q<Label>("mesure");
        labelResultat.text = "Prenez le satellite et lancez-le autour de la planète";
    }

    void Update()
    {
        planete.Rotate(0f, 12f * Time.deltaTime, 0f, Space.World);
    }

    public float Distance(Vector3 p) => Vector3.Distance(p, Centre);
    public float VitesseOrbitale(float r) => Mathf.Sqrt(GM / r);
    public float VitesseLiberation(float r) => Mathf.Sqrt(2f * GM / r);

    // a = F/m = G.M / r², dirigée vers le centre de la planète
    public Vector3 Acceleration(Vector3 p)
    {
        Vector3 d = Centre - p;
        float r = Mathf.Max(d.magnitude, rayonPlanete * 0.5f);
        return d / r * (GM / (r * r));
    }

    public override void Interagir(JoueurInteraction joueur)
    {
        // Le satellite apparaît du côté de la scientifique, à la distance de lancement
        Vector3 versJoueur = joueur.transform.position - Centre;
        versJoueur.y = 0f;
        Vector3 position = Centre + versJoueur.normalized * rayonLancement;

        enMain = Instantiate(prefabSatellite, position, Quaternion.LookRotation(-versJoueur));
        enMain.Initialiser(this);
        joueur.Lanceur.Prendre(enMain);
    }

    public void SatelliteRepose(Satellite s)
    {
        if (s == enMain) enMain = null;
        Destroy(s.gameObject);
    }

    public void SatelliteLance(Satellite s, float vitesse)
    {
        enMain = null;
        vitesseDernierLancer = vitesse;
    }

    public void ResultatSatellite(Satellite s, Satellite.Resultat r)
    {
        float vo = VitesseOrbitale(rayonLancement);
        float vl = VitesseLiberation(rayonLancement);
        string titre, texte;
        switch (r)
        {
            case Satellite.Resultat.Orbite:
                titre = "Orbite réussie !";
                texte = $"v = {vitesseDernierLancer:F2} entre v orbitale ({vo:F2}) et v libération ({vl:F2}).\n" +
                        "La gravité courbe sans cesse la trajectoire : le satellite tombe autour de la planète.";
                enOrbite.Add(s);
                if (enOrbite.Count > maxSatellitesEnOrbite)
                {
                    if (enOrbite[0] != null) Destroy(enOrbite[0].gameObject);
                    enOrbite.RemoveAt(0);
                }
                if (sonSucces != null) sonSucces.Play();
                GestionLabo.Instance.Terminer(Experience.Orbites);
                break;
            case Satellite.Resultat.Crash:
                titre = "Le satellite s'est écrasé";
                texte = $"v = {vitesseDernierLancer:F2} : trop lent ou mal orienté.\n" +
                        $"Lancez-le perpendiculairement à la planète, près de v = √(GM/r) = {vo:F2}.";
                if (sonChoc != null) sonChoc.Play();
                StartCoroutine(DetruireApres(s, 2f));
                break;
            default:
                titre = "Le satellite s'est échappé";
                texte = $"v = {vitesseDernierLancer:F2} ≥ v libération √(2GM/r) = {vl:F2} :\n" +
                        "l'attraction ne suffit plus à le retenir.";
                StartCoroutine(DetruireApres(s, 3f));
                break;
        }
        if (labelResultat != null) labelResultat.text = titre;
        GestionLabo.Instance.Interface.AfficherResultat(titre, texte);
    }

    private IEnumerator DetruireApres(Satellite s, float delai)
    {
        yield return new WaitForSeconds(delai);
        if (s != null) Destroy(s.gameObject);
    }
}
