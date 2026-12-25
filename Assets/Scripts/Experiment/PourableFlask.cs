using UnityEngine;

namespace ChemLab
{
    /// <summary>Verse des gouttes physiques lorsque le flacon est incline.</summary>
    public sealed class PourableFlask : MonoBehaviour
    {
        [SerializeField] private Transform spout;
        [SerializeField] private Droplet dropletPrefab;
        [SerializeField] private ItemId reagent = ItemId.HCl;
        [SerializeField] private float concentration = 0.1f;
        [SerializeField] private float volumeMl = 50f;
        [SerializeField] private float dropVolumeMl = 0.5f;
        [SerializeField] private float fineDropVolumeMl = 0.1f;
        [SerializeField, Range(0f, 180f)] private float pourAngle = 55f;
        [SerializeField] private float maximumDropsPerSecond = 4f;
        private float accumulator;
        public float RemainingMl => volumeMl;
        private void Update()
        {
            if (volumeMl <= 0 || spout == null || dropletPrefab == null) return;
            float angle = Vector3.Angle(transform.up, Vector3.down);
            if (angle < pourAngle) { accumulator = 0; return; }
            float rate = Mathf.Lerp(0.5f, maximumDropsPerSecond, Mathf.InverseLerp(pourAngle, 180f, angle));
            accumulator += Time.deltaTime * rate;
            while (accumulator >= 1f && volumeMl > 0)
            {
                accumulator -= 1f;
                float amount = angle < pourAngle + 18f ? fineDropVolumeMl : dropVolumeMl;
                amount = Mathf.Min(amount, volumeMl); volumeMl -= amount;
                Droplet drop = Instantiate(dropletPrefab, spout.position, Quaternion.identity);
                drop.Configure(reagent, amount, concentration);
                Rigidbody body = drop.GetComponent<Rigidbody>();
                if (body != null) body.linearVelocity = spout.forward * 0.4f + Vector3.down * 0.3f;
            }
        }
        public void Configure(ItemId id, float molarity, float startingVolume, Transform pourPoint, Droplet prefab)
        { reagent = id; concentration = molarity; volumeMl = startingVolume; spout = pourPoint; dropletPrefab = prefab; }
    }
}
