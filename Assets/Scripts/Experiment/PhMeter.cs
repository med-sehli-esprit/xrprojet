using UnityEngine;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Affiche le pH mesure et le conseil d'agitation.</summary>
    public sealed class PhMeter : MonoBehaviour
    {
        [SerializeField] private LiquidContainer container;
        [SerializeField] private MagneticStirrer stirrer;
        [SerializeField] private Text display;
        [SerializeField] private float slowResponse = 0.8f;
        [SerializeField] private float fastResponse = 8f;
        private float shownPh = 7f;
        private void Update()
        {
            if (container == null || display == null) return;
            float speed = stirrer != null && stirrer.IsOn ? fastResponse : slowResponse;
            // Le pH affiche depend de l'etalonnage fait pendant la preparation (poste 08).
            float measured = SolutionRecord.Instance != null ? SolutionRecord.Instance.MeasuredPh(container.Ph) : container.Ph;
            shownPh = Mathf.Lerp(shownPh, measured, 1f - Mathf.Exp(-speed * Time.deltaTime));
            display.text = $"pH : {shownPh:0.00}" + (stirrer != null && !stirrer.IsOn ? "\nPensez a agiter" : "");
        }
        public float DisplayedPh => shownPh;
        public void Configure(LiquidContainer liquid, MagneticStirrer agitator, Text label) { container = liquid; stirrer = agitator; display = label; }
    }
}
