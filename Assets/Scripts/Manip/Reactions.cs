using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Regles de reaction evaluees sur le contenu reel d'un recipient (ce que l'utilisateur y a verse).
    /// Precipites, virage de la phenolphtaleine, decomposition catalysee de H2O2, horloge a iode.
    /// </summary>
    public static class Reactions
    {
        private struct Precip { public Sp A, B; public Color C; public string Name; public Precip(Sp a, Sp b, Color c, string n) { A = a; B = b; C = c; Name = n; } }

        private static readonly Precip[] Precipitates =
        {
            new Precip(Sp.AgNO3, Sp.NaCl,      new Color(.97f, .97f, .95f), "AgCl blanc (noircit a la lumiere)"),
            new Precip(Sp.AgNO3, Sp.KI,        new Color(.98f, .95f, .62f), "AgI jaune pale"),
            new Precip(Sp.AgNO3, Sp.SolutionX, new Color(.97f, .97f, .95f), "precipite blanc : X contient des ions chlorure Cl-"),
            new Precip(Sp.CuSO4, Sp.NaOH,      new Color(.35f, .65f, 1f),   "Cu(OH)2 bleu"),
            new Precip(Sp.FeCl3, Sp.NaOH,      new Color(.62f, .3f, .1f),   "Fe(OH)3 rouille"),
            new Precip(Sp.SolutionX, Sp.NaOH,  new Color(.62f, .3f, .1f),   "precipite rouille : X contient des ions fer III Fe3+"),
            new Precip(Sp.PbNO3, Sp.KI,        new Color(1f, .85f, .05f),   "PbI2 jaune d'or"),
        };

        /// <summary>Derniere observation par recipient (lue par les postes).</summary>
        public static string LastObservation(Vessel v) => v != null && v.TryGetComponent(out Observation o) ? o.Text : null;

        public static void Evaluate(Vessel v)
        {
            if (v.IsWaste) return;

            // precipites : quantite = reactif limitant
            float total = 0f; Color colour = Color.white; string name = null;
            foreach (Precip p in Precipitates)
            {
                float a = v.Contents.Get(p.A), b = v.Contents.Get(p.B);
                if (a < .02f || b < .02f) continue;
                float amount = Mathf.Min(a, b);
                if (amount > total) { colour = p.C; name = p.Name; }
                total += amount;
                if (v.Fire("precip:" + p.Name)) Observation.Set(v, "Precipite : " + p.Name);
            }
            if (total > v.PrecipitateAmount + .01f)
            {
                Vector3 local = v.transform.InverseTransformPoint(new Vector3(v.transform.position.x, v.SurfaceY - .01f, v.transform.position.z));
                ParticleSystem ps = ManipFX.Precipitate(v.transform, local, .008f, colour);
                var main = ps.main; main.stopAction = ParticleSystemStopAction.Destroy;
                ps.Play();
                v.SetPrecipitate(colour, total);
            }

            // phenolphtaleine en milieu basique : rose
            if (v.Has(Sp.Phenol, .03f) && (v.Has(Sp.NaOH, .05f)))
            {
                v.SetReactionColor(new Color(1f, .1f, .6f, .6f), Mathf.Clamp01(v.Contents.Get(Sp.NaOH) / 1.5f));
                if (v.Fire("phenol")) Observation.Set(v, "La phenolphtaleine vire au rose : milieu basique (NaOH forme)");
            }

            // dentifrice d'elephant : 2 H2O2 -> 2 H2O + O2, catalyse par I-
            float catalyst = v.Dissolved(Sp.KISolid) + v.Contents.Get(Sp.KI) * .1f;
            if (v.Has(Sp.H2O2, 8f) && catalyst > .2f && v.Fire("elephant"))
            {
                ElephantFoam f = v.gameObject.AddComponent<ElephantFoam>();
                f.Begin(v, catalyst);
            }

            // chou rouge : indicateur naturel, la couleur depend du pH
            if (v.Has(Sp.Cabbage, .3f))
            {
                float ph = CabbagePh(v, out string kind);
                Color c = CabbageColor(ph);
                v.SetReactionColor(c, 1f);
                if (kind != null && v.Fire("chou:" + kind)) Observation.Set(v, $"Chou rouge {CabbageName(ph)} : pH ~ {ph:0} ({kind})");
            }

            // feu tricolore : glucose + soude + indigo carmin
            if (v.Has(Sp.GlucoseBase, 5f) && v.Has(Sp.Indigo, .1f) && v.Fire("feu"))
                v.gameObject.AddComponent<TrafficLight>().Begin(v);

            // horloge a iode : A (iodate) + B (hydrogenosulfite + amidon)
            if (v.Has(Sp.KIO3, 1f) && v.Has(Sp.NaHSO3Starch, 1f) && v.Fire("clock"))
            {
                IodineClock c = v.gameObject.AddComponent<IodineClock>();
                c.Begin(v);
            }
        }

        public static void Shaken(Vessel v) { if (v.TryGetComponent(out TrafficLight t)) t.Shake(); }
        public static void Tick(Vessel v, float dt) { }

        /// <summary>pH apparent d'un melange au chou rouge (le produit ajoute en plus grande quantite l'emporte).</summary>
        public static float CabbagePh(Vessel v, out string kind)
        {
            float lemon = v.Contents.Get(Sp.Lemon), lessive = v.Contents.Get(Sp.Lessive) + v.Contents.Get(Sp.NaOH), bicarb = v.Contents.Get(Sp.Bicarb);
            float most = Mathf.Max(lemon, Mathf.Max(lessive, bicarb));
            if (most < .2f) { kind = v.Has(Sp.Water, 1f) ? "neutre" : null; return 7f; }
            if (most == lemon) { kind = "acide"; return 2f; }
            if (most == lessive) { kind = "tres basique"; return 12f; }
            kind = "basique"; return 8.5f;
        }

        public static Color CabbageColor(float ph)
        {
            Color[] c = { new Color(.95f, .05f, .15f, .85f), new Color(1f, .25f, .55f, .85f), new Color(.45f, .12f, .6f, .85f), new Color(.15f, .35f, .95f, .85f), new Color(.1f, .75f, .45f, .85f), new Color(.95f, .9f, .1f, .85f) };
            float[] at = { 2f, 4f, 7f, 8.5f, 10f, 12f };
            if (ph <= at[0]) return c[0];
            for (int i = 1; i < at.Length; i++) if (ph <= at[i]) return Color.Lerp(c[i - 1], c[i], (ph - at[i - 1]) / (at[i] - at[i - 1]));
            return c[c.Length - 1];
        }

        public static string CabbageName(float ph) => ph < 3f ? "rouge" : ph < 6f ? "rose" : ph < 8f ? "violet" : ph < 9.5f ? "bleu" : ph < 11f ? "vert" : "jaune";
    }

    /// <summary>Texte d'observation attache a un recipient.</summary>
    public sealed class Observation : MonoBehaviour
    {
        public string Text { get; private set; }
        public float Time { get; private set; }
        public static void Set(Vessel v, string text)
        {
            if (!v.TryGetComponent(out Observation o)) o = v.gameObject.AddComponent<Observation>();
            o.Text = text; o.Time = UnityEngine.Time.time;
            VRHud.Confirm(text);
        }
    }

    /// <summary>Eruption de mousse : debit selon le catalyseur, mousse abondante seulement avec du savon.</summary>
    public sealed class ElephantFoam : MonoBehaviour, IResettable
    {
        public void ResetState() { if (foam != null) Destroy(foam.gameObject); if (steam != null) Destroy(steam.gameObject); Destroy(this); }
        private Vessel v; private ParticleSystem foam, steam; private float t; private float power; private bool soap;
        public float Peak { get; private set; }

        public void Begin(Vessel vessel, float catalyst)
        {
            v = vessel;
            soap = v.Has(Sp.Soap, .3f);
            power = Mathf.Clamp(catalyst / 1.5f, .35f, 1.6f) * Mathf.Clamp(v.Contents.Get(Sp.H2O2) / 40f, .4f, 1.4f);
            Transform mouth = v.Mouth != null ? v.Mouth.transform : v.transform;
            foam = ManipFX.Foam(mouth, Vector3.zero, v.Mouth != null ? v.Mouth.Radius : .03f);
            Color c = v.Has(Sp.Dye, .05f) ? Chem.Tint(Sp.Dye) : Color.white; c.a = 1f;
            Color light = Color.Lerp(c, Color.white, .55f);
            var main = foam.main; main.startColor = new ParticleSystem.MinMaxGradient(c, light);
            if (!soap) { main.startSize = new ParticleSystem.MinMaxCurve(.01f, .02f); main.startSpeed = new ParticleSystem.MinMaxCurve(.2f, .4f); }
            foam.Play();
            steam = ManipFX.Steam(mouth, new Vector3(0f, .03f, 0f), new Color(1f, 1f, 1f, .5f));
            var se = steam.emission; se.rateOverTime = 25f; steam.Play();
            ManipAudio.Play(ManipAudio.Kind.Whoosh, mouth.position, 1f);
            Observation.Set(v, soap ? "Eruption de mousse : O2 piege par le savon, reaction exothermique" : "Degagement gazeux sans mousse : il manque le liquide vaisselle");
        }

        private void Update()
        {
            if (v == null) return;
            t += Time.deltaTime;
            // debit : montee brutale puis decroissance (H2O2 consomme)
            float rate = power * (soap ? 520f : 60f) * Mathf.Clamp01(t * 3f) * Mathf.Exp(-t / 3.2f);
            var e = foam.emission; e.rateOverTime = rate;
            Peak = Mathf.Max(Peak, rate);
            if (t < 6f) v.TemperatureC = Mathf.Min(78f, v.TemperatureC + Time.deltaTime * 9f * power);   // reaction exothermique
            if (t > 14f) { foam.Stop(); steam.Stop(); enabled = false; }
        }
    }

    /// <summary>
    /// Horloge a iode : la solution reste incolore pendant un temps qui depend de la concentration en iodate,
    /// puis vire brusquement au bleu-noir (complexe iode-amidon).
    /// </summary>
    public sealed class IodineClock : MonoBehaviour, IResettable
    {
        public void ResetState() => Destroy(this);
        private Vessel v; private float started; private float delay; private bool done;
        public float Elapsed => done ? delay : Time.time - started;
        public bool Done => done;
        public float FractionA { get; private set; }
        public float TemperatureC { get; private set; }
        public System.Action<IodineClock> Turned;
        public float Delay => delay;
        public void FastForward() { delay = Mathf.Min(delay, Time.time - started + .2f); }

        public void Begin(Vessel vessel)
        {
            v = vessel; started = Time.time;
            FractionA = v.Contents.Get(Sp.KIO3) / Mathf.Max(1f, v.Volume);
            TemperatureC = v.TemperatureC;
            // t inversement proportionnel a [IO3-] (et plus rapide a chaud) ; t = 10 s pour un melange 50/50 a 20 C
            delay = 10f * .5f / Mathf.Max(.05f, FractionA) * Mathf.Pow(.5f, (TemperatureC - 20f) / 10f);
            delay *= Random.Range(.97f, 1.03f);
            Observation.Set(v, "Melange incolore... chronometre lance");
        }

        private void Update()
        {
            if (done || v == null) return;
            if (!v.HasFired("clock")) { enabled = false; return; }   // becher vide avant le virage
            if (Time.time - started < delay) return;
            done = true;
            v.SnapReactionColor(new Color(.04f, .05f, .2f, .95f));
            Observation.Set(v, $"Virage bleu-noir apres {delay:0.0} s");
            Turned?.Invoke(this);
        }
    }

    /// <summary>Remis a zero par le bouton "Recommencer" d'un poste.</summary>
    public interface IResettable { void ResetState(); }

    /// <summary>
    /// Feu tricolore : le glucose reduit l'indigo carmin (vert -> rouge -> jaune) ;
    /// en agitant, l'oxygene de l'air le re-oxyde et la solution redevient verte.
    /// </summary>
    public sealed class TrafficLight : MonoBehaviour, IResettable
    {
        private Vessel v;
        public float Oxygen { get; private set; } = 1f;
        public bool ReachedYellow { get; private set; }
        public bool ReachedRed { get; private set; }
        public int Revivals { get; private set; }
        private bool wasYellow;

        public void Begin(Vessel vessel) { v = vessel; Observation.Set(v, "Solution verte : l'indicateur est oxyde"); }
        public void ResetState() => Destroy(this);

        public void Shake()
        {
            float before = Oxygen;
            Oxygen = Mathf.Min(1f, Oxygen + Time.deltaTime * 1.2f);
            if (wasYellow && Oxygen > .75f && before <= .75f)
            {
                Revivals++; wasYellow = false;
                Observation.Set(v, "En agitant, l'oxygene de l'air re-oxyde l'indicateur : retour au vert !");
                ManipAudio.Play(ManipAudio.Kind.Success, v.transform.position, .5f);
            }
        }

        /// <summary>Test sans casque.</summary>
        public void ForceShake() { for (int i = 0; i < 60; i++) Shake(); Oxygen = 1f; if (wasYellow) { Revivals++; wasYellow = false; Observation.Set(v, "En agitant, l'oxygene de l'air re-oxyde l'indicateur : retour au vert !"); } }
        public void FastForward() { Oxygen = .05f; }

        private void Update()
        {
            if (v == null) return;
            if (!v.Has(Sp.Indigo, .05f)) { Destroy(this); return; }
            Oxygen = Mathf.Max(0f, Oxygen - Time.deltaTime / 22f);
            Color green = new Color(.1f, .8f, .3f, .85f), red = new Color(.9f, .1f, .12f, .85f), yellow = new Color(1f, .82f, .1f, .85f);
            Color c = Oxygen > .5f ? Color.Lerp(red, green, (Oxygen - .5f) * 2f) : Color.Lerp(yellow, red, Oxygen * 2f);
            v.SnapReactionColor(c);
            if (!ReachedRed && Oxygen < .5f) { ReachedRed = true; Observation.Set(v, "Rouge : l'indicateur est en partie reduit par le glucose"); }
            if (Oxygen < .12f && !wasYellow)
            {
                wasYellow = true;
                if (!ReachedYellow) { ReachedYellow = true; Observation.Set(v, "Jaune : l'indicateur est completement reduit"); }
            }
        }
    }
}
