using UnityEngine;

// Zone autour d'une expérience : quand la scientifique y entre (OnTriggerEnter),
// l'interface affiche en grand le but et les étapes de l'expérience.
[RequireComponent(typeof(BoxCollider))]
public class ZoneConsigne : MonoBehaviour
{
    [SerializeField] private string titre = "Expérience";
    [TextArea(3, 8)]
    [SerializeField] private string etapes = "1. ...";

    void Awake()
    {
        GetComponent<BoxCollider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
            GestionLabo.Instance.Interface.AfficherConsignes(titre, etapes);
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
            GestionLabo.Instance.Interface.CacherConsignes(titre);
    }

    // Pour le cockpit : la navette affiche aussi ses consignes
    public void Afficher() => GestionLabo.Instance.Interface.AfficherConsignes(titre, etapes);
    public void Cacher() => GestionLabo.Instance.Interface.CacherConsignes(titre);
}
