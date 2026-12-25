using UnityEngine;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Valide les etapes de la manipulation de titrage.</summary>
    public sealed class ExperimentController : MonoBehaviour
    {
        [SerializeField] private LiquidContainer flask;
        [SerializeField] private Text instructionText;
        [SerializeField] private ResultsPanel results;
        [SerializeField] private CsvExporter exporter;
        [SerializeField] private TitrationGraph graph;
        [SerializeField] private PreparationManager preparation;
        [SerializeField] private BuretteValve buretteValve;
        [SerializeField] private ChemistryRoomObjectives roomObjectives;
        [SerializeField] private float baseConcentration = 0.1f;
        private float actualAcidConcentration;
        private int step;
        private float initialBaseMl;
        private float lastRecordedBaseMl;
        private readonly System.Collections.Generic.List<double> curveVolumes = new System.Collections.Generic.List<double>();
        private readonly System.Collections.Generic.List<double> curvePh = new System.Collections.Generic.List<double>();
        public float ActualAcidConcentration => actualAcidConcentration;
        private SolutionRecord Solutions => preparation != null && preparation.Solutions != null ? preparation.Solutions : SolutionRecord.Instance;
        private float ReadingErrorMl => Solutions != null ? Solutions.ReadingErrorMl : 0f;
        private float MeasuredPh(float truePh) => Solutions != null ? Solutions.MeasuredPh(truePh) : truePh;
        private static readonly string[] Steps = { "1. Verser 20 mL de HCl dans l'erlenmeyer.", "2. Ajouter 2 a 3 gouttes de phenolphtaleine.", "3. Remplir la burette avec 30 a 50 mL de NaOH.", "4. Placer l'erlenmeyer sous la burette et allumer l'agitateur.", "5. Titrer et observer le virage rose.", "6. Cliquez sur J'ai observe le virage pour afficher les resultats." };
        private void Start()
        {
            if (preparation != null) preparation.OnReset += BeginRun;
            BeginRun();
        }
        private void OnDestroy() { if (preparation != null) preparation.OnReset -= BeginRun; }
        public void BeginRun()
        {
            actualAcidConcentration = Random.Range(0.08f, 0.120001f); step = 0;
            if (flask != null) flask.ResetContents(); if (exporter != null) exporter.ResetRows(); if (graph != null) graph.Clear();
            curveVolumes.Clear(); curvePh.Clear();
            if (buretteValve != null) buretteValve.ResetForRun();
            if (results != null) results.Hide(); UpdateInstruction();
        }
        private void Update()
        {
            if (flask == null) return;
            if (step == 0 && flask.AcidVolumeMl >= 19.5f && flask.AcidVolumeMl <= 20.5f) Advance();
            else if (step == 1 && flask.HasIndicator) Advance();
            else if (step >= 4 && flask.BaseVolumeMl - lastRecordedBaseMl >= 0.01f && exporter != null)
            {
                // Volume lu sur la burette (zero et bulle de la preparation) et pH lu sur le pH-metre etalonne
                lastRecordedBaseMl = flask.BaseVolumeMl;
                float readVolume = lastRecordedBaseMl - initialBaseMl + ReadingErrorMl;
                float readPh = MeasuredPh(flask.Ph);
                exporter.AddRow(readVolume, readPh);
                curveVolumes.Add(readVolume); curvePh.Add(readPh);
            }
        }
        public void NotifyBuretteFilled(float volumeMl)
        {
            if (step != 2 || volumeMl < 30f || volumeMl > 50f || buretteValve == null) return;
            SolutionRecord solutions = Solutions;
            if (solutions != null && !solutions.BuretteReady)
            {
                if (instructionText != null) instructionText.text = "La burette n'est pas prete : rincage, remplissage et zero au poste 07.";
                return;
            }
            buretteValve.Fill(volumeMl);
            if (solutions != null) buretteValve.SetConcentration(solutions.BuretteConcentration);
            Advance();
        }
        public void AddAcidSample() { if (flask != null && step == 0) flask.AddAcid(20f, actualAcidConcentration); }
        public void AddIndicatorSample() { if (flask != null && step == 1) { flask.SetIndicator(true); Advance(); } }
        public void FillBuretteForDemonstration(float volumeMl) { NotifyBuretteFilled(volumeMl); }
        public void NotifyPlacedAndStirring(bool placed, bool stirring) { if (step == 3 && placed && stirring) { initialBaseMl = flask != null ? flask.BaseVolumeMl : 0; lastRecordedBaseMl = initialBaseMl; Advance(); } }
        public void ConfirmColorChange()
        {
            if (step < 4 || flask == null || !flask.HasIndicator || flask.Ph < 8.2f) return;
            SolutionRecord solutions = Solutions;
            // L'eleve calcule avec la concentration ecrite sur l'etiquette et le volume lu sur la burette.
            float labelConcentration = solutions != null ? solutions.LabelConcentration : baseConcentration;
            float trueBase = solutions != null ? solutions.BuretteConcentration : baseConcentration;
            float readVeq = flask.BaseVolumeMl - initialBaseMl + ReadingErrorMl;
            float equivalent = (float)ChemistryModel.EquivalentVolumeMl(actualAcidConcentration, 20f, trueBase);
            float calculated = (float)ChemistryModel.CalculateAcidConcentration(labelConcentration, readVeq, 20f);
            float error = (float)ChemistryModel.RelativeErrorPercent(calculated, actualAcidConcentration);
            string details = null;
            if (curveVolumes.Count >= 2)
            {
                float curveVeq = (float)PreparationChemistry.EquivalenceFromCurve(curveVolumes, curvePh);
                details = $"Veq courbe pH (derivee max) : {curveVeq:0.00} mL";
            }
            if (solutions != null)
                details = (details == null ? string.Empty : details + "\n") +
                    $"Preparation : NaOH etiquetee {labelConcentration:0.0000}, reelle {trueBase:0.0000} mol/L, erreur de lecture {ReadingErrorMl:+0.00;-0.00} mL";
            if (results != null) results.Show(readVeq, calculated, actualAcidConcentration, error, details);
            step = Steps.Length; UpdateInstruction(); if (preparation != null) preparation.MarkFinished();
            if (roomObjectives != null) roomObjectives.Complete(ChemistryRoomObjectives.Experiment.Titration);
            Debug.Log($"Veq theorique : {equivalent:0.00} mL");
        }
        public void Restart()
        {
            if (preparation != null && preparation.State != PreparationManager.LabState.Running && preparation.State != PreparationManager.LabState.Finished) return;
            BeginRun(); if (preparation != null) preparation.RestartExperiment();
        }
        public void Configure(LiquidContainer target, Text instructions, ResultsPanel resultPanel, CsvExporter csv, TitrationGraph titrationGraph, PreparationManager preparationManager)
        { flask = target; instructionText = instructions; results = resultPanel; exporter = csv; graph = titrationGraph; preparation = preparationManager; UpdateInstruction(); }
        public void ConfigureBurette(BuretteValve valve) { buretteValve = valve; }
        public void ConfigureRoomObjectives(ChemistryRoomObjectives objectives) { roomObjectives = objectives; }
        public string ExportCsv() => exporter != null ? exporter.Export() : "Export impossible : aucun exporteur CSV.";
        /// <summary>Etape en cours, affichee dans l'invite des boutons du poste (le tableau mural est loin de la paillasse).</summary>
        public int StepIndex => step;
        public int StepCount => Steps.Length;
        /// <summary>Phenolphtaleine rose : il faut fermer le robinet et confirmer le virage.</summary>
        public bool ColorChanged => flask != null && flask.HasIndicator && flask.Ph >= 8.2f;
        public string CurrentInstruction => step < Steps.Length ? Steps[step] : "Titrage termine.";
        private void Advance() { step = Mathf.Min(step + 1, Steps.Length - 1); UpdateInstruction(); }
        private void UpdateInstruction() { if (instructionText != null) instructionText.text = step < Steps.Length ? Steps[step] : "Titrage termine."; }
    }
}
