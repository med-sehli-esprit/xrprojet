using UnityEngine;

// Fait tourner la planète sur elle-même (transformation géométrique : rotation).
public class RotationPlanete : MonoBehaviour
{
    [SerializeField] private float vitesseRotation = 30f;

    void Update()
    {
        transform.Rotate(0, vitesseRotation * Time.deltaTime, 0);
    }
}
