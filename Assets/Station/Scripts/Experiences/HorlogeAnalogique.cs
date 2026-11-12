using UnityEngine;

// Horloge murale : ses aiguilles tournent (Transform) selon un temps donné par l'expérience.
// L'axe de rotation est la normale du cadran, trouvée automatiquement à partir du modèle 3D.
public class HorlogeAnalogique : MonoBehaviour
{
    [SerializeField] private Transform aiguilleHeures;
    [SerializeField] private Transform aiguilleMinutes;
    [SerializeField] private Transform aiguilleSecondes;
    [SerializeField] private MeshFilter cadran;          // le disque du cadran (son axe le plus fin = la normale)
    [SerializeField] private bool sensInverse;

    // Temps affiché, en secondes (l'expérience le fait avancer à sa vitesse)
    public double Temps { get; set; }

    private Vector3 axeH, axeM, axeS;
    private Quaternion rotH, rotM, rotS;

    void Start()
    {
        // Normale du cadran en coordonnées monde
        Vector3 taille = cadran.sharedMesh.bounds.size;
        Vector3 axeLocal = taille.x <= taille.y && taille.x <= taille.z ? Vector3.right
                         : (taille.y <= taille.z ? Vector3.up : Vector3.forward);
        Vector3 normale = cadran.transform.TransformDirection(axeLocal).normalized;

        Preparer(aiguilleHeures, normale, out axeH, out rotH);
        Preparer(aiguilleMinutes, normale, out axeM, out rotM);
        Preparer(aiguilleSecondes, normale, out axeS, out rotS);
    }

    private static void Preparer(Transform aiguille, Vector3 normale, out Vector3 axe, out Quaternion rot)
    {
        axe = aiguille.parent != null ? aiguille.parent.InverseTransformDirection(normale) : normale;
        rot = aiguille.localRotation;
    }

    void LateUpdate()
    {
        double t = Temps;
        float s = Mathf.Floor((float)(t % 60.0)) * 6f;           // la trotteuse avance seconde par seconde
        float m = (float)(t / 60.0 % 60.0) * 6f;
        float h = (float)(t / 3600.0 % 12.0) * 30f;
        float sens = sensInverse ? 1f : -1f;

        aiguilleSecondes.localRotation = Quaternion.AngleAxis(sens * s, axeS) * rotS;
        aiguilleMinutes.localRotation = Quaternion.AngleAxis(sens * m, axeM) * rotM;
        aiguilleHeures.localRotation = Quaternion.AngleAxis(sens * h, axeH) * rotH;
    }
}
