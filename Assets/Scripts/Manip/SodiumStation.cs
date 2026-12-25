using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>3 - Sodium dans l'eau : 2 Na + 2 H2O -> 2 NaOH + H2, derriere l'ecran (pose en phase A).</summary>
    public sealed class SodiumStation : ManipStation
    {
        [SerializeField] private Vessel dish, jug, phenol;
        [SerializeField] private EquipmentSlot screenSlot;
        [SerializeField] private Tweezers tweezers;
        [SerializeField] private ReagentSource sodium;
        private bool released;

        public override string Title => "3 - Sodium dans l'eau";
        public void Configure(Vessel crystallizer, Vessel waterJug, Vessel indicator, EquipmentSlot screenPlace, Tweezers pince, ReagentSource jar)
        { dish = crystallizer; jug = waterJug; phenol = indicator; screenSlot = screenPlace; tweezers = pince; sodium = jar; }

        protected override void Start()
        {
            base.Start();
            tweezers.SafetyCheck = () => screenSlot != null && !screenSlot.Filled ? "Remets d'abord l'ecran de protection a sa place" : null;
            tweezers.Released += piece => { if (piece != null) released = true; };
        }

        protected override void BuildSteps()
        {
            steps.Add(new Step("Verser l'eau du pichet dans le cristallisoir", () => dish.Contents.Get(Sp.Water) >= 200f, () => jug.Held ? dish.transform : jug.transform));
            steps.Add(new Step("Ajouter quelques gouttes de phenolphtaleine", () => dish.Has(Sp.Phenol, .1f), () => phenol.Held ? dish.transform : phenol.transform));
            steps.Add(new Step("Prendre un morceau de sodium avec la pince", () => tweezers.Loaded || released, () => tweezers.Held ? sodium.transform : tweezers.transform));
            steps.Add(new Step("Lacher le sodium sur l'eau, derriere l'ecran", () => dish.HasFired("sodium"), () => dish.transform));
        }

        protected override void OnReset() { released = false; }

        protected override void Update()
        {
            if (released) Note("Le sodium fond en bille et file sur l'eau en sifflant");
            if (dish.HasFired("sodium")) { Note("Petit eclat : le gaz H2 s'enflamme"); if (dish.Has(Sp.Phenol, .1f)) Note("L'eau devient rose : il s'est forme de la soude"); }
            base.Update();
        }

        protected override void AutoGesture(int i)
        {
            switch (i)
            {
                case 0: jug.GetComponent<PourSpout>().PourInto(dish, 300f); break;
                case 1: phenol.GetComponent<PourSpout>().PourInto(dish, .15f); break;
                case 2: tweezers.Pick(); break;
                case 3: tweezers.Release(dish); break;
            }
        }
    }
}
