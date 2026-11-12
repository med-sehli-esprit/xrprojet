using UnityEngine;
using UnityEngine.InputSystem;

// Déplacement du joueur : ZQSD ou flèches (action Move), regard à la souris (action Look).
// Le curseur est bloqué au centre de l'écran : on vise un bouton avec le viseur et on clique.
[RequireComponent(typeof(Rigidbody))]
public class JoueurDeplacement : MonoBehaviour
{
    [SerializeField] private float vitesse = 3f;
    [SerializeField] private float sensibilite = 0.15f;
    [SerializeField] private Transform cameraJoueur;

    private Rigidbody rb;
    private InputAction moveAction;
    private InputAction lookAction;
    private Vector2 moveInput;
    private float rotationVerticale = 0f;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Move");
        lookAction = InputSystem.actions.FindAction("Look");
        BloquerCurseur(true);
    }

    void Update()
    {
        // Échap : libérer la souris (pour revenir à l'éditeur) ; clic gauche : la bloquer de nouveau
        if (Keyboard.current.escapeKey.wasPressedThisFrame) BloquerCurseur(false);
        if (Mouse.current.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked) BloquerCurseur(true);

        // On lit l'intention de déplacement (ZQSD, flèches ou manette)
        moveInput = moveAction.ReadValue<Vector2>();

        // Regarder autour : il suffit de bouger la souris
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            Vector2 look = lookAction.ReadValue<Vector2>();
            transform.Rotate(0, look.x * sensibilite, 0);
            rotationVerticale = Mathf.Clamp(rotationVerticale - look.y * sensibilite, -70f, 70f);
            cameraJoueur.localEulerAngles = new Vector3(rotationVerticale, 0, 0);
        }
    }

    void FixedUpdate()
    {
        // Déplacement physique dans FixedUpdate (Rigidbody) : le joueur ne traverse pas la table
        Vector3 direction = transform.forward * moveInput.y + transform.right * moveInput.x;
        rb.linearVelocity = new Vector3(direction.x * vitesse, rb.linearVelocity.y, direction.z * vitesse);
    }

    private void BloquerCurseur(bool bloquer)
    {
        Cursor.lockState = bloquer ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !bloquer;
    }
}
