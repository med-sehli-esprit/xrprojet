using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Boite de gants jetables : plonger la main vide dans l'ouverture pour changer de gant.</summary>
    public sealed class GloveBox : MonoBehaviour
    {
        [SerializeField] private Vector3 center, size = new Vector3(.24f, .12f, .14f);   // zone de la main (local)
        private const float Seconds = .3f;
        private float since = -1f, nextUse;

        public void Configure(Vector3 zoneCenter, Vector3 zoneSize) { center = zoneCenter; size = zoneSize; }
        public Vector3 Opening => transform.TransformPoint(center);

        public bool Contains(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world) - center;
            return Mathf.Abs(p.x) < size.x * .5f && Mathf.Abs(p.y) < size.y * .5f && Mathf.Abs(p.z) < size.z * .5f;
        }

        private void Update()
        {
            if (Contamination.I == null) return;
            Contamination.Glove inside = null;
            foreach (Contamination.Glove g in Contamination.I.Gloves) if (g.Root != null && g.Holding.Count == 0 && Contains(g.Root.position)) { inside = g; break; }
            if (inside == null) { since = -1f; return; }
            if (since < 0f) since = Time.time;
            if (Time.time - since < Seconds || Time.time < nextUse) return;
            nextUse = Time.time + 2f;
            if (!EpiItem.IsWorn(EpiItem.Kind.Gants)) { VRHud.Confirm("Mets d'abord tes gants (table EPI)"); return; }
            Contamination.I.NewGloves(inside);
            VRHud.Confirm("Gant propre enfile");
            VRHud.Pulse(inside.Root.GetComponentInChildren<UnityEngine.XR.Interaction.Toolkit.Interactors.XRBaseInputInteractor>(), .5f, .1f);
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .5f);
        }
    }
}
