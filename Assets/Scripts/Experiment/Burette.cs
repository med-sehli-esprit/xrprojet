using UnityEngine;

namespace ChemLab
{
    /// <summary>Relie une burette au contenant cible.</summary>
    public sealed class Burette : MonoBehaviour
    {
        [SerializeField] private Transform tip;
        [SerializeField] private Droplet dropletPrefab;
        [SerializeField] private LiquidContainer target;
        [SerializeField] private float baseConcentration = 0.1f;
        [SerializeField] private float volumeMl = 50f;
        [SerializeField] private Transform level;          // colonne de solution visible dans le tube (facultative)
        [SerializeField] private float levelTopY, levelBottomY;
        public LiquidContainer Target => target;
        public float RemainingMl => volumeMl;
        /// <summary>Concentration reelle de la solution chargee (fournie par la preparation).</summary>
        public void SetConcentration(float concentration) { if (concentration > 0f) baseConcentration = concentration; }
        public void Refill(float amountMl) { volumeMl = Mathf.Clamp(amountMl, 0f, 50f); UpdateLevel(); }
        public bool Dispense(float amountMl)
        {
            if (dropletPrefab == null || tip == null || target == null || volumeMl <= 0) return false;
            float amount = Mathf.Min(amountMl, volumeMl); volumeMl -= amount; UpdateLevel();
            Droplet drop = Instantiate(dropletPrefab, tip.position, Quaternion.identity);
            drop.Activate();
            drop.Configure(ItemId.NaOH, amount, baseConcentration);
            Rigidbody body = drop.GetComponent<Rigidbody>(); if (body != null) body.linearVelocity = Vector3.down * 0.25f;
            return true;
        }
        public void Configure(Transform outlet, Droplet prefab, LiquidContainer container) { tip = outlet; dropletPrefab = prefab; target = container; }
        /// <summary>Colonne (cylindre, repere local) : haut = 0 mL, bas = 50 mL ecoules.</summary>
        public void ConfigureLevel(Transform column, float topLocalY, float bottomLocalY) { level = column; levelTopY = topLocalY; levelBottomY = bottomLocalY; UpdateLevel(); }
        private void Start() { UpdateLevel(); }
        private void UpdateLevel()
        {
            if (level == null) return;
            float top = Mathf.Lerp(levelBottomY, levelTopY, Mathf.Clamp01(volumeMl / 50f));
            float h = Mathf.Max(0.001f, top - levelBottomY);
            level.gameObject.SetActive(volumeMl > 0.01f);
            Vector3 sc = level.localScale; sc.y = h * 0.5f; level.localScale = sc;   // cylindre Unity : 2 unites de haut
            Vector3 lp = level.localPosition; lp.y = levelBottomY + h * 0.5f; level.localPosition = lp;
        }
    }
}
