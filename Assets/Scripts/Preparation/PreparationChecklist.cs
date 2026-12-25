using UnityEngine;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Affiche l'etat de chaque prerequis sur une fiche de preparation.</summary>
    public sealed class PreparationChecklist : MonoBehaviour
    {
        [SerializeField] private Text checklistText;
        [SerializeField] private RequirementSocket[] sockets = System.Array.Empty<RequirementSocket>();
        public void Configure(Text text, RequirementSocket[] requirements) { checklistText = text; sockets = requirements; Refresh(); }
        public void Refresh()
        {
            if (checklistText == null) return;
            System.Text.StringBuilder builder = new System.Text.StringBuilder("FICHE DE PREPARATION\n\nSECURITE\n");
            foreach (RequirementSocket socket in sockets)
                if (socket != null && PreparationManager.IsSafetyItem(socket.ExpectedItem)) AppendSocket(builder, socket);
            builder.Append("\nMATERIEL\n");
            foreach (RequirementSocket socket in sockets)
                if (socket != null && !PreparationManager.IsSafetyItem(socket.ExpectedItem) &&
                    socket.ExpectedItem != ItemId.HCl && socket.ExpectedItem != ItemId.NaOH && socket.ExpectedItem != ItemId.Phenolphthalein)
                    AppendSocket(builder, socket);
            builder.Append("\nREACTIFS\n");
            foreach (RequirementSocket socket in sockets)
                if (socket != null && (socket.ExpectedItem == ItemId.HCl || socket.ExpectedItem == ItemId.NaOH || socket.ExpectedItem == ItemId.Phenolphthalein))
                    AppendSocket(builder, socket);
            SolutionRecord record = SolutionRecord.Instance;
            if (record != null)
            {
                builder.Append("\nSOLUTIONS ET INSTRUMENTS\n");
                builder.Append(record.NaOHPrepared ? "[x] " : "[ ] ").AppendLine("Solution NaOH preparee et etiquetee");
                builder.Append(record.BuretteReady ? "[x] " : "[ ] ").AppendLine("Burette rincee, remplie, zero ajuste");
                builder.Append(record.PhMeterReady ? "[x] " : "[ ] ").AppendLine("pH-metre etalonne (pH 7 et 4)");
            }
            checklistText.text = builder.ToString();
        }
        private static void AppendSocket(System.Text.StringBuilder builder, RequirementSocket socket)
        { builder.Append(socket.IsValid ? "[x] " : "[ ] ").AppendLine(socket.Label); }
    }
}
