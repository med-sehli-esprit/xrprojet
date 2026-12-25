using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Poste 08 : etalonnage du pH-metre avec les solutions tampons pH 7 puis pH 4,
    /// en rincant l'electrode a l'eau distillee entre chaque solution.
    /// Un pH-metre non etalonne fausse toute la courbe du titrage pH-metrique.
    /// </summary>
    public sealed class PhMeterCalibrationStation : PreparationStation
    {
        public enum Step { RinseElectrode, Buffer7, Buffer4 }

        [SerializeField] private Transform probe;
        [SerializeField] private Transform rinsePoint;
        [SerializeField] private Transform buffer7Point;
        [SerializeField] private Transform buffer4Point;

        private bool electrodeClean;
        private Vector3 restPosition;
        private Vector3 probeTarget;
        private bool hasRest;

        public override string Title => "pH-metre";
        public override bool IsComplete => record != null && record.PhMeterReady;

        public void ConfigureVisuals(Transform electrode, Transform rinse, Transform buffer7, Transform buffer4)
        {
            probe = electrode; rinsePoint = rinse; buffer7Point = buffer7; buffer4Point = buffer4;
        }

        protected override void Start()
        {
            if (probe != null) { restPosition = probe.position; probeTarget = restPosition; hasRest = true; }
            base.Start();
        }

        public override bool CanPerform(int step)
        {
            if (record == null || record.PhMeterReady) return false;
            switch ((Step)step)
            {
                case Step.RinseElectrode: return !electrodeClean;
                case Step.Buffer7: return !record.Calibrated7;
                case Step.Buffer4: return record.Calibrated7 && !record.Calibrated4;
                default: return false;
            }
        }

        public override string Label(int step)
        {
            switch ((Step)step)
            {
                case Step.RinseElectrode: return "rincer l'electrode a l'eau distillee";
                case Step.Buffer7: return "plonger l'electrode dans le tampon pH 7 et etalonner";
                default: return "plonger l'electrode dans le tampon pH 4 et etalonner";
            }
        }

        public override void Perform(int step, JoueurInteraction player)
        {
            if (!CanPerform(step)) return;
            switch ((Step)step)
            {
                case Step.RinseElectrode:
                    electrodeClean = true; MoveProbe(rinsePoint);
                    Show("Electrode rincee\nEssuyez-la doucement sans frotter");
                    return;
                case Step.Buffer7:
                    Calibrate(7, buffer7Point, player);
                    return;
                case Step.Buffer4:
                    Calibrate(4, buffer4Point, player);
                    return;
            }
        }

        private void Calibrate(int bufferPh, Transform point, JoueurInteraction player)
        {
            MoveProbe(point);
            float before = record.MeasuredPh(bufferPh);
            bool clean = electrodeClean;
            record.RecordCalibration(bufferPh, clean);
            electrodeClean = false;
            if (!clean) Say(player, "Electrode non rincee : le tampon precedent a contamine la mesure.");
            string next = bufferPh == 7 ? "Rincez l'electrode puis passez au tampon pH 4" : "pH-metre etalonne : pret pour le titrage";
            Show($"Tampon pH {bufferPh} : lu {before:0.00} -> corrige {record.MeasuredPh(bufferPh):0.00}\n{next}");
            if (record.PhMeterReady && objectives != null) objectives.Complete(ChemistryRoomObjectives.Experiment.PhMeterCalibration);
        }

        private void MoveProbe(Transform point)
        {
            if (point != null) probeTarget = point.position;
        }

        protected override void ResetStation()
        {
            electrodeClean = false;
            if (hasRest) probeTarget = restPosition;
            Show("pH-metre non etalonne\nRincez l'electrode, puis tampon pH 7, puis tampon pH 4");
        }

        private void Update()
        {
            if (probe != null && hasRest) probe.position = Vector3.MoveTowards(probe.position, probeTarget, 0.8f * Time.deltaTime);
        }
    }
}
