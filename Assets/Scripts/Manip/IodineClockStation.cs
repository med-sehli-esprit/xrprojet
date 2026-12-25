using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // =====================================================================================================
    /// <summary>4 - Horloge a iode : A + B, la solution reste incolore puis devient bleu-noir d'un coup.</summary>
    public sealed class IodineClockStation : ManipStation
    {
        [SerializeField] private Vessel bottleA, bottleB, beaker;
        [SerializeField] private TMPro.TextMeshPro stopwatch;
        private IodineClock running;

        public override string Title => "4 - Horloge a iode";
        public void Configure(Vessel a, Vessel b, Vessel mix, TMPro.TextMeshPro watch) { bottleA = a; bottleB = b; beaker = mix; stopwatch = watch; }

        protected override void BuildSteps()
        {
            steps.Add(new Step("Verser la solution A dans le becher", () => beaker.Has(Sp.KIO3, 15f), () => bottleA.Held ? beaker.transform : bottleA.transform));
            steps.Add(new Step("Verser la solution B : le chronometre demarre", () => beaker.HasFired("clock"), () => bottleB.Held ? beaker.transform : bottleB.transform));
            steps.Add(new Step("Attendre... et regarder le becher !", () => running != null && running.Done, () => beaker.transform));
        }

        protected override void OnReset() { running = null; }

        protected override void Update()
        {
            if (running == null) running = beaker.GetComponent<IodineClock>();
            if (running != null && running.Done) Note($"Virage bleu-noir d'un coup apres {running.Elapsed:0.0} s !");
            if (stopwatch != null)
            {
                float t = running != null ? running.Elapsed : 0f;
                stopwatch.text = $"{(int)(t / 60f):00}:{t % 60f:00.0}";
                stopwatch.color = running != null && running.Done ? new Color(.5f, 1f, .8f) : Color.white;
            }
            base.Update();
        }

        protected override void AutoGesture(int i)
        {
            if (i == 0) bottleA.GetComponent<PourSpout>().PourInto(beaker, 20f);
            else if (i == 1) bottleB.GetComponent<PourSpout>().PourInto(beaker, 20f);
            else if (i == 2 && running != null) running.FastForward();
        }
    }
}
