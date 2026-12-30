using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// 0 - Preparer une solution : 100 mL de KI a 0,10 mol/L, de la pesee au flacon etiquete.
    /// La concentration obtenue est calculee avec ce que l'eleve a vraiment pese et verse ;
    /// le flacon rempli est accepte ensuite au poste 5 (precipites).
    /// </summary>
    public sealed class SolutionStation : ManipStation
    {
        public const float MolarMass = 166f, TargetC = .10f, TargetMl = 100f, ToleranceG = .05f, MinKept = .88f, MinBottleMl = 10f;
        public const float TargetG = TargetC * MolarMass * TargetMl / 1000f;   // 1,66 g
        private const string EmptyId = "solution-flacon", FilledId = "precip-ki";

        [SerializeField] private Vessel beaker, bottle;
        [SerializeField] private WashBottle water;
        [SerializeField] private VolumetricFlask flask;
        [SerializeField] private FlaskClosure funnel, stopper;
        [SerializeField] private Balance balance;
        [SerializeField] private Spatula spatula;
        [SerializeField] private StirringRod rod;
        [SerializeField] private ReagentSource jar;
        [SerializeField] private TMPro.TMP_Text bottleLabel;

        private float inRangeSince = -1f, weighed, finalMl, finalG;
        private bool rinsing, transferred;
        // solution perdue (renversee) : l'etape en cours est remplacee par une consigne claire vers "Recommencer"
        private Step blocked, original;
        private float lostSince = -1f;
        private StationResetButton resetButton;

        public override string Title => "0 - Preparer une solution";
        /// <summary>Concentration obtenue (mol/L), 0 tant que la solution n'est pas homogene.</summary>
        public float Concentration { get; private set; }
        public float ErrorPercent => (Concentration / TargetC - 1f) * 100f;
        public Vessel Bottle => bottle;

        public void Configure(Vessel becher, Vessel flacon, WashBottle pissette, VolumetricFlask fiole, FlaskClosure entonnoir, FlaskClosure bouchon, Balance scale, Spatula spat, StirringRod agitateur, ReagentSource pot, TMPro.TMP_Text label)
        { beaker = becher; bottle = flacon; water = pissette; flask = fiole; funnel = entonnoir; stopper = bouchon; balance = scale; spatula = spat; rod = agitateur; jar = pot; bottleLabel = label; }

        private float KiIn(Vessel v) => v.Contents.Get(Sp.KISolid);
        private bool BeakerOnPan => balance.GrossG >= beaker.MassG - .05f && !beaker.Held;
        private static Transform Next(bool held, Component tool, Component target) => held ? target.transform : tool.transform;
        private bool WaterHeld => water.GetComponent<Vessel>().Held;

        protected override void BuildSteps()
        {
            steps.Add(new Step("Poser le becher vide sur la balance, puis tarer (0,00 g)", () => BeakerOnPan && KiIn(beaker) <= 0f && beaker.Volume < .1f && Mathf.Abs(balance.NetG) < .02f,
                () => BeakerOnPan || beaker.Held ? balance.transform : beaker.transform));
            steps.Add(new Step($"Peser {TargetG:0.00} g de KI (gachette au-dessus du becher : petites pincees)", WeighedOk, () => Next(spatula.Held, spatula, spatula.LoadedG > 0f ? beaker : jar)));
            steps.Add(new Step("Verser environ 40 mL d'eau dans le becher (pissette : gachette)", () => beaker.Volume >= 30f, () => Next(WaterHeld, water, beaker)));
            steps.Add(new Step("Tourner l'agitateur dans le becher : tout doit se dissoudre", () => beaker.Volume >= 5f && beaker.Contents.TotalUndissolved <= 0f, () => Next(rod.Held, rod, beaker)));
            steps.Add(new Step("Poser l'entonnoir sur le col de la fiole jaugee", () => flask.FunnelOn, () => Next(HeldPiece(funnel), funnel, flask)));
            steps.Add(new Step("Verser le becher dans la fiole", Transferred, () => Next(beaker.Held, beaker, flask)));
            steps.Add(new Step("Rincer le becher avec un peu d'eau et reverser dans la fiole", Rinsed, () => !rinsing ? Next(WaterHeld, water, beaker) : Next(beaker.Held, beaker, flask)));
            steps.Add(new Step("Retirer l'entonnoir et completer jusqu'au trait, yeux au niveau du trait", () => flask.AtMark && !flask.FunnelOn,
                () => flask.FunnelOn ? funnel.transform : flask.Reading ? null : Next(WaterHeld, water, flask)));
            steps.Add(new Step("Boucher la fiole", () => flask.Stoppered, () => Next(HeldPiece(stopper), stopper, flask)));
            steps.Add(new Step("Tenir la fiole et la retourner 3 fois pour homogeneiser", () => flask.Inversions >= 3, () => flask.transform));
            steps.Add(new Step("Deboucher et remplir le flacon etiquete", () => bottle.Has(Sp.KI, MinBottleMl), () => flask.Stoppered ? stopper.transform : Next(flask.Vessel.Held, flask, bottle)));
        }

        private static bool HeldPiece(FlaskClosure c) => c.GetComponent<Equipment>().Held;

        /// <summary>Masse correcte et stable pendant 1,5 s (pas seulement traversee en ajoutant de la poudre).</summary>
        private bool WeighedOk()
        {
            float g = KiIn(beaker);
            if (!BeakerOnPan || Mathf.Abs(g - TargetG) > ToleranceG + .001f) { inRangeSince = -1f; return false; }
            if (inRangeSince < 0f) inRangeSince = Time.time;
            if (Time.time - inRangeSince < 1.5f) return false;
            weighed = g;
            return true;
        }

        private bool Transferred() => transferred = KiIn(flask.Vessel) >= weighed * MinKept && beaker.Volume < 4f;

        /// <summary>Trop de produit perdu pour finir : aucun geste restant ne peut valider l'etape.</summary>
        public bool Lost
        {
            get
            {
                if (weighed <= 0f || Completed) return false;
                if (Concentration > 0f) return flask.Vessel.Contents.Get(Sp.KI) + bottle.Contents.Get(Sp.KI) < MinBottleMl;
                float left = KiIn(beaker) + KiIn(flask.Vessel);
                return transferred ? left < .01f : left < weighed * MinKept;
            }
        }

        /// <summary>Tant que la solution est perdue, la fiche, la fleche et l'assistante montrent "Recommencer".</summary>
        private void ExplainLoss()
        {
            if (!Lost) { lostSince = -1f; Unblock(); return; }
            if (lostSince < 0f) lostSince = Time.time;
            if (blocked != null || Time.time - lostSince < 1f) return;   // 1 s : laisse le jet finir de tomber
            int current = CurrentStep;
            if (current < 0) return;
            blocked = steps[current];
            original = new Step(blocked.Text, blocked.Done, blocked.Target);
            blocked.Text = "Trop de KI perdu : appuyer sur Recommencer, puis repeser";
            blocked.Done = () => false;
            blocked.Target = () => ResetButton != null ? ResetButton.transform : null;
            VRHud.Confirm("Trop de KI perdu : appuie sur Recommencer");
        }

        private void Unblock()
        {
            if (blocked == null) return;
            blocked.Text = original.Text; blocked.Done = original.Done; blocked.Target = original.Target;
            blocked = original = null;
        }

        /// <summary>Le bouton "Recommencer" de ce poste : le plus proche de la paillasse.</summary>
        private StationResetButton ResetButton
        {
            get
            {
                if (resetButton != null) return resetButton;
                float best = float.MaxValue;
                foreach (StationResetButton b in FindObjectsByType<StationResetButton>(FindObjectsSortMode.None))
                {
                    float d = (b.transform.position - Area.position).sqrMagnitude;
                    if (d < best) { best = d; resetButton = b; }
                }
                return resetButton;
            }
        }

        private bool Rinsed()
        {
            if (!rinsing) { if (beaker.Volume >= 8f) rinsing = true; return false; }
            return beaker.Volume < 3f;
        }

        protected override void Update()
        {
            if (Concentration <= 0f && flask.Inversions >= 3 && KiIn(flask.Vessel) > 0f) Homogenise();
            bool filled = bottle.Has(Sp.KI, 1f);
            Equipment e = bottle.GetComponent<Equipment>();
            if (filled != (e.Id == FilledId))
            {
                e.Configure(filled ? FilledId : EmptyId, filled ? "Ta solution de KI" : "Flacon vide");
                bottleLabel.text = filled ? $"KI {Concentration:0.000} mol/L" : "KI  ... mol/L";
            }
            ExplainLoss();
            base.Update();
        }

        /// <summary>Le melange eau + KI dissous devient une solution de KI (espece utilisee par les reactions du labo).</summary>
        private void Homogenise()
        {
            finalMl = flask.Vessel.Volume; finalG = KiIn(flask.Vessel);
            Concentration = finalG / MolarMass / (finalMl / 1000f);
            flask.Vessel.Empty();
            flask.Vessel.Add(Sp.KI, finalMl);
        }

        protected override string Readings
        {
            get
            {
                if (blocked != null)
                    return Concentration > 0f
                        ? $"Solution renversee : il en reste {flask.Vessel.Volume + bottle.Volume:0} mL, il en faut {MinBottleMl:0} pour le flacon"
                        : $"KI perdu : il reste {KiIn(beaker) + KiIn(flask.Vessel):0.00} g sur {weighed:0.00} g peses\nLa concentration serait fausse : il faut refaire la pesee";
                if (Concentration <= 0f)
                {
                    string s = $"Balance : {balance.Displayed:0.00} g   Becher : {beaker.Volume:0} mL";
                    if (KiIn(beaker) > TargetG + ToleranceG && beaker.Volume < .1f) s += "\nTrop de KI : pointe vide dans le becher pour en reprendre";
                    if (beaker.Volume + flask.Vessel.Volume > TargetMl) s += "\nTrop d'eau : le trait sera depasse, la solution sera diluee";
                    return s;
                }
                float error = ErrorPercent;
                string verdict = Mathf.Abs(error) <= 3f ? "tres precis !" : Mathf.Abs(error) <= 8f ? "correct" : error < 0f ? "trop diluee" : "trop concentree";
                return $"Ta solution : {finalG:0.00} g dans {finalMl:0.0} mL\nC = {Concentration:0.000} mol/L   ecart {error:+0.0;-0.0} % : {verdict}";
            }
        }

        protected override void OnReset() { inRangeSince = -1f; weighed = finalMl = finalG = 0f; Concentration = 0f; rinsing = transferred = false; lostSince = -1f; blocked = original = null; }

        protected override void AutoGesture(int i)
        {
            Vessel source = water.GetComponent<Vessel>();
            switch (i)
            {
                case 0: if (!BeakerOnPan) Place(beaker, balance.Pan.position + Vector3.up * .002f, Quaternion.identity); else balance.Tare(); break;
                case 1: if (KiIn(beaker) < 1f) beaker.Add(Sp.KISolid, TargetG); break;
                case 2: beaker.Receive(source.Draw(40f)); break;
                case 3: beaker.ForceDissolve(); break;
                case 4: if (!flask.FunnelOn) flask.Attach(funnel); break;
                case 5: beaker.GetComponent<PourSpout>().PourInto(flask.Vessel, beaker.Volume); break;
                case 6: if (!rinsing) beaker.Receive(source.Draw(10f)); else beaker.GetComponent<PourSpout>().PourInto(flask.Vessel, beaker.Volume); break;
                case 7: if (flask.FunnelOn) flask.Detach(); else { flask.Vessel.Receive(source.Draw(TargetMl - flask.Vessel.Volume)); flask.MarkRead(); } break;
                case 8: if (!flask.Stoppered) flask.Attach(stopper); break;
                case 9: flask.ForceMix(); break;
                case 10: if (flask.Stoppered) flask.Detach(); else flask.GetComponent<PourSpout>().PourInto(bottle, 25f); break;
            }
        }
    }
}
