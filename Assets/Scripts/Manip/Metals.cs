using System.Collections.Generic;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Pince metallique : saisit un petit morceau de sodium dans le bocal d'huile, le relache (gachette)
    /// ou des que la pointe touche l'eau. Refuse si l'ecran de protection n'est pas en place.
    /// </summary>
    public sealed class Tweezers : HandTool, IResettable
    {
        public void ResetState() { if (piece != null) Destroy(piece); piece = null; }
        [SerializeField] private GameObject piecePrefab;   // morceau de sodium (desactive, clone a chaque prise)
        private GameObject piece;
        public System.Func<string> SafetyCheck;             // renvoie un message si la manipulation est interdite
        public System.Action<SodiumPiece> Released;
        public bool Loaded => piece != null;

        public void Configure(GameObject prefab) { piecePrefab = prefab; }

        protected override void Enter(Mouth m)
        {
            if (piece == null && m.Source != null && m.Source.Species == Sp.Na) { Pick(); Haptic(.2f); return; }
            if (piece != null && m.Vessel != null) Release(m.Vessel);
        }

        public void Pick()
        {
            if (piece != null || piecePrefab == null || tip == null) return;
            piece = Instantiate(piecePrefab, tip.position, Quaternion.identity, tip);
            piece.transform.localPosition = Vector3.zero;
            piece.SetActive(true);
            VRHud.Confirm("Morceau de sodium (taille d'un petit pois)");
        }

        public override void Trigger()
        {
            if (piece == null) return;
            Mouth m = Mouth.Below(tip.position, null, out _);
            Release(m != null ? m.Vessel : null);
        }

        public void Release(Vessel into)
        {
            if (piece == null) return;
            string refusal = SafetyCheck?.Invoke();
            if (!string.IsNullOrEmpty(refusal) && into != null) { Say(refusal); return; }
            piece.transform.SetParent(null, true);
            SodiumPiece s = piece.GetComponent<SodiumPiece>();
            if (s == null) s = piece.AddComponent<SodiumPiece>();
            piece = null;
            s.Drop(into);
            Released?.Invoke(s);
            Haptic(.3f);
        }
    }

    /// <summary>
    /// Sodium sur l'eau : fond en bille, file a la surface en sifflant, degage H2 et laisse une trainee rose
    /// (NaOH forme + phenolphtaleine), puis disparait avec un petit eclat orange.
    /// </summary>
    public sealed class SodiumPiece : MonoBehaviour
    {
        private Vessel water;
        private float life = 7f;
        private Vector3 velocity;
        private float startScale;
        private ParticleSystem fizz, trail;
        private Vector3 centre; private float radius;
        public bool Done { get; private set; }

        public void Drop(Vessel into)
        {
            water = into;
            startScale = transform.localScale.x;
            if (water == null || water.Volume < 50f)
            {
                // pas d'eau : le morceau tombe sur la paillasse (a ramasser)
                Rigidbody rb = gameObject.AddComponent<Rigidbody>(); rb.mass = .01f;
                SphereCollider c = gameObject.AddComponent<SphereCollider>(); c.radius = .5f;
                Done = true;
                return;
            }
            centre = water.Mouth != null ? water.Mouth.transform.position : water.transform.position;
            radius = water.Mouth != null ? water.Mouth.Radius * .8f : .1f;
            transform.position = new Vector3(transform.position.x, water.SurfaceY + .004f, transform.position.z);
            velocity = Random.insideUnitSphere; velocity.y = 0f; velocity = velocity.normalized * .18f;
            fizz = ManipFX.Steam(transform, Vector3.zero, new Color(1f, 1f, 1f, .5f));
            var fm = fizz.main; fm.startSize = new ParticleSystem.MinMaxCurve(.01f, .03f); fm.startLifetime = new ParticleSystem.MinMaxCurve(.4f, .9f);
            var fe = fizz.emission; fe.rateOverTime = 90f; fizz.Play();
            bool indicator = water.Has(Sp.Phenol, .05f);
            trail = ManipFX.Particles("Trainee", water.transform, Vector3.zero, ManipFX.I != null ? ManipFX.I.ParticleAlpha : null);
            var tm = trail.main; tm.startLifetime = 6f; tm.startSize = new ParticleSystem.MinMaxCurve(.02f, .035f);
            tm.startColor = indicator ? new Color(1f, .1f, .6f, .55f) : new Color(1f, 1f, 1f, .08f);
            var ts = trail.sizeOverLifetime; ts.enabled = true; ts.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, .6f, 1f, 3f));
            var tc = trail.colorOverLifetime; tc.enabled = true;
            Gradient g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            tc.color = g;
            trail.Play();
            ManipFX.Burst(transform.position, new Color(1f, 1f, 1f, .7f), 20, .3f, .006f, .4f, .8f, false);
            ManipAudio.Play(ManipAudio.Kind.Fizz, transform.position, .6f);
        }

        private void Update()
        {
            if (water == null || Done) return;
            float dt = Time.deltaTime;
            life -= dt;
            // course erratique a la surface, rebonds sur les bords du cristallisoir
            velocity += new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)) * 1.6f * dt;
            velocity = Vector3.ClampMagnitude(velocity, .32f);
            Vector3 p = transform.position + velocity * dt;
            Vector3 flat = p - centre; flat.y = 0f;
            if (flat.magnitude > radius) { velocity = Vector3.Reflect(velocity, -flat.normalized) * .9f; p = centre + flat.normalized * radius; }
            p.y = water.SurfaceY + .004f + Mathf.Abs(Mathf.Sin(Time.time * 40f)) * .002f;
            transform.position = p;
            transform.Rotate(0f, 720f * dt, 0f);
            float k = Mathf.Clamp01(life / 7f);
            transform.localScale = Vector3.one * startScale * Mathf.Lerp(.25f, 1f, k);
            if (trail != null) trail.Emit(new ParticleSystem.EmitParams { position = trail.transform.InverseTransformPoint(new Vector3(p.x, water.SurfaceY + .001f, p.z)), applyShapeToPosition = false }, 1);
            if (water.Has(Sp.Phenol, .05f)) water.SetReactionColor(new Color(1f, .15f, .6f, .55f), Mathf.Clamp01((7f - life) / 9f));
            water.TemperatureC += dt * .6f;
            if (life <= 0f) Finish();
        }

        private void Finish()
        {
            Done = true;
            ManipFX.Burst(transform.position, new Color(1f, .6f, .1f), 40, .6f, .012f, .35f, .3f);
            if (fizz != null) { fizz.transform.SetParent(null, true); fizz.Stop(); Destroy(fizz.gameObject, 2f); }
            ManipAudio.Play(ManipAudio.Kind.Pop, transform.position, .7f);
            water.Add(Sp.NaOH, 1f);
            water.Fire("sodium");
            Destroy(gameObject);
        }
    }

    /// <summary>Fil de cuivre enroule : introduit dans un tube de nitrate d'argent, il s'y fixe et l'arbre d'argent pousse.</summary>
    public sealed class CopperWire : HandTool
    {
        [SerializeField] private Transform crystalsRoot;
        public Vessel Inside { get; private set; }
        public float Growth { get; private set; }
        private readonly List<Transform> crystals = new List<Transform>();
        private readonly List<float> crystalTargets = new List<float>();
        private Mesh crystalMesh;

        public void Configure(Transform root) { crystalsRoot = root; }

        protected override void Enter(Mouth m)
        {
            if (Inside != null || m.Vessel == null) return;
            if (!m.Vessel.Has(Sp.AgNO3, 3f)) { Say("Il faut au moins 3 mL de nitrate d'argent dans le tube."); return; }
            Insert(m.Vessel);
        }

        public void Insert(Vessel tube)
        {
            Inside = tube;
            if (grab != null && grab.isSelected && grab.interactionManager != null)
                foreach (var i in new List<UnityEngine.XR.Interaction.Toolkit.Interactors.IXRSelectInteractor>(grab.interactorsSelecting))
                    grab.interactionManager.SelectExit(i, grab);
            if (grab != null) grab.enabled = false;
            Rigidbody rb = GetComponent<Rigidbody>(); if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
            Transform mouth = tube.Mouth != null ? tube.Mouth.transform : tube.transform;
            transform.SetParent(tube.transform, true);
            transform.SetPositionAndRotation(mouth.position - Vector3.up * .055f, Quaternion.identity);
            Haptic(.3f);
            VRHud.Confirm("Fil de cuivre plonge dans AgNO3");
        }

        protected override void Update()
        {
            base.Update();
            if (Inside == null) return;
            float dt = Time.deltaTime;
            if (Growth < 1f && Inside.Has(Sp.AgNO3, 1f))
            {
                Growth = Mathf.Min(1f, Growth + dt / 45f);
                // Cu + 2 Ag+ -> Cu2+ + 2 Ag : la solution bleuit, des cristaux d'argent couvrent le fil
                Inside.SetReactionColor(new Color(.35f, .6f, 1f, .5f), Growth * .9f);
                while (crystals.Count < Mathf.FloorToInt(Growth * 90f)) SpawnCrystal();
            }
            for (int i = 0; i < crystals.Count; i++)
                if (crystals[i] != null) crystals[i].localScale = Vector3.MoveTowards(crystals[i].localScale, Vector3.one * crystalTargets[i], dt * .02f);
        }

        private void SpawnCrystal()
        {
            if (crystalsRoot == null) crystalsRoot = transform;
            if (crystalMesh == null) crystalMesh = BuildNeedle();
            GameObject c = new GameObject("Cristal d'argent");
            c.transform.SetParent(crystalsRoot, false);
            float h = Random.Range(-.045f, .03f);
            float a = Random.Range(0f, 360f);
            c.transform.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(.006f, h, 0f);
            c.transform.localRotation = Quaternion.Euler(Random.Range(-60f, 60f), a, Random.Range(40f, 100f));
            c.transform.localScale = Vector3.zero;
            c.AddComponent<MeshFilter>().sharedMesh = crystalMesh;
            MeshRenderer r = c.AddComponent<MeshRenderer>();
            if (ManipFX.I != null && ManipFX.I.Metal != null) r.sharedMaterial = ManipFX.I.Metal;
            crystals.Add(c.transform); crystalTargets.Add(Random.Range(.6f, 1.4f));
        }

        /// <summary>Aiguille de cristal (bipyramide allongee) : 1 cm de long a l'echelle 1.</summary>
        private static Mesh BuildNeedle()
        {
            Mesh m = new Mesh { name = "Aiguille d'argent" };
            Vector3[] v = { new Vector3(0, 0, 0), new Vector3(.0015f, .002f, 0), new Vector3(0, .002f, .0015f), new Vector3(-.0015f, .002f, 0), new Vector3(0, .002f, -.0015f), new Vector3(0, .01f, 0) };
            int[] t = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
            m.vertices = v; m.triangles = t; m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
