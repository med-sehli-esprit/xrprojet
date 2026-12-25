using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Voltametre de Hofmann : on le remplit d'eau salee, on allume le generateur, les gaz s'accumulent
    /// en haut des tubes (H2 cote -, deux fois plus que O2 cote +). Une allumette au sommet du tube H2 : POP.
    /// </summary>
    public sealed class HofmannCell : MonoBehaviour, IResettable
    {
        [SerializeField] private Vessel reservoir;
        [SerializeField] private PowerSupply power;
        [SerializeField] private Transform columnH2, columnO2;   // liquide dans les tubes (echelle Y 1 = plein)
        [SerializeField] private Transform topH2, topO2;          // sommet des tubes (robinet)
        [SerializeField] private Transform electrodeH2, electrodeO2;
        private ParticleSystem bubblesH2, bubblesO2;
        private float filled;

        public float H2 { get; private set; }   // mL de gaz
        public float O2 { get; private set; }
        public bool Filled => filled > .95f;
        public bool Running => power != null && power.On && Filled;
        public int Pops { get; private set; }
        public float TotalH2 { get; private set; }   // gaz produit depuis le debut (le rapport reste 2:1 meme apres un test)
        public float TotalO2 { get; private set; }
        public bool OxygenTested { get; private set; }
        public const float TubeMl = 20f;

        public void Configure(Vessel tank, PowerSupply supply, Transform colH2, Transform colO2, Transform tH2, Transform tO2, Transform eH2, Transform eO2)
        { reservoir = tank; power = supply; columnH2 = colH2; columnO2 = colO2; topH2 = tH2; topO2 = tO2; electrodeH2 = eH2; electrodeO2 = eO2; }

        private void Start()
        {
            bubblesH2 = ManipFX.Bubbles(electrodeH2, Vector3.zero, .004f);
            bubblesO2 = ManipFX.Bubbles(electrodeO2, Vector3.zero, .004f);
            SetColumns();
        }

        public void ResetState() { H2 = O2 = TotalH2 = TotalO2 = 0f; filled = 0f; Pops = 0; OxygenTested = false; SetColumns(); if (power != null && power.On) power.Set(false); }

        public Transform TopH2 => topH2;
        public Transform TopO2 => topO2;

        private void Update()
        {
            // l'eau salee versee dans le reservoir remplit les tubes
            float want = reservoir != null ? Mathf.Clamp01(reservoir.Volume / 60f) : 0f;
            bool conductive = reservoir != null && reservoir.Has(Sp.Na2SO4, 20f);
            filled = Mathf.MoveTowards(filled, want, Time.deltaTime * .4f);
            bool run = power != null && power.On && filled > .95f && conductive;
            if (power != null && power.On && filled > .95f && !conductive && Time.frameCount % 300 == 0) VRHud.Confirm("Rien ne se passe : l'eau pure ne conduit pas. Il faut de l'eau salee.");
            if (run)
            {
                TotalH2 += Time.deltaTime * .9f; TotalO2 += Time.deltaTime * .45f;
                H2 = Mathf.Min(TubeMl, H2 + Time.deltaTime * .9f);
                O2 = Mathf.Min(TubeMl * .5f, O2 + Time.deltaTime * .45f);
            }
            Emit(bubblesH2, run ? 40f : 0f);
            Emit(bubblesO2, run ? 20f : 0f);
            SetColumns();
        }

        private static void Emit(ParticleSystem ps, float rate)
        {
            if (ps == null) return;
            var e = ps.emission; e.rateOverTime = rate;
            if (rate > 0f && !ps.isPlaying) ps.Play();
        }

        private void SetColumns()
        {
            Scale(columnH2, filled * (1f - H2 / TubeMl));
            Scale(columnO2, filled * (1f - O2 / TubeMl));
        }

        private static void Scale(Transform t, float k)
        {
            if (t == null) return;
            t.gameObject.SetActive(k > .01f);
            Vector3 s = t.localScale; s.y = Mathf.Max(.001f, k); t.localScale = s;
        }

        /// <summary>Allumette enflammee approchee d'un sommet de tube.</summary>
        public bool TryFlame(Vector3 p)
        {
            if (topH2 != null && Vector3.Distance(p, topH2.position) < .07f && H2 > 4f)
            {
                H2 = 0f; Pops++;
                ManipFX.Burst(topH2.position, new Color(1f, .75f, .35f), 60, .9f, .015f, .35f, 0f);
                ManipFX.Burst(topH2.position, Color.white, 25, 1.4f, .01f, .15f, 0f);
                ManipAudio.Play(ManipAudio.Kind.Pop, topH2.position, 1f);
                Light flash = new GameObject("Flash").AddComponent<Light>();
                flash.transform.position = topH2.position; flash.type = LightType.Point; flash.range = 3f; flash.intensity = 6f; flash.color = new Color(1f, .8f, .5f);
                Destroy(flash.gameObject, .12f);
                VRHud.Confirm("POP ! Le dihydrogene H2 brule avec une petite detonation");
                return true;
            }
            if (topO2 != null && Vector3.Distance(p, topO2.position) < .07f && O2 > 2f && !OxygenTested)
            {
                OxygenTested = true;
                VRHud.Confirm("La flamme se ravive : c'est du dioxygene O2");
                return true;
            }
            return false;
        }

        /// <summary>Test sans casque.</summary>
        public void FastForward() { filled = 1f; H2 = TubeMl; O2 = TubeMl * .5f; TotalH2 += TubeMl; TotalO2 += TubeMl * .5f; SetColumns(); }
    }
}
