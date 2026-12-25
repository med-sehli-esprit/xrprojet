using UnityEngine;

namespace ChemLab
{
    /// <summary>Goutte physique qui reagit avec la zone de remplissage.</summary>
    [RequireComponent(typeof(Rigidbody), typeof(SphereCollider))]
    public sealed class Droplet : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float volumeMl = 0.5f;
        [SerializeField] private ItemId reagent = ItemId.NaOH;
        [SerializeField] private float concentration = 0.1f;
        public void Configure(ItemId reagentId, float volume, float molarity) { reagent = reagentId; volumeMl = Mathf.Max(0.01f, volume); concentration = Mathf.Max(0f, molarity); }
        public void Activate() { gameObject.SetActive(true); }
        private void OnTriggerEnter(Collider other)
        {
            LiquidContainer container = other.GetComponentInParent<LiquidContainer>();
            if (container == null) return;
            if (reagent == ItemId.HCl) container.AddAcid(volumeMl, concentration);
            else if (reagent == ItemId.NaOH) container.AddBase(volumeMl, concentration);
            else if (reagent == ItemId.Phenolphthalein) container.AddIndicatorDrop();
            Destroy(gameObject);
        }
        private void OnCollisionEnter(Collision collision) { Destroy(gameObject, 2f); }
    }
}
