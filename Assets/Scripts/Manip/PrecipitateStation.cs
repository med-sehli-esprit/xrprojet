using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>5 - Precipites colores : quelques gouttes de reactif dans 3 tubes -> bleu, rouille, jaune d'or.</summary>
    public sealed class PrecipitateStation : ManipStation
    {
        [SerializeField] private Vessel tubeCu, tubeFe, tubePb, naoh, ki;

        public override string Title => "5 - Precipites colores";
        public void Configure(Vessel cu, Vessel fe, Vessel pb, Vessel sNaOH, Vessel sKI) { tubeCu = cu; tubeFe = fe; tubePb = pb; naoh = sNaOH; ki = sKI; }

        protected override void BuildSteps()
        {
            Drop("Soude (NaOH) dans le tube de sulfate de cuivre", tubeCu, naoh, Sp.NaOH);
            Drop("Soude (NaOH) dans le tube de chlorure de fer", tubeFe, naoh, Sp.NaOH);
            Drop("Iodure (KI) dans le tube de nitrate de plomb", tubePb, ki, Sp.KI);
        }

        private void Drop(string text, Vessel tube, Vessel dropper, Sp reagent)
            => steps.Add(new Step(text, () => tube.Has(reagent, .02f) && tube.PrecipitateAmount > .01f, () => dropper.Held ? tube.transform : dropper.transform));

        protected override void Update()
        {
            if (tubeCu.PrecipitateAmount > .01f) Note("Cuivre + soude : precipite BLEU");
            if (tubeFe.PrecipitateAmount > .01f) Note("Fer + soude : precipite couleur ROUILLE");
            if (tubePb.PrecipitateAmount > .01f) Note("Plomb + iodure : pluie d'or JAUNE");
            base.Update();
        }

        protected override void AutoGesture(int i)
        {
            if (i == 0) naoh.GetComponent<PourSpout>().PourInto(tubeCu, .5f);
            else if (i == 1) naoh.GetComponent<PourSpout>().PourInto(tubeFe, .5f);
            else if (i == 2) ki.GetComponent<PourSpout>().PourInto(tubePb, .5f);
        }
    }
}
