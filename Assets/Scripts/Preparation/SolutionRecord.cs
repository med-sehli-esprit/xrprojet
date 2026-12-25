using System;
using System.Text;
using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Fiche de preparation : contrat entre la preparation (solutions, burette, pH-metre)
    /// et les experiences chimiques. La preparation y ecrit ce qui a ete reellement fait,
    /// les experiences y lisent les concentrations et les erreurs de mesure qui en decoulent.
    /// </summary>
    public sealed class SolutionRecord : MonoBehaviour
    {
        public const float NominalConcentration = 0.10f;
        public const float FlaskVolumeMl = 100f;
        private const float UncalibratedOffset = 0.35f;
        private const float UncalibratedSlope = 0.94f;
        private const float ContaminationOffset = 0.06f;

        public static SolutionRecord Instance { get; private set; }
        public event Action Changed;
        public event Action Cleared;

        // Solution de NaOH
        public bool NaOHPrepared { get; private set; }
        public float DisplayedMassG { get; private set; }
        public float PureNaOHMassG { get; private set; }
        public float FinalVolumeMl { get; private set; } = FlaskVolumeMl;
        public float LabelConcentration => NaOHPrepared ? (float)PreparationChemistry.ConcentrationFromMass(DisplayedMassG, FlaskVolumeMl) : NominalConcentration;
        public float ActualConcentration => NaOHPrepared ? (float)PreparationChemistry.ConcentrationFromMass(PureNaOHMassG, FinalVolumeMl) : NominalConcentration;

        // Burette
        public bool BuretteRinsedWithWater { get; private set; }
        public bool BuretteRinsedWithSolution { get; private set; }
        public bool BuretteFilled { get; private set; }
        public bool BubblePurged { get; private set; }
        public bool ZeroAdjusted { get; private set; }
        public float ZeroOffsetMl { get; private set; }
        public bool BuretteReady => BuretteFilled && ZeroAdjusted;
        public float BuretteConcentration => (float)PreparationChemistry.BuretteConcentration(ActualConcentration, BuretteRinsedWithSolution);
        /// <summary>Erreur ajoutee a toute lecture de volume delivre (zero mal ajuste + bulle).</summary>
        public float ReadingErrorMl => ZeroOffsetMl + (BubblePurged ? 0f : (float)PreparationChemistry.BubbleErrorMl);

        // pH-metre
        public bool Calibrated7 { get; private set; }
        public bool Calibrated4 { get; private set; }
        public float PhOffset { get; private set; } = UncalibratedOffset;
        public float PhSlope { get; private set; } = UncalibratedSlope;
        public bool PhMeterReady => Calibrated7 && Calibrated4;

        public bool AllReady => NaOHPrepared && BuretteReady && PhMeterReady;

        private void Awake() { Instance = this; }
        private void OnDestroy() { if (Instance == this) Instance = null; }

        public float MeasuredPh(float truePh) => (float)PreparationChemistry.MeasuredPh(truePh, PhOffset, PhSlope);

        public void RecordNaOHSolution(float displayedMassG, float pureMassG, float finalVolumeMl)
        {
            DisplayedMassG = displayedMassG; PureNaOHMassG = pureMassG; FinalVolumeMl = finalVolumeMl; NaOHPrepared = true;
            Notify();
        }

        public void RecordBuretteRinse(bool withSolution)
        {
            if (withSolution) BuretteRinsedWithSolution = true; else BuretteRinsedWithWater = true;
            Notify();
        }

        public void RecordBuretteFilled() { BuretteFilled = true; BubblePurged = false; ZeroAdjusted = false; ZeroOffsetMl = 0f; Notify(); }
        /// <summary>Burette completee apres un zero manque : la bulle deja chassee ne revient pas.</summary>
        public void RecordRefill() { ZeroAdjusted = false; ZeroOffsetMl = 0f; Notify(); }
        public void RecordBubblePurged() { BubblePurged = true; Notify(); }
        public void RecordZero(float trueReadingMl) { ZeroAdjusted = true; ZeroOffsetMl = trueReadingMl; Notify(); }
        public void EmptyBurette() { BuretteFilled = false; BubblePurged = false; ZeroAdjusted = false; ZeroOffsetMl = 0f; Notify(); }

        /// <summary>Etalonnage : pH 7 fixe le decalage, pH 4 fixe la pente. Une electrode non rincee laisse un petit decalage.</summary>
        public void RecordCalibration(int bufferPh, bool electrodeClean)
        {
            float residual = electrodeClean ? 0f : ContaminationOffset;
            if (bufferPh == 7) { Calibrated7 = true; PhOffset = residual; }
            else if (bufferPh == 4) { Calibrated4 = true; PhSlope = 1f; PhOffset += residual; }
            Notify();
        }

        public void ResetAll()
        {
            NaOHPrepared = false; DisplayedMassG = 0f; PureNaOHMassG = 0f; FinalVolumeMl = FlaskVolumeMl;
            BuretteRinsedWithWater = false; BuretteRinsedWithSolution = false;
            EmptyBurette();
            Calibrated7 = false; Calibrated4 = false; PhOffset = UncalibratedOffset; PhSlope = UncalibratedSlope;
            Cleared?.Invoke();
            Notify();
        }

        public string NextStep
        {
            get
            {
                if (!NaOHPrepared) return "Preparer la solution de NaOH (poste 06)";
                if (!BuretteFilled) return "Rincer et remplir la burette (poste 07)";
                if (!ZeroAdjusted) return "Ajuster le zero de la burette (poste 07)";
                if (!Calibrated7) return "Etalonner le pH-metre avec le tampon pH 7 (poste 08)";
                if (!Calibrated4) return "Etalonner le pH-metre avec le tampon pH 4 (poste 08)";
                return string.Empty;
            }
        }

        public string Summary()
        {
            StringBuilder b = new StringBuilder();
            b.Append(NaOHPrepared
                ? $"NaOH : m = {DisplayedMassG:0.000} g dans {FlaskVolumeMl:0} mL -> c = {LabelConcentration:0.0000} mol/L"
                : "NaOH : solution non preparee");
            b.Append('\n');
            b.Append(BuretteFilled
                ? $"Burette : rincee {(BuretteRinsedWithSolution ? "a la solution" : BuretteRinsedWithWater ? "a l'eau seulement" : "non")}, bulle {(BubblePurged ? "chassee" : "presente")}, zero {(ZeroAdjusted ? "ajuste" : "a faire")}"
                : "Burette : vide");
            b.Append(" | pH-metre : ").Append(PhMeterReady ? "etalonne (pH 7 et 4)" : Calibrated7 ? "pH 7 seulement" : "non etalonne");
            return b.ToString();
        }

        private void Notify() { Changed?.Invoke(); }
    }
}
