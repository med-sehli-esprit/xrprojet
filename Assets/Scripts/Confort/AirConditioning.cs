using TMPro;
using UnityEngine;

namespace ChemLab.Confort
{
    /// <summary>
    /// Climatisation de l'annexe : interrupteur, molette de consigne (16 a 30 C) et temperature simulee de la salle.
    /// La salle rejoint peu a peu la consigne (loi de Newton) ; clim eteinte, elle revient a la temperature naturelle.
    /// Retours : volet qui s'ouvre, souffle visible (bleu = froid, orange = chaud), bruit d'air et afficheurs.
    /// </summary>
    public sealed class AirConditioning : MonoBehaviour
    {
        public const float Min = 16f, Max = 30f;
        [SerializeField] private WallSwitch power;
        [SerializeField] private WristKnob thermostat;
        [SerializeField] private AirConditionerUnit[] units;
        [SerializeField] private TMP_Text display;
        [SerializeField] private float naturalTemperature = 27f;
        [SerializeField] private float timeConstant = 20f;   // secondes : accelere par rapport au reel pour etre observable

        private float nextText;
        public float RoomTemperature { get; private set; }
        public float Setpoint => Mathf.Round(Mathf.Lerp(Min, Max, thermostat.Value) * 2f) * .5f;
        public bool On => power.On;

        public void Configure(WallSwitch sw, WristKnob knob, AirConditionerUnit[] indoorUnits, TMP_Text text)
        { power = sw; thermostat = knob; units = indoorUnits; display = text; }

        private void Awake() { RoomTemperature = naturalTemperature; }
        private void OnEnable() { power.Toggled += OnPower; thermostat.Changed += OnKnob; RefreshText(); }
        private void OnDisable() { power.Toggled -= OnPower; thermostat.Changed -= OnKnob; }

        private void OnPower(bool on) { RefreshText(); VRHud.Confirm(on ? $"Climatisation en marche : consigne {Setpoint:0.0} °C" : "Climatisation arretee"); }
        private void OnKnob(float _) { RefreshText(); }

        private void Update()
        {
            float goal = On ? Setpoint : naturalTemperature;
            float tau = On ? timeConstant : timeConstant * 3f;
            RoomTemperature = Mathf.Lerp(goal, RoomTemperature, Mathf.Exp(-Time.deltaTime / tau));
            float gap = Setpoint - RoomTemperature;
            // ventilation forte loin de la consigne, douce une fois la temperature atteinte
            float flow = On ? Mathf.Lerp(.3f, 1f, Mathf.Clamp01(Mathf.Abs(gap) / 4f)) : 0f;
            foreach (AirConditionerUnit u in units) if (u != null) u.Drive(flow, Mathf.Clamp(gap / 2f, -1f, 1f), Setpoint);
            if (Time.time >= nextText) { nextText = Time.time + .5f; RefreshText(); }
        }

        private void RefreshText()
        {
            if (display == null) return;
            string state = !On ? "ARRET" : $"Consigne {Setpoint:0.0} °C";
            display.text = $"Salle {RoomTemperature:0.0} °C  -  {state}";
        }
    }
}
