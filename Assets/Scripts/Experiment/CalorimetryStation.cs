using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Experience 09 : chaleur de neutralisation HCl + NaOH dans un calorimetre.
    /// Utilise la solution de NaOH preparee au poste 06 : sa concentration reelle fixe
    /// l'elevation de temperature, sa concentration etiquetee sert au calcul de l'eleve.
    /// </summary>
    public sealed class CalorimetryStation : Interactable
    {
        private const float AcidConcentration = 0.10f;
        private const float VolumeEachMl = 50f;
        private const float RiseTimeConstant = 2.5f;

        [SerializeField] private SolutionRecord record;
        [SerializeField] private ChemistryReadout readout;
        [SerializeField] private ChemistryRoomObjectives objectives;
        [SerializeField] private LiquidContainer calorimeterLiquid;
        [SerializeField] private Transform stirRod;

        private int step;               // 0 vide, 1 acide verse, 2 melange en cours, 3 resultat
        private float initialTemperature;
        private float temperature;
        private float targetRise;
        private float mixTime;
        private float nextDisplay;

        public override string Invite
        {
            get
            {
                switch (step)
                {
                    case 0: return "E : verser 50 mL de HCl 0,10 mol/L et mesurer la temperature initiale";
                    case 1: return record != null && record.NaOHPrepared ? "E : verser 50 mL de la solution de NaOH preparee" : "Solution de NaOH a preparer au poste 06";
                    case 2: return Time.time - mixTime < 8f ? "Agitation... attendez le maximum de temperature" : "E : relever la temperature maximale";
                    default: return "E : vider et rincer le calorimetre";
                }
            }
        }

        public override bool Disponible => step != 1 || (record != null && record.NaOHPrepared);

        public void Configure(SolutionRecord solutionRecord, ChemistryReadout output, ChemistryRoomObjectives roomObjectives, LiquidContainer liquid, Transform rod)
        {
            record = solutionRecord; readout = output; objectives = roomObjectives; calorimeterLiquid = liquid; stirRod = rod;
        }

        private void Start() { ResetRun(); }

        public override void Interagir(JoueurInteraction player)
        {
            switch (step)
            {
                case 0:
                    initialTemperature = 20f + Random.Range(-0.4f, 0.4f);
                    temperature = initialTemperature;
                    if (calorimeterLiquid != null) calorimeterLiquid.AddAcid(VolumeEachMl, AcidConcentration);
                    step = 1;
                    break;
                case 1:
                    if (record == null || !record.NaOHPrepared) return;
                    targetRise = (float)PreparationChemistry.TemperatureRiseK(AcidConcentration, VolumeEachMl, record.ActualConcentration, VolumeEachMl);
                    if (calorimeterLiquid != null) calorimeterLiquid.AddBase(VolumeEachMl, record.ActualConcentration);
                    mixTime = Time.time;
                    step = 2;
                    break;
                case 2:
                    if (Time.time - mixTime < 8f) return;
                    ShowResult();
                    step = 3;
                    return;
                default:
                    ResetRun();
                    return;
            }
            Refresh(true);
        }

        private void ShowResult()
        {
            float measuredRise = Mathf.Round((temperature - initialTemperature) * 100f) / 100f;   // thermometre au 1/100 de degre
            float labelConcentration = record != null ? record.LabelConcentration : SolutionRecord.NominalConcentration;
            float moles = Mathf.Min(AcidConcentration, labelConcentration) * VolumeEachMl / 1000f;
            float enthalpy = (float)PreparationChemistry.EnthalpyFromRise(measuredRise, 2f * VolumeEachMl, moles);
            float error = (float)ChemistryModel.RelativeErrorPercent(enthalpy, PreparationChemistry.NeutralisationEnthalpy);
            if (readout != null)
                readout.SetText($"dT = {measuredRise:0.00} K  ->  DrH = {enthalpy:0.0} kJ/mol\nReference -57,1 kJ/mol | ecart {error:0.0} % (pertes thermiques et preparation)");
            if (objectives != null) objectives.Complete(ChemistryRoomObjectives.Experiment.Calorimetry);
        }

        private void ResetRun()
        {
            step = 0; temperature = 20f; initialTemperature = 20f; targetRise = 0f;
            if (calorimeterLiquid != null) calorimeterLiquid.ResetContents();
            Refresh(true);
        }

        private void Update()
        {
            if (step == 2)
            {
                // Approche exponentielle du maximum : la chaleur se repartit dans le melange
                float t = Time.time - mixTime;
                temperature = initialTemperature + targetRise * (1f - Mathf.Exp(-t / RiseTimeConstant));
                if (stirRod != null) stirRod.Rotate(Vector3.up, 240f * Time.deltaTime, Space.World);
            }
            if (step < 3 && Time.time >= nextDisplay) Refresh(false);
        }

        private void Refresh(bool force)
        {
            nextDisplay = Time.time + 0.25f;
            if (readout == null || step == 3) return;
            string line = step == 0 ? "Calorimetre vide" : step == 1 ? "50 mL de HCl - temperature initiale relevee" : "Melange en cours d'agitation";
            readout.SetText($"Thermometre : {temperature:0.00} degC\n{line}");
        }
    }
}
