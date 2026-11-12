using UnityEngine;

// Applique la gravité de la zone où se trouve l'objet (chapitre 3 : AddForce dans FixedUpdate).
// La gravité globale de Unity est désactivée sur ce Rigidbody : c'est nous qui l'appliquons.
// Le frottement de l'air (Drag) dépend de la zone : dans le vide, plume et marteau tombent ensemble.
[RequireComponent(typeof(Rigidbody))]
public class ChampGravite : MonoBehaviour
{
    [SerializeField] private float dragDansAir = 0.05f;   // plume : grand, marteau : presque nul

    public float GraviteActuelle { get; private set; } = ZoneGravite.GraviteStation;

    private Rigidbody rb;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
    }

    void FixedUpdate()   // TOUJOURS FixedUpdate pour la physique
    {
        if (rb.isKinematic) return;

        GraviteActuelle = ZoneGravite.GraviteEn(rb.position);
        rb.linearDamping = dragDansAir * ZoneGravite.AirEn(rb.position);

        // Acceleration : même accélération quelle que soit la masse (comme la vraie gravité)
        rb.AddForce(Vector3.down * GraviteActuelle, ForceMode.Acceleration);
    }
}
