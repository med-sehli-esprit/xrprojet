using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>Bouton du tableau d'accueil : se teleporte devant la paillasse de l'experience choisie.</summary>
    public sealed class StationGoButton : Interactable
    {
        [SerializeField] private ManipStation station;
        public void Configure(ManipStation s) { station = s; }
        public override string Invite => station != null ? "Aller a : " + station.Title : "Aller";
        public override void Interagir(JoueurInteraction joueur)
        {
            if (station == null) return;
            ManipStation.Selected = station;
            Teleport.To(station.Area.position, station.Area.forward);
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .5f);
        }
    }
}
