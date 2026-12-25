using UnityEngine;

namespace ChemLab
{
    /// <summary>Fait tourner le barreau et suit le pH theorique.</summary>
    public sealed class MagneticStirrer : Interactable
    {
        [SerializeField] private Transform stirBar;
        [SerializeField] private bool isOn;
        public bool IsOn => isOn;
        public override string Invite => isOn ? "E : arreter l'agitateur" : "E : demarrer l'agitateur";
        // une fois lance, l'agitateur tourne pendant tout le titrage : E reste libre pour le robinet de la burette juste au-dessus
        public override bool Disponible => !isOn;
        public override void Interagir(JoueurInteraction player) => Toggle();
        public void Toggle() => isOn = !isOn;
        public void SetOn(bool value) => isOn = value;
        public void ConfigureBar(Transform bar) { stirBar = bar; }
        private void Update() { if (isOn && stirBar != null) stirBar.Rotate(Vector3.up, 420f * Time.deltaTime, Space.Self); }
    }
}
