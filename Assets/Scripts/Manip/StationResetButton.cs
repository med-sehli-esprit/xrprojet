using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>Bouton "Recommencer" d'un poste (vise au rayon ou touche E).</summary>
    public sealed class StationResetButton : Interactable
    {
        [SerializeField] private ManipStation station;
        public void Configure(ManipStation s) { station = s; }
        public override string Invite => "Recommencer l'experience (tout ranger)";
        public override void Interagir(JoueurInteraction joueur) { if (station != null) station.ResetStation(); }
    }
}
