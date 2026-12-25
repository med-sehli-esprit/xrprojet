using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Bec Bunsen : ouvrir le gaz puis allumer ; la flamme prend la couleur des ions qu'on y introduit.</summary>
    public sealed class BunsenBurner : Interactable, IResettable
    {
        public void ResetState() { GasOpen = Lit = false; if (flame != null) flame.Stop(); if (glow != null) glow.enabled = false; }
        [SerializeField] private Transform flamePoint;
        [SerializeField] private Light glow;
        private ParticleSystem flame;
        private float colourUntil;
        private Color colour;

        public bool GasOpen { get; private set; }
        public bool Lit { get; private set; }
        public Transform FlamePoint => flamePoint;
        public override string Invite => !GasOpen ? "E : ouvrir le robinet de gaz" : !Lit ? "E : allumer le bec Bunsen (allume-gaz)" : "E : fermer le gaz";

        public void Configure(Transform point, Light light) { flamePoint = point; glow = light; }

        private void Start()
        {
            flame = ManipFX.Flame(flamePoint, Vector3.zero);
            if (glow != null) glow.enabled = false;
        }

        public override void Interagir(JoueurInteraction joueur)
        {
            if (!GasOpen) { GasOpen = true; VRHud.Confirm("Gaz ouvert : allumez immediatement"); return; }
            if (!Lit) { Ignite(); return; }
            GasOpen = Lit = false; flame.Stop(); if (glow != null) glow.enabled = false;
        }

        public void Ignite()
        {
            GasOpen = Lit = true;
            ManipFX.Burst(flamePoint.position, new Color(1f, .7f, .3f), 25, .4f, .01f, .25f, -.2f);
            flame.Play(); if (glow != null) glow.enabled = true;
        }

        /// <summary>Le point est-il dans la flamme (zone chaude au-dessus du cone bleu) ?</summary>
        public bool InFlame(Vector3 p)
        {
            if (!Lit) return false;
            Vector3 d = p - flamePoint.position;
            return d.y > .02f && d.y < .16f && new Vector2(d.x, d.z).magnitude < .03f;
        }

        public void Colour(Color c, float seconds) { colour = c; colourUntil = Time.time + seconds; }

        private void Update()
        {
            if (flame == null) return;
            bool coloured = Lit && Time.time < colourUntil;
            Color c = coloured ? colour : new Color(.3f, .5f, 1f);
            var col = flame.colorOverLifetime; col.color = ManipFX.FlameGradient(c);
            var main = flame.main; main.startSize = coloured ? new ParticleSystem.MinMaxCurve(.035f, .06f) : new ParticleSystem.MinMaxCurve(.025f, .045f);
            if (glow != null) { glow.color = c; glow.intensity = Lit ? (coloured ? 1.6f : .6f) + Mathf.PerlinNoise(Time.time * 9f, 0f) * .3f : 0f; }
        }
    }

}
