using UnityEngine;

namespace ChemLab
{
    /// <summary>Instancie des objets a la demande, avec un stock limite.</summary>
    public sealed class ItemDispenser : Interactable
    {
        [SerializeField] private GameObject itemPrefab;
        [SerializeField, Range(0, 3)] private int stock = 3;
        [SerializeField] private Transform spawnPoint;
        public override string Invite => stock > 0 ? "E : prendre " + (itemPrefab != null ? itemPrefab.name : "un flacon") : "Distributeur vide";
        public override bool Disponible => stock > 0 && itemPrefab != null;
        public override void Interagir(JoueurInteraction player)
        {
            if (!Disponible || player == null || player.Anim == null) return;
            Vector3 position = player.Anim.MainDroite != null ? player.Anim.MainDroite.position : transform.position + transform.forward * 0.5f;
            GameObject instance = Instantiate(itemPrefab, position, Quaternion.identity);
            LabItem item = instance.GetComponent<LabItem>(); stock--;
            if (item != null) item.Interagir(player);
        }
        public void Configure(GameObject prefab, Transform point, int initialStock = 3) { itemPrefab = prefab; spawnPoint = point; stock = Mathf.Clamp(initialStock, 0, 3); }
        public LabItem DispenseAt(Vector3 position)
        {
            if (stock <= 0 || itemPrefab == null) return null;
            GameObject instance = Instantiate(itemPrefab, position, Quaternion.identity); stock--;
            return instance.GetComponent<LabItem>();
        }
        public bool Dispense()
        {
            if (stock <= 0 || itemPrefab == null) return false;
            Vector3 position = spawnPoint != null ? spawnPoint.position : transform.position + transform.forward * 0.5f;
            Instantiate(itemPrefab, position, Quaternion.identity); stock--; return true;
        }
    }
}
