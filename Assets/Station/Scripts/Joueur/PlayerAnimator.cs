using UnityEngine;

// Traduit l'état du moteur en paramètres de l'Animator (chapitre 4, partie 5).
// Il ne lit aucune entrée clavier : le mouvement et les interactions pilotent l'animation.
[RequireComponent(typeof(Animator))]
public class PlayerAnimator : MonoBehaviour
{
    [SerializeField] private PlayerMotor motor;

    // Identifiants hachés une seule fois (partie 5.2)
    private static readonly int SpeedHash = Animator.StringToHash("Speed");
    private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
    private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int RamasserHash = Animator.StringToHash("Ramasser");
    private static readonly int LancerHash = Animator.StringToHash("Lancer");
    private static readonly int TourneHash = Animator.StringToHash("Tourne");

    private Animator animator;

    public Animator Animator => animator;

    void Awake()
    {
        animator = GetComponent<Animator>();
    }

    void OnEnable()
    {
        motor.Jumped += OnJumped;
    }

    void OnDisable()
    {
        motor.Jumped -= OnJumped;
    }

    void Update()
    {
        // Speed amorti (dampTime 0,1 s) pour des transitions fluides
        animator.SetFloat(SpeedHash, motor.CurrentSpeed, 0.1f, Time.deltaTime);
        animator.SetBool(IsGroundedHash, motor.IsGrounded);
        animator.SetFloat(VerticalSpeedHash, motor.VerticalSpeed);
    }

    private void OnJumped() { animator.SetTrigger(JumpHash); }

    public void Ramasser() { animator.SetTrigger(RamasserHash); }
    public void Lancer() { animator.SetTrigger(LancerHash); }
    // Mains sur une commande (valve, joystick) : animation en boucle
    public void SetTourne(bool actif) { animator.SetBool(TourneHash, actif); }

    // Os de la main droite (squelette Humanoid de Mixamo) : là où l'objet est tenu
    public Transform MainDroite => animator.GetBoneTransform(HumanBodyBones.RightHand);
}
