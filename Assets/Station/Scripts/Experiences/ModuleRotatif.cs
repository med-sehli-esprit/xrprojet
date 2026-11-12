using UnityEngine;

// Module de la station qui tourne sur lui-même (gravité artificielle).
// Rigidbody cinématique tourné dans FixedUpdate avec MoveRotation (chapitre 3).
[RequireComponent(typeof(Rigidbody))]
public class ModuleRotatif : MonoBehaviour
{
    [SerializeField] private float omega = 24f;   // vitesse de rotation en degrés par seconde (4 tours/min)

    public float Omega => omega;                    // degrés / s
    public float ToursParMinute => omega / 6f;

    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;
    }

    void FixedUpdate()
    {
        rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, 0f, omega * Time.fixedDeltaTime));
    }
}
