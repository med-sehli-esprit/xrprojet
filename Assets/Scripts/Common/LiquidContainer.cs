using UnityEngine;

namespace ChemLab
{
    /// <summary>Contient le liquide et met a jour son volume visuel.</summary>
    public sealed class LiquidContainer : MonoBehaviour
    {
        [SerializeField, Min(1f)] private float capacityMl = 100f;
        [SerializeField] private Transform liquidVisual;
        [SerializeField] private Renderer liquidRenderer;
        [SerializeField] private bool hasIndicator;
        [SerializeField] private float acidConcentration;
        [SerializeField] private float acidVolumeMl;
        [SerializeField] private float baseConcentration = 0.1f;
        [SerializeField] private float baseVolumeMl;
        [SerializeField] private float indicatorDrops;
        [SerializeField, Min(.1f)] private float maximumLiquidHeight = .42f;
        [SerializeField, Min(.1f)] private float visualResponse = 7f;
        private Vector3 initialLiquidScale;
        private Vector3 targetLiquidScale;
        private Vector3 targetLiquidPosition;
        private float liquidBottom;
        private Color targetColor = Color.clear;
        private Material runtimeLiquidMaterial;
        private ReactionAnimation reactionAnimation;
        private bool reactionPlayed;
        public float VolumeMl => acidVolumeMl + baseVolumeMl;
        public float AcidVolumeMl => acidVolumeMl;
        public float BaseVolumeMl => baseVolumeMl;
        public float AcidConcentration => acidConcentration;
        public float Ph => (float)ChemistryModel.CalculatePh(acidConcentration, acidVolumeMl, baseConcentration, baseVolumeMl);
        public bool HasIndicator => hasIndicator;
        private void Awake()
        {
            InitializeVisualState();
            RefreshVisual();
        }
        public void SetIndicator(bool value) { hasIndicator = value; RefreshVisual(); }
        public void ConfigureVisual(Transform visual, Renderer renderer)
        {
            liquidVisual = visual;
            liquidRenderer = renderer;
            InitializeVisualState();
            RefreshVisual();
        }
        private void InitializeVisualState()
        {
            reactionAnimation = GetComponent<ReactionAnimation>();
            if (liquidVisual != null)
            {
                initialLiquidScale = liquidVisual.localScale;
                targetLiquidScale = initialLiquidScale;
                liquidBottom = liquidVisual.localPosition.y - initialLiquidScale.y * .5f;
                targetLiquidPosition = liquidVisual.localPosition;
            }
            runtimeLiquidMaterial = liquidRenderer != null && Application.isPlaying ? liquidRenderer.material : null;
        }
        public void AddIndicatorDrop() { hasIndicator = true; indicatorDrops += 1f; RefreshVisual(); }
        public void AddAcid(float volumeMl, float concentration)
        {
            if (volumeMl <= 0 || VolumeMl >= capacityMl) return;
            float accepted = Mathf.Min(volumeMl, capacityMl - VolumeMl);
            float moles = acidConcentration * acidVolumeMl / 1000f + concentration * accepted / 1000f;
            acidVolumeMl += accepted;
            acidConcentration = acidVolumeMl > 0 ? moles * 1000f / acidVolumeMl : 0;
            RefreshVisual();
        }
        public void AddBase(float volumeMl, float concentration)
        {
            if (volumeMl <= 0 || VolumeMl >= capacityMl) return;
            float accepted = Mathf.Min(volumeMl, capacityMl - VolumeMl);
            baseConcentration = concentration;
            baseVolumeMl += accepted;
            RefreshVisual();
        }
        /// <summary>Ajoute un solvant sans changer la quantite de matiere dissoute.</summary>
        public void AddDiluent(float volumeMl)
        {
            if (volumeMl <= 0 || VolumeMl >= capacityMl) return;
            float accepted = Mathf.Min(volumeMl, capacityMl - VolumeMl);
            float acidMoles = acidConcentration * acidVolumeMl / 1000f;
            acidVolumeMl += accepted;
            acidConcentration = acidVolumeMl > 0f ? acidMoles * 1000f / acidVolumeMl : 0f;
            RefreshVisual();
        }
        public void ResetContents() { acidConcentration = 0; acidVolumeMl = 0; baseVolumeMl = 0; indicatorDrops = 0; hasIndicator = false; reactionPlayed = false; RefreshVisual(); }
        private void Update()
        {
            float blend = 1f - Mathf.Exp(-visualResponse * Time.deltaTime);
            if (liquidVisual != null)
            {
                liquidVisual.localScale = Vector3.Lerp(liquidVisual.localScale, targetLiquidScale, blend);
                liquidVisual.localPosition = Vector3.Lerp(liquidVisual.localPosition, targetLiquidPosition, blend);
            }
            if (runtimeLiquidMaterial != null) runtimeLiquidMaterial.color = Color.Lerp(runtimeLiquidMaterial.color, targetColor, blend);
        }
        private void RefreshVisual()
        {
            if (liquidVisual != null)
            {
                float fill = capacityMl > 0 ? Mathf.Clamp01(VolumeMl / capacityMl) : 0;
                targetLiquidScale = initialLiquidScale;
                targetLiquidScale.y = Mathf.Lerp(.015f, maximumLiquidHeight, fill);
                targetLiquidPosition = liquidVisual.localPosition;
                targetLiquidPosition.y = liquidBottom + targetLiquidScale.y * .5f;
            }
            Color color = Color.clear;
            if (hasIndicator && VolumeMl > 0)
            {
                float ph = Ph;
                if (ph >= 8.2f) color = Color.Lerp(new Color(1f, 0.4f, 0.65f, 0.22f), new Color(1f, 0f, 0.55f, 0.75f), Mathf.InverseLerp(8.2f, 10f, ph));
            }
            targetColor = color;
            if (!reactionPlayed && color.a > .2f)
            {
                reactionPlayed = true;
                if (reactionAnimation != null) reactionAnimation.Play(color);
            }
        }
    }
}
