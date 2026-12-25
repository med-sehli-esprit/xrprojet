using UnityEngine;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Ajoute des reactifs dans des tubes vides et calcule le resultat reellement melange.</summary>
    public sealed class ChemistryDemoStation : Interactable
    {
        public enum DemoType { Indicator, Dilution, PhScale }
        private const float AcidConcentration = 0.1f;
        private const float AcidVolumeMl = 10f;
        [SerializeField] private DemoType demoType;
        public DemoType Type => demoType;
        [SerializeField] private MonoBehaviour statusText;
        [SerializeField] private LiquidContainer targetContainer;
        [SerializeField, Min(0.1f)] private float baseDropMl = 0.5f;
        [SerializeField] private float waterAddedMl;
        [SerializeField] private bool acidAdded;
        [SerializeField] private bool indicatorAdded;
        // serialises : configures par le builder dans l'editeur (sinon perdus au lancement)
        [SerializeField] private ChemistryRoomObjectives roomObjectives;
        [SerializeField] private LiquidContainer[] phSamples;
        private int phScaleIndex = -1;
        private bool completed;

        public override string Invite
        {
            get
            {
                if (completed && demoType != DemoType.PhScale) return "E : vider le tube et recommencer";
                if (demoType == DemoType.Indicator)
                    return !acidAdded ? "E : verser 10 mL de HCl" : !indicatorAdded ? "E : ajouter la phenolphtaleine" : "E : ajouter 0,5 mL de NaOH";
                if (demoType == DemoType.Dilution)
                    return !acidAdded ? "E : verser 10 mL de HCl" : "E : ajouter 10 mL d'eau distillee";
                return "E : preparer l'echantillon suivant dans son tube";
            }
        }

        public void Configure(DemoType type, MonoBehaviour output, LiquidContainer container, ChemistryRoomObjectives objectives, LiquidContainer[] samples = null)
        {
            demoType = type;
            statusText = output;
            targetContainer = container;
            roomObjectives = objectives;
            phSamples = samples;
            ResetDemo();
        }

        public override void Interagir(JoueurInteraction player)
        {
            if (demoType == DemoType.Indicator) AdvanceIndicatorTest();
            else if (demoType == DemoType.Dilution) AdvanceDilution();
            else AdvancePhScale();
        }

        private void AdvanceIndicatorTest()
        {
            if (completed) { ResetDemo(); return; }
            if (targetContainer == null) return;
            if (!acidAdded)
            {
                targetContainer.AddAcid(AcidVolumeMl, AcidConcentration);
                acidAdded = true;
                SetStatus("HCl ajoute : 10 mL a 0,10 mol/L. Ajoutez la phenolphtaleine.");
                return;
            }
            if (!indicatorAdded)
            {
                targetContainer.AddIndicatorDrop();
                indicatorAdded = true;
                SetStatus("Indicateur ajoute. Ajoutez la soude par gouttes de 0,5 mL et observez le pH.");
                return;
            }
            targetContainer.AddBase(baseDropMl, AcidConcentration);
            float ph = targetContainer.Ph;
            completed = ph >= 8.2f;
            SetStatus($"Soude ajoutee : {targetContainer.BaseVolumeMl:0.0} mL | pH {ph:0.00}\n" +
                (completed ? "Virage rose observe. Appuyez sur E pour recommencer." : "La solution reste incolore. Continuez goutte a goutte."));
            if (completed && roomObjectives != null) roomObjectives.Complete(ChemistryRoomObjectives.Experiment.Indicator);
        }

        private void AdvanceDilution()
        {
            if (completed) { ResetDemo(); return; }
            if (targetContainer == null) return;
            if (!acidAdded)
            {
                targetContainer.AddAcid(AcidVolumeMl, AcidConcentration);
                acidAdded = true;
                SetStatus("HCl ajoute : 10 mL a 0,10 mol/L. Ajoutez l'eau distillee par portions de 10 mL.");
                return;
            }
            targetContainer.AddDiluent(10f);
            waterAddedMl += 10f;
            float concentration = targetContainer.AcidConcentration;
            float ph = targetContainer.Ph;
            completed = waterAddedMl >= 90f;
            SetStatus($"Eau ajoutee : {waterAddedMl:0} mL | c = {concentration:0.000} mol/L | pH = {ph:0.00}\n" +
                (completed ? "Dilution au dixieme terminee. Appuyez sur E pour recommencer." : "Conservation de la matiere : c1 x V1 = c2 x V2."));
            if (completed && roomObjectives != null) roomObjectives.Complete(ChemistryRoomObjectives.Experiment.Dilution);
        }

        private void AdvancePhScale()
        {
            if (phSamples == null || phSamples.Length < 3) return;
            phScaleIndex = (phScaleIndex + 1) % 3;
            LiquidContainer sample = phSamples[phScaleIndex];
            if (sample == null) return;
            sample.ResetContents();
            sample.AddAcid(AcidVolumeMl, AcidConcentration);
            string description;
            if (phScaleIndex == 0) description = "Echantillon acide : HCl seul.";
            else if (phScaleIndex == 1)
            {
                sample.AddBase(10f, AcidConcentration);
                description = "Echantillon neutre : quantites egales de HCl et de NaOH.";
            }
            else
            {
                sample.AddBase(20f, AcidConcentration);
                description = "Echantillon basique : NaOH en exces.";
                completed = true;
            }
            SetStatus($"Comparaison des pH : {description}\npH theorique : {sample.Ph:0.00} / 14");
            if (completed && roomObjectives != null) roomObjectives.Complete(ChemistryRoomObjectives.Experiment.PhScale);
        }

        private void ResetDemo()
        {
            waterAddedMl = 0f;
            acidAdded = false;
            indicatorAdded = false;
            completed = false;
            phScaleIndex = -1;
            if (targetContainer != null) targetContainer.ResetContents();
            if (phSamples != null) foreach (LiquidContainer sample in phSamples) if (sample != null) sample.ResetContents();
            if (statusText == null) return;
            if (demoType == DemoType.Indicator) SetStatus("Tube vide : ajoutez 10 mL de HCl, l'indicateur, puis dosez avec la soude.");
            else if (demoType == DemoType.Dilution) SetStatus("Tube vide : ajoutez 10 mL de HCl, puis diluez avec de l'eau distillee.");
            else SetStatus("Trois tubes vides : preparez les echantillons acide, neutre puis basique.");
        }

        private void SetStatus(string message)
        {
            if (statusText is ChemistryReadout readout) readout.SetText(message);
            else if (statusText is Text legacyText) legacyText.text = message;
        }
    }
}
