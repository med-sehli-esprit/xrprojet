using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Robot assistant (chapitre 3 : AI Navigation, NavMeshAgent + SetDestination).
// Il suit la scientifique, la guide vers la prochaine expérience (H) et range les balles.
[RequireComponent(typeof(NavMeshAgent))]
public class RobotAssistant : MonoBehaviour
{
    private enum Etat { Suivre, Guider, Ramasser, Rapporter }

    [SerializeField] private Transform joueur;
    [SerializeField] private Transform pince;              // où il tient la balle
    [SerializeField] private Transform bacBalles;          // où il dépose les balles
    [SerializeField] private Animator animator;
    [SerializeField] private UIDocument bulle;
    [SerializeField] private AudioSource sonBip;
    [SerializeField] private float distanceSuivi = 2.5f;
    [SerializeField] private float rayonRecherche = 25f;

    private static readonly string[] Explications =
    {
        "Gravité : prenez une balle (E), visez (clic maintenu) et lancez-la dans chaque chambre. Comparez les trajectoires !",
        "Pont : prenez des poutres, construisez le pont, puis ajoutez des masses. Essayez un treillis avec des triangles !",
        "Amarrage : au poste de pilotage, tournez à la même vitesse que le module (Δω = 0) et approchez à moins de 0,5 m/s.",
        "Temps : prenez la planète bleue (E) et approchez-la du trou noir. Regardez son horloge ralentir...",
        "Circuit : prenez une pile, des lampes et des fils, posez-les sur la plaque. Comparez série et parallèle !"
    };
    private const string ExplicationSas =
        "Sas : la navette est amarrée. Tournez la valve pour remettre l'air. Observez le ballon et l'eau.";

    private NavMeshAgent agent;
    private InputAction guideAction;
    private Etat etat = Etat.Suivre;
    private Transform cibleGuide;
    private string nomGuide;
    private BalleLancer balleCible;
    private ObjetARanger objetCible;      // masse tombée, morceau du pont...
    private Label labelBulle;
    private float prochaineRecherche;
    private float finAction;
    private Coroutine coroutineBulle;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    void Start()
    {
        guideAction = InputSystem.actions.FindAction("Guide");
        labelBulle = bulle.rootVisualElement.Q<Label>("texte");
        bulle.rootVisualElement.style.display = DisplayStyle.None;
        GestionLabo.Instance.ExperienceTerminee += OnExperienceTerminee;
        GestionLabo.Instance.NavetteAmarreeEvent += OnNavetteAmarree;
        Dire("Bonjour ! Je suis ARC-7, votre assistant. Appuyez sur H pour que je vous guide.", 6f);
    }

    void OnDestroy()
    {
        if (GestionLabo.Instance == null) return;
        GestionLabo.Instance.ExperienceTerminee -= OnExperienceTerminee;
        GestionLabo.Instance.NavetteAmarreeEvent -= OnNavetteAmarree;
    }

    void Update()
    {
        if (guideAction != null && guideAction.WasPressedThisFrame()) Guider();

        switch (etat)
        {
            case Etat.Suivre: MajSuivre(); break;
            case Etat.Guider: MajGuider(); break;
            case Etat.Ramasser: MajRamasser(); break;
            case Etat.Rapporter: MajRapporter(); break;
        }

        // L'animation de marche ne joue que lorsque le robot avance
        if (animator != null) animator.speed = agent.velocity.magnitude > 0.1f ? 1.3f : 0f;

        // La bulle regarde toujours la caméra
        if (Camera.main != null) bulle.transform.rotation = Camera.main.transform.rotation;
    }

    private void MajSuivre()
    {
        if (Vector3.Distance(transform.position, joueur.position) > distanceSuivi)
            agent.SetDestination(joueur.position);
        else
            agent.ResetPath();

        // Deux fois par seconde : une balle au repos à ranger ?
        if (Time.time < prochaineRecherche) return;
        prochaineRecherche = Time.time + 0.25f;
        foreach (BalleLancer b in BalleLancer.Toutes)
        {
            // Une balle sortie de sa chambre est rangée tout de suite ; dans la chambre, on attend la fin de la mesure
            bool aRanger = b.Libre && (b.AuRepos || (!b.DansChambre && b.transform.position.y < 0.4f));
            if (aRanger && !b.Reservee && Vector3.Distance(b.transform.position, transform.position) < rayonRecherche)
            {
                balleCible = b;
                b.Reservee = true;
                finAction = Time.time + 15f;
                etat = Etat.Ramasser;
                Dire("Je range la balle !", 2f);
                return;
            }
        }
        foreach (ObjetARanger o in ObjetARanger.Tous)
        {
            if (o.ARanger && !o.Reservee && Vector3.Distance(o.transform.position, transform.position) < rayonRecherche)
            {
                objetCible = o;
                o.Reservee = true;
                finAction = Time.time + 15f;
                etat = Etat.Ramasser;
                Dire("Je nettoie !", 2f);
                return;
            }
        }
    }

    // La cible actuelle (balle ou objet), null si elle a disparu ou a été prise par la scientifique
    private Transform Cible()
    {
        if (balleCible != null) return balleCible.Tenue ? null : balleCible.transform;
        if (objetCible != null) return objetCible.Porte ? null : objetCible.transform;
        return null;
    }

    private void Ramasser()
    {
        if (balleCible != null) balleCible.EtreRamassee(pince);
        else objetCible.EtreRamasse(pince);
    }

    private void Abandonner()
    {
        if (balleCible != null) balleCible.Reservee = false;
        if (objetCible != null) objetCible.Reservee = false;
        balleCible = null;
        objetCible = null;
        etat = Etat.Suivre;
    }

    private void DetruireCharge()
    {
        if (balleCible != null) Destroy(balleCible.gameObject);
        if (objetCible != null) Destroy(objetCible.gameObject);
        balleCible = null;
        objetCible = null;
    }

    private void MajRamasser()
    {
        Transform cible = Cible();
        if (cible == null) { balleCible = null; objetCible = null; etat = Etat.Suivre; return; }

        // Le robot va vers le point du NavMesh le plus proche de l'objet (il peut encore rouler)
        if (NavMesh.SamplePosition(cible.position, out NavMeshHit hit, 2.5f, NavMesh.AllAreas))
            agent.SetDestination(hit.position);

        Vector3 d = cible.position - transform.position;
        d.y = 0f;
        bool arrive = d.magnitude < 1.1f || (!agent.pathPending && agent.remainingDistance < 0.4f && d.magnitude < 2.5f);
        if (arrive)
        {
            Ramasser();
            agent.SetDestination(bacBalles.position);
            finAction = Time.time + 20f;
            etat = Etat.Rapporter;
        }
        else if (Time.time > finAction)   // inaccessible : on abandonne
            Abandonner();
    }

    private void MajRapporter()
    {
        Vector3 d = bacBalles.position - transform.position;
        d.y = 0f;
        if (d.magnitude < 1.6f || Time.time > finAction)
        {
            DetruireCharge();
            if (sonBip != null) sonBip.Play();
            etat = Etat.Suivre;
        }
    }

    public void Guider()
    {
        cibleGuide = GestionLabo.Instance.ProchainPoint(out nomGuide);
        if (cibleGuide == null)
        {
            Dire("Toutes les expériences sont terminées. Bravo, docteur !", 5f);
            return;
        }
        if (etat == Etat.Rapporter) DetruireCharge();
        else if (etat == Etat.Ramasser) Abandonner();
        balleCible = null;
        objetCible = null;
        agent.SetDestination(cibleGuide.position);
        etat = Etat.Guider;
        Dire("Suivez-moi : " + nomGuide + ".", 3f);
    }

    public void GuiderVers(Transform cible, string explication)
    {
        if (cible == null || agent == null || !agent.isOnNavMesh) return;
        if (etat == Etat.Rapporter) DetruireCharge();
        else if (etat == Etat.Ramasser) Abandonner();
        balleCible = null; objetCible = null;
        cibleGuide = cible; nomGuide = "Laboratoire de chimie";
        agent.SetDestination(cible.position); etat = Etat.Guider;
        Dire(explication, 4f);
    }

    private void MajGuider()
    {
        if (agent.pathPending || agent.remainingDistance > 0.6f) return;
        if (Vector3.Distance(joueur.position, transform.position) < 4f)
        {
            Dire(ExplicationPour(cibleGuide), 9f);
            etat = Etat.Suivre;
        }
    }

    private string ExplicationPour(Transform point)
    {
        if (nomGuide == "Laboratoire de chimie") return "Le laboratoire de chimie est ici. Placez les prerequis, puis suivez le titrage sur la paillasse.";
        if (GestionLabo.Instance.NavetteAmarree && !GestionLabo.Instance.EstTerminee(Experience.Amarrage)
            && nomGuide == GestionLabo.NomsExperiences[(int)Experience.Amarrage])
            return ExplicationSas;
        for (int i = 0; i < GestionLabo.NomsExperiences.Length; i++)
            if (GestionLabo.NomsExperiences[i] == nomGuide) return Explications[i];
        return "";
    }

    private void OnExperienceTerminee(Experience e)
    {
        Dire("Excellent ! " + GestionLabo.NomsExperiences[(int)e] + " : réussi. (H pour la suite)", 5f);
    }

    private void OnNavetteAmarree()
    {
        Dire("Navette amarrée ! Direction le sas.", 4f);
    }

    public void Dire(string texte, float duree)
    {
        if (coroutineBulle != null) StopCoroutine(coroutineBulle);
        coroutineBulle = StartCoroutine(AfficherBulle(texte, duree));
    }

    private IEnumerator AfficherBulle(string texte, float duree)
    {
        labelBulle.text = texte;
        bulle.rootVisualElement.style.display = DisplayStyle.Flex;
        if (sonBip != null) sonBip.Play();
        yield return new WaitForSeconds(duree);
        bulle.rootVisualElement.style.display = DisplayStyle.None;
    }
}
