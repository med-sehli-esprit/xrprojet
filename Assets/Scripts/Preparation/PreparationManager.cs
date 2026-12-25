using System;
using UnityEngine;
using UnityEngine.UI;

namespace ChemLab
{
    /// <summary>Gere les prerequis et le passage a l'experience.</summary>
    public sealed class PreparationManager : Interactable
    {
        public enum LabState { Preparation, Ready, Running, Finished }
        [SerializeField] private RequirementSocket[] sockets = Array.Empty<RequirementSocket>();
        [SerializeField] private PreparationChecklist checklist;
        [SerializeField] private Button startButton;
        [SerializeField] private Text statusText;
        [SerializeField] private GameObject[] startingItemPrefabs = Array.Empty<GameObject>();
        [SerializeField] private Vector3[] startingItemPositions = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] experimentStagingPositions = Array.Empty<Vector3>();
        [SerializeField] private SolutionRecord solutionRecord;
        public SolutionRecord Solutions => solutionRecord;
        private bool SolutionsReady => solutionRecord == null || solutionRecord.AllReady;
        public event Action<LabState> OnStateChanged;
        public event Action OnReset;
        public LabState State { get; private set; } = LabState.Preparation;
        public int ValidatedCount { get; private set; }
        public int TotalCount => sockets.Length;
        public override string Invite => State == LabState.Ready ? "E : lancer l'experience de chimie" : "Preparation : validez tous les prerequis";
        public override bool Disponible => State == LabState.Ready;
        public override void Interagir(JoueurInteraction player) => StartExperiment();
        public void Configure(RequirementSocket[] requirements, PreparationChecklist list, Button start, Text status)
        {
            sockets = requirements ?? Array.Empty<RequirementSocket>(); checklist = list; startButton = start; statusText = status;
            foreach (RequirementSocket socket in sockets) if (socket != null) { socket.OnValidated += HandleValidated; socket.OnRejected += HandleRejected; }
            Refresh();
        }
        /// <summary>Relie la fiche des solutions : l'experience ne demarre que si elles sont pretes.</summary>
        public void ConfigureSolutions(SolutionRecord record)
        {
            if (solutionRecord != null) solutionRecord.Changed -= Refresh;
            solutionRecord = record;
            if (solutionRecord != null) solutionRecord.Changed += Refresh;
            Refresh();
        }
        // les abonnements faits dans l'editeur (Configure) ne sont pas serialises : on les refait au lancement
        private void Start()
        {
            if (solutionRecord != null) { solutionRecord.Changed -= Refresh; solutionRecord.Changed += Refresh; }
            foreach (RequirementSocket socket in sockets)
                if (socket != null) { socket.OnValidated -= HandleValidated; socket.OnValidated += HandleValidated; socket.OnRejected -= HandleRejected; socket.OnRejected += HandleRejected; }
            Refresh();
        }
        public static bool IsSafetyItem(ItemId id) => id == ItemId.Goggles || id == ItemId.Gloves || id == ItemId.LabCoat;
        public bool CanPlace(ItemId itemId, out string message)
        {
            message = string.Empty;
            if (IsSafetyItem(itemId)) return true;
            foreach (RequirementSocket socket in sockets)
            {
                if (socket == null || !IsSafetyItem(socket.ExpectedItem) || socket.IsValid) continue;
                message = "Securite d'abord : blouse, lunettes et gants avant le materiel et les reactifs.";
                return false;
            }
            return true;
        }
        public void ConfigureStartingItems(GameObject[] prefabs, Vector3[] positions) { startingItemPrefabs = prefabs ?? Array.Empty<GameObject>(); startingItemPositions = positions ?? Array.Empty<Vector3>(); }
        public void ConfigureExperimentStagingPositions(Vector3[] positions) { experimentStagingPositions = positions ?? Array.Empty<Vector3>(); }
        public bool PlaceNextRequired()
        {
            // EPI d'abord (meme ordre que la regle de securite), puis le reste
            foreach (bool safetyPass in new[] { true, false })
            foreach (RequirementSocket socket in sockets)
            {
                if (socket == null || socket.IsValid || IsSafetyItem(socket.ExpectedItem) != safetyPass) continue;
                foreach (LabItem item in FindObjectsByType<LabItem>(FindObjectsSortMode.None))
                    if (item != null && item.Id == socket.ExpectedItem) return socket.TryPlace(item);
                return false;
            }
            return false;
        }
        public bool TestDecoy()
        {
            foreach (RequirementSocket socket in sockets) if (socket != null && !socket.IsValid && socket.ExpectedItem == ItemId.HCl)
                foreach (LabItem item in FindObjectsByType<LabItem>(FindObjectsSortMode.None))
                    if (item != null && item.Id == ItemId.ConcentratedSulfuricAcid) return socket.TryPlace(item);
            return false;
        }
        private void OnDestroy()
        {
            foreach (RequirementSocket socket in sockets) if (socket != null) { socket.OnValidated -= HandleValidated; socket.OnRejected -= HandleRejected; }
            if (solutionRecord != null) solutionRecord.Changed -= Refresh;
        }
        private void HandleValidated(LabItem item) { Refresh(); }
        private void HandleRejected(LabItem item, string message) { if (statusText != null) statusText.text = message; }
        public void NotifyItemRemoved(LabItem item) { foreach (RequirementSocket socket in sockets) if (socket != null && socket.AcceptedItem == item) socket.Clear(); Refresh(); }
        public void StartExperiment()
        {
            Refresh();
            if (State != LabState.Ready)
            {
                if (statusText != null) statusText.text = "Preparation incomplete : validez chaque prerequis avant de commencer.";
                return;
            }
            int stagedCount = Mathf.Min(sockets.Length, experimentStagingPositions.Length);
            for (int i = 0; i < stagedCount; i++)
            {
                RequirementSocket socket = sockets[i];
                if (socket == null || socket.AcceptedItem == null) continue;
                socket.ReleaseForStaging();
                socket.AcceptedItem.transform.SetPositionAndRotation(experimentStagingPositions[i], Quaternion.identity);
                Rigidbody body = socket.AcceptedItem.GetComponent<Rigidbody>();
                if (body != null) { if (!body.isKinematic) body.linearVelocity = Vector3.zero; body.isKinematic = true; }
            }
            SetState(LabState.Running);
        }
        public void RestartExperiment() { SetState(LabState.Running); }
        public void MarkFinished() { SetState(LabState.Finished); }
        public void ResetPreparation()
        {
            foreach (LabItem item in FindObjectsByType<LabItem>(FindObjectsSortMode.None)) if (item != null) Destroy(item.gameObject);
            foreach (RequirementSocket socket in sockets) if (socket != null) socket.Clear();
            SetState(LabState.Preparation);
            if (solutionRecord != null) solutionRecord.ResetAll();
            int count = Mathf.Min(startingItemPrefabs.Length, startingItemPositions.Length);
            for (int i = 0; i < count; i++) if (startingItemPrefabs[i] != null) Instantiate(startingItemPrefabs[i], startingItemPositions[i], Quaternion.identity);
            SetState(LabState.Preparation); Refresh();
            OnReset?.Invoke();
        }
        private void Refresh()
        {
            ValidatedCount = 0;
            foreach (RequirementSocket socket in sockets) if (socket != null && socket.IsValid) ValidatedCount++;
            if (checklist != null) checklist.Refresh();
            if (startButton != null) startButton.interactable = State == LabState.Ready;
            if (statusText != null)
            {
                string next = string.Empty;
                RequirementSocket missing = NextMissingSocket();
                if (missing != null) next = "\nProchaine etape : " + missing.Label;
                if (next.Length == 0 && solutionRecord != null && !solutionRecord.AllReady) next = "\nProchaine etape : " + solutionRecord.NextStep;
                string solutions = solutionRecord != null ? "\n" + solutionRecord.Summary() : string.Empty;
                statusText.text = $"Prerequis valides {ValidatedCount}/{sockets.Length}{next}{solutions}";
            }
            if (State == LabState.Preparation || State == LabState.Ready)
                SetState(ValidatedCount == sockets.Length && sockets.Length > 0 && SolutionsReady ? LabState.Ready : LabState.Preparation);
        }
        /// <summary>Prochain prerequis manquant, les EPI en premier.</summary>
        public RequirementSocket NextMissingSocket()
        {
            foreach (RequirementSocket socket in sockets)
                if (socket != null && !socket.IsValid && IsSafetyItem(socket.ExpectedItem)) return socket;
            foreach (RequirementSocket socket in sockets)
                if (socket != null && !socket.IsValid) return socket;
            return null;
        }
        private void SetState(LabState state)
        {
            if (State == state) return;
            State = state;
            OnStateChanged?.Invoke(state);
            if (startButton != null) startButton.interactable = state == LabState.Ready;
            if (statusText != null && state == LabState.Running) statusText.text = "Materiel apporte sur la paillasse de titrage. Suivez les etapes du panneau.";
            else if (statusText != null && state == LabState.Finished) statusText.text = "Manipulation terminee. Consultez les resultats.";
        }
    }
}
