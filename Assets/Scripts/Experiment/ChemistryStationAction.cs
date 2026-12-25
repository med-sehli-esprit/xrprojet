using UnityEngine;

namespace ChemLab
{
    /// <summary>Relie une interaction E de la station a une etape chimique.</summary>
    public sealed class ChemistryStationAction : Interactable
    {
        public enum ActionType { AddAcid, AddIndicator, FillBurette, ValidateSetup, ConfirmVirage, Restart, ResetPreparation, ExportCsv }
        [SerializeField] private ActionType action;
        public ActionType Type => action;
        [SerializeField] private ExperimentController experiment;
        [SerializeField] private PreparationManager preparation;
        [SerializeField] private MagneticStirrer stirrer;
        public override string Invite => "E : " + ActionLabel(action) + (experiment != null && preparation != null && preparation.State == PreparationManager.LabState.Running ? "\nEtape : " + experiment.CurrentInstruction : string.Empty);
        public override bool Disponible
        {
            get
            {
                if (action == ActionType.ResetPreparation || action == ActionType.ExportCsv) return true;
                if (action == ActionType.Restart)
                    return preparation == null || preparation.State == PreparationManager.LabState.Running || preparation.State == PreparationManager.LabState.Finished;
                return preparation == null || preparation.State == PreparationManager.LabState.Running;
            }
        }
        public void Configure(ActionType type, ExperimentController controller, PreparationManager manager, MagneticStirrer magneticStirrer)
        { action = type; experiment = controller; preparation = manager; stirrer = magneticStirrer; }
        public override void Interagir(JoueurInteraction player)
        {
            if (experiment == null) return;
            switch (action)
            {
                case ActionType.AddAcid: experiment.AddAcidSample(); break;
                case ActionType.AddIndicator: experiment.AddIndicatorSample(); break;
                case ActionType.FillBurette: experiment.FillBuretteForDemonstration(40f); break;
                case ActionType.ValidateSetup:
                    if (stirrer != null) stirrer.SetOn(true);
                    experiment.NotifyPlacedAndStirring(true, stirrer != null && stirrer.IsOn);
                    break;
                case ActionType.ConfirmVirage:
                    experiment.ConfirmColorChange();
                    ResultsPanel panel = FindFirstObjectByType<ResultsPanel>(FindObjectsInactive.Include);
                    if (panel != null && panel.gameObject.activeSelf && player != null && player.Interface != null)
                        player.Interface.AfficherResultat("Titrage HCl / NaOH", panel.LastSummary);
                    else if (player != null && player.Interface != null)
                        player.Interface.Message("Pas de virage persistant : la solution n'est pas encore rose (pH < 8,2). Continuez le titrage.", 4f);
                    break;
                case ActionType.Restart: experiment.Restart(); break;
                case ActionType.ResetPreparation: if (preparation != null) preparation.ResetPreparation(); break;
                case ActionType.ExportCsv: Debug.Log("CSV : " + experiment.ExportCsv()); break;
            }
        }
        private static string ActionLabel(ActionType type)
        {
            switch (type)
            {
                case ActionType.AddAcid: return "verser 20 mL de HCl";
                case ActionType.AddIndicator: return "ajouter la phenolphtaleine";
                case ActionType.FillBurette: return "installer la burette preparee (poste 07) sur le support";
                case ActionType.ValidateSetup: return "placer l'erlenmeyer et demarrer l'agitateur";
                case ActionType.ConfirmVirage: return "confirmer le virage";
                case ActionType.Restart: return "recommencer le titrage";
                case ActionType.ResetPreparation: return "reinitialiser la preparation";
                default: return "exporter les donnees CSV";
            }
        }
    }
}
