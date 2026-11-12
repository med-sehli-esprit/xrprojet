using UnityEngine;

// Balle lâchée : mesure son temps de chute (collision avec la table) et son passage au capteur (trigger).
public class Balle : MonoBehaviour
{
    public GestionGravite gestion; // donné par GestionGravite au moment de l'Instantiate

    [SerializeField] private float dureeDeVie = 30f;

    private float tempsDepart;
    private bool aAtterri = false;
    private Renderer rend;

    void Start()
    {
        tempsDepart = Time.time;
        rend = GetComponent<Renderer>();

        // Sécurité : la balle disparaît toute seule si personne ne la ramasse
        Destroy(gameObject, dureeDeVie);
    }

    void OnCollisionEnter(Collision collision)
    {
        // Se déclenche au premier contact : on ne garde que le premier contact avec le sol
        if (!aAtterri && (collision.gameObject.CompareTag("Table") || collision.gameObject.CompareTag("Sol")))
        {
            aAtterri = true;
            float temps = Time.time - tempsDepart;
            ContactPoint contact = collision.contacts[0];
            Debug.Log("Balle sur " + collision.gameObject.name + " après " + temps.ToString("F2") + " s, vitesse d'impact : "
                      + collision.relativeVelocity.magnitude.ToString("F1") + " m/s");
            gestion.BalleAtterrie(this, temps, contact.point.y);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        // Le capteur est une zone traversable (Is Trigger)
        if (other.CompareTag("Capteur"))
        {
            rend.material.color = Color.green;
            gestion.BallePasseCapteur(Time.time - tempsDepart);
            Debug.Log("La balle passe devant le capteur");
        }
    }
}
