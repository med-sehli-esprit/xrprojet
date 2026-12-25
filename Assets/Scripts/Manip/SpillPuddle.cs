using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Flaque laissee par un liquide verse a cote : elle reste sur la paillasse jusqu'au coup d'eponge.</summary>
    public sealed class SpillPuddle : MonoBehaviour
    {
        private const float MergeDistance = .1f, MaxRadius = .14f, MinMl = .04f;
        private static readonly List<SpillPuddle> all = new List<SpillPuddle>();
        private static Mesh mesh;

        private Material material;
        private float ml, limit, shown;

        public static IReadOnlyList<SpillPuddle> All => all;
        public float Ml => ml;
        public float Radius => shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { all.Clear(); mesh = null; }

        /// <summary>Liquide qui tombe de "from" sans recipient dessous.</summary>
        public static void Add(Vector3 from, float amountMl, Color color)
        {
            if (amountMl <= 0f || ManipFX.I == null || !Surface(from, 2f, out Vector3 at)) return;
            SpillPuddle puddle = null;
            foreach (SpillPuddle p in all)
                if (Mathf.Abs(p.transform.position.y - at.y) < .02f && Flat(p.transform.position - at) < Mathf.Max(MergeDistance, p.shown)) { puddle = p; break; }
            if (puddle == null)
            {
                GameObject go = new GameObject("Flaque", typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetPositionAndRotation(at + Vector3.up * .0015f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                go.GetComponent<MeshFilter>().sharedMesh = mesh != null ? mesh : mesh = Blob();
                MeshRenderer r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = ManipFX.I.Liquid; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                puddle = go.AddComponent<SpillPuddle>();
                puddle.material = r.material;
                puddle.limit = puddle.FreeRadius();
                go.transform.localScale = Vector3.zero;
                all.Add(puddle);
            }
            Color old = puddle.material.GetColor("_BaseColor");
            color.a = Mathf.Clamp(color.a, .3f, .8f);
            puddle.material.SetColor("_BaseColor", puddle.ml > 0f ? Color.Lerp(old, color, amountMl / (puddle.ml + amountMl)) : color);
            puddle.ml += amountMl;
        }

        /// <summary>Support fixe sous le point (les flacons et outils mobiles sont ignores).</summary>
        private static bool Surface(Vector3 from, float distance, out Vector3 at)
        {
            at = default; float best = float.MaxValue;
            foreach (RaycastHit h in Physics.RaycastAll(from, Vector3.down, distance, ~0, QueryTriggerInteraction.Ignore))
                if (h.distance < best && h.normal.y > .7f && h.collider.attachedRigidbody == null && !(h.collider is CharacterController)) { best = h.distance; at = h.point; }
            return best < float.MaxValue;
        }

        /// <summary>La flaque s'arrete au bord de la paillasse.</summary>
        private float FreeRadius()
        {
            for (float r = .02f; r < MaxRadius; r += .02f)
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = transform.position + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * r + Vector3.up * .02f;
                    if (!Surface(p, .1f, out Vector3 at) || Mathf.Abs(at.y - transform.position.y) > .006f) return Mathf.Max(.012f, r - .02f);
                }
            return MaxRadius;
        }

        private void Update()
        {
            float target = Mathf.Min(limit, .0126f * Mathf.Sqrt(ml));   // environ 2 mm d'epaisseur
            shown = Mathf.MoveTowards(shown, target, Time.deltaTime * .15f);
            transform.localScale = new Vector3(shown, 1f, shown);
        }

        /// <summary>L'eponge enleve du liquide ; renvoie vrai quand la surface est seche.</summary>
        public bool Wipe(float amountMl)
        {
            // une grande flaque ne depasse pas sa taille affichee : on essuie la surface, pas un volume cache
            ml = Mathf.Min(ml, Mathf.Pow(Mathf.Max(shown, .012f) / .0126f, 2f)) - amountMl;
            if (ml > MinMl) return false;
            all.Remove(this); Destroy(gameObject);
            return true;
        }

        public bool Touches(Vector3 point, float reach) => Mathf.Abs(point.y - transform.position.y) < .045f && Flat(point - transform.position) < shown + reach;

        /// <summary>Sur la paillasse (1,8 x 1 m) ou au sol devant ; "area" = place de l'eleve, a 0,9 m du centre de la paillasse.</summary>
        public static bool InReach(Vector3 point, Transform area)
        {
            Vector3 l = area.InverseTransformPoint(point);
            return Mathf.Abs(l.x) < 1.3f && l.z > -.8f && l.z < 1.6f;
        }
        public static bool Near(Transform area) { foreach (SpillPuddle p in all) if (InReach(p.transform.position, area)) return true; return false; }
        public static void ClearNear(Transform area)
        {
            for (int i = all.Count - 1; i >= 0; i--)
                if (InReach(all[i].transform.position, area)) { Destroy(all[i].gameObject); all.RemoveAt(i); }
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>Disque de rayon 1 au contour irregulier.</summary>
        private static Mesh Blob()
        {
            const int n = 40;
            var v = new Vector3[n + 1]; var nrm = new Vector3[n + 1]; var t = new int[n * 3];
            nrm[0] = Vector3.up;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n, r = .88f + .08f * Mathf.Sin(a * 3f + .7f) + .04f * Mathf.Sin(a * 5f);
                v[i + 1] = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r); nrm[i + 1] = Vector3.up;
                t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = (i + 1) % n + 1;
            }
            Mesh m = new Mesh { name = "Flaque", vertices = v, normals = nrm, triangles = t };
            m.RecalculateBounds();
            return m;
        }

        private void OnDestroy() { if (material != null) Destroy(material); }
    }
}
