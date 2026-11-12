using System;
using UnityEngine;
using UnityEngine.InputSystem;

// Moteur de déplacement de la scientifique (chapitre 4, partie 2) : CharacterController déplacé par code.
// Il lit les entrées (Input System), calcule la vitesse et publie son état pour l'animation.
[RequireComponent(typeof(CharacterController))]
public class PlayerMotor : MonoBehaviour
{
    [SerializeField] private Transform cameraTransform;   // Main Camera : la direction est relative à la caméra (TPS)
    [SerializeField] private float walkSpeed = 1.6f;      // marche (seuil du Blend Tree)
    [SerializeField] private float runSpeed = 3.6f;       // course (touche Shift)
    [SerializeField] private float acceleration = 12f;
    [SerializeField] private float rotationSpeed = 720f;  // degrés par seconde
    [SerializeField] private float gravity = -9.81f;      // gravité artificielle de la station (rotation)
    [SerializeField] private float jumpHeight = 1.0f;

    // État publié : l'animation et le robot le lisent sans connaître les entrées
    public float CurrentSpeed { get; private set; }
    public bool IsGrounded { get; private set; }
    public float VerticalSpeed => verticalVelocity.y;
    public bool CanMove { get; set; } = true;
    // Pendant la visée, le personnage regarde dans la direction de la caméra
    public bool OrienterVersCamera { get; set; }
    public event Action Jumped;

    private CharacterController controller;
    private InputAction moveAction;
    private InputAction jumpAction;
    private InputAction sprintAction;
    private Vector3 verticalVelocity;
    private Vector3 currentHorizontal;

    void Awake()
    {
        controller = GetComponent<CharacterController>();
    }

    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Move");
        jumpAction = InputSystem.actions.FindAction("Jump");
        sprintAction = InputSystem.actions.FindAction("Sprint");
    }

    void Update()
    {
        // 1. Au sol : petite valeur négative pour garder isGrounded stable
        IsGrounded = controller.isGrounded;
        if (IsGrounded && verticalVelocity.y < 0f)
            verticalVelocity.y = -2f;

        // 2. Entrées
        Vector2 moveInput = CanMove ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        bool sprint = CanMove && sprintAction.IsPressed() && !OrienterVersCamera;

        // 3. Direction relative à la caméra, projetée sur le plan horizontal
        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();
        Vector3 direction = camForward * moveInput.y + camRight * moveInput.x;
        direction = Vector3.ClampMagnitude(direction, 1f);   // la diagonale n'est pas plus rapide

        // 4. Vitesse horizontale avec accélération (on marche pendant la visée)
        float targetSpeed = sprint ? runSpeed : walkSpeed;
        currentHorizontal = Vector3.MoveTowards(currentHorizontal, direction * targetSpeed, acceleration * Time.deltaTime);
        CurrentSpeed = currentHorizontal.magnitude;

        // 5. Orientation : vers le déplacement, ou vers la caméra pendant la visée
        Vector3 regard = OrienterVersCamera ? camForward : direction;
        if (regard.sqrMagnitude > 0.01f)
        {
            Quaternion cible = Quaternion.LookRotation(regard);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, cible, rotationSpeed * Time.deltaTime);
        }

        // 6. Saut : v = racine(-2 g h)
        if (CanMove && jumpAction.WasPressedThisFrame() && IsGrounded)
        {
            verticalVelocity.y = Mathf.Sqrt(jumpHeight * -2f * gravity);
            Jumped?.Invoke();
        }

        // 7. Gravité, puis un seul Move par frame (horizontal + vertical)
        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move((currentHorizontal + verticalVelocity) * Time.deltaTime);
    }

    // Arrêt net (quand on prend une commande : valve, joystick, poste de pilotage)
    public void Arreter()
    {
        currentHorizontal = Vector3.zero;
        CurrentSpeed = 0f;
    }

    // Place le joueur devant une commande, face à elle
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        controller.enabled = false;
        transform.SetPositionAndRotation(position, rotation);
        controller.enabled = true;
        Arreter();
        verticalVelocity = Vector3.zero;
    }
}
