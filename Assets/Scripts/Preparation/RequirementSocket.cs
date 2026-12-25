using System;
using UnityEngine;

namespace ChemLab
{
    /// <summary>Accepte un seul identifiant d'objet et fournit un etat visuel.</summary>
    [RequireComponent(typeof(Collider))]
    public sealed class RequirementSocket : Interactable
    {
        [SerializeField] private ItemId expectedItem;
        [SerializeField] private Renderer indicator;
        [SerializeField] private Transform placement;
        [SerializeField] private string requirementLabel;
        [SerializeField] private PreparationManager preparationManager;
        public event Action<LabItem> OnValidated;
        public event Action<LabItem, string> OnRejected;
        /// <summary>Le socket XR doit lacher l'objet : true = mise en place pour l'experience (objet garde verrouille), false = remise a zero.</summary>
        public event Action<bool> Releasing;
        /// <summary>En VR, le socket XR gere la pose : on ignore la detection par trigger.</summary>
        public bool ExternallyManaged { get; set; }
        public Transform Placement => placement;
        public bool CanAccept(LabItem item, out string message)
        {
            message = string.Empty;
            if (item == null) return false;
            if (AcceptedItem == item) return true;
            if (IsValid) { message = Label + " : deja valide."; return false; }
            if (item.Id != expectedItem) { message = RejectionMessage(item); return false; }
            return preparationManager == null || preparationManager.CanPlace(item.Id, out message);
        }
        public void AcceptExternal(LabItem item)
        {
            if (item == null || AcceptedItem == item) return;
            AcceptedItem = item; SetColor(Color.green); OnValidated?.Invoke(item);
        }
        public void Reject(LabItem item, string message)
        {
            SetColor(Color.red); rejectionUntil = Time.time + 1f; OnRejected?.Invoke(item, message);
        }
        public void ReleaseForStaging() => Releasing?.Invoke(true);
        public ItemId ExpectedItem => expectedItem;
        public LabItem AcceptedItem { get; private set; }
        public bool IsValid => AcceptedItem != null;
        public string Label => string.IsNullOrWhiteSpace(requirementLabel) ? expectedItem.ToString() : requirementLabel;
        public override string Invite => IsValid ? Label + " : prerequis valide" : "E : placer " + Label;
        // un emplacement vide n'est propose que si le joueur tient un objet : sinon on laisse la priorite aux objets a prendre
        public override bool Disponible => !IsValid && LabItem.Held != null;
        public void Configure(ItemId id, string label, Renderer visual, Transform anchor, PreparationManager manager = null) { expectedItem = id; requirementLabel = label; indicator = visual; placement = anchor; preparationManager = manager; SetColor(Color.gray); }
        public bool TryPlace(LabItem item)
        {
            if (item == null) return false;
            if (AcceptedItem == item) return true;
            if (IsValid) return false;
            if (item.Id != expectedItem) { SetColor(Color.red); rejectionUntil = Time.time + 0.8f; OnRejected?.Invoke(item, RejectionMessage(item)); return false; }
            if (preparationManager != null && !preparationManager.CanPlace(item.Id, out string message))
            {
                SetColor(Color.red);
                rejectionUntil = Time.time + 1f;
                OnRejected?.Invoke(item, message);
                return false;
            }
            AcceptedItem = item;
            item.SnapTo(placement);
            SetColor(Color.green); OnValidated?.Invoke(item); return true;
        }
        public override void Interagir(JoueurInteraction player)
        {
            if (player == null || player.Lanceur == null) return;
            LabItem held = null;
            foreach (LabItem candidate in player.GetComponentsInChildren<LabItem>()) if (candidate != null && candidate.IsHeld) { held = candidate; break; }
            if (held == null) return;
            if (held.Id != expectedItem)
            {
                TryPlace(held);
                if (player.Interface != null) player.Interface.Message(RejectionMessage(held), 3f);
                return;
            }
            player.Lanceur.PoserSurSocket(this);
        }
        public void Clear() { Releasing?.Invoke(false); if (AcceptedItem != null) { Rigidbody body = AcceptedItem.GetComponent<Rigidbody>(); if (body != null) body.isKinematic = false; } AcceptedItem = null; SetColor(Color.gray); }
        public string RejectionMessage(LabItem item)
        {
            if (item.Id == ItemId.ConcentratedSulfuricAcid) return "Mauvais reactif : cette experience utilise du HCl dilue.";
            if (item.Id == ItemId.DistilledWater || item.Id == ItemId.Ethanol) return "Mauvais reactif : prenez le flacon demande.";
            return "Cet objet ne correspond pas a l'emplacement : " + Label + ".";
        }
        private float rejectionUntil;
        // En mode edition (builder), on evite renderer.material qui cree des materiaux orphelins dans la scene.
        private void SetColor(Color color)
        {
            if (indicator != null && Application.isPlaying) indicator.material.color = color;
        }
        private void Update() { if (rejectionUntil > 0f && Time.time >= rejectionUntil) { rejectionUntil = 0f; SetColor(IsValid ? Color.green : Color.gray); } }
        private void OnTriggerEnter(Collider other) { if (ExternallyManaged) return; LabItem item = other.GetComponentInParent<LabItem>(); if (item != null && !item.IsHeld) TryPlace(item); }
    }
}
