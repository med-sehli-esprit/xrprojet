using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Robot assistant : va ramasser les balles tombées (AI Navigation).
// Les balles tombent sur la table : le robot ne peut pas monter dessus,
// il va donc au point du NavMesh le plus proche de la balle (au bord de la table).
[RequireComponent(typeof(NavMeshAgent))]
public class RobotCollecteur : MonoBehaviour
{
    [SerializeField] private float distanceRamassage = 2.5f; // distance horizontale pour "attraper" la balle

    private NavMeshAgent agent;
    private Queue<Transform> ballesARamasser = new Queue<Transform>();
    private Transform cible;
    private Vector3 positionDepart;
    private bool retourEnCours = false;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
    }

    void Start()
    {
        positionDepart = transform.position;
    }

    // Appelée par GestionGravite quand une balle touche la table ou le sol
    public void AjouterBalle(Transform balle)
    {
        ballesARamasser.Enqueue(balle);
    }

    void Update()
    {
        // Prendre la balle suivante (elle a pu être détruite entre-temps, d'où le test null)
        while (cible == null && ballesARamasser.Count > 0)
        {
            cible = ballesARamasser.Dequeue();
            if (cible != null) AllerVers(cible.position);
        }

        if (cible != null)
        {
            retourEnCours = false;
            if (EstArrive())
            {
                Debug.Log("Robot : balle ramassée");
                Destroy(cible.gameObject);
                cible = null;
            }
        }
        else if (!retourEnCours)
        {
            // Plus rien à ramasser : retour à la position de départ
            agent.SetDestination(positionDepart);
            retourEnCours = true;
        }
    }

    // Cherche le point du NavMesh le plus proche de la balle et y envoie le robot
    private void AllerVers(Vector3 positionBalle)
    {
        NavMeshHit point;
        if (NavMesh.SamplePosition(positionBalle, out point, 3f, NavMesh.AllAreas))
            agent.SetDestination(point.position);
        else
            agent.SetDestination(positionBalle);
    }

    private bool EstArrive()
    {
        // Distance horizontale entre le robot et la balle (on ignore la hauteur de la table)
        Vector3 ecart = cible.position - transform.position;
        ecart.y = 0f;
        if (ecart.magnitude <= distanceRamassage) return true;

        // Ou bien : le robot est au bout de son chemin (il ne peut pas aller plus près)
        return !agent.pathPending && agent.remainingDistance <= agent.stoppingDistance;
    }
}
