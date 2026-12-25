using ChemLab.Manip;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Confort
{
    /// <summary>
    /// Chaise de laboratoire a roulettes. Geste reel : on l'attrape (grip) et elle roule au sol en suivant la main,
    /// bute contre les paillasses et garde un peu d'elan. Gachette en la tenant : s'asseoir.
    /// Pour se lever : se deplacer / se teleporter, ou bouton B / Y.
    /// L'avant de la chaise (sens du regard une fois assis) est l'axe +Z de l'objet.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public sealed class RollingChair : XRBaseInteractable
    {
        [SerializeField] private float seatedEyeHeight = 1.2f;
        [SerializeField] private float maxSpeed = 3f;
        [SerializeField] private float leaveDistance = .45f;   // assis : au-dela, on considere que le joueur s'est leve

        private static RollingChair occupied;
        private Rigidbody rb;
        private Transform hand;
        private Vector3 grabLocal; private float targetYaw; private Quaternion lastHandRotation;
        private XROrigin origin; private CharacterController body;
        private bool ignoringBody; private float drop, lastOriginYaw, rolled;
        private Vector3 lastPosition;

        public bool Occupied => occupied == this;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { occupied = null; }

        protected override void Awake()
        {
            base.Awake();
            rb = GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
            // inertie calculee depuis les colliders = axes inclines : combinee aux rotations bloquees, la chaise penchait
            rb.centerOfMass = new Vector3(0f, .4f, 0f);
            rb.inertiaTensorRotation = Quaternion.identity; rb.inertiaTensor = new Vector3(1f, .7f, 1f);
            lastPosition = transform.position;
        }

        // ------------------------------------------------------------------ faire rouler
        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            hand = args.interactorObject.GetAttachTransform(this);
            grabLocal = Quaternion.Inverse(rb.rotation) * (hand.position - rb.position); grabLocal.y = 0f;
            targetYaw = rb.rotation.eulerAngles.y; lastHandRotation = hand.rotation;
            IgnoreBody(true);   // sinon la chaise pousse le joueur qui la tient
            VRHud.Pulse(args.interactorObject, .4f, .08f);
            VRHud.Confirm("Fais rouler la chaise avec la main. Gachette : s'asseoir");
        }

        protected override void OnSelectExited(SelectExitEventArgs args) { base.OnSelectExited(args); hand = null; }

        protected override void OnActivated(ActivateEventArgs args) { base.OnActivated(args); Sit(); }

        private void FixedUpdate()
        {
            if (hand != null && isSelected && !Occupied)
            {
                targetYaw += WristKnob.Twist(hand.rotation * Quaternion.Inverse(lastHandRotation), Vector3.up);
                lastHandRotation = hand.rotation;
                Vector3 target = hand.position - Quaternion.Euler(0f, targetYaw, 0f) * grabLocal;
                Vector3 gap = target - rb.position; gap.y = 0f;
                rb.linearVelocity = Vector3.ClampMagnitude(gap * 12f, maxSpeed);
                rb.angularVelocity = Vector3.up * Mathf.Clamp(Mathf.DeltaAngle(rb.rotation.eulerAngles.y, targetYaw) * Mathf.Deg2Rad * 12f, -6f, 6f);
            }
            else if (ignoringBody && !Occupied && body != null && Flat(body.bounds.center - rb.position).magnitude > .6f) IgnoreBody(false);

            // les roulettes se sentent dans la manette
            rolled += Flat(rb.position - lastPosition).magnitude; lastPosition = rb.position;
            if (rolled > .2f) { rolled = 0f; if (isSelected) VRHud.Pulse(firstInteractorSelecting, .12f, .03f); }
        }

        // ------------------------------------------------------------------ s'asseoir / se lever
        public void Sit()
        {
            if (occupied != null || !FindBody()) return;
            if (isSelected) interactionManager.CancelInteractableSelection((IXRSelectInteractable)this);
            occupied = this;
            rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.isKinematic = true;

            bool on = body != null && body.enabled; if (on) body.enabled = false;
            origin.MatchOriginUpCameraForward(Vector3.up, transform.forward);
            Vector3 eye = origin.Camera.transform.position;
            // on abaisse la vue a hauteur assise ; si le joueur est deja assis pour de vrai, on ne change rien
            drop = Mathf.Clamp(eye.y - origin.transform.position.y - seatedEyeHeight, 0f, 1f);
            origin.CameraFloorOffsetObject.transform.localPosition += Vector3.down * drop;
            Vector3 shift = rb.position - eye; shift.y = 0f;
            origin.transform.position += shift;
            if (on) body.enabled = true;
            ignoringBody = false; IgnoreBody(true);   // reactiver le CharacterController efface l'exception de collision
            lastOriginYaw = origin.transform.eulerAngles.y;
            VRHud.Confirm("Assis. Tourne pour pivoter ; deplace-toi ou B / Y pour te lever");
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .4f);
        }

        public void Stand()
        {
            if (!Occupied) return;
            occupied = null;
            origin.CameraFloorOffsetObject.transform.localPosition += Vector3.up * drop; drop = 0f;
            rb.isKinematic = false;
            // comme en vrai : en se levant, on repousse la chaise derriere soi
            if (Flat(origin.Camera.transform.position - rb.position).magnitude < .6f) rb.linearVelocity = -transform.forward * 2f;
        }

        private void LateUpdate()
        {
            if (!Occupied) return;
            // le siege pivote avec le joueur (rotation par crans ou continue)
            float yaw = origin.transform.eulerAngles.y, delta = Mathf.DeltaAngle(lastOriginYaw, yaw); lastOriginYaw = yaw;
            if (Mathf.Abs(delta) > .01f) transform.Rotate(0f, delta, 0f, Space.World);
            if (VRInput.BackPressed || Flat(origin.Camera.transform.position - transform.position).magnitude > leaveDistance) Stand();
        }

        protected override void OnDisable() { Stand(); base.OnDisable(); }

        // ------------------------------------------------------------------ aides
        private bool FindBody()
        {
            if (origin == null) origin = FindAnyObjectByType<XROrigin>();
            if (origin != null && body == null) body = origin.GetComponentInChildren<CharacterController>();
            return origin != null && origin.Camera != null;
        }

        private void IgnoreBody(bool ignore)
        {
            if (ignoringBody == ignore || !FindBody() || body == null) return;
            ignoringBody = ignore;
            foreach (Collider c in colliders) if (c != null) Physics.IgnoreCollision(c, body, ignore);
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}
