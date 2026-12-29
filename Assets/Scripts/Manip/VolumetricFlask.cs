using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>
    /// Fiole jaugee : le niveau suit la vraie forme du verre (il monte vite dans le col), le trait de jauge se lit
    /// yeux au niveau du menisque, le col recoit un entonnoir ou un bouchon, et on homogeneise en retournant la fiole bouchee.
    /// </summary>
    [RequireComponent(typeof(Vessel))]
    public sealed class VolumetricFlask : MonoBehaviour, IResettable, IXRSelectFilter, IXRHoverFilter
    {
        private const float FunnelRadius = .034f, MaxDistance = .7f, MaxAngle = 8f, HoldSeconds = 1f, ToleranceMl = 1f;

        [SerializeField] private float nominalMl = 100f;
        [SerializeField] private float[] heights, radii;       // forme interieure du verre, du fond vers le col (m)
        [SerializeField] private float markHeight;
        [SerializeField] private MeshFilter liquid;
        [SerializeField] private XRSocketInteractor neck;
        [SerializeField] private Transform display;
        [SerializeField] private TMPro.TMP_Text text;

        private Vessel vessel;
        private PourSpout spout;
        private Mesh mesh;
        private float[] volumes;
        private float drawnMl = -1f, neckMouthRadius, aligned;
        private bool turnedOver;
        private FlaskClosure closure;

        public Vessel Vessel => vessel;
        public bool FunnelOn => closure != null && closure.Type == FlaskClosure.Kind.Funnel;
        public bool Stoppered => closure != null && closure.Type == FlaskClosure.Kind.Stopper;
        public int Inversions { get; private set; }
        /// <summary>Niveau verifie au trait de jauge, yeux a la bonne hauteur.</summary>
        public bool AtMark { get; private set; }
        public bool Reading => display.gameObject.activeSelf;
        public float EyeAngle { get; private set; }
        public Vector3 Mark => transform.TransformPoint(new Vector3(0f, markHeight, 0f));
        public float ApparentGapMm { get; private set; }
        public XRSocketInteractor Neck => neck;
        public bool canProcess => isActiveAndEnabled;

        public void Configure(float ml, float[] h, float[] r, float mark, MeshFilter liquidMesh, XRSocketInteractor socket, Transform card, TMPro.TMP_Text label)
        { nominalMl = ml; heights = h; radii = r; markHeight = mark; liquid = liquidMesh; neck = socket; display = card; text = label; }

        private void Awake()
        {
            vessel = GetComponent<Vessel>(); spout = GetComponent<PourSpout>();
            mesh = new Mesh { name = "Liquide de la fiole" }; mesh.MarkDynamic(); liquid.sharedMesh = mesh;
            volumes = new float[heights.Length];
            float atMark = 0f;
            for (int i = 1; i < heights.Length; i++)
            {
                volumes[i] = volumes[i - 1] + Frustum(heights[i - 1], heights[i], radii[i - 1], radii[i]);
                if (markHeight > heights[i - 1] && markHeight <= heights[i]) atMark = volumes[i - 1] + Frustum(heights[i - 1], markHeight, radii[i - 1], RadiusAt(markHeight));
            }
            for (int i = 0; i < volumes.Length; i++) volumes[i] *= nominalMl / atMark;
            display.gameObject.SetActive(false); display.SetParent(null, true);   // detachee : voir ProductLabel
            neck.selectFilters.Add(this); neck.hoverFilters.Add(this);
            neck.selectEntered.AddListener(a => { closure = ((Component)a.interactableObject).GetComponent<FlaskClosure>(); ApplyClosure(); ManipAudio.Play(ManipAudio.Kind.Click, neck.transform.position, .5f); });
            neck.selectExited.AddListener(_ => { closure = null; ApplyClosure(); });
        }

        private void Start()
        {
            neckMouthRadius = vessel.Mouth.Radius;
            // l'entonnoir et le bouchon entrent dans le col : leurs colliders ne doivent pas repousser la fiole
            Collider[] mine = GetComponentsInChildren<Collider>();
            foreach (FlaskClosure c in FindObjectsByType<FlaskClosure>(FindObjectsSortMode.None))
                foreach (Collider a in c.GetComponentsInChildren<Collider>()) foreach (Collider b in mine) if (a != b && !b.isTrigger) Physics.IgnoreCollision(a, b);
        }

        private void ApplyClosure()
        {
            vessel.Mouth.gameObject.SetActive(!Stoppered);
            vessel.Mouth.Configure(FunnelOn ? FunnelRadius : neckMouthRadius, .12f);
            spout.enabled = !Stoppered;
            if (Stoppered) { Inversions = 0; turnedOver = false; }
        }

        private static bool Accept(IXRInteractable i) => i is Component c && c.GetComponent<FlaskClosure>() != null;
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Accept(interactable);
        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Accept(interactable);

        private void Update()
        {
            float angle = Vector3.Angle(transform.up, Vector3.up);
            if (Stoppered && vessel.Held && vessel.Volume > 1f)
            {
                if (angle > 130f) turnedOver = true;
                else if (angle < 45f && turnedOver) { turnedOver = false; Inversions++; ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .3f); VRHud.Confirm($"Fiole retournee : {Inversions} fois"); }
            }
        }

        private void LateUpdate()
        {
            if (Mathf.Abs(vessel.Volume - drawnMl) > .02f) Draw(vessel.Volume);
            Read();
        }

        // ------------------------------------------------------------------ lecture du trait de jauge
        private void Read()
        {
            Camera eyes = Camera.main;
            Vector3 to = eyes != null ? Mark - eyes.transform.position : Vector3.zero;
            // utile seulement quand le niveau est dans le col, entonnoir et bouchon retires
            if (eyes == null || closure != null || vessel.Volume < nominalMl * .85f || to.magnitude > MaxDistance || Vector3.Angle(eyes.transform.forward, to) > 30f)
            { aligned = 0f; if (Reading) display.gameObject.SetActive(false); return; }

            Vector3 flat = to; flat.y = 0f;
            float slope = -to.y / Mathf.Max(.05f, flat.magnitude);
            EyeAngle = Mathf.Atan(slope) * Mathf.Rad2Deg;
            bool upright = Vector3.Angle(transform.up, Vector3.up) < 8f, level = upright && Mathf.Abs(EyeAngle) <= MaxAngle;
            // parallaxe : le menisque est au centre du col, le trait est grave sur la paroi
            ApparentGapMm = (Height(vessel.Volume) - markHeight + RadiusAt(markHeight) * slope) * 1000f;
            float ml = vessel.Volume - nominalMl;
            aligned = level && ml > -ToleranceMl ? aligned + Time.deltaTime : 0f;
            if (aligned >= HoldSeconds && !AtMark) MarkRead();

            display.gameObject.SetActive(true);
            Vector3 side = Vector3.Cross(Vector3.up, flat.normalized);   // carte a gauche : la pissette, tenue a droite, la cacherait
            display.SetPositionAndRotation(Mark - side * .09f, Quaternion.LookRotation(to));
            string gap = Mathf.Abs(ApparentGapMm) < 1.5f ? "Juste au trait" : ApparentGapMm < 0f ? $"{-ApparentGapMm:0} mm sous le trait" : $"{ApparentGapMm:0} mm au-dessus";
            string hint = !upright ? "Pose la fiole bien droite" : !level ? (EyeAngle > 0f ? "Yeux trop hauts : baisse-toi" : "Yeux trop bas : releve-toi")
                : ml > ToleranceMl ? "Trait depasse : solution trop diluee" : ml > -ToleranceMl ? "Bonne lecture" : "Ajoute de l'eau goutte a goutte";
            text.text = $"<b>{gap}</b>\n<size=70%>{hint}</size>";
            text.color = level && Mathf.Abs(ml) <= ToleranceMl ? new Color(.45f, 1f, .7f) : new Color(1f, .72f, .35f);
        }

        public void MarkRead() { AtMark = true; ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .4f); }

        // ------------------------------------------------------------------ forme du liquide
        private static float Frustum(float h0, float h1, float r0, float r1) => Mathf.PI * (h1 - h0) * (r0 * r0 + r0 * r1 + r1 * r1) / 3f;

        private float RadiusAt(float h)
        {
            for (int i = 1; i < heights.Length; i++) if (h <= heights[i]) return Mathf.Lerp(radii[i - 1], radii[i], Mathf.InverseLerp(heights[i - 1], heights[i], h));
            return radii[radii.Length - 1];
        }

        private float Height(float ml)
        {
            for (int i = 1; i < volumes.Length; i++) if (ml <= volumes[i]) return Mathf.Lerp(heights[i - 1], heights[i], Mathf.InverseLerp(volumes[i - 1], volumes[i], ml));
            return heights[heights.Length - 1];
        }

        private void Draw(float ml)
        {
            drawnMl = ml;
            liquid.gameObject.SetActive(ml > .1f);
            if (ml <= .1f) return;
            const int seg = 24;
            float top = Height(ml);
            int rings = 1; while (rings < heights.Length && heights[rings] < top) rings++;
            var v = new Vector3[(rings + 1) * seg + 2]; var t = new int[rings * seg * 6 + seg * 6];
            for (int k = 0; k <= rings; k++)
            {
                float h = k < rings ? heights[k] : top, r = (k < rings ? radii[k] : RadiusAt(top)) * .985f;
                for (int i = 0; i < seg; i++) { float a = i * Mathf.PI * 2f / seg; v[k * seg + i] = new Vector3(Mathf.Cos(a) * r, h, Mathf.Sin(a) * r); }
            }
            int bottom = v.Length - 2, cap = v.Length - 1, n = 0;
            v[bottom] = new Vector3(0f, heights[0], 0f); v[cap] = new Vector3(0f, top, 0f);
            for (int i = 0; i < seg; i++)
            {
                int j = (i + 1) % seg;
                for (int k = 0; k < rings; k++)
                {
                    int a = k * seg + i, b = k * seg + j, c = a + seg, d = b + seg;
                    t[n++] = a; t[n++] = c; t[n++] = b; t[n++] = b; t[n++] = c; t[n++] = d;
                }
                t[n++] = bottom; t[n++] = i; t[n++] = j;
                t[n++] = cap; t[n++] = rings * seg + j; t[n++] = rings * seg + i;
            }
            mesh.Clear(); mesh.vertices = v; mesh.triangles = t; mesh.RecalculateNormals(); mesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ remise a zero et tests
        public void ResetState()
        {
            AtMark = false; Inversions = 0; turnedOver = false; aligned = 0f;
            neck.socketActive = false;   // sinon le col re-attrape le bouchon avant qu'il soit parti
            StartCoroutine(ReactivateNeck());
        }

        private IEnumerator ReactivateNeck() { yield return new WaitForSeconds(.6f); neck.socketActive = true; }

        /// <summary>Test sans casque : pose l'entonnoir ou le bouchon sur le col.</summary>
        public void Attach(FlaskClosure c)
        {
            IXRSelectInteractable g = c.GetComponent<XRGrabInteractable>();
            if (neck.hasSelection) Detach();
            neck.interactionManager.SelectEnter((IXRSelectInteractor)neck, g);
        }

        /// <summary>Test sans casque : retire la piece et la range a sa place.</summary>
        public void Detach()
        {
            if (closure == null) return;
            Equipment e = closure.GetComponent<Equipment>();
            neck.socketActive = false; e.ReturnHome(); StartCoroutine(ReactivateNeck());
        }

        public void ForceMix() { Inversions = 3; }
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}
