using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Contenu d'un flacon au lancement (le contenu chimique n'est pas serialise).</summary>
    [RequireComponent(typeof(Vessel))]
    public sealed class InitialContents : MonoBehaviour
    {
        [SerializeField] private Sp species;
        [SerializeField] private float amount;
        public void Configure(Sp s, float value) { species = s; amount = value; }
        private void Start() => Refill();
        public void Refill() { Vessel v = GetComponent<Vessel>(); if (v.Volume < .01f) v.Add(species, amount); }
    }
}
