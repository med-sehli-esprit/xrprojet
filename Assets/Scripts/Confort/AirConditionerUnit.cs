using TMPro;
using UnityEngine;

namespace ChemLab.Confort
{
    /// <summary>Unite murale de climatisation : volet motorise, souffle d'air, bruit et afficheur.</summary>
    public sealed class AirConditionerUnit : MonoBehaviour
    {
        [SerializeField] private Transform flap;
        [SerializeField] private ParticleSystem air;
        [SerializeField] private AudioSource sound;
        [SerializeField] private TMP_Text led;
        private static AudioClip noise;
        private static readonly Color Cool = new Color(.55f, .82f, 1f), Neutral = new Color(.9f, .95f, 1f), Hot = new Color(1f, .68f, .4f);
        private float open, flow; private string shown;

        public float Opening => open;
        public bool Blowing => air != null && air.isEmitting;

        public void Configure(Transform flapPivot, ParticleSystem particles, AudioSource source, TMP_Text text) { flap = flapPivot; air = particles; sound = source; led = text; }

        /// <param name="targetFlow">0 = arret, 1 = ventilation maximale</param>
        /// <param name="heat">-1 = froid, +1 = chaud</param>
        public void Drive(float targetFlow, float heat, float setpoint)
        {
            open = Mathf.MoveTowards(open, targetFlow > 0f ? 1f : 0f, Time.deltaTime * .8f);
            // l'air ne sort qu'une fois le volet ouvert ; a l'arret le souffle retombe avant la fermeture
            flow = Mathf.MoveTowards(flow, open > .6f ? targetFlow : 0f, Time.deltaTime * .8f);
            if (flap != null) flap.localRotation = Quaternion.Euler(Mathf.Lerp(0f, -55f, open) - (flow > 0f ? Mathf.Sin(Time.time * .7f) * 12f : 0f), 0f, 0f);
            if (air != null)
            {
                var emission = air.emission; emission.rateOverTime = 70f * flow;
                var main = air.main; main.startSpeed = Mathf.Lerp(.8f, 2.2f, flow);
                Color c = heat < 0f ? Color.Lerp(Neutral, Cool, -heat) : Color.Lerp(Neutral, Hot, heat); c.a = .16f;
                main.startColor = c;
                if (flow > 0f && !air.isPlaying) air.Play();
                else if (flow <= 0f && air.isPlaying) air.Stop();
            }
            if (sound != null)
            {
                if (noise == null) noise = MakeNoise();
                sound.volume = .22f * flow;
                if (flow > 0f && !sound.isPlaying) { sound.clip = noise; sound.loop = true; sound.Play(); }
                else if (flow <= 0f && sound.isPlaying) sound.Stop();
            }
            string text = targetFlow > 0f ? setpoint.ToString("0.0") : "";
            if (led != null && text != shown) { shown = text; led.text = text; }
        }

        // souffle grave, boucle sans couture (la fin est fondue dans le debut)
        private static AudioClip MakeNoise()
        {
            const int rate = 22050, n = rate * 3, fade = rate / 2;
            float[] raw = new float[n + fade]; System.Random rnd = new System.Random(5); float lp = 0f;
            for (int i = 0; i < raw.Length; i++) { lp += ((float)(rnd.NextDouble() * 2 - 1) - lp) * .12f; raw[i] = lp * 1.8f; }
            float[] d = new float[n];
            for (int i = 0; i < n; i++) d[i] = i < fade ? Mathf.Lerp(raw[n + i], raw[i], i / (float)fade) : raw[i];
            AudioClip clip = AudioClip.Create("Souffle clim", n, 1, rate, false); clip.SetData(d, 0);
            return clip;
        }
    }
}
