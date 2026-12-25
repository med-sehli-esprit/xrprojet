using UnityEngine;
using UnityEngine.InputSystem;

namespace ChemLab
{
    /// <summary>Ouvre et ferme le robinet de la burette.</summary>
    public sealed class BuretteValve : Interactable
    {
        [SerializeField] private Burette burette;
        [SerializeField] private float dropInterval = 0.4f;      // ~0,5 mL/s robinet ouvert (realiste)
        [SerializeField] private float dropVolumeMl = 0.2f;
        [SerializeField] private float fineDropVolumeMl = 0.05f;  // une goutte
        [SerializeField] private Renderer handle;
        [SerializeField] private bool fineDrops;
        public bool IsOpen { get; private set; }
        private float filledMl;
        public override string Invite => (IsOpen ? "E : fermer le robinet (Maj : goutte a goutte)" : "E : ouvrir le robinet") + (burette != null && filledMl > 0f ? $"   |   volume verse : {filledMl - burette.RemainingMl:0.0} mL" : string.Empty);
        public override void Interagir(JoueurInteraction player) => Toggle();
        private float elapsed;
        public void Toggle() => SetOpen(!IsOpen);
        public void ToggleFineDrops() { fineDrops = !fineDrops; }
        public void ResetForRun() { SetOpen(false); if (burette != null) burette.Refill(0f); fineDrops = false; filledMl = 0f; }
        public void Fill(float volumeMl) { SetOpen(false); if (burette != null) burette.Refill(volumeMl); filledMl = burette != null ? burette.RemainingMl : 0f; }
        public void SetConcentration(float concentration) { if (burette != null) burette.SetConcentration(concentration); }
        public float RemainingMl => burette != null ? burette.RemainingMl : 0f;
        public void SetOpen(bool open) { IsOpen = open; elapsed = 0; if (handle != null) handle.material.color = open ? Color.green : Color.gray; }
        public void Configure(Burette source, Renderer visual) { burette = source; handle = visual; }
        private void Update()
        {
            if (!IsOpen || burette == null) return;
            elapsed += Time.deltaTime;
            if (elapsed < dropInterval) return;
            elapsed = 0;
            // Maj maintenue : goutte a goutte a l'approche de l'equivalence
            bool fine = fineDrops || (Keyboard.current != null && Keyboard.current.shiftKey.isPressed) || VRInput.RightPrimary;
            burette.Dispense(fine ? fineDropVolumeMl : dropVolumeMl);
        }
    }
}
