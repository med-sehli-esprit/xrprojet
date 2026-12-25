using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemLab.Manip
{
    /// <summary>
    /// Pissette d'eau distillee : la tenir et serrer avec la gachette. Une pression courte donne quelques gouttes
    /// (ajuster au trait de jauge), une pression longue donne un vrai jet.
    /// </summary>
    [RequireComponent(typeof(Vessel), typeof(XRGrabInteractable))]
    public sealed class WashBottle : MonoBehaviour
    {
        private const float DropFlow = 1.2f, JetFlow = 12f, DropSeconds = .7f, Assist = .012f;

        [SerializeField] private Transform nozzle;
        private Vessel vessel;
        private LineRenderer line;
        private float squeezed;

        public bool Squeezing { get; private set; }
        public Transform Nozzle => nozzle;
        public void Configure(Transform tip) { nozzle = tip; }

        private void Awake()
        {
            vessel = GetComponent<Vessel>();
            XRGrabInteractable grab = GetComponent<XRGrabInteractable>();
            grab.activated.AddListener(_ => Squeeze(true));
            grab.deactivated.AddListener(_ => Squeeze(false));
            grab.selectExited.AddListener(_ => Squeeze(false));
            GameObject go = new GameObject("Jet de la pissette");
            go.transform.SetParent(transform, false);
            line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true; line.positionCount = 2; line.enabled = false; line.numCapVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Squeeze(bool on) { Squeezing = on; squeezed = 0f; if (!on) line.enabled = false; }

        private void Update()
        {
            if (!Squeezing || vessel.Volume < .1f) { line.enabled = false; return; }
            squeezed += Time.deltaTime;
            float flow = Mathf.Lerp(DropFlow, JetFlow, (squeezed - DropSeconds) / 1.2f);
            Vector3 from = nozzle.position;
            Mouth target = Aim(from);
            Mixture part = vessel.Draw(flow * Time.deltaTime);
            Color colour = part.Color(); colour.a = .6f;
            Vector3 end;
            if (target != null)
            {
                target.Vessel.Receive(part);
                Vector3 centre = target.transform.position;
                end = new Vector3(centre.x, Mathf.Max(target.Vessel.SurfaceY, centre.y - .2f), centre.z);
            }
            else
            {
                SpillPuddle.Add(from, part.Volume, part.Color());
                end = Physics.Raycast(from, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Ignore) ? hit.point : from + Vector3.down;
            }
            if (line.sharedMaterial == null && ManipFX.I != null) line.sharedMaterial = ManipFX.I.Stream;
            line.enabled = true;
            line.startWidth = line.endWidth = Mathf.Lerp(.0015f, .004f, flow / JetFlow);
            line.startColor = line.endColor = colour;
            line.SetPosition(0, from); line.SetPosition(1, end);
        }

        /// <summary>Le col d'une fiole est etroit : on tolere un petit ecart autour du bec.</summary>
        private Mouth Aim(Vector3 from)
        {
            Mouth m = Mouth.Below(from, vessel, out _);
            for (int i = 0; m == null && i < 8; i++) m = Mouth.Below(from + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * Assist, vessel, out _);
            return m;
        }
    }
}
