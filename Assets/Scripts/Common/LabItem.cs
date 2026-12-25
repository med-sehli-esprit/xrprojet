using UnityEngine;

namespace ChemLab
{
    /// <summary>Identifie un objet manipulable du laboratoire.</summary>
    [DisallowMultipleComponent]
    public sealed class LabItem : Interactable, ILancable
    {
        [SerializeField] private ItemId itemId;
        [SerializeField] private string displayName;
        [SerializeField] private ItemCategory category;
        [SerializeField] private bool isRequired = true;
        private Rigidbody body;
        private Collider itemCollider;
        private Collider playerCollider;
        private bool isHeld;
        public ItemId Id => itemId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? itemId.ToString() : displayName;
        public ItemCategory Category => category;
        public bool IsRequired => isRequired;
        public bool IsHeld => isHeld;
        /// <summary>Objet actuellement tenu par le joueur (un seul a la fois).</summary>
        public static LabItem Held { get; private set; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void ResetHeld() => Held = null;
        public Transform Transform => transform;
        public string InviteTenue => "Visez un emplacement de preparation et cliquez pour poser l'objet.";
        public override string Invite => "E : prendre " + DisplayName;
        // une seule main : on ne propose pas un autre objet tant que le joueur en tient un
        public override bool Disponible => body != null && !body.isKinematic && Held == null;
        private void Awake() { body = GetComponent<Rigidbody>(); itemCollider = GetComponent<Collider>(); }
        public override void Interagir(JoueurInteraction player)
        {
            if (player == null || player.Lanceur == null || player.Anim == null || player.Anim.MainDroite == null) return;
            Prendre(player.Anim.MainDroite, player.GetComponent<Collider>());
            player.Lanceur.Prendre(this);
        }
        public void Prendre(Transform hand, Collider playerBody)
        {
            if (body == null) body = GetComponent<Rigidbody>();
            if (itemCollider == null) itemCollider = GetComponent<Collider>();
            if (body == null || hand == null) return;
            playerCollider = playerBody; isHeld = true; Held = this; if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; } body.isKinematic = true;
            if (itemCollider != null) itemCollider.enabled = false;
            transform.SetParent(hand, false); transform.localPosition = new Vector3(0f, 0.09f, 0.04f); transform.localRotation = Quaternion.identity;
        }
        public Vector3 VitesseLancer(float power, Transform camera) => camera.forward * Mathf.Lerp(2f, 9f, power);
        public string InfoLancer(Vector3 velocity) => "Objet de laboratoire : manipulez-le avec precaution.";
        public int Predire(Vector3 velocity, Vector3[] points)
        {
            if (points == null || points.Length == 0) return 0;
            Vector3 p = transform.position; Vector3 v = velocity; points[0] = p;
            for (int i = 1; i < points.Length; i++) { v += Physics.gravity * 0.03f; Vector3 next = p + v * 0.03f; points[i] = next; if (Physics.Linecast(p, next, out RaycastHit hit)) { points[i] = hit.point; return i + 1; } p = next; }
            return points.Length;
        }
        public void Lancer(Vector3 velocity) { Release(); if (body != null) body.linearVelocity = velocity; }
        public void Poser() => Release();
        /// <summary>Pose l'objet centre sur son emplacement de preparation.</summary>
        public void SnapTo(Transform anchor)
        {
            isHeld = false; if (Held == this) Held = null;
            transform.SetParent(null, true);
            if (anchor != null) transform.SetPositionAndRotation(anchor.position, anchor.rotation);
            if (body != null)
            {
                if (!body.isKinematic) { body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
                body.isKinematic = true;
            }
            if (itemCollider != null) itemCollider.enabled = true;
            playerCollider = null;
        }
        private void Release()
        {
            isHeld = false; if (Held == this) Held = null; transform.SetParent(null, true);
            if (body != null) { body.isKinematic = false; body.linearVelocity = Vector3.zero; body.angularVelocity = Vector3.zero; }
            if (itemCollider != null) itemCollider.enabled = true;
            playerCollider = null;
        }
        /// <summary>Tenue par une main VR (XR Grab) : l'objet reste sous controle de la physique XR.</summary>
        public void BeginExternalHold() { isHeld = true; Held = this; }
        public void EndExternalHold() { isHeld = false; if (Held == this) Held = null; }
        public void Configure(ItemId id, string label, ItemCategory itemCategory, bool required = true)
        { itemId = id; displayName = label; category = itemCategory; isRequired = required; }
    }
}
