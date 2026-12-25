using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Agitateur en verre : la pointe dans le liquide, tourner pour dissoudre (immobile, il ne fait rien).</summary>
    public sealed class StirringRod : HandTool
    {
        private const float PerMetre = 8f;
        private Vector3 last;
        private float nextPulse;

        protected override void Enter(Mouth m) { last = tip.position; }

        protected override void Stay(Mouth m)
        {
            float moved = Mathf.Min((tip.position - last).magnitude, .05f);
            last = tip.position;
            if (m.Vessel == null || moved < .0002f || m.Vessel.Contents.TotalUndissolved <= 0f) return;
            m.Vessel.Stir(1f - Mathf.Exp(-PerMetre * moved));
            if (Time.time > nextPulse) { nextPulse = Time.time + .12f; Haptic(.12f, .03f); }
        }
    }
}
