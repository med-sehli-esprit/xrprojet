using TMPro;
using UnityEngine;

namespace ChemLab.Confort
{
    /// <summary>
    /// Eclairage de l'annexe chimie : marche / arret, intensite et ambiance (blanc chaud a blanc froid).
    /// Agit sur les plafonniers, les spots de poste, les dalles lumineuses et la sonde de reflexion.
    /// Lumiere eteinte, la lueur des bandes et l'ambiance generale servent d'eclairage de securite.
    /// </summary>
    public sealed class LabLighting : MonoBehaviour
    {
        [SerializeField] private WallSwitch power;
        [SerializeField] private WristKnob dimmer;
        [SerializeField] private WristKnob warmth;
        [SerializeField] private Light[] lamps;
        [SerializeField] private Renderer[] panels;
        [SerializeField] private ReflectionProbe probe;
        [SerializeField] private TMP_Text display;

        private static readonly Color Warm = new Color(1f, .78f, .55f), Cold = new Color(.76f, .88f, 1f);
        private static readonly int Emission = Shader.PropertyToID("_EmissionColor"), Base = Shader.PropertyToID("_BaseColor");
        private float[] baseIntensity; private Color[] baseColor, panelEmission; private float probeIntensity;
        private MaterialPropertyBlock block;
        private float shownLevel = -1f; private Color shownTint;

        public float Level => power.On ? Mathf.Lerp(.1f, 1f, dimmer.Value) : 0f;
        public float CurrentLevel => shownLevel;
        public int LampCount => lamps.Length;

        public void Configure(WallSwitch sw, WristKnob level, WristKnob tint, Light[] lights, Renderer[] ceiling, ReflectionProbe reflection, TMP_Text text)
        { power = sw; dimmer = level; warmth = tint; lamps = lights; panels = ceiling; probe = reflection; display = text; }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            baseIntensity = new float[lamps.Length]; baseColor = new Color[lamps.Length];
            for (int i = 0; i < lamps.Length; i++) if (lamps[i] != null) { baseIntensity[i] = lamps[i].intensity; baseColor[i] = lamps[i].color; }
            panelEmission = new Color[panels.Length];
            for (int i = 0; i < panels.Length; i++) if (panels[i] != null) panelEmission[i] = panels[i].sharedMaterial.GetColor(Emission);
            if (probe != null) probeIntensity = probe.intensity;
        }

        private void OnEnable() { power.Toggled += OnPower; dimmer.Changed += OnKnob; warmth.Changed += OnKnob; RefreshText(); }
        private void OnDisable() { power.Toggled -= OnPower; dimmer.Changed -= OnKnob; warmth.Changed -= OnKnob; }

        private void OnPower(bool on)
        {
            RefreshText();
            VRHud.Confirm(on ? "Eclairage allume" : "Eclairage eteint : les flammes se voient mieux dans le noir");
        }
        private void OnKnob(float _) { RefreshText(); }

        private void Update()
        {
            Color tint = warmth.Value < .5f ? Color.Lerp(Warm, Color.white, warmth.Value * 2f) : Color.Lerp(Color.white, Cold, warmth.Value * 2f - 1f);
            float level = shownLevel < 0f ? Level : Mathf.MoveTowards(shownLevel, Level, Time.deltaTime * 2.5f);
            if (Mathf.Approximately(level, shownLevel) && tint == shownTint) return;
            shownLevel = level; shownTint = tint;
            for (int i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] == null) continue;
                lamps[i].intensity = baseIntensity[i] * level; lamps[i].color = baseColor[i] * tint;
                lamps[i].enabled = level > .001f;   // une lampe eteinte ne coute rien au rendu
            }
            for (int i = 0; i < panels.Length; i++)
            {
                if (panels[i] == null) continue;
                block.SetColor(Emission, panelEmission[i] * tint * level);
                block.SetColor(Base, Color.white * Mathf.Lerp(.25f, 1f, level));
                panels[i].SetPropertyBlock(block);
            }
            if (probe != null) probe.intensity = probeIntensity * Mathf.Lerp(.15f, 1f, level);
        }

        private void RefreshText()
        {
            if (display == null) return;
            string tone = warmth.Value < .35f ? "chaud" : warmth.Value > .65f ? "froid" : "neutre";
            display.text = power.On ? $"{Mathf.RoundToInt(Mathf.Lerp(10f, 100f, dimmer.Value))} %  -  blanc {tone}" : "ETEINT";
        }
    }
}
