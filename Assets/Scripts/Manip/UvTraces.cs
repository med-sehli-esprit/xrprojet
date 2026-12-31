using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Traces laissees sur un objet par des gants sales. Invisibles tant qu'une lampe UV ne les eclaire pas.</summary>
    public sealed class UvTraces : MonoBehaviour
    {
        public const float MinStrength = .12f;
        private const int Max = 44;   // = MAX_SPOTS du shader
        private sealed class Spot { public Vector3 Local, Out; public float Radius, Strength; public Color Tint; }

        private readonly List<Spot> spots = new List<Spot>();
        private readonly List<Renderer> overlays = new List<Renderer>();
        private readonly List<Matrix4x4> toRoot = new List<Matrix4x4>();
        private static readonly Vector4[] positions = new Vector4[Max], tints = new Vector4[Max], dirs = new Vector4[Max];
        private static MaterialPropertyBlock block;
        private static readonly int SpotsId = Shader.PropertyToID("_Spots"), DirsId = Shader.PropertyToID("_Dirs"), TintsId = Shader.PropertyToID("_Tints"), CountId = Shader.PropertyToID("_SpotCount"), ToRootId = Shader.PropertyToID("_ToRoot");

        public string Label { get; private set; }
        public string Product { get; private set; }
        public Color Tint { get; private set; }
        public bool Dirty => spots.Count > 0;
        public bool Seen { get; set; }
        public int Count => spots.Count;
        public int OverlayCount => overlays.Count;
        public float Strength { get { float m = 0f; foreach (Spot s in spots) m = Mathf.Max(m, s.Strength); return m; } }
        public Vector3 World(int i) => transform.TransformPoint(spots[i].Local);

        /// <summary>Prepare un double de chaque maillage visible de l'objet (sans les textes ni les liquides).</summary>
        public void Build(string label, Material material)
        {
            Label = label;
            foreach (MeshRenderer r in GetComponentsInChildren<MeshRenderer>())
            {
                MeshFilter f = r.GetComponent<MeshFilter>();
                if (!r.enabled || f == null || f.sharedMesh == null || r.isPartOfStaticBatch || r.GetComponent<TMP_Text>() != null || r.GetComponent<TextMesh>() != null) continue;
                if (r.name.Contains("iquide") || r.name.Contains("Flaque") || r.sharedMaterial == material) continue;
                GameObject go = new GameObject("Trace UV", typeof(MeshFilter), typeof(MeshRenderer)); go.layer = r.gameObject.layer;
                go.transform.SetParent(r.transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = f.sharedMesh;
                MeshRenderer o = go.GetComponent<MeshRenderer>();
                var mats = new Material[f.sharedMesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = material;
                o.sharedMaterials = mats; o.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; o.receiveShadows = false; o.enabled = false;
                overlays.Add(o); toRoot.Add(transform.worldToLocalMatrix * r.transform.localToWorldMatrix);
            }
            // main animee : le double partage ses os
            foreach (SkinnedMeshRenderer r in GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                GameObject go = new GameObject("Trace UV"); go.layer = r.gameObject.layer; go.transform.SetParent(r.transform, false);
                SkinnedMeshRenderer o = go.AddComponent<SkinnedMeshRenderer>();
                o.sharedMesh = r.sharedMesh; o.bones = r.bones; o.rootBone = r.rootBone; o.localBounds = r.localBounds;
                var mats = new Material[r.sharedMesh.subMeshCount]; for (int i = 0; i < mats.Length; i++) mats[i] = material;
                o.sharedMaterials = mats; o.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; o.receiveShadows = false; o.enabled = false;
                overlays.Add(o); toRoot.Add(transform.worldToLocalMatrix * r.localToWorldMatrix);
            }
        }

        /// <summary>Position et rayon en metres (monde) ; direction nulle = halo tout autour du point.</summary>
        public void Add(Vector3 world, Vector3 outward, float radius, float strength, Color tint, string product)
        {
            if (spots.Count >= Max) spots.RemoveAt(0);
            spots.Add(new Spot { Local = transform.InverseTransformPoint(world), Out = transform.InverseTransformDirection(outward), Radius = radius / Mathf.Max(1e-4f, transform.lossyScale.x), Strength = strength, Tint = tint });
            Product = product; Tint = tint;
        }

        /// <summary>Frotter : enleve de la matiere autour du point. Vrai si quelque chose a ete frotte.</summary>
        public bool Wipe(Vector3 world, float reach, float amount)
        {
            bool touched = false;
            for (int i = spots.Count - 1; i >= 0; i--)
            {
                // comme a l'affichage, l'empreinte est projetee sur la surface dans la direction du contact
                Vector3 r = world - World(i), o = transform.TransformDirection(spots[i].Out); float deep = Vector3.Dot(r, o);
                if (Mathf.Abs(deep) > .16f || (r - o * deep).sqrMagnitude > reach * reach) continue;
                touched = true;
                spots[i].Strength -= amount;
                if (spots[i].Strength < MinStrength) spots.RemoveAt(i);
            }
            return touched;
        }

        public void SetStrength(float s) { if (s < MinStrength) spots.Clear(); else foreach (Spot x in spots) x.Strength = s; }
        public void Clear() { spots.Clear(); Seen = false; Show(false); }

        public void Show(bool on)
        {
            on &= spots.Count > 0;
            if (on)
            {
                block ??= new MaterialPropertyBlock();
                for (int i = 0; i < spots.Count; i++)
                {
                    Spot s = spots[i];
                    positions[i] = new Vector4(s.Local.x, s.Local.y, s.Local.z, s.Radius);
                    dirs[i] = s.Out;
                    tints[i] = new Vector4(s.Tint.r, s.Tint.g, s.Tint.b, s.Strength);
                }
            }
            for (int i = 0; i < overlays.Count; i++)
            {
                if (overlays[i] == null) continue;
                overlays[i].enabled = on;
                if (!on) continue;
                block.Clear(); block.SetVectorArray(SpotsId, positions); block.SetVectorArray(TintsId, tints); block.SetVectorArray(DirsId, dirs);
                block.SetFloat(CountId, spots.Count); block.SetMatrix(ToRootId, toRoot[i]);
                overlays[i].SetPropertyBlock(block);
            }
        }

        private void OnDisable() { Show(false); }
    }
}
