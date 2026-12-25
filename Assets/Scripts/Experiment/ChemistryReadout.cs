using UnityEngine;
using UnityEngine.UIElements;

namespace ChemLab
{
    /// <summary>Affiche un titre et un resultat avec le style des ecrans de la station.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class ChemistryReadout : MonoBehaviour
    {
        [SerializeField] private string panelTitle;
        [SerializeField, TextArea(2, 5)] private string currentText;
        private Label titleLabel;
        private Label valueLabel;
        private Label measureLabel;

        public void Configure(string title)
        {
            panelTitle = title;
            Refresh();
        }

        public void SetText(string text)
        {
            currentText = text ?? string.Empty;
            Refresh();
        }

        private void Start()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null) return;
            titleLabel = root.Q<Label>("titre");
            valueLabel = root.Q<Label>("valeur");
            measureLabel = root.Q<Label>("mesure");
            Refresh();
        }

        private void Refresh()
        {
            if (titleLabel != null) titleLabel.text = panelTitle ?? string.Empty;
            if (valueLabel == null || measureLabel == null) return;

            int lineBreak = string.IsNullOrEmpty(currentText) ? -1 : currentText.IndexOf('\n');
            if (lineBreak < 0)
            {
                valueLabel.text = currentText ?? string.Empty;
                measureLabel.text = string.Empty;
            }
            else
            {
                valueLabel.text = currentText.Substring(0, lineBreak);
                measureLabel.text = currentText.Substring(lineBreak + 1);
            }
        }
    }
}
