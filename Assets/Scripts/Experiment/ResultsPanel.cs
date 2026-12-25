using UnityEngine;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Presente les mesures et la concentration estimee.</summary>
    public sealed class ResultsPanel : MonoBehaviour
    {
        [SerializeField] private Text resultText;
        /// <summary>Dernier bilan affiche (repris dans le HUD du joueur, le tableau mural etant loin de la paillasse).</summary>
        public string LastSummary { get; private set; } = string.Empty;
        public void Show(float measuredVeqMl, float calculated, float actual, float relativeError, string details = null)
        {
            LastSummary = $"Veq mesure : {measuredVeqMl:0.00} mL\nConcentration calculee : {calculated:0.000} mol/L\nValeur reelle : {actual:0.000} mol/L\nErreur relative : {relativeError:0.00} %" + (string.IsNullOrEmpty(details) ? string.Empty : "\n" + details);
            if (resultText != null) resultText.text = $"Resultats\nVeq mesure : {measuredVeqMl:0.00} mL\nConcentration calculee : {calculated:0.000} mol/L\nValeur reelle : {actual:0.000} mol/L\nErreur relative : {relativeError:0.00} %"
                + (string.IsNullOrEmpty(details) ? string.Empty : "\n" + details);
            gameObject.SetActive(true);
        }
        public void Hide() { gameObject.SetActive(false); }
        public void Configure(Text label) { resultText = label; }
    }
}
