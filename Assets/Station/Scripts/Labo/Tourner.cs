using UnityEngine;

// Rotation continue d'un objet de décor (planètes holographiques, anneaux...).
public class Tourner : MonoBehaviour
{
    [SerializeField] private Vector3 vitesse = new Vector3(0f, 15f, 0f);   // degrés par seconde
    [SerializeField] private Space espace = Space.Self;

    void Update()
    {
        transform.Rotate(vitesse * Time.deltaTime, espace);
    }
}
