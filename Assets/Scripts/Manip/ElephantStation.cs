using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>2 - Dentifrice d'elephant : catalyseur KI + H2O2 -> colonne de mousse chaude.</summary>
    public sealed class ElephantStation : ManipStation
    {
        [SerializeField] private Vessel cylinder, h2o2, soap, dye, hotWater, beaker;
        [SerializeField] private Balance balance;
        [SerializeField] private Spatula spatula;
        [SerializeField] private ReagentSource kiJar;
        [SerializeField] private TMPro.TextMeshPro thermometer;
        private float maxTemp = 20f;

        public override string Title => "2 - Dentifrice d'elephant";
        public void Configure(Vessel cyl, Vessel peroxide, Vessel soapBottle, Vessel dyeBottle, Vessel hot, Vessel smallBeaker, Balance scale, Spatula spat, ReagentSource jar, TMPro.TextMeshPro thermo)
        { cylinder = cyl; h2o2 = peroxide; soap = soapBottle; dye = dyeBottle; hotWater = hot; beaker = smallBeaker; balance = scale; spatula = spat; kiJar = jar; thermometer = thermo; }

        private MeniscusReading Meniscus => cylinder.GetComponent<MeniscusReading>();

        protected override void BuildSteps()
        {
            steps.Add(new Step("Verser l'eau oxygenee H2O2 dans la grande eprouvette", () => cylinder.Has(Sp.H2O2, 30f), () => h2o2.Held ? cylinder.transform : h2o2.transform));
            steps.Add(new Step("Lire le volume : mettre les yeux au niveau du menisque", () => Meniscus == null || Meniscus.ReadOk, () => Meniscus.Reading ? null : cylinder.transform));
            steps.Add(new Step("Ajouter du savon et du colorant dans l'eprouvette", () => cylinder.Has(Sp.Soap, .15f) && cylinder.Has(Sp.Dye, .1f),
                () => !cylinder.Has(Sp.Soap, .15f) ? (soap.Held ? cylinder.transform : soap.transform) : (dye.Held ? cylinder.transform : dye.transform)));
            steps.Add(new Step("Peser environ 2 g de KI dans le petit becher (spatule + balance)", () => beaker.Contents.Get(Sp.KISolid) >= 1.5f,
                () => spatula.LoadedG > 0f ? beaker.transform : spatula.Held ? kiJar.transform : spatula.transform));
            steps.Add(new Step("Ajouter l'eau chaude au becher pour dissoudre le KI", () => beaker.Volume >= 8f, () => hotWater.Held ? beaker.transform : hotWater.transform));
            steps.Add(new Step("Verser d'un coup le becher dans l'eprouvette !", () => cylinder.HasFired("elephant"), () => beaker.Held ? cylinder.transform : beaker.transform));
        }

        protected override string Readings
        {
            get
            {
                string s = $"Balance : {balance.Displayed:0.00} g";
                if (Meniscus != null && Meniscus.ReadOk) s += $"   Volume lu : {Meniscus.ReadMl:0} mL";
                if (maxTemp > 22f) s += $"   Temperature max : {maxTemp:0} C";
                return s;
            }
        }

        protected override void OnReset() { maxTemp = 20f; }

        protected override void Update()
        {
            maxTemp = Mathf.Max(maxTemp, cylinder.TemperatureC);
            if (thermometer != null) thermometer.text = $"{cylinder.TemperatureC:0} C";
            if (cylinder.HasFired("elephant")) { Note("Une enorme colonne de mousse jaillit !"); if (maxTemp > 40f) Note($"La mousse est chaude : {maxTemp:0} C (reaction exothermique)"); }
            base.Update();
        }

        protected override void AutoGesture(int i)
        {
            switch (i)
            {
                case 0: h2o2.GetComponent<PourSpout>().PourInto(cylinder, 40f); break;
                case 1: Meniscus.MarkRead(); break;
                case 2: soap.GetComponent<PourSpout>().PourInto(cylinder, .3f); dye.GetComponent<PourSpout>().PourInto(cylinder, .2f); break;
                case 3: beaker.Add(Sp.KISolid, 2f); break;
                case 4: hotWater.GetComponent<PourSpout>().PourInto(beaker, 10f); beaker.ForceDissolve(); break;
                case 5: beaker.GetComponent<PourSpout>().PourInto(cylinder, beaker.Volume); break;
            }
        }
    }
}
