using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    // Les 8 experiences : phase A (materiel apporte, geree par ManipStation), phase B = 3 ou 4 gestes simples.

    // =====================================================================================================
    /// <summary>1 - Tests de flamme : chaque metal colore la flamme ; retrouver le sel mystere X.</summary>
    public sealed class FlameTestStation : ManipStation
    {
        [SerializeField] private BunsenBurner burner;
        [SerializeField] private FlameLoop loop;
        [SerializeField] private Vessel hcl;
        [SerializeField] private ReagentSource[] salts;      // 4 sels connus puis X en dernier
        private readonly HashSet<Sp> seen = new HashSet<Sp>();
        private string answer;

        public override string Title => "1 - Tests de flamme";
        public void Configure(BunsenBurner b, FlameLoop l, Vessel acid, ReagentSource[] dishes) { burner = b; loop = l; hcl = acid; salts = dishes; }

        protected override void Start()
        {
            Sp[] known = { Sp.LiCl, Sp.NaClSalt, Sp.CuCl2, Sp.SrCl2 };
            Chem.UnknownSalt = known[Random.Range(0, known.Length)];
            base.Start();
            if (loop != null) loop.Observed += OnObserved;
        }

        private void OnObserved(Sp salt, string description, bool contaminated)
        {
            if (contaminated) { Note($"{Chem.Formula(salt)} : couleur melangee -> nettoie l'anse dans HCl"); return; }
            seen.Add(salt);
            if (salt == Sp.SaltX) { answer = Chem.Formula(Chem.UnknownSalt); Note($"Sel X : flamme {description} = meme couleur que {answer} !"); }
            else Note($"{Chem.Formula(salt)} : flamme {description}");
        }

        private int KnownSeen() { int n = 0; foreach (ReagentSource s in salts) if (s.Species != Sp.SaltX && seen.Contains(s.Species)) n++; return n; }
        private ReagentSource NextKnown() { foreach (ReagentSource s in salts) if (s.Species != Sp.SaltX && !seen.Contains(s.Species)) return s; return null; }
        private ReagentSource X() { foreach (ReagentSource s in salts) if (s.Species == Sp.SaltX) return s; return null; }

        protected override void BuildSteps()
        {
            steps.Add(new Step("Allumer le bec Bunsen (bouton du gaz)", () => burner.Lit, () => burner.transform));
            steps.Add(new Step("Nettoyer l'anse : la tremper dans le becher de HCl", () => loop.Washes > 0, () => loop.Held ? hcl.transform : loop.transform));
            steps.Add(new Step("Tester les 4 sels : anse dans le sel puis dans la flamme", () => KnownSeen() >= 4, () => SaltTarget(NextKnown())));
            steps.Add(new Step("Tester le sel mystere X : de quel metal s'agit-il ?", () => seen.Contains(Sp.SaltX), () => SaltTarget(X())));
        }

        private Transform SaltTarget(ReagentSource dish)
        {
            if (dish == null) return burner.FlamePoint;
            if (!loop.Held) return loop.transform;
            var held = loop.Salts;
            if (held.Count > 0 && held[held.Count - 1] == dish.Species) return burner.FlamePoint;
            if (held.Count > 0) return hcl.transform;
            return dish.transform;
        }

        protected override string Readings => $"Sels testes : {KnownSeen()} / 4" + (answer != null ? $"   X = {answer}" : "");
        protected override void OnReset() { seen.Clear(); answer = null; }

        protected override void AutoGesture(int i)
        {
            if (i == 0) { burner.Ignite(); return; }
            if (i == 1) { loop.Wash(); return; }
            ReagentSource dish = i == 2 ? NextKnown() : X();
            if (dish == null) return;
            if (loop.Salts.Count > 0) loop.Wash();
            if (!burner.Lit) burner.Ignite();
            loop.Dip(dish.Species);
            loop.TestBurn(burner);
        }
    }

}
