using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>Eponge : la tenir et frotter la flaque pour l'absorber (poser sans bouger ne suffit pas).</summary>
    [RequireComponent(typeof(XRGrabInteractable))]
    public sealed class Sponge : MonoBehaviour
    {
        private const float MlPerMetre = 35f, Reach = .045f;
        private XRGrabInteractable grab;
        private Vector3 homePosition, last;
        private Quaternion homeRotation;
        private float nextPulse;

        public Vector3 HomePosition => homePosition;

        private void Awake() { grab = GetComponent<XRGrabInteractable>(); homePosition = last = transform.position; homeRotation = transform.rotation; }

        private void LateUpdate()
        {
            float moved = Mathf.Min((transform.position - last).magnitude, .1f);
            last = transform.position;
            if (!grab.isSelected || moved < .0005f) return;
            if (Contamination.I != null && Contamination.I.Wipe(transform.position, moved) && Time.time > nextPulse) { nextPulse = Time.time + .08f; VRHud.Pulse(grab.firstInteractorSelecting, .2f, .05f); }
            for (int i = SpillPuddle.All.Count - 1; i >= 0; i--)
            {
                SpillPuddle p = SpillPuddle.All[i];
                if (!p.Touches(transform.position, Reach)) continue;
                Vector3 at = p.transform.position;
                bool dry = p.Wipe(moved * MlPerMetre);
                if (Time.time > nextPulse) { nextPulse = Time.time + .08f; VRHud.Pulse(grab.firstInteractorSelecting, .25f, .05f); }
                if (dry) { VRHud.Confirm("Surface essuyee"); ManipAudio.Play(ManipAudio.Kind.Click, at, .5f); }
            }
        }

        public void ReturnHome()
        {
            if (grab.isSelected) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            Rigidbody rb = GetComponent<Rigidbody>();
            transform.SetPositionAndRotation(homePosition, homeRotation);
            rb.position = homePosition; rb.rotation = homeRotation;
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            last = homePosition;
        }
    }
}
