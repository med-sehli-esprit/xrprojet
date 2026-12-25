using UnityEngine;

namespace ChemLab
{
    /// <summary>Objet du poste (balance, pissette, fiole...) qui declenche une etape avec E.</summary>
    public sealed class PreparationAction : Interactable
    {
        [SerializeField] private PreparationStation station;
        [SerializeField] private int step;
        public PreparationStation Station => station;
        public int Step => step;

        public override string Invite => station == null ? string.Empty : "E : " + station.Label(step) + (string.IsNullOrEmpty(station.LiveReading) ? string.Empty : "   |   " + station.LiveReading);
        public override bool Disponible => station != null && station.IsUsable && station.CanPerform(step);
        public override void Interagir(JoueurInteraction player) { if (station != null) station.Perform(step, player); }

        public void Configure(PreparationStation target, int stepIndex) { station = target; step = stepIndex; }
    }
}
