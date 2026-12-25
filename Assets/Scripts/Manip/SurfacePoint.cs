using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Point de contact d'une main sur un objet, et direction vers l'exterieur. Les colliders sont de simples boites autour du modele :
    /// le shader projette ensuite la trace dans cette direction sur la vraie surface.
    /// </summary>
    public static class SurfacePoint
    {
        public static Vector3 Closest(Collider c, Vector3 p) => c is MeshCollider m && !m.convex ? c.bounds.ClosestPoint(p) : c.ClosestPoint(p);

        public static Vector3 On(IReadOnlyList<Collider> colliders, Vector3 p, Vector3 toEyes, out Vector3 outward)
        {
            Vector3 near = p; float best = float.MaxValue; Collider used = null;
            foreach (Collider c in colliders)
            {
                if (c == null || c.isTrigger) continue;
                Vector3 q = Closest(c, p); float d = (q - p).sqrMagnitude;
                if (d < best) { best = d; near = q; used = c; }
            }
            outward = toEyes;
            if (used == null) return p;
            if (best > 1e-4f) outward = (p - near).normalized;
            else if (used.Raycast(new Ray(p + toEyes * .5f, -toEyes), out RaycastHit hit, .6f)) near = hit.point;   // main dans l'objet : on ressort du cote de l'eleve
            return near;
        }
    }
}
