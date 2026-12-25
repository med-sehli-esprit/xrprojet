using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Especes chimiques manipulees (solutions en mL, solides en g).</summary>
    public enum Sp
    {
        Water, HotWater, H2O2, Soap, Dye, KI, KISolid,
        AgNO3, NaCl, CuSO4, NaOH, FeCl3, PbNO3, SolutionX,
        KIO3, NaHSO3Starch, Phenol, HCl,
        LiCl, NaClSalt, KCl, CuCl2, SrCl2, CaCl2, SaltX, Na,
        Cabbage, Lemon, Bicarb, Lessive, GlucoseBase, Indigo, Na2SO4
    }

    public static class Chem
    {
        private struct Info
        {
            public string Name, Formula; public Color Tint; public bool Solid; public float Density;
            public Info(string n, string f, Color c, bool solid = false, float density = 1f) { Name = n; Formula = f; Tint = c; Solid = solid; Density = density; }
        }

        private static readonly Dictionary<Sp, Info> Table = new Dictionary<Sp, Info>
        {
            { Sp.Water,        new Info("eau distillee", "H2O", new Color(.78f,.9f,1f,.30f)) },
            { Sp.HotWater,     new Info("eau chaude (60 C)", "H2O", new Color(.8f,.9f,1f,.30f)) },
            { Sp.H2O2,         new Info("peroxyde d'hydrogene 30 %", "H2O2", new Color(.85f,.95f,1f,.32f), false, 1.11f) },
            { Sp.Soap,         new Info("liquide vaisselle", "tensioactif", new Color(.55f,.95f,.55f,.75f)) },
            { Sp.Dye,          new Info("colorant alimentaire", "colorant", new Color(.95f,.15f,.35f,.92f)) },
            { Sp.KI,           new Info("solution d'iodure de potassium", "KI (aq)", new Color(.95f,.95f,.8f,.35f)) },
            { Sp.KISolid,      new Info("iodure de potassium", "KI (s)", new Color(.97f,.97f,.95f,1f), true) },
            { Sp.AgNO3,        new Info("nitrate d'argent 0,1 mol/L", "AgNO3", new Color(.85f,.9f,.95f,.30f)) },
            { Sp.NaCl,         new Info("chlorure de sodium 0,1 mol/L", "NaCl", new Color(.85f,.92f,1f,.30f)) },
            { Sp.CuSO4,        new Info("sulfate de cuivre 0,1 mol/L", "CuSO4", new Color(.2f,.55f,1f,.62f)) },
            { Sp.NaOH,         new Info("soude 0,1 mol/L", "NaOH", new Color(.85f,.92f,1f,.30f)) },
            { Sp.FeCl3,        new Info("chlorure de fer III 0,1 mol/L", "FeCl3", new Color(.95f,.7f,.2f,.62f)) },
            { Sp.PbNO3,        new Info("nitrate de plomb 0,1 mol/L", "Pb(NO3)2", new Color(.85f,.9f,.95f,.30f)) },
            { Sp.SolutionX,    new Info("solution inconnue X", "X", new Color(.95f,.72f,.25f,.55f)) },
            { Sp.KIO3,         new Info("solution A : iodate de potassium", "KIO3", new Color(.85f,.92f,1f,.30f)) },
            { Sp.NaHSO3Starch, new Info("solution B : hydrogenosulfite + amidon", "NaHSO3 + amidon", new Color(.9f,.92f,.95f,.36f)) },
            { Sp.Phenol,       new Info("phenolphtaleine", "indicateur", new Color(.9f,.92f,.95f,.35f)) },
            { Sp.HCl,          new Info("acide chlorhydrique (nettoyage)", "HCl", new Color(.85f,.92f,1f,.30f)) },
            { Sp.LiCl,         new Info("chlorure de lithium", "LiCl", Color.white, true) },
            { Sp.NaClSalt,     new Info("chlorure de sodium", "NaCl", Color.white, true) },
            { Sp.KCl,          new Info("chlorure de potassium", "KCl", Color.white, true) },
            { Sp.CuCl2,        new Info("chlorure de cuivre II", "CuCl2", new Color(.35f,.75f,.65f), true) },
            { Sp.SrCl2,        new Info("chlorure de strontium", "SrCl2", Color.white, true) },
            { Sp.CaCl2,        new Info("chlorure de calcium", "CaCl2", Color.white, true) },
            { Sp.SaltX,        new Info("sel inconnu X", "X", new Color(.95f,.95f,.9f), true) },
            { Sp.Na,           new Info("sodium metallique (sous huile)", "Na", new Color(.75f,.76f,.78f), true) },
            { Sp.Cabbage,      new Info("jus de chou rouge", "anthocyanes", new Color(.42f,.12f,.55f,.85f)) },
            { Sp.Lemon,        new Info("jus de citron", "acide citrique", new Color(1f,.97f,.6f,.45f)) },
            { Sp.Bicarb,       new Info("bicarbonate de soude", "NaHCO3", new Color(.9f,.95f,1f,.35f)) },
            { Sp.Lessive,      new Info("lessive (soude diluee)", "NaOH dilue", new Color(.85f,.92f,1f,.35f)) },
            { Sp.GlucoseBase,  new Info("glucose + soude", "C6H12O6 + NaOH", new Color(.88f,.93f,1f,.35f)) },
            { Sp.Indigo,       new Info("indigo carmin", "indicateur", new Color(.1f,.2f,.85f,.9f)) },
            { Sp.Na2SO4,       new Info("eau + sulfate de sodium", "Na2SO4 (aq)", new Color(.8f,.9f,1f,.3f)) },
        };

        /// <summary>Le sel inconnu X du test de flamme (tire au hasard au lancement).</summary>
        public static Sp UnknownSalt = Sp.CuCl2;

        public static string Name(Sp s) => Table[s].Name;
        public static string Formula(Sp s) => Table[s].Formula;
        public static Color Tint(Sp s) => Table[s].Tint;
        public static bool IsSolid(Sp s) => Table[s].Solid;
        public static float Density(Sp s) => Table[s].Density;

        /// <summary>Couleur de flamme (test de flamme) d'un sel : couleur et nom de l'observation.</summary>
        public static bool FlameColor(Sp salt, out Color color, out string description)
        {
            switch (salt)
            {
                case Sp.LiCl:     color = new Color(1f, .08f, .18f); description = "rouge carmin (Li+)"; return true;
                case Sp.NaClSalt: color = new Color(1f, .78f, .08f); description = "jaune orange intense (Na+)"; return true;
                case Sp.KCl:      color = new Color(.72f, .45f, 1f);  description = "lilas pale (K+)"; return true;
                case Sp.CuCl2:    color = new Color(.15f, 1f, .55f);  description = "vert-bleu (Cu2+)"; return true;
                case Sp.SrCl2:    color = new Color(1f, .02f, .05f);  description = "rouge vif (Sr2+)"; return true;
                case Sp.CaCl2:    color = new Color(1f, .42f, .08f);  description = "rouge brique (Ca2+)"; return true;
                case Sp.SaltX:    FlameColor(UnknownSalt, out color, out description); description = description.Substring(0, description.IndexOf('(')).Trim(); return true;
                default: color = new Color(.35f, .55f, 1f); description = "flamme bleue (aucun ion)"; return false;
            }
        }
    }

    /// <summary>Contenu d'un recipient : quantites par espece (mL pour les solutions, g pour les solides).</summary>
    public sealed class Mixture
    {
        private readonly Dictionary<Sp, float> amounts = new Dictionary<Sp, float>();
        private readonly Dictionary<Sp, float> undissolved = new Dictionary<Sp, float>();

        public IEnumerable<KeyValuePair<Sp, float>> Amounts => amounts;
        public float Get(Sp s) => amounts.TryGetValue(s, out float v) ? v : 0f;
        public float Undissolved(Sp s) => undissolved.TryGetValue(s, out float v) ? v : 0f;
        public float TotalUndissolved { get { float t = 0f; foreach (var kv in undissolved) t += kv.Value; return t; } }

        /// <summary>Volume de liquide (mL).</summary>
        public float Volume { get { float v = 0f; foreach (var kv in amounts) if (!Chem.IsSolid(kv.Key)) v += kv.Value; return v; } }
        public float SolidMass { get { float m = 0f; foreach (var kv in amounts) if (Chem.IsSolid(kv.Key)) m += kv.Value; return m; } }
        public float Mass { get { float m = 0f; foreach (var kv in amounts) m += Chem.IsSolid(kv.Key) ? kv.Value : kv.Value * Chem.Density(kv.Key); return m; } }
        public bool IsEmpty => amounts.Count == 0;

        public void Add(Sp s, float amount)
        {
            if (amount <= 0f) return;
            amounts[s] = Get(s) + amount;
            if (Chem.IsSolid(s)) undissolved[s] = Undissolved(s) + amount;
        }

        /// <summary>Dissout jusqu'a "fraction" du solide non dissous (s'il y a de l'eau).</summary>
        public bool Dissolve(float fraction)
        {
            if (Volume < .5f || undissolved.Count == 0) return false;
            var keys = new List<Sp>(undissolved.Keys);
            foreach (Sp s in keys)
            {
                float left = undissolved[s] * (1f - Mathf.Clamp01(fraction));
                if (left < .005f) undissolved.Remove(s); else undissolved[s] = left;
            }
            return true;
        }

        public void TakeSolid(Sp s, float grams)
        {
            float taken = Mathf.Min(grams, Undissolved(s));
            if (taken <= 0f) return;
            amounts[s] = Get(s) - taken; undissolved[s] = Undissolved(s) - taken;
            if (amounts[s] < .0005f) amounts.Remove(s);
            if (undissolved[s] < .0005f) undissolved.Remove(s);
        }

        /// <summary>Retire "ml" de liquide (avec la meme proportion de tout ce qui est dissous).</summary>
        public Mixture Take(float ml)
        {
            Mixture part = new Mixture();
            float volume = Volume;
            if (volume <= 0f || ml <= 0f) return part;
            float f = Mathf.Clamp01(ml / volume);
            var keys = new List<Sp>(amounts.Keys);
            foreach (Sp s in keys)
            {
                bool solidLeftBehind = Chem.IsSolid(s);
                float dissolvedPart = amounts[s] - Undissolved(s);
                float moved = solidLeftBehind ? dissolvedPart * f : amounts[s] * f;
                if (moved <= 0f) continue;
                part.amounts[s] = moved;
                amounts[s] -= moved;
                if (amounts[s] < .0005f) amounts.Remove(s);
            }
            return part;
        }

        public void Merge(Mixture other)
        {
            foreach (var kv in other.amounts) amounts[kv.Key] = Get(kv.Key) + kv.Value;
            foreach (var kv in other.undissolved) undissolved[kv.Key] = Undissolved(kv.Key) + kv.Value;
        }

        public void Clear() { amounts.Clear(); undissolved.Clear(); }

        /// <summary>Couleur moyenne ponderee par les volumes.</summary>
        public Color Color()
        {
            float total = 0f; Color c = new Color(0, 0, 0, 0);
            foreach (var kv in amounts)
            {
                if (Chem.IsSolid(kv.Key)) continue;
                float w = kv.Value * (kv.Key == Sp.Dye ? 40f : kv.Key == Sp.CuSO4 || kv.Key == Sp.FeCl3 || kv.Key == Sp.SolutionX ? 3f : 1f);
                c += Chem.Tint(kv.Key) * w; total += w;
            }
            return total > 0f ? c / total : new Color(.8f, .9f, 1f, .3f);
        }

        public string Describe()
        {
            if (IsEmpty) return "vide";
            StringBuilder sb = new StringBuilder();
            foreach (var kv in amounts)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(Chem.IsSolid(kv.Key) ? $"{kv.Value:0.00} g {Chem.Formula(kv.Key)}" : $"{kv.Value:0.#} mL {Chem.Formula(kv.Key)}");
            }
            return sb.ToString();
        }
    }
}
