using UnityEngine;
using UnityEngine.InputSystem;

// Ce que la scientifique peut lancer : la balle (expérience 1) et le satellite (expérience 2).
// Chaque objet sait calculer sa vitesse de lancer et prédire sa trajectoire avec SA physique.
public interface ILancable
{
    Transform Transform { get; }
    string InviteTenue { get; }
    Vector3 VitesseLancer(float puissance, Transform camera);
    string InfoLancer(Vector3 vitesse);                        // texte affiché sous la barre de puissance
    int Predire(Vector3 vitesse, Vector3[] points);           // remplit la trajectoire, renvoie le nombre de points
    void Lancer(Vector3 vitesse);
    void Poser();
}

// Lancer à la main (chapitre 3 : Input System + physique) :
// clic maintenu = la puissance monte et la trajectoire prédite s'affiche, clic relâché = lancer.
public class LanceurObjet : MonoBehaviour
{
    [SerializeField] private PlayerMotor motor;
    [SerializeField] private PlayerAnimator anim;
    [SerializeField] private ThirdPersonCamera cam;
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private InterfaceLabo interfaceLabo;
    [SerializeField] private LineRenderer trajectoire;
    [SerializeField] private Transform marqueurImpact;
    [SerializeField] private AudioSource sonLancer;
    [SerializeField] private float tempsCharge = 1.2f;       // secondes pour atteindre 100 %

    public bool Tient => tenu != null && tenu.Transform != null;
    public string InviteTenue => tenu != null ? tenu.InviteTenue : "";

    private ILancable tenu;
    private InputAction attackAction;
    private bool enCharge;
    private float puissance;
    private readonly Vector3[] points = new Vector3[120];

    void Start()
    {
        attackAction = InputSystem.actions.FindAction("Attack");
        CacherTrajectoire();
    }

    public void Prendre(ILancable objet)
    {
        tenu = objet;
        cam.Visee = true;                 // caméra au-dessus de l'épaule
        motor.OrienterVersCamera = true;  // la scientifique regarde où elle vise
        anim.Ramasser();
    }

    void Update()
    {
        if (!Tient)
        {
            if (tenu != null) Relacher();  // l'objet a été détruit
            return;
        }

        // Début de la charge
        if (attackAction.WasPressedThisFrame())
        {
            enCharge = true;
            puissance = 0.15f;
        }

        if (enCharge)
        {
            puissance = Mathf.Min(1f, puissance + Time.deltaTime / tempsCharge);
            Vector3 v = tenu.VitesseLancer(puissance, cameraTransform);
            AfficherTrajectoire(v);
            interfaceLabo.AfficherPuissance(puissance, tenu.InfoLancer(v));

            // Relâché : on lance
            if (attackAction.WasReleasedThisFrame())
            {
                tenu.Lancer(v);
                anim.Lancer();
                if (sonLancer != null) sonLancer.Play();
                Relacher();
            }
        }
    }

    public void Poser()
    {
        if (tenu != null) tenu.Poser();
        Relacher();
    }

    private void Relacher()
    {
        tenu = null;
        enCharge = false;
        cam.Visee = false;
        motor.OrienterVersCamera = false;
        interfaceLabo.CacherPuissance();
        CacherTrajectoire();
    }

    private void AfficherTrajectoire(Vector3 vitesse)
    {
        int n = tenu.Predire(vitesse, points);
        trajectoire.positionCount = n;
        trajectoire.SetPositions(points);
        trajectoire.enabled = n > 1;
        if (marqueurImpact != null)
        {
            marqueurImpact.gameObject.SetActive(n > 1);
            if (n > 1) marqueurImpact.position = points[n - 1];
        }
    }

    private void CacherTrajectoire()
    {
        trajectoire.positionCount = 0;
        trajectoire.enabled = false;
        if (marqueurImpact != null) marqueurImpact.gameObject.SetActive(false);
    }
}
