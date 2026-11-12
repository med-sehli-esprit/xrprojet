using UnityEngine;
using UnityEngine.InputSystem;

// Interactions de la scientifique (chapitre 3 : entrées et événements).
// Cherche l'objet utilisable le plus proche, affiche l'invite et déclenche l'action avec E.
public class JoueurInteraction : MonoBehaviour
{
    [SerializeField] private float rayon = 1.8f;
    [SerializeField] private LayerMask masqueInteraction;   // layer Interactable
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private PlayerAnimator anim;
    [SerializeField] private ThirdPersonCamera cam;
    [SerializeField] private LanceurObjet lanceur;
    [SerializeField] private InterfaceLabo interfaceLabo;

    public PlayerMotor Motor => motor;
    public PlayerAnimator Anim => anim;
    public ThirdPersonCamera Cam => cam;
    public LanceurObjet Lanceur => lanceur;
    public InterfaceLabo Interface => interfaceLabo;
    public bool EnCommande => commande != null;

    private InputAction interactAction;
    private Interactable proche;
    private ICommande commande;
    private int frameDebutCommande;
    private readonly Collider[] resultats = new Collider[16];

    void Start()
    {
        interactAction = InputSystem.actions.FindAction("Interact");
    }

    void Update()
    {
        // 1. Une commande est en cours : elle gère les entrées, E pour la quitter
        if (commande != null)
        {
            commande.MajCommande();
            if (commande == null) return;   // la commande a pu se terminer d'elle-même
            interfaceLabo.AfficherInvite(commande.InviteCommande);
            if (interactAction.WasPressedThisFrame() && Time.frameCount != frameDebutCommande)
                commande.Quitter();
            return;
        }

        // 2. Recherche de l'objet utilisable le plus proche
        proche = ChercherProche();

        if (proche != null)
            interfaceLabo.AfficherInvite(proche.Invite);
        else if (lanceur.Tient)
            interfaceLabo.AfficherInvite(lanceur.InviteTenue);
        else
            interfaceLabo.CacherInvite();

        // 3. E : utiliser l'objet, ou poser ce qu'on tient
        if (interactAction.WasPressedThisFrame())
        {
            if (proche != null) proche.Interagir(this);
            else if (lanceur.Tient) lanceur.Poser();
        }
    }

    private Interactable ChercherProche()
    {
        Vector3 centre = transform.position + Vector3.up;
        int n = Physics.OverlapSphereNonAlloc(centre, rayon, resultats, masqueInteraction, QueryTriggerInteraction.Collide);
        Interactable meilleur = null;
        float meilleureDistance = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            Interactable it = resultats[i].GetComponentInParent<Interactable>();
            if (it == null || !it.Disponible) continue;
            float d = Vector3.Distance(centre, resultats[i].bounds.ClosestPoint(centre));
            if (d < meilleureDistance)
            {
                meilleureDistance = d;
                meilleur = it;
            }
        }
        return meilleur;
    }

    // Une commande (valve, joystick, navette) prend le contrôle : le joueur ne marche plus
    public void CommencerCommande(ICommande c)
    {
        commande = c;
        frameDebutCommande = Time.frameCount;
        motor.Arreter();
        motor.CanMove = false;
    }

    public void TerminerCommande()
    {
        commande = null;
        motor.CanMove = true;
        anim.SetTourne(false);
        cam.Visee = false;
        interfaceLabo.CacherInvite();
    }
}
