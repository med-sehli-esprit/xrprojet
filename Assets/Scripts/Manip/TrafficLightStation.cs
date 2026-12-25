using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>7 - Feu tricolore : vert -> rouge -> jaune tout seul ; on agite -> retour au vert.</summary>
    public sealed class TrafficLightStation : ManipStation
    {
        [SerializeField] private Vessel flask, solution, indigo;

        public override string Title => "7 - Feu tricolore";
        public void Configure(Vessel erlen, Vessel glucoseBase, Vessel indicator) { flask = erlen; solution = glucoseBase; indigo = indicator; }

        private TrafficLight Light => flask.GetComponent<TrafficLight>();

        protected override void BuildSteps()
        {
            steps.Add(new Step("Verser la solution glucose + soude dans l'erlenmeyer", () => flask.Has(Sp.GlucoseBase, 40f), () => solution.Held ? flask.transform : solution.transform));
            steps.Add(new Step("Ajouter l'indicateur indigo carmin : vert !", () => Light != null, () => indigo.Held ? flask.transform : indigo.transform));
            steps.Add(new Step("Poser l'erlenmeyer et attendre : rouge puis jaune", () => Light != null && Light.ReachedYellow, () => flask.transform));
            steps.Add(new Step("Prendre l'erlenmeyer et l'agiter fort : retour au vert !", () => Light != null && Light.Revivals > 0, () => flask.transform));
        }

        protected override void Update()
        {
            TrafficLight l = Light;
            if (l != null) Note("Vert : l'indicateur contient de l'oxygene");
            if (l != null && l.ReachedRed) Note("Rouge : le sucre lui retire son oxygene...");
            if (l != null && l.ReachedYellow) Note("Jaune : il n'y a plus d'oxygene");
            if (l != null && l.Revivals > 0) Note("Agiter fait entrer l'oxygene de l'air : re-vert !");
            base.Update();
        }

        protected override void AutoGesture(int i)
        {
            if (i == 0) solution.GetComponent<PourSpout>().PourInto(flask, 60f);
            else if (i == 1) indigo.GetComponent<PourSpout>().PourInto(flask, .3f);
            else if (i == 2 && Light != null) Light.FastForward();
            else if (i == 3 && Light != null) Light.ForceShake();
        }
    }
}
