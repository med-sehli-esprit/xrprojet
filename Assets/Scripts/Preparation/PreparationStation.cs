using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Base d'un poste de preparation. Chaque poste expose des etapes numerotees,
    /// declenchees par des PreparationAction (touche E sur l'objet du poste).
    /// Les postes se verrouillent des que l'experience chimique commence :
    /// la preparation s'arrete la ou commence la reaction.
    /// </summary>
    public abstract class PreparationStation : MonoBehaviour
    {
        [SerializeField] protected SolutionRecord record;
        [SerializeField] protected ChemistryReadout readout;
        [SerializeField] protected ChemistryRoomObjectives objectives;
        [SerializeField] protected PreparationManager preparation;

        public abstract string Title { get; }
        public abstract bool IsComplete { get; }
        public abstract bool CanPerform(int step);
        public abstract string Label(int step);
        /// <summary>Lecture de l'instrument (balance, burette, pH-metre) affichee sous l'invite, ou null.</summary>
        public virtual string LiveReading => null;
        /// <summary>Etape conseillee par le guide (fleche) : par defaut la premiere etape possible ; -1 si aucune.</summary>
        public virtual int RecommendedStep { get { for (int i = 0; i < 16; i++) if (CanPerform(i)) return i; return -1; } }
        public abstract void Perform(int step, JoueurInteraction player);
        protected abstract void ResetStation();

        /// <summary>Faux pendant le titrage : on ne modifie plus la preparation.</summary>
        public bool IsUsable => preparation == null ||
            preparation.State == PreparationManager.LabState.Preparation || preparation.State == PreparationManager.LabState.Ready;

        public void ConfigureBase(SolutionRecord solutionRecord, ChemistryReadout output, ChemistryRoomObjectives roomObjectives, PreparationManager manager)
        {
            record = solutionRecord; readout = output; objectives = roomObjectives; preparation = manager;
        }

        protected virtual void Start()
        {
            if (record != null) record.Cleared += ResetStation;
            ResetStation();
        }

        protected virtual void OnDestroy()
        {
            if (record != null) record.Cleared -= ResetStation;
        }

        protected void Show(string text)
        {
            if (readout != null) readout.SetText(text);
        }

        protected static void Say(JoueurInteraction player, string text)
        {
            if (player != null && player.Interface != null) player.Interface.Message(text, 4f);
        }
    }
}
