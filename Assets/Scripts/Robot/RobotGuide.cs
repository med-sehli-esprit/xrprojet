using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Robot guide avec patrouille et destination d'aide.</summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class RobotGuide : MonoBehaviour
    {
        [SerializeField] private Transform[] patrolPoints = System.Array.Empty<Transform>();
        [SerializeField] private Text speechText;
        [SerializeField] private float arrivalDistance = 1.2f;
        private NavMeshAgent agent;
        private int patrolIndex;
        private bool guiding;
        private void Awake() { agent = GetComponent<NavMeshAgent>(); }
        private void Start() { if (patrolPoints.Length > 0) agent.SetDestination(patrolPoints[0].position); Say("Bonjour, je suis LAB-1. Appuyez sur Aide pour trouver un prerequis."); }
        private void Update()
        {
            if (guiding || patrolPoints.Length == 0 || agent.pathPending || agent.remainingDistance > arrivalDistance) return;
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
            if (patrolPoints[patrolIndex] != null) agent.SetDestination(patrolPoints[patrolIndex].position);
        }
        public void GuideTo(Transform target, string message)
        {
            if (target == null || agent == null || !agent.isOnNavMesh) return;
            Vector3 destination = target.position - target.forward * 1.2f;
            if (NavMesh.SamplePosition(destination, out NavMeshHit hit, 3f, NavMesh.AllAreas)) destination = hit.position;
            agent.SetDestination(destination); guiding = true; Say(message);
        }
        public void Say(string message) { if (speechText != null) speechText.text = message; }
        public void Configure(Transform[] points, Text bubble) { patrolPoints = points ?? System.Array.Empty<Transform>(); speechText = bubble; }
    }
}
