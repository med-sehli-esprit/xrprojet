using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemLab.Manip
{
    /// <summary>
    /// Recipient reel : contenu chimique (Mixture), niveau et couleur du liquide, solide au fond, precipite,
    /// agitation a la main (dissolution), temperature. Les reactions sont evaluees a chaque changement.
    /// </summary>
    public sealed class Vessel : MonoBehaviour
    {
        [SerializeField] private string displayName = "Becher";
        [SerializeField] private float capacityMl = 100f;
        [SerializeField] private float emptyMassG = 50f;
        [SerializeField] private Transform liquidPivot;        // echelle Y 0..1 = vide..plein
        [SerializeField] private Renderer liquidRenderer;
        [SerializeField] private Transform solidPile;          // poudre non dissoute au fond
        [SerializeField] private Transform precipitateLayer;   // depot au fond (echelle Y 0..1)
        [SerializeField] private Renderer precipitateRenderer;
        [SerializeField] private bool isWaste;                 // bac de recuperation : se vide tout seul
        [SerializeField] private bool showReading;             // eprouvette graduee : affiche le volume lu
        [SerializeField] private TMPro.TextMeshPro reading;

        public readonly Mixture Contents = new Mixture();
        public event Action<Vessel> Changed;

        public string DisplayName => displayName;
        public float CapacityMl => capacityMl;
        public float Volume => Contents.Volume;
        public float MassG => emptyMassG + Contents.Mass;
        public float TemperatureC { get; set; } = 20f;
        public bool IsWaste => isWaste;
        public bool Held => grab != null && grab.isSelected && !(grab.firstInteractorSelecting is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor);
        public XRGrabInteractable Grab => grab;
        public Mouth Mouth { get; private set; }
        /// <summary>Energie d'agitation accumulee (secousses a la main).</summary>
        public float ShakeEnergy { get; private set; }
        public float PrecipitateAmount { get; private set; }
        public Color PrecipitateColor { get; private set; } = Color.white;

        private readonly HashSet<string> fired = new HashSet<string>();
        private XRGrabInteractable grab;
        private Material liquidMaterial, precipitateMaterial;
        private Color colorOverride; private float overrideWeight; private float overrideTarget;
        private Vector3 lastPos, lastVel;
        private Vector3 solidScale;
        private float shownFill;
        private float nextReading;

        public void Configure(string name, float capacity, float emptyMass, Transform liquid, Renderer liquidR, Transform pile, Transform layer, Renderer layerR, bool waste = false, bool graduated = false, TMPro.TextMeshPro readout = null)
        {
            displayName = name; capacityMl = capacity; emptyMassG = emptyMass; liquidPivot = liquid; liquidRenderer = liquidR;
            solidPile = pile; precipitateLayer = layer; precipitateRenderer = layerR; isWaste = waste; showReading = graduated; reading = readout;
        }

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            Mouth = GetComponentInChildren<Mouth>(true);
            if (liquidRenderer != null) liquidMaterial = liquidRenderer.material;
            if (precipitateRenderer != null) precipitateMaterial = precipitateRenderer.material;
            if (solidPile != null) solidScale = solidPile.localScale;
            lastPos = transform.position;
            Refresh(true);
        }

        // ---------------------------------------------------------------- contenu
        public void Add(Sp s, float amount)
        {
            if (amount <= 0f) return;
            if (!Chem.IsSolid(s)) amount = Mathf.Min(amount, Mathf.Max(0f, capacityMl - Volume));
            if (amount <= 0f) return;
            Contents.Add(s, amount);
            if (s == Sp.HotWater) { TemperatureC = Mathf.Lerp(TemperatureC, 60f, amount / Mathf.Max(1f, Volume)); Contents.Dissolve(.7f); }   // l'eau chaude dissout vite
            AfterChange();
        }

        /// <summary>Recoit un melange verse (jet). Renvoie le volume reellement accepte.</summary>
        public float Receive(Mixture part)
        {
            float v = part.Volume;
            float room = Mathf.Max(0f, capacityMl - Volume);
            if (v > room + .001f) { part = part.Take(room); v = room; }   // debordement : le surplus est perdu
            float before = Volume;
            Contents.Merge(part);
            float t = part.Volume > 0f ? Mathf.Lerp(TemperatureC, 20f, part.Volume / Mathf.Max(.01f, before + part.Volume)) : TemperatureC;
            TemperatureC = t;
            AfterChange();
            return v;
        }

        /// <summary>Retire du liquide pour le verser ailleurs.</summary>
        public Mixture Draw(float ml)
        {
            Mixture part = Contents.Take(Mathf.Min(ml, Volume));
            AfterChange();
            return part;
        }

        public void TakeSolid(Sp s, float g) { Contents.TakeSolid(s, g); AfterChange(); }

        /// <summary>Test sans casque : equivalent d'une agitation complete.</summary>
        public void ForceDissolve() { if (Contents.Dissolve(1f)) AfterChange(); }

        /// <summary>Agitateur : dissout une fraction de ce qui reste au fond.</summary>
        public void Stir(float fraction) { if (Contents.TotalUndissolved > 0f && Contents.Dissolve(fraction)) AfterChange(); }

        public void Empty()
        {
            Contents.Clear(); fired.Clear(); PrecipitateAmount = 0f; overrideWeight = overrideTarget = 0f; TemperatureC = 20f;
            AfterChange();
        }

        /// <summary>Bouton "Recommencer" : reactions arretees, contenu d'origine.</summary>
        public void ResetAll()
        {
            foreach (IResettable r in GetComponentsInChildren<IResettable>()) r.ResetState();
            if (TryGetComponent(out Observation o)) Destroy(o);
            Empty();
            PrecipitateAmount = 0f;
            overrideWeight = overrideTarget = 0f;
            if (TryGetComponent(out InitialContents ic)) ic.Refill();
            Refresh(true);
        }

        public bool Has(Sp s, float min = .01f) => Contents.Get(s) >= min;
        public float Dissolved(Sp s) => Contents.Get(s) - Contents.Undissolved(s);

        /// <summary>Une regle de reaction ne se declenche qu'une fois par contenu.</summary>
        public bool Fire(string rule) => fired.Add(rule);
        public bool HasFired(string rule) => fired.Contains(rule);

        /// <summary>Couleur imposee par une reaction (weight 0..1 vers la couleur, transition douce).</summary>
        public void SetReactionColor(Color c, float weight) { colorOverride = c; overrideTarget = Mathf.Clamp01(weight); }
        public void SnapReactionColor(Color c) { colorOverride = c; overrideTarget = overrideWeight = 1f; }

        public void SetPrecipitate(Color c, float amount)
        {
            PrecipitateColor = c;
            PrecipitateAmount = amount;
        }

        private void AfterChange()
        {
            if (Volume < .3f && Contents.TotalUndissolved < .01f && !isWaste) { fired.Clear(); PrecipitateAmount = 0f; overrideTarget = overrideWeight = 0f; }
            Reactions.Evaluate(this);
            Refresh(false);
            Changed?.Invoke(this);
        }

        // ---------------------------------------------------------------- agitation et dissolution
        private void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 vel = (transform.position - lastPos) / dt;
            float accel = (vel - lastVel).magnitude / dt;
            lastPos = transform.position; lastVel = vel;
            if (Held && accel > 8f && Volume > .5f)
            {
                ShakeEnergy += Mathf.Min(accel - 8f, 60f) * dt;
                if (Contents.TotalUndissolved > 0f && Contents.Dissolve(Mathf.Min(accel - 8f, 60f) * dt * .035f)) AfterChange();
                Reactions.Shaken(this);
            }
            else if (Contents.TotalUndissolved > 0f && Volume > .5f && Contents.Dissolve(dt * .015f * (TemperatureC > 40f ? 3f : 1f))) AfterChange();   // dissolution lente sans agiter

            if (isWaste && Volume > 0f) { Contents.Clear(); fired.Clear(); }
            TemperatureC = Mathf.MoveTowards(TemperatureC, 20f, dt * (TemperatureC > 40f ? .25f : .05f));
            Reactions.Tick(this, dt);

            overrideWeight = Mathf.MoveTowards(overrideWeight, overrideTarget, dt * 1.5f);
            Refresh(false);
            if (showReading && reading != null && Time.time > nextReading)
            {
                nextReading = Time.time + .1f;
                reading.text = $"{Volume:0.0} mL";
            }
        }

        private void Refresh(bool instant)
        {
            float fill = capacityMl > 0f ? Mathf.Clamp01(Volume / capacityMl) : 0f;
            shownFill = instant ? fill : Mathf.MoveTowards(shownFill, fill, Time.deltaTime * .8f + Mathf.Abs(fill - shownFill) * .2f);
            if (liquidPivot != null)
            {
                liquidPivot.gameObject.SetActive(shownFill > .002f);
                Vector3 s = liquidPivot.localScale; s.y = Mathf.Max(.001f, shownFill); liquidPivot.localScale = s;
            }
            if (liquidMaterial != null)
            {
                Color c = Contents.Color();
                if (PrecipitateAmount > 0f) c = Color.Lerp(c, new Color(PrecipitateColor.r, PrecipitateColor.g, PrecipitateColor.b, .75f), Mathf.Clamp01(PrecipitateAmount * .6f));
                if (overrideWeight > 0f) c = Color.Lerp(c, colorOverride, overrideWeight);
                if (Contents.TotalUndissolved > .05f) c = Color.Lerp(c, new Color(.95f, .95f, .92f, .6f), .35f);   // trouble tant que ce n'est pas dissous
                SetColor(liquidMaterial, c);
            }
            if (solidPile != null)
            {
                float g = Contents.TotalUndissolved;
                solidPile.gameObject.SetActive(g > .005f);
                float k = Mathf.Clamp(Mathf.Pow(g / 2f, .33f), .25f, 1.4f);
                solidPile.localScale = new Vector3(solidScale.x * k, solidScale.y * k, solidScale.z * k);
            }
            if (precipitateLayer != null)
            {
                precipitateLayer.gameObject.SetActive(PrecipitateAmount > .01f);
                Vector3 s = precipitateLayer.localScale; s.y = Mathf.Clamp(PrecipitateAmount * .08f, .001f, .25f); precipitateLayer.localScale = s;
                if (precipitateMaterial != null) SetColor(precipitateMaterial, new Color(PrecipitateColor.r, PrecipitateColor.g, PrecipitateColor.b, 1f));
            }
        }

        private static void SetColor(Material m, Color c)
        {
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); else m.color = c;
        }

        /// <summary>Hauteur du liquide (monde) : pour poser un objet a la surface.</summary>
        public float SurfaceY
        {
            get
            {
                if (liquidPivot == null) return transform.position.y;
                Renderer r = liquidRenderer;
                return r != null && liquidPivot.gameObject.activeInHierarchy ? r.bounds.max.y : liquidPivot.position.y;
            }
        }

        public Vector3 BottomCenter => liquidPivot != null ? liquidPivot.position : transform.position;
    }
}
