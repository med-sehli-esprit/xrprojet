using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>8 - Electrolyse de l'eau : 2 H2O -> 2 H2 + O2 ; deux fois plus de H2 ; l'allumette fait POP.</summary>
    public sealed class ElectrolysisStation : ManipStation
    {
        [SerializeField] private HofmannCell cell;
        [SerializeField] private PowerSupply power;
        [SerializeField] private Vessel tank, saltWater;
        [SerializeField] private Match match;

        public override string Title => "8 - Electrolyse de l'eau";
        public void Configure(HofmannCell hofmann, PowerSupply supply, Vessel reservoir, Vessel bottle, Match m) { cell = hofmann; power = supply; tank = reservoir; saltWater = bottle; match = m; }

        protected override void BuildSteps()
        {
            steps.Add(new Step("Verser l'eau salee dans le reservoir de l'appareil", () => cell.Filled && tank.Has(Sp.Na2SO4, 20f), () => saltWater.Held ? tank.transform : saltWater.transform));
            steps.Add(new Step("Allumer le generateur (bouton)", () => power.On, () => power.transform));
            steps.Add(new Step("Observer les bulles : quel tube se remplit 2 fois plus vite ?", () => cell.H2 >= 10f, () => cell.TopH2));
            steps.Add(new Step("Craquer l'allumette (gachette) et l'approcher du tube H2", () => cell.Pops > 0, () => match.Held ? cell.TopH2 : match.transform));
        }

        protected override string Readings => cell != null && (cell.H2 > 0f || cell.O2 > 0f) ? $"Gaz : H2 = {cell.H2:0.0} mL   O2 = {cell.O2:0.0} mL   (produit : {cell.TotalH2:0} mL de H2 pour {cell.TotalO2:0} mL de O2 = {(cell.TotalO2 > .1f ? cell.TotalH2 / cell.TotalO2 : 0f):0.0} pour 1)" : null;

        protected override void Update()
        {
            if (cell.Running) Note("Des bulles montent sur les deux electrodes");
            if (cell.H2 > 6f) Note("Cote - : deux fois plus de gaz que cote + (H2O = 2 H pour 1 O)");
            if (cell.Pops > 0) Note("POP ! Le dihydrogene brule");
            base.Update();
        }

        protected override void AutoGesture(int i)
        {
            if (i == 0) saltWater.GetComponent<PourSpout>().PourInto(tank, 80f);
            else if (i == 1) power.Set(true);
            else if (i == 2) cell.FastForward();
            else if (i == 3) match.AutoPop(cell);
        }
    }
}
