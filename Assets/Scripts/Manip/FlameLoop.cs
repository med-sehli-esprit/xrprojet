using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Anse en fil de nichrome : la nettoyer dans HCl, la tremper dans un sel, la porter dans la flamme.
    /// Une anse mal nettoyee contamine la flamme (le jaune du sodium masque tout).
    /// </summary>
    public sealed class FlameLoop : HandTool, IResettable
    {
        public void ResetState() { salts.Clear(); clean = true; saltLeft = 0f; Washes = 0; if (bead != null) bead.gameObject.SetActive(false); }
        [SerializeField] private Renderer bead;
        private readonly List<Sp> salts = new List<Sp>();
        private float saltLeft;
        private bool clean = true;
        private BunsenBurner[] burners;
        private float inFlameTime;

        public bool Clean => clean;
        public int Washes { get; private set; }
        public IReadOnlyList<Sp> Salts => salts;
        public System.Action<Sp, string, bool> Observed;   // sel principal, description, contamine

        public void Configure(Renderer saltBead) { bead = saltBead; }

        protected override void Awake() { base.Awake(); if (bead != null) bead.gameObject.SetActive(false); }

        protected override void Enter(Mouth m)
        {
            if (m.Vessel != null && m.Vessel.Has(Sp.HCl, 1f)) { Wash(); Haptic(.15f); return; }
            if (m.Source != null && Chem.IsSolid(m.Source.Species) && m.Source.Species != Sp.KISolid && m.Source.Species != Sp.Na) { Dip(m.Source.Species); Haptic(.2f); }
        }

        public void Wash()
        {
            salts.Clear(); clean = true; saltLeft = 0f; Washes++;
            if (bead != null) bead.gameObject.SetActive(false);
            VRHud.Confirm("Anse nettoyee dans HCl");
        }

        public void Dip(Sp salt)
        {
            if (!salts.Contains(salt)) salts.Add(salt);
            if (salts.Count > 1) clean = false;
            saltLeft = 4f;
            if (bead != null) { bead.gameObject.SetActive(true); bead.material.color = Chem.Tint(salt); }
        }

        protected override void Update()
        {
            base.Update();
            if (tip == null) return;
            if (burners == null || burners.Length == 0) burners = FindObjectsByType<BunsenBurner>(FindObjectsSortMode.None);
            foreach (BunsenBurner b in burners)
            {
                if (b == null || !b.InFlame(tip.position)) continue;
                inFlameTime += Time.deltaTime;
                if (saltLeft <= 0f || salts.Count == 0) continue;
                saltLeft -= Time.deltaTime;
                Sp main = salts.Contains(Sp.NaClSalt) ? Sp.NaClSalt : salts[salts.Count - 1];   // le sodium masque les autres couleurs
                Chem.FlameColor(main, out Color c, out string text);
                b.Colour(c, .25f);
                if (saltLeft <= 3.6f && saltLeft + Time.deltaTime > 3.6f) Observed?.Invoke(salts[salts.Count - 1], text, !clean);
                if (saltLeft <= 0f && bead != null) bead.gameObject.SetActive(false);
            }
        }

        /// <summary>Test sans casque : passe l'anse chargee dans la flamme.</summary>
        public void TestBurn(BunsenBurner b)
        {
            if (b == null || salts.Count == 0) return;
            Sp main = salts.Contains(Sp.NaClSalt) ? Sp.NaClSalt : salts[salts.Count - 1];
            Chem.FlameColor(main, out Color c, out string text);
            b.Colour(c, 3f);
            Observed?.Invoke(salts[salts.Count - 1], text, !clean);
            saltLeft = 0f; if (bead != null) bead.gameObject.SetActive(false);
        }
    }
}
