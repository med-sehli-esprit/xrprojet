using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Verser en inclinant le recipient tenu en main : le debit depend de l'inclinaison et du niveau,
    /// le jet tombe de la levre la plus basse et remplit le recipient situe dessous (sinon il est perdu).
    /// Mode "gouttes" pour les flacons compte-gouttes.
    /// </summary>
    [RequireComponent(typeof(Vessel))]
    public sealed class PourSpout : MonoBehaviour
    {
        [SerializeField] private float lipRadius = .035f;
        [SerializeField] private float maxFlowMlPerSecond = 30f;
        [SerializeField] private bool drops;                 // flacon compte-gouttes
        [SerializeField] private float dropMl = .05f;

        private Vessel vessel;
        private LineRenderer line;
        private float dropTimer;
        private Mouth lastTarget;
        private float spilledMl;

        public bool Pouring { get; private set; }
        public Vessel Target => lastTarget != null ? lastTarget.Vessel : null;
        public float LipRadius => lipRadius;
        public float SpilledMl => spilledMl;

        public void Configure(float lip, float maxFlow, bool dropMode) { lipRadius = lip; maxFlowMlPerSecond = maxFlow; drops = dropMode; }

        private void Awake()
        {
            vessel = GetComponent<Vessel>();
            GameObject go = new GameObject("Jet de liquide");
            go.transform.SetParent(transform, false);
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = 6; line.enabled = false;
            line.numCapVertices = 3; line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (ManipFX.I != null && ManipFX.I.Stream != null) line.sharedMaterial = ManipFX.I.Stream;
        }

        /// <summary>Angle d'inclinaison (degres) a partir duquel le liquide atteint la levre.</summary>
        private float Threshold()
        {
            float fill = vessel.CapacityMl > 0f ? Mathf.Clamp01(vessel.Volume / vessel.CapacityMl) : 0f;
            return drops ? 95f : Mathf.Lerp(105f, 28f, fill);
        }

        private void Update()
        {
            if (line.sharedMaterial == null && ManipFX.I != null) line.sharedMaterial = ManipFX.I.Stream;
            float tilt = Vector3.Angle(transform.up, Vector3.up);
            float over = tilt - Threshold();
            Pouring = vessel.Volume > .02f && over > 0f;
            if (!Pouring) { line.enabled = false; return; }

            // levre la plus basse : direction horizontale vers laquelle le recipient penche
            Vector3 tiltDir = Vector3.ProjectOnPlane(transform.up, Vector3.up);
            if (tiltDir.sqrMagnitude < 1e-4f) tiltDir = transform.forward;
            tiltDir.Normalize();
            Vector3 top = vessel.Mouth != null ? vessel.Mouth.transform.position : transform.position + transform.up * .1f;
            Vector3 lip = top + tiltDir * lipRadius;
            lip.y = Mathf.Min(lip.y, top.y);

            float dt = Time.deltaTime;
            float ml;
            if (drops)
            {
                dropTimer -= dt;
                if (dropTimer > 0f) { line.enabled = false; return; }
                dropTimer = Mathf.Lerp(.9f, .25f, Mathf.Clamp01(over / 50f));
                ml = dropMl;
            }
            else ml = maxFlowMlPerSecond * Mathf.Clamp01(over / 45f) * Mathf.Lerp(.35f, 1f, Mathf.Clamp01(vessel.Volume / Mathf.Max(1f, vessel.CapacityMl))) * dt;

            Mouth target = Mouth.Below(lip, vessel, out float height);
            lastTarget = target;
            Vector3 end;
            if (target != null) end = new Vector3(lip.x, Mathf.Max(target.Vessel.SurfaceY, target.transform.position.y - .2f), lip.z);
            else end = Physics.Raycast(lip + Vector3.down * .01f, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : lip + Vector3.down * 1f;

            Mixture part = vessel.Draw(ml);
            if (target != null) target.Vessel.Receive(part);
            else { spilledMl += part.Volume; SpillPuddle.Add(lip, part.Volume, part.Color()); }

            if (drops) { FallingDrop.Spawn(lip, end, part.Color()); line.enabled = false; return; }
            DrawStream(lip, end, part.Color(), Mathf.Clamp01(over / 45f));
        }

        private void DrawStream(Vector3 lip, Vector3 end, Color c, float strength)
        {
            line.enabled = true;
            float width = Mathf.Lerp(.003f, .011f, strength);
            line.startWidth = width; line.endWidth = width * .7f;
            c.a = Mathf.Max(c.a, .55f);
            line.startColor = c; line.endColor = c;
            // petite parabole : le liquide quitte la levre avec une vitesse horizontale
            Vector3 outward = (lip - (vessel.Mouth != null ? vessel.Mouth.transform.position : lip)); outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-6f ? outward.normalized * .02f * strength : Vector3.zero;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / (float)(line.positionCount - 1);
                Vector3 p = Vector3.Lerp(lip, end, t) + outward * Mathf.Sin(t * Mathf.PI) * 1.2f;
                line.SetPosition(i, p);
            }
        }

        /// <summary>Test sans casque : verse "ml" directement dans "target".</summary>
        public void PourInto(Vessel target, float ml)
        {
            if (target == null) return;
            Mixture part = vessel.Draw(ml);
            target.Receive(part);
        }
    }

    /// <summary>Goutte qui tombe (visuel) d'un flacon compte-gouttes.</summary>
    public sealed class FallingDrop : MonoBehaviour
    {
        private Vector3 from, to; private float t; private float duration;

        public static void Spawn(Vector3 from, Vector3 to, Color c)
        {
            if (ManipFX.I == null) return;
            ParticleSystem ps = ManipFX.Particles("Goutte", ManipFX.I.transform, Vector3.zero, ManipFX.I.ParticleAlpha, false);
            ps.transform.position = from;
            var main = ps.main; main.loop = false; main.startLifetime = 2f; main.startSize = .007f; c.a = Mathf.Max(c.a, .8f); main.startColor = c;
            main.stopAction = ParticleSystemStopAction.Destroy;
            ps.Emit(1); ps.Play();
            FallingDrop d = ps.gameObject.AddComponent<FallingDrop>();
            d.from = from; d.to = to; d.duration = Mathf.Sqrt(2f * Mathf.Max(.01f, from.y - to.y) / 9.81f);
        }

        private void Update()
        {
            t += Time.deltaTime;
            transform.position = Vector3.Lerp(from, to, Mathf.Clamp01(t / Mathf.Max(.05f, duration)) * Mathf.Clamp01(t / Mathf.Max(.05f, duration)));
            if (t > duration) Destroy(gameObject);
        }
    }
}
