using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Triangle (pyramide inversee) qui flotte, rebondit et tourne au-dessus de la cible du guide,
    /// avec un court texte en dessous. Reste visible en transparence derriere les meubles.
    /// </summary>
    public sealed class HintMarker : MonoBehaviour
    {
        private const float Width = 0.17f;
        private const float Height = 0.22f;
        private const float Gap = 0.22f;           // espace entre le haut de l'objet et la pointe
        private const float BounceHeight = 0.07f;
        private const float BounceSpeed = 3.2f;
        private const float SpinSpeed = 110f;

        private Transform pyramid;
        private TextMesh label;
        private TextMesh labelShadow;
        private Transform target;
        private Vector3 targetTop;
        private bool hasTarget;

        public static HintMarker Create(Transform parent, Material material, Color color)
        {
            GameObject root = new GameObject("Indicateur guide");
            root.transform.SetParent(parent, false);
            HintMarker marker = root.AddComponent<HintMarker>();
            marker.Build(material, color);
            marker.Hide();
            return marker;
        }

        private void Build(Material material, Color color)
        {
            GameObject shape = new GameObject("Triangle");
            shape.transform.SetParent(transform, false);
            shape.AddComponent<MeshFilter>().sharedMesh = BuildPyramid();
            MeshRenderer renderer = shape.AddComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            Material m = material != null ? new Material(material) : CreateFallbackMaterial();
            if (m.HasProperty("_Color")) m.SetColor("_Color", color);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
            renderer.sharedMaterial = m;
            pyramid = shape.transform;

            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            labelShadow = CreateText("Texte ombre", font, new Color(0f, 0f, 0f, .85f));
            label = CreateText("Texte", font, Color.Lerp(color, Color.white, .55f));
        }

        private TextMesh CreateText(string name, Font font, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(transform, false);
            TextMesh text = go.AddComponent<TextMesh>();
            text.font = font;
            text.fontSize = 64;
            text.characterSize = .0105f;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            MeshRenderer r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = font.material;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return text;
        }

        private static Material CreateFallbackMaterial()
        {
            Shader shader = Shader.Find("ChemLab/HintOverlay");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
            return new Material(shader);
        }

        /// <summary>Pyramide a base carree, pointe vers le bas ; faces separees pour un ombrage net.</summary>
        private static Mesh BuildPyramid()
        {
            float h = Width * .5f;
            Vector3 apex = Vector3.zero;
            Vector3[] top =
            {
                new Vector3(-h, Height, -h), new Vector3(h, Height, -h), new Vector3(h, Height, h), new Vector3(-h, Height, h)
            };
            var vertices = new System.Collections.Generic.List<Vector3>();
            var triangles = new System.Collections.Generic.List<int>();
            for (int i = 0; i < 4; i++)
            {
                Vector3 a = top[i], b = top[(i + 1) % 4];
                int start = vertices.Count;
                vertices.Add(apex); vertices.Add(a); vertices.Add(b);   // sens horaire vu de l'exterieur (face avant Unity)
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
            }
            int capStart = vertices.Count;
            vertices.AddRange(top);
            triangles.AddRange(new[] { capStart, capStart + 2, capStart + 1, capStart, capStart + 3, capStart + 2 });
            Mesh mesh = new Mesh { name = "Triangle guide" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public void Show(Transform newTarget, string text)
        {
            if (newTarget == null) { Hide(); return; }
            target = newTarget;
            hasTarget = true;
            targetTop = TopOf(target);
            string value = text ?? string.Empty;
            if (label.text != value) { label.text = value; labelShadow.text = value; }
            if (!gameObject.activeSelf) gameObject.SetActive(true);
        }

        public void Hide()
        {
            hasTarget = false;
            target = null;
            if (gameObject.activeSelf) gameObject.SetActive(false);
        }

        /// <summary>Haut de l'objet : renderers visibles, sinon colliders, sinon sa position.</summary>
        private static Vector3 TopOf(Transform t)
        {
            bool found = false;
            Bounds bounds = new Bounds(t.position, Vector3.zero);
            foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || r is ParticleSystemRenderer || r.GetComponent<TextMesh>() != null) continue;
                if (found) bounds.Encapsulate(r.bounds); else { bounds = r.bounds; found = true; }
            }
            if (!found)
                foreach (Collider c in t.GetComponentsInChildren<Collider>())
                {
                    if (!c.enabled) continue;
                    if (found) bounds.Encapsulate(c.bounds); else { bounds = c.bounds; found = true; }
                }
            // un objet tres haut (burette, support) : la fleche reste a hauteur des yeux
            float top = Mathf.Min(bounds.max.y, bounds.min.y + 1.4f);
            return new Vector3(bounds.center.x, top, bounds.center.z);
        }

        private void LateUpdate()
        {
            if (!hasTarget || target == null) { if (hasTarget) Hide(); return; }
            if (Time.frameCount % 10 == 0) targetTop = TopOf(target);   // l'objet peut bouger (pris, tombe)

            Camera cam = Camera.main;
            float distance = cam != null ? Vector3.Distance(cam.transform.position, targetTop) : 3f;
            float scale = Mathf.Clamp(distance / 3.5f, 1f, 2.6f);   // reste lisible de loin

            float bounce = (Mathf.Sin(Time.time * BounceSpeed) * .5f + .5f) * BounceHeight * scale;
            Vector3 tip = targetTop + Vector3.up * (Gap * scale + bounce);
            transform.position = tip;
            pyramid.localScale = Vector3.one * scale;
            pyramid.localRotation = Quaternion.Euler(0f, Time.time * SpinSpeed, 0f);

            Vector3 textPos = tip + Vector3.up * ((Height + .05f) * scale);
            Quaternion face = cam != null ? Quaternion.LookRotation(textPos - cam.transform.position, Vector3.up) : Quaternion.identity;
            label.transform.SetPositionAndRotation(textPos, face);
            label.transform.localScale = Vector3.one * scale;
            labelShadow.transform.SetPositionAndRotation(textPos + face * new Vector3(.006f, -.006f, .004f) * scale, face);
            labelShadow.transform.localScale = Vector3.one * scale;
        }
    }
}
