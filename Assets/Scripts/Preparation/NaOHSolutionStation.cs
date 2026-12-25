using System.Collections;
using UnityEngine;


namespace ChemLab
{
    /// <summary>
    /// Poste 06 : preparation de 100 mL de NaOH a 0,10 mol/L.
    /// Pesee sur balance (NaOH hygroscopique : la masse affichee monte avec l'humidite),
    /// transfert dans la fiole jaugee, ajustement au trait, homogeneisation, etiquetage.
    /// </summary>
    public sealed class NaOHSolutionStation : PreparationStation
    {
        public enum Step { PlaceWatchGlass, Tare, AddNaOH, RemoveNaOH, Transfer, AddWater, AdjustToMark, Homogenize, LabelFlask, Restart }

        private const float WatchGlassMassG = 12.403f;
        private const float HumidityGramsPerSecond = 0.0006f;
        private const float MillimetresPerMl = 13f;   // col etroit de la fiole : 1 mL ~ 13 mm

        [SerializeField] private GameObject watchGlass;
        [SerializeField] private Transform naohPile;
        [SerializeField] private Transform flask;
        [SerializeField] private Transform flaskLiquid;
        [SerializeField] private ChemistryReadout flaskLabel;

        private bool glassOn, tared, transferred, homogenized, labelled, ruined, flipping;
        private float pureMassG, waterAbsorbedG, transferredDisplayG;
        private int volumeTenths;   // volume de la fiole en dixiemes de mL
        private float nextDisplay;
        private Vector3 flaskLiquidScale;
        private Vector3 pileScale;

        public override string Title => "Solution de NaOH";
        public override bool IsComplete => labelled;
        public override string LiveReading
        {
            get
            {
                if (glassOn && !transferred) return $"balance : {DisplayedMassG:0.000} g (cible {TargetMassG:0.000} g)";
                if (transferred && !labelled) return $"fiole : {VolumeMl:0.0} / 100,0 mL";
                return null;
            }
        }
        public override int RecommendedStep
        {
            get
            {
                if (CanPerform((int)Step.Restart)) return (int)Step.Restart;
                if (CanPerform((int)Step.LabelFlask)) return (int)Step.LabelFlask;
                if (CanPerform((int)Step.Homogenize)) return (int)Step.Homogenize;
                if (tared && !transferred && !flipping)
                {
                    float gap = DisplayedMassG - TargetMassG;
                    if (gap < -0.004f) return (int)Step.AddNaOH;
                    if (gap > 0.004f && CanPerform((int)Step.RemoveNaOH)) return (int)Step.RemoveNaOH;
                    return (int)Step.Transfer;
                }
                return base.RecommendedStep;
            }
        }
        private float VolumeMl => volumeTenths / 10f;
        private float TargetMassG => (float)PreparationChemistry.TargetMassG(SolutionRecord.NominalConcentration, SolutionRecord.FlaskVolumeMl);
        private float DisplayedMassG
        {
            get
            {
                if (!glassOn) return 0f;
                float onPlate = transferred ? 0f : pureMassG + waterAbsorbedG;
                return tared ? onPlate : WatchGlassMassG + onPlate;
            }
        }

        public void ConfigureVisuals(GameObject glass, Transform pile, Transform volumetricFlask, Transform liquid, ChemistryReadout label)
        {
            watchGlass = glass; naohPile = pile; flask = volumetricFlask; flaskLiquid = liquid; flaskLabel = label;
        }

        protected override void Start()
        {
            if (flaskLiquid != null) flaskLiquidScale = flaskLiquid.localScale;
            if (naohPile != null) pileScale = naohPile.localScale;
            base.Start();
        }

        public override bool CanPerform(int step)
        {
            if (flipping) return false;
            switch ((Step)step)
            {
                case Step.PlaceWatchGlass: return !glassOn;
                case Step.Tare: return glassOn && !tared;
                case Step.AddNaOH: return tared && !transferred;
                case Step.RemoveNaOH: return tared && !transferred && pureMassG >= 0.01f;
                case Step.Transfer: return tared && !transferred && pureMassG > 0f;
                case Step.AddWater: return transferred && !ruined && volumeTenths < 800;
                case Step.AdjustToMark: return transferred && !ruined && !homogenized && volumeTenths >= 800;
                case Step.Homogenize: return transferred && !ruined && !homogenized && Mathf.Abs(volumeTenths - 1000) <= 1;
                case Step.LabelFlask: return homogenized && !labelled;
                // recommencer seulement si la solution est fausse (trait depasse ou masse hors tolerance) : evite d'effacer un bon travail par erreur
                case Step.Restart: return ruined || (transferred && !labelled && Mathf.Abs(transferredDisplayG - TargetMassG) > 0.01f);
                default: return false;
            }
        }

        public override string Label(int step)
        {
            switch ((Step)step)
            {
                case Step.PlaceWatchGlass: return "poser le verre de montre sur la balance";
                case Step.Tare: return "tarer la balance";
                case Step.AddNaOH: return DisplayedMassG < 0.34f ? "ajouter des pastilles de NaOH (spatule)" : "ajouter une petite quantite de NaOH";
                case Step.RemoveNaOH: return "retirer un peu de NaOH (spatule)";
                case Step.Transfer: return "transferer dans la fiole avec l'entonnoir et rincer le verre de montre";
                case Step.AddWater: return "ajouter de l'eau distillee (pissette) et dissoudre";
                case Step.AdjustToMark: return VolumeMl < 99f ? "completer avec la pissette" : "ajuster au trait de jauge goutte a goutte";
                case Step.Homogenize: return "boucher et retourner la fiole pour homogeneiser";
                case Step.LabelFlask: return "etiqueter la solution";
                default: return ruined ? "jeter la solution et recommencer" : "recommencer la solution";
            }
        }

        public override void Perform(int step, JoueurInteraction player)
        {
            if (!CanPerform(step)) return;
            switch ((Step)step)
            {
                case Step.PlaceWatchGlass:
                    glassOn = true; if (watchGlass != null) watchGlass.SetActive(true);
                    break;
                case Step.Tare:
                    tared = true;
                    break;
                case Step.AddNaOH:
                    pureMassG += DisplayedMassG < 0.34f ? 0.05f : 0.01f;
                    break;
                case Step.RemoveNaOH:
                    pureMassG = Mathf.Max(0f, pureMassG - 0.01f);
                    break;
                case Step.Transfer:
                    transferredDisplayG = DisplayedMassG;
                    transferred = true; volumeTenths = 200;   // eau de rincage du verre de montre
                    if (Mathf.Abs(transferredDisplayG - TargetMassG) > 0.01f)
                        Say(player, $"Masse pesee {transferredDisplayG:0.000} g au lieu de {TargetMassG:0.000} g : la concentration sera differente.");
                    break;
                case Step.AddWater:
                    volumeTenths = Mathf.Min(800, volumeTenths + 200);
                    break;
                case Step.AdjustToMark:
                    volumeTenths += VolumeMl < 95f ? 50 : VolumeMl < 99f ? 10 : 2;
                    if (volumeTenths > 1001)
                    {
                        ruined = true;
                        Say(player, "Trait de jauge depasse : le volume n'est plus connu. La solution est a refaire.");
                    }
                    break;
                case Step.Homogenize:
                    StartCoroutine(FlipFlask());
                    break;
                case Step.LabelFlask:
                    labelled = true;
                    if (record != null) record.RecordNaOHSolution(transferredDisplayG, pureMassG, VolumeMl);
                    if (flaskLabel != null && record != null) flaskLabel.SetText($"NaOH {record.LabelConcentration:0.0000} mol/L\nV = {VolumeMl:0.0} mL");
                    if (objectives != null) objectives.Complete(ChemistryRoomObjectives.Experiment.SolutionNaOH);
                    break;
                case Step.Restart:
                    ResetStation();
                    break;
            }
            Refresh();
        }

        private IEnumerator FlipFlask()
        {
            flipping = true;
            Quaternion start = flask != null ? flask.localRotation : Quaternion.identity;
            for (int turn = 0; turn < 3; turn++)
            {
                for (float t = 0f; t < 1f; t += Time.deltaTime * 2.2f)
                {
                    if (flask != null) flask.localRotation = start * Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI) * 180f);
                    yield return null;
                }
            }
            if (flask != null) flask.localRotation = start;
            homogenized = true; flipping = false;
            Refresh();
        }

        protected override void ResetStation()
        {
            StopAllCoroutines();
            glassOn = tared = transferred = homogenized = labelled = ruined = flipping = false;
            pureMassG = waterAbsorbedG = transferredDisplayG = 0f; volumeTenths = 0;
            if (watchGlass != null) watchGlass.SetActive(false);
            if (flaskLabel != null) flaskLabel.SetText("Fiole jaugee 100 mL\nnon etiquetee");
            Refresh();
        }

        private void Update()
        {
            // Les pastilles de NaOH captent l'humidite de l'air tant qu'elles restent a l'air libre.
            if (tared && !transferred && pureMassG > 0f) waterAbsorbedG += HumidityGramsPerSecond * Time.deltaTime;
            if (Time.time >= nextDisplay) { nextDisplay = Time.time + 0.2f; Refresh(); }
        }

        private void Refresh()
        {
            if (naohPile != null)
            {
                float k = transferred ? 0f : Mathf.Clamp01(pureMassG / 0.4f);
                naohPile.localScale = new Vector3(pileScale.x * k, pileScale.y * k, pileScale.z * k);
            }
            if (flaskLiquid != null)
            {
                Vector3 s = flaskLiquidScale; s.y = Mathf.Max(0.001f, flaskLiquidScale.y * Mathf.Clamp01(VolumeMl / 100f));
                flaskLiquid.localScale = s;
            }
            Show(StatusText());
        }

        private string StatusText()
        {
            if (labelled) return $"Solution etiquetee : NaOH {record?.LabelConcentration ?? 0f:0.0000} mol/L\nMasse pesee {transferredDisplayG:0.000} g - fiole jaugee 100,0 mL";
            if (ruined) return "Trait de jauge depasse\nSolution inutilisable : jetez-la et recommencez";
            if (homogenized) return "Solution homogene\nEtiquetez la fiole";
            if (transferred)
            {
                if (volumeTenths < 800) return $"Fiole : {VolumeMl:0} mL\nAjoutez de l'eau et dissolvez les pastilles";
                float gap = (100f - VolumeMl) * MillimetresPerMl;
                string level = Mathf.Abs(volumeTenths - 1000) <= 1 ? "Menisque sur le trait de jauge" : $"Menisque {gap:0} mm sous le trait";
                return level + "\nBas du menisque tangent au trait, oeil a sa hauteur";
            }
            if (!glassOn) return $"Balance : 0,000 g\nObjectif : {TargetMassG:0.000} g de NaOH (c = 0,10 mol/L, V = 100 mL)";
            string drift = pureMassG > 0f ? "NaOH hygroscopique : pesez rapidement" : "Ajoutez les pastilles a la spatule";
            return $"Balance : {DisplayedMassG:0.000} g{(tared ? "" : " (non taree)")}\n{drift}";
        }
    }
}
