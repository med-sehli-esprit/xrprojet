using UnityEngine;

// Mesure le temps de chute d'un objet jusqu'au premier contact (OnCollisionEnter).
public class ObjetChute : MonoBehaviour
{
    public bool Touche { get; private set; }
    public float TempsChute { get; private set; }

    private float tDepart;

    void Start()
    {
        tDepart = Time.time;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (Touche) return;
        Touche = true;
        TempsChute = Time.time - tDepart;
    }
}
