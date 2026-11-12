using UnityEngine;
using UnityEngine.InputSystem;

// Caméra TPS orbitale (chapitre 4, partie 3.5) : yaw / pitch lus sur l'action Look,
// collision avec SphereCast, calcul en LateUpdate après le déplacement du personnage.
// Mode "visée" : la caméra passe au-dessus de l'épaule pour lancer avec précision.
public class ThirdPersonCamera : MonoBehaviour
{
    [SerializeField] private Transform target;             // CameraTarget (enfant de la scientifique)
    [SerializeField] private float distance = 4f;
    [SerializeField] private float minDistance = 0.6f;
    [SerializeField] private float sensitivity = 0.1f;      // degrés par unité de delta (souris : pas de deltaTime)
    [SerializeField] private float minPitch = -35f;
    [SerializeField] private float maxPitch = 60f;
    [SerializeField] private float collisionRadius = 0.25f;
    [SerializeField] private LayerMask collisionMask;       // décors uniquement (pas le layer Player)
    [SerializeField] private float zoomOutSmoothTime = 0.15f;

    [Header("Visée (au-dessus de l'épaule)")]
    [SerializeField] private float distanceVisee = 2.0f;
    [SerializeField] private Vector3 decalageVisee = new Vector3(0.55f, 0.15f, 0f);
    [SerializeField] private float transitionVisee = 8f;

    public bool Visee { get; set; }
    public float Yaw => yaw;

    private InputAction lookAction;
    private float yaw, pitch;
    private float currentDistance, distanceVelocity;
    private float facteurVisee;   // 0 = normal, 1 = visée (interpolé)

    void Start()
    {
        lookAction = InputSystem.actions.FindAction("Look");
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = angles.x > 180f ? angles.x - 360f : angles.x;
        currentDistance = distance;
    }

    void LateUpdate()
    {
        // 1. Entrées (seulement quand le curseur est bloqué : pas pendant les menus)
        if (Cursor.lockState == CursorLockMode.Locked)
        {
            // On limite les pics de mouvement (curseur qui se recentre, perte de focus)
            Vector2 look = Vector2.ClampMagnitude(lookAction.ReadValue<Vector2>(), 80f);
            float s = Visee ? sensitivity * 0.6f : sensitivity;   // visée plus précise
            yaw += look.x * s;
            pitch = Mathf.Clamp(pitch - look.y * s, minPitch, maxPitch);
        }

        facteurVisee = Mathf.MoveTowards(facteurVisee, Visee ? 1f : 0f, transitionVisee * Time.deltaTime);

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 pivot = target.position + rotation * (decalageVisee * facteurVisee);
        Vector3 backward = rotation * Vector3.back;
        float distanceVoulue = Mathf.Lerp(distance, distanceVisee, facteurVisee);

        // 2. Collision : on raccourcit la distance si un décor gêne
        float wanted = distanceVoulue;
        if (Physics.SphereCast(pivot, collisionRadius, backward, out RaycastHit hit,
                               distanceVoulue, collisionMask, QueryTriggerInteraction.Ignore))
        {
            wanted = Mathf.Max(hit.distance, minDistance);
        }

        // Rapprochement immédiat, éloignement progressif
        if (wanted < currentDistance) currentDistance = wanted;
        else currentDistance = Mathf.SmoothDamp(currentDistance, wanted, ref distanceVelocity, zoomOutSmoothTime);

        // 3. Application
        transform.SetPositionAndRotation(pivot + backward * currentDistance, rotation);
    }

    // Oriente la caméra (par exemple face à une commande)
    public void Regarder(float nouveauYaw, float nouveauPitch)
    {
        yaw = nouveauYaw;
        pitch = nouveauPitch;
    }
}
