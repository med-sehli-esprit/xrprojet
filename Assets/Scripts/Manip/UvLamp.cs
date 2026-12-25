using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>Lampe UV portative : gachette = allumer / eteindre. Lachee pres de son support ou tombee au sol, elle y revient.</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class UvLamp : MonoBehaviour
    {
        [SerializeField] private Light beam;
        [SerializeField] private Renderer lens;
        private const float Range = 3.5f, OuterAngle = 24f, InnerAngle = 13f;
        private static readonly int PosId = Shader.PropertyToID("_UvLampPos"), DirId = Shader.PropertyToID("_UvLampDir"), ConeId = Shader.PropertyToID("_UvLampCone"), Emission = Shader.PropertyToID("_EmissionColor");
        private XRGrabInteractable grab; private Rigidbody body;
        private Vector3 home; private Quaternion homeRotation;
        private MaterialPropertyBlock block; private bool atHome = true; private float fallenSince = -1f;

        public bool On { get; private set; }
        public bool AtHome => atHome;
        public bool Held => grab.isSelected;
        public Transform Lens => beam.transform;

        public void Configure(Light spot, Renderer glass) { beam = spot; lens = glass; }

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>(); body = GetComponent<Rigidbody>();
            home = transform.position; homeRotation = transform.rotation;
            block = new MaterialPropertyBlock();
            beam.type = LightType.Spot; beam.range = Range * 1.3f; beam.spotAngle = OuterAngle * 2f; beam.innerSpotAngle = InnerAngle * 2f;
            grab.activated.AddListener(_ => Toggle());
            grab.selectEntered.AddListener(_ => { atHome = false; fallenSince = -1f; if (!On) VRHud.Confirm("Lampe UV : gachette pour l'allumer"); });
            Set(false);
        }

        public bool IsHeldBy(Transform hand)
        {
            foreach (IXRSelectInteractor i in grab.interactorsSelecting) if (i.transform.IsChildOf(hand)) return true;
            return false;
        }

        public void Toggle() { Set(!On); ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .5f); foreach (IXRSelectInteractor i in grab.interactorsSelecting) VRHud.Pulse(i, .3f, .05f); }

        private void Set(bool on)
        {
            On = on; beam.enabled = on;
            block.SetColor(Emission, on ? new Color(.9f, .5f, 3.2f) : Color.black); lens.SetPropertyBlock(block);
            Push();
        }

        private void Update()
        {
            if (atHome || grab.isSelected) return;
            if ((transform.position - home).sqrMagnitude < .09f) { GoHome(); return; }
            if (body.isKinematic) { body.isKinematic = false; body.useGravity = true; }   // etait fixee au support au moment de la prise
            bool low = transform.position.y < home.y - .75f;   // sous le niveau des paillasses : tombee
            if (!low) fallenSince = -1f; else if (fallenSince < 0f) fallenSince = Time.time; else if (Time.time - fallenSince > 2f) GoHome();
        }

        private void GoHome()
        {
            if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            body.isKinematic = true;
            transform.SetPositionAndRotation(home, homeRotation); body.position = home; body.rotation = homeRotation;
            atHome = true; fallenSince = -1f; Set(false);
        }

        private void LateUpdate() { if (On) Push(); }

        private void Push()
        {
            Vector3 p = beam.transform.position, d = beam.transform.forward;
            float gain = Contamination.I == null || Contamination.I.Dark ? 1.5f : .12f;   // en pleine lumiere la fluorescence est noyee
            Shader.SetGlobalVector(PosId, new Vector4(p.x, p.y, p.z, Range));
            Shader.SetGlobalVector(DirId, new Vector4(d.x, d.y, d.z, On ? gain : 0f));
            Shader.SetGlobalVector(ConeId, new Vector4(Mathf.Cos(OuterAngle * Mathf.Deg2Rad), Mathf.Cos(InnerAngle * Mathf.Deg2Rad), 0f, 0f));
        }

        /// <summary>Le faisceau atteint ce point (aucun meuble entre les deux ; "own" = l'objet lui-meme).</summary>
        public bool Lights(Vector3 point, Transform own)
        {
            Vector3 d = point - Lens.position; float dist = d.magnitude;
            if (!On || dist > Range * .85f || Vector3.Angle(d, Lens.forward) > OuterAngle - 4f) return false;
            foreach (RaycastHit h in Physics.RaycastAll(Lens.position, d / dist, Mathf.Max(0f, dist - .04f), ~0, QueryTriggerInteraction.Ignore))
            {
                Transform t = h.collider.transform;
                if (t.IsChildOf(transform) || own != null && (t.IsChildOf(own) || own.IsChildOf(t))) continue;
                if (h.collider.attachedRigidbody != null || h.collider is CharacterController || t.gameObject.layer == VRInteractableBridge.ProxyLayer) continue;   // verrerie et objets mobiles : la lumiere passe a cote
                return false;
            }
            return true;
        }
    }
}
