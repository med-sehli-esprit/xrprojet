using System.Collections;
using UnityEngine;

namespace ChemLab
{
    /// <summary>Actualise periodiquement l'inventaire des objets de scene.</summary>
    public sealed class LabInventory : MonoBehaviour
    {
        [SerializeField, Min(0.25f)] private float refreshRateHz = 4f;
        private LabItem[] items = System.Array.Empty<LabItem>();
        public LabItem[] Items => items;
        private void OnEnable() { StartCoroutine(RefreshLoop()); }
        private IEnumerator RefreshLoop()
        {
            var wait = new WaitForSeconds(1f / Mathf.Max(0.25f, refreshRateHz));
            while (true) { items = FindObjectsByType<LabItem>(FindObjectsSortMode.None); yield return wait; }
        }
        public LabItem GetNearestMissing(ItemId id)
        {
            LabItem nearest = null;
            float best = float.PositiveInfinity;
            foreach (LabItem item in items)
            {
                if (item == null || item.Id != id) continue;
                float distance = (item.transform.position - transform.position).sqrMagnitude;
                if (distance < best) { best = distance; nearest = item; }
            }
            return nearest;
        }
        public string GetSummary(int validated, int total) => $"Materiel present : {items.Length}\nPrerequis valides {validated}/{total}";
    }
}
