using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Poste 07 : rincage de la burette (eau puis solution), remplissage au-dessus du zero,
    /// purge de la bulle d'air sous le robinet et ajustement du zero (lecture du menisque).
    /// </summary>
    public sealed class BuretteSetupStation : PreparationStation
    {
        public enum Step { RinseWater, RinseSolution, Fill, PurgeBubble, AdjustZero, Empty }

        public const float MetresPerMl = 0.012f;   // 50 mL sur 60 cm de tube gradue

        [SerializeField] private Transform liquidColumn;   // cylindre dont le haut est le menisque
        [SerializeField] private Transform zeroMark;
        [SerializeField] private GameObject bubble;
        [SerializeField] private BuretteZeroCommand zeroCommand;

        private bool filled;
        private float trueReadingMl;   // negatif = au-dessus du zero

        public override string Title => "Burette";
        public override bool IsComplete => record != null && record.BuretteReady;
        public float TrueReadingMl => trueReadingMl;
        public float MeniscusWorldY => zeroMark != null ? zeroMark.position.y - trueReadingMl * MetresPerMl : transform.position.y;
        public Transform ZeroMark => zeroMark;

        public void ConfigureVisuals(Transform column, Transform zero, GameObject airBubble, BuretteZeroCommand command)
        {
            liquidColumn = column; zeroMark = zero; bubble = airBubble; zeroCommand = command;
        }

        public override int RecommendedStep
        {
            get
            {
                if (record == null) return -1;
                if (!filled)
                {
                    if (!record.BuretteRinsedWithWater) return (int)Step.RinseWater;
                    if (!record.BuretteRinsedWithSolution && CanPerform((int)Step.RinseSolution)) return (int)Step.RinseSolution;
                    return CanPerform((int)Step.Fill) ? (int)Step.Fill : -1;
                }
                if (!record.BubblePurged) return (int)Step.PurgeBubble;
                if (CanPerform((int)Step.AdjustZero)) return (int)Step.AdjustZero;
                if (CanPerform((int)Step.Fill)) return (int)Step.Fill;
                return -1;
            }
        }
        public override bool CanPerform(int step)
        {
            if (record == null) return false;
            switch ((Step)step)
            {
                case Step.RinseWater: return !filled;
                case Step.RinseSolution: return !filled && record.NaOHPrepared;
                case Step.Fill: return record.NaOHPrepared && (!filled || (!record.ZeroAdjusted && trueReadingMl > 0.05f));
                case Step.PurgeBubble: return filled && !record.BubblePurged;
                case Step.AdjustZero: return filled && !record.ZeroAdjusted && trueReadingMl <= 0.05f;
                case Step.Empty: return filled && !record.ZeroAdjusted;   // pas de vidange accidentelle une fois le zero valide
                default: return false;
            }
        }

        public override string Label(int step)
        {
            switch ((Step)step)
            {
                case Step.RinseWater: return "rincer la burette a l'eau distillee";
                case Step.RinseSolution: return "rincer la burette avec la solution de NaOH";
                case Step.Fill: return filled ? "completer la burette au-dessus du zero" : "remplir la burette au-dessus du zero (entonnoir)";
                case Step.PurgeBubble: return "ouvrir le robinet en grand pour chasser la bulle d'air";
                case Step.AdjustZero: return "ajuster le zero (lecture du menisque)";
                default: return "vider la burette";
            }
        }

        public override void Perform(int step, JoueurInteraction player)
        {
            if (!CanPerform(step)) return;
            switch ((Step)step)
            {
                case Step.RinseWater:
                    record.RecordBuretteRinse(false);
                    Say(player, "Burette rincee a l'eau : il reste de l'eau sur les parois.");
                    break;
                case Step.RinseSolution:
                    record.RecordBuretteRinse(true);
                    Say(player, "Burette rincee avec la solution : elle ne la diluera pas.");
                    break;
                case Step.Fill:
                    bool refill = filled;
                    filled = true; trueReadingMl = -2f;
                    if (refill) record.RecordRefill(); else record.RecordBuretteFilled();
                    break;
                case Step.PurgeBubble:
                    trueReadingMl += 0.6f;
                    record.RecordBubblePurged();
                    break;
                case Step.AdjustZero:
                    if (zeroCommand != null && player != null) zeroCommand.Begin(this, player);
                    break;
                case Step.Empty:
                    filled = false; trueReadingMl = 0f;
                    record.EmptyBurette();
                    break;
            }
            Refresh();
        }

        /// <summary>Appele par la commande de lecture pendant que le robinet est ouvert.</summary>
        public void Drain(float volumeMl)
        {
            if (!filled) return;
            trueReadingMl = Mathf.Min(50f, trueReadingMl + volumeMl);
            Refresh();
        }

        public void ValidateZero(float apparentReadingMl, JoueurInteraction player)
        {
            if (Mathf.Abs(apparentReadingMl) <= 0.05f && trueReadingMl > -1f)
            {
                record.RecordZero(trueReadingMl);
                if (objectives != null) objectives.Complete(ChemistryRoomObjectives.Experiment.Burette);
                Say(player, "Zero valide. La lecture a ete faite " + EyeAdvice(trueReadingMl));
            }
            else if (trueReadingMl > 0.05f)
                Say(player, "Le niveau est sous le zero : completez la burette et recommencez.");
            else
                Say(player, "La lecture n'indique pas 0,00 mL : zero non valide.");
            Refresh();
        }

        private static string EyeAdvice(float offset)
        {
            if (Mathf.Abs(offset) < 0.02f) return "avec l'oeil a hauteur du menisque.";
            return offset > 0f ? "avec l'oeil trop haut (erreur de parallaxe)." : "avec l'oeil trop bas (erreur de parallaxe).";
        }

        protected override void ResetStation()
        {
            filled = false; trueReadingMl = 0f;
            Refresh();
        }

        private void Refresh()
        {
            if (liquidColumn != null && zeroMark != null)
            {
                // colonne de 50 mL sous le zero, plus la reserve au-dessus quand la burette est remplie
                float bottom = zeroMark.localPosition.y - 50f * MetresPerMl;
                float top = filled ? zeroMark.localPosition.y - trueReadingMl * MetresPerMl : bottom;
                float height = Mathf.Max(0.001f, top - bottom);
                Vector3 scale = liquidColumn.localScale; scale.y = height * 0.5f;   // un cylindre Unity mesure 2 unites
                liquidColumn.localScale = scale;
                Vector3 p = liquidColumn.localPosition; p.y = bottom + height * 0.5f; liquidColumn.localPosition = p;
                liquidColumn.gameObject.SetActive(filled);
            }
            if (bubble != null) bubble.SetActive(filled && record != null && !record.BubblePurged);
            if (record == null) return;
            if (!filled)
                Show((record.BuretteRinsedWithSolution ? "Burette rincee a la solution" : record.BuretteRinsedWithWater ? "Burette rincee a l'eau" : "Burette non rincee")
                    + "\n" + (record.NaOHPrepared ? "Remplissez-la avec la solution de NaOH preparee" : "Preparez d'abord la solution de NaOH (poste 06)"));
            else if (!record.ZeroAdjusted)
                Show((trueReadingMl < 0f ? "Niveau au-dessus du zero" : "Niveau sous le zero") + "\n" +
                    (record.BubblePurged ? "Ajustez le zero en lisant le bas du menisque" : "Bulle d'air sous le robinet : chassez-la"));
            else
                Show("Burette prete : zero ajuste\n" + (record.BubblePurged ? "Pas de bulle d'air" : "Attention : bulle encore presente"));
        }
    }
}
