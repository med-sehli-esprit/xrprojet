using UnityEngine;

// Tourne l'objet vers la caméra (horloge de la planète, toujours lisible).
public class FaceCamera : MonoBehaviour
{
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;
        Vector3 d = transform.position - cam.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(d);
    }
}
