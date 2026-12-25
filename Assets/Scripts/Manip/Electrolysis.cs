using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Generateur de tension continue : bouton marche / arret (vise au rayon ou touche E).</summary>
    public sealed class PowerSupply : Interactable
    {
        [SerializeField] private Renderer led;
        [SerializeField] private TMPro.TextMeshPro screen;
        public bool On { get; private set; }
        public override string Invite => On ? "Eteindre le generateur" : "Allumer le generateur (6 V)";
        public void Configure(Renderer light, TMPro.TextMeshPro display) { led = light; screen = display; }
        public override void Interagir(JoueurInteraction joueur) => Set(!On);

        public void Set(bool on)
        {
            On = on;
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .6f);
            if (led != null) led.material.color = on ? new Color(.2f, 1f, .3f) : new Color(.25f, .05f, .05f);
            if (screen != null) screen.text = on ? "6.0 V" : "0.0 V";
        }
    }

}
