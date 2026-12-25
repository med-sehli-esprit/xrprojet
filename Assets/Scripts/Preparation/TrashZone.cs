using UnityEngine;

namespace ChemLab
{
    /// <summary>Detruit les objets jetes et informe le gestionnaire.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class TrashZone : MonoBehaviour
    {
        [SerializeField] private PreparationManager manager;
        public void Configure(PreparationManager preparationManager) { manager = preparationManager; }
        private void OnTriggerEnter(Collider other) => Consume(other);
        // objet lache a l'interieur de la poubelle alors qu'il etait encore tenu (VR)
        private void OnTriggerStay(Collider other) => Consume(other);
        private void Consume(Collider other)
        {
            LabItem item = other.GetComponentInParent<LabItem>();
            if (item == null || item.IsHeld) return;
            if (manager != null) manager.NotifyItemRemoved(item);
            Destroy(item.gameObject);
        }
    }
}
