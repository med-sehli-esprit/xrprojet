using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Transformers;

namespace ChemLab.Manip
{
    /// <summary>
    /// Saisie qui respecte les paillasses, les murs et le sol : l'objet tenu glisse dessus au lieu de les traverser.
    /// Le mouvement reste "Instantaneous" : le versement et les outils gardent leur precision, et le bouchon ou
    /// l'entonnoir pris par un socket ne sont pas secoues comme avec "Velocity Tracking".
    /// Seuls les grands colliders fixes arretent l'objet : une spatule entre toujours dans un pot.
    /// </summary>
    public sealed class SolidGrabTransformer : XRGeneralGrabTransformer
    {
        private const float MinSolidSize = .6f, StepLength = .01f, LetGo = .45f;
        private static readonly Collider[] near = new Collider[96];
        private static readonly List<Collider> surfaces = new List<Collider>();
        private static readonly Dictionary<Collider, bool> solids = new Dictionary<Collider, bool>();
        private Vector3 last; private bool hasLast;

        /// <summary>Vrai si une surface retient l'objet en ce moment.</summary>
        public bool Blocked { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { solids.Clear(); }

        public override void OnGrab(XRGrabInteractable grab) { base.OnGrab(grab); hasLast = false; Blocked = false; }

        public override void Process(XRGrabInteractable grab, XRInteractionUpdateOrder.UpdatePhase phase, ref Pose pose, ref Vector3 scale)
        {
            base.Process(grab, phase, ref pose, ref scale);
            if (phase != XRInteractionUpdateOrder.UpdatePhase.Dynamic && phase != XRInteractionUpdateOrder.UpdatePhase.OnBeforeRender) return;
            if (grab.firstInteractorSelecting is XRSocketInteractor) { hasLast = false; Blocked = false; return; }

            Vector3 wanted = pose.position;
            float gap = hasLast ? (wanted - last).magnitude : float.MaxValue;
            Vector3 p = gap > LetGo ? wanted : last;   // loin de la main (ou teleportation) : l'objet la rejoint
            int steps = gap > LetGo ? 1 : Mathf.Clamp(Mathf.CeilToInt(gap / StepLength), 1, 45);
            int count = Nearby(grab, p, wanted, pose.rotation);
            Vector3 step = (wanted - p) / steps;   // pas constant : un grand pas enfoncerait l'objet, qui ressortirait par le cote
            for (int i = 0; i < steps; i++)
            {
                p += step;
                if (count > 0) p = PushOut(grab, p, pose.rotation);
            }
            Blocked = (p - wanted).sqrMagnitude > 1e-6f;
            pose.position = last = p; hasLast = true;
        }

        /// <summary>Surfaces fixes autour du trajet de l'objet : cherchees une fois par image.</summary>
        private static int Nearby(XRGrabInteractable grab, Vector3 from, Vector3 to, Quaternion rotation)
        {
            surfaces.Clear();
            Vector3 origin = grab.transform.position; float reach = .02f;
            foreach (Collider c in grab.colliders)
                if (c != null && c.enabled && !c.isTrigger) reach = Mathf.Max(reach, (c.bounds.center - origin).magnitude + c.bounds.extents.magnitude);
            int n = Physics.OverlapSphereNonAlloc((from + to) * .5f, reach + (to - from).magnitude * .5f, near, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++) if (Solid(near[i])) surfaces.Add(near[i]);
            return surfaces.Count;
        }

        private static Vector3 PushOut(XRGrabInteractable grab, Vector3 position, Quaternion rotation)
        {
            Transform t = grab.transform;
            Quaternion turn = rotation * Quaternion.Inverse(t.rotation);
            for (int pass = 0; pass < 2; pass++)
            {
                bool moved = false;
                foreach (Collider c in grab.colliders)
                {
                    if (c == null || !c.enabled || c.isTrigger || !c.gameObject.activeInHierarchy) continue;
                    Vector3 cp = position + turn * (c.transform.position - t.position); Quaternion cr = turn * c.transform.rotation;
                    foreach (Collider s in surfaces)
                    {
                        if (!Physics.ComputePenetration(c, cp, cr, s, s.transform.position, s.transform.rotation, out Vector3 dir, out float depth) || depth < 1e-4f) continue;
                        position += dir * depth; cp += dir * depth; moved = true;
                    }
                }
                if (!moved) break;
            }
            return position;
        }

        private static bool Solid(Collider c)
        {
            if (c == null) return false;
            if (solids.TryGetValue(c, out bool known)) return known;
            Vector3 size = c.bounds.size;
            bool solid = c.attachedRigidbody == null && !(c is CharacterController) && Mathf.Max(size.x, size.z) >= MinSolidSize
                && c.gameObject.layer != VRInteractableBridge.ProxyLayer && c.GetComponentInParent<Vessel>() == null && c.GetComponentInParent<ReagentSource>() == null;
            solids[c] = solid;
            return solid;
        }
    }
}
