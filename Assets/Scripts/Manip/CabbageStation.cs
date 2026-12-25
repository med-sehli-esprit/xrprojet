using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>6 - Chou rouge : le jus change de couleur selon le pH -> arc-en-ciel dans 4 tubes.</summary>
    public sealed class CabbageStation : ManipStation
    {
        [SerializeField] private Vessel juice;
        [SerializeField] private Vessel[] tubes;     // citron, eau, bicarbonate, lessive

        public override string Title => "6 - Arc-en-ciel au chou rouge";
        public void Configure(Vessel cabbage, Vessel[] productTubes) { juice = cabbage; tubes = productTubes; }

        private int Coloured() { int n = 0; foreach (Vessel t in tubes) if (t.Has(Sp.Cabbage, .3f)) n++; return n; }
        private Vessel NextTube() { foreach (Vessel t in tubes) if (!t.Has(Sp.Cabbage, .3f)) return t; return null; }

        protected override void BuildSteps()
        {
            string[] names = { "citron (acide)", "eau (neutre)", "bicarbonate (basique)", "lessive (tres basique)" };
            for (int k = 0; k < tubes.Length; k++)
            {
                Vessel tube = tubes[k];
                steps.Add(new Step("Verser du jus de chou dans le tube " + names[Mathf.Min(k, names.Length - 1)], () => tube.Has(Sp.Cabbage, .3f), () => juice.Held ? tube.transform : juice.transform));
            }
        }

        protected override string Readings => $"Tubes colores : {Coloured()} / {tubes.Length}";

        protected override void Update()
        {
            foreach (Vessel t in tubes)
            {
                if (!t.Has(Sp.Cabbage, .3f)) continue;
                float ph = Reactions.CabbagePh(t, out string kind);
                if (kind != null) Note($"{Reactions.CabbageName(ph).ToUpperInvariant()} : {kind} (pH ~ {ph:0})");
            }
            base.Update();
        }

        protected override void AutoGesture(int i) { Vessel t = NextTube(); if (t != null) juice.GetComponent<PourSpout>().PourInto(t, 3f); }
    }
}
