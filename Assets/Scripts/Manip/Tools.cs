using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemLab.Manip
{
    /// <summary>Pot de reactif solide, coupelle de sel ou bocal de sodium : source inepuisable d'une espece.</summary>
    public sealed class ReagentSource : MonoBehaviour
    {
        [SerializeField] private Sp species;
        [SerializeField] private string label;
        public Sp Species => species;
        public string Label => string.IsNullOrEmpty(label) ? Chem.Name(species) : label;
        public void Configure(Sp s, string text) { species = s; label = text; }
    }

    /// <summary>Base des outils tenus en main : pointe, etat "dans une ouverture", gachette.</summary>
    public abstract class HandTool : MonoBehaviour
    {
        [SerializeField] protected Transform tip;
        protected XRGrabInteractable grab;
        private Mouth inside;

        public Transform Tip => tip;
        public bool Held => grab != null && grab.isSelected && !(grab.firstInteractorSelecting is UnityEngine.XR.Interaction.Toolkit.Interactors.XRSocketInteractor);

        public void ConfigureTip(Transform t) { tip = t; }

        protected virtual void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            if (grab != null) grab.activated.AddListener(_ => Trigger());
        }

        protected virtual void Update()
        {
            if (tip == null) return;
            Mouth m = Mouth.Find(tip.position, .01f, gameObject);
            if (m != inside)
            {
                if (inside != null) Exit(inside);
                inside = m;
                if (m != null) Enter(m);
            }
            if (inside != null) Stay(inside);
        }

        protected virtual void Enter(Mouth m) { }
        protected virtual void Exit(Mouth m) { }
        protected virtual void Stay(Mouth m) { }
        /// <summary>Gachette (activate) de la manette.</summary>
        public virtual void Trigger() { }

        protected void Haptic(float amplitude = .3f, float duration = .05f)
        {
            if (grab == null) return;
            foreach (var interactor in grab.interactorsSelecting) VRHud.Pulse(interactor, amplitude, duration);
        }

        protected static void Say(string text)
        {
            VRHud.Confirm(text);
            if (GestionLabo.Instance != null && GestionLabo.Instance.Interface != null) GestionLabo.Instance.Interface.Message(text, 3f);
        }
    }

}
