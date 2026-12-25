using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Allumette : gachette = la craquer (elle brule 25 s). Approchee du tube H2 : POP.</summary>
    public sealed class Match : HandTool, IResettable
    {
        [SerializeField] private Transform head;
        private ParticleSystem flame;
        private float burning;
        private HofmannCell[] cells;
        public bool Lit => burning > 0f;

        public void Configure(Transform matchHead) { head = matchHead; }

        protected override void Awake() { base.Awake(); }

        private void Start()
        {
            flame = ManipFX.Flame(tip, Vector3.zero);
            var main = flame.main; main.startSize = new ParticleSystem.MinMaxCurve(.012f, .02f); main.startSpeed = .05f;
            var col = flame.colorOverLifetime; col.color = ManipFX.FlameGradient(new Color(1f, .6f, .15f));
            flame.Stop();
        }

        public override void Trigger() => Strike();

        public void Strike()
        {
            if (Lit) return;
            burning = 25f;
            ManipFX.Burst(tip.position, new Color(1f, .7f, .2f), 15, .3f, .006f, .2f, 0f);
            ManipAudio.Play(ManipAudio.Kind.Fizz, tip.position, .3f);
            if (flame != null) flame.Play();
        }

        public void ResetState() { burning = 0f; if (flame != null) flame.Stop(); }

        protected override void Update()
        {
            base.Update();
            if (!Lit) return;
            burning -= Time.deltaTime;
            if (burning <= 0f) { if (flame != null) flame.Stop(); return; }
            if (cells == null || cells.Length == 0) cells = FindObjectsByType<HofmannCell>(FindObjectsSortMode.None);
            foreach (HofmannCell c in cells)
            {
                if (c == null) continue;
                int before = c.Pops;
                if (c.TryFlame(tip.position) && c.Pops > before) { burning = 0f; flame.Stop(); }   // le souffle eteint l'allumette
            }
        }

        /// <summary>Test sans casque : allumette enflammee au sommet du tube H2.</summary>
        public void AutoPop(HofmannCell c) { Strike(); c.TryFlame(c.TopH2.position); burning = 0f; if (flame != null) flame.Stop(); }
    }
}
