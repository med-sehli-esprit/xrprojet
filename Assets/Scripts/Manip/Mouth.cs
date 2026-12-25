using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Ouverture d'un recipient, d'un pot de reactif, d'une coupelle de sel ou d'une flamme.
    /// Les outils (spatule, anse, pince, fil de cuivre) et les jets de liquide cherchent l'ouverture la plus proche.
    /// </summary>
    public sealed class Mouth : MonoBehaviour
    {
        private static readonly List<Mouth> All = new List<Mouth>();

        [SerializeField] private float radius = .04f;
        [SerializeField] private float depth = .08f;

        public float Radius => radius;
        public Vessel Vessel { get; private set; }
        public ReagentSource Source { get; private set; }

        public void Configure(float openingRadius, float insideDepth) { radius = openingRadius; depth = insideDepth; }

        private void OnEnable()
        {
            Vessel = GetComponentInParent<Vessel>();
            Source = GetComponentInParent<ReagentSource>();
            All.Add(this);
        }

        private void OnDisable() => All.Remove(this);

        /// <summary>Le point est-il dans l'ouverture (cylindre de rayon r, de la levre jusqu'a "depth" en dessous) ?</summary>
        public bool Contains(Vector3 point, float margin = 0f)
        {
            Vector3 local = point - transform.position;
            float h = Vector3.Dot(local, Vector3.up);
            if (h > .03f + margin || h < -depth - margin) return false;
            local.y = 0f;
            return local.magnitude <= radius + margin;
        }

        /// <summary>Ouverture la plus proche contenant le point (hors "except").</summary>
        public static Mouth Find(Vector3 point, float margin = 0f, Object except = null)
        {
            Mouth best = null; float bestD = float.MaxValue;
            foreach (Mouth m in All)
            {
                if (m == null || (except != null && (m.Vessel == except || m.Source == except || m.gameObject == except))) continue;
                if (!m.Contains(point, margin)) continue;
                float d = (m.transform.position - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = m; }
            }
            return best;
        }

        /// <summary>Ouverture situee sous le point (jet de liquide), dans un rayon horizontal elargi.</summary>
        public static Mouth Below(Vector3 point, Object except, out float dropHeight)
        {
            Mouth best = null; dropHeight = 0f; float bestY = float.MinValue;
            foreach (Mouth m in All)
            {
                if (m == null || m.Vessel == null || m.Vessel == except) continue;
                Vector3 d = point - m.transform.position;
                if (d.y < -.02f || d.y > 1.2f) continue;
                d.y = 0f;
                if (d.magnitude > m.radius * 1.15f + .006f) continue;
                if (m.transform.position.y > bestY) { bestY = m.transform.position.y; best = m; dropHeight = point.y - m.transform.position.y; }
            }
            return best;
        }
    }
}
