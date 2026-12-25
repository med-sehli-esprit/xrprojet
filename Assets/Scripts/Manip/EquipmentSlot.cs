using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>
    /// Emplacement marque sur la paillasse (contour lumineux + etiquette) : n'accepte que le bon materiel.
    /// Un mauvais objet est refuse avec une explication.
    /// </summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    public sealed class EquipmentSlot : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [SerializeField] private string id;
        [SerializeField] private string label;
        [SerializeField] private string why;
        [SerializeField] private Renderer outline;
        private XRSocketInteractor socket;
        private Material outlineMat;
        private float lastRefusal;
        private Object lastRefused;

        public string Id => id;
        public string Label => label;
        public bool Filled => socket != null && socket.hasSelection;
        public bool EverFilled { get; private set; }
        public bool canProcess => isActiveAndEnabled;
        public XRSocketInteractor Socket => socket;

        public void Configure(string equipmentId, string text, string reason, Renderer frame) { id = equipmentId; label = text; why = reason; outline = frame; }

        private void Awake()
        {
            socket = GetComponent<XRSocketInteractor>();
            socket.selectFilters.Add(this);
            socket.hoverFilters.Add(this);
            // retour haptique : la main qui tient le bon materiel vibre quand il arrive sur l'emplacement
            socket.hoverEntered.AddListener(args =>
            {
                if (Filled || !(args.interactableObject is XRGrabInteractable g)) return;
                foreach (var interactor in g.interactorsSelecting)
                    if (!(interactor is XRSocketInteractor)) VRHud.Pulse(interactor, .35f, .08f);
            });
            socket.selectEntered.AddListener(_ =>
            {
                if (!EverFilled) { ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .5f); VRHud.Confirm("En place : " + label); }
                EverFilled = true;
            });
            if (outline != null) outlineMat = outline.material;
        }

        public void ResetSlot() { EverFilled = false; }

        private bool Accept(IXRInteractable interactable)
        {
            if (!(interactable is Component c)) return false;
            Equipment e = c.GetComponent<Equipment>();
            if (e != null && e.Id == id) return true;
            // refus explique (une fois toutes les 3 s par objet), seulement si l'objet est tenu tout pres
            if (e != null && e.Held && (Time.time > lastRefusal + 3f || lastRefused != e))
            {
                lastRefusal = Time.time; lastRefused = e;
                string text = $"Ici il faut : {label}. ({e.DisplayName} ne convient pas{(string.IsNullOrEmpty(why) ? "" : " : " + why)})";
                VRHud.Confirm(text);
                ManipAudio.Play(ManipAudio.Kind.Error, transform.position, .35f);
                if (e.Grab != null) foreach (var interactor in e.Grab.interactorsSelecting) VRHud.Pulse(interactor, .8f, .2f);
            }
            return false;
        }

        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Accept(interactable);
        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Accept(interactable);

        /// <summary>Test sans casque : pose l'objet directement dans l'emplacement.</summary>
        public bool AutoFill()
        {
            if (Filled) { EverFilled = true; return true; }
            Equipment e = Equipment.FindFree(id, transform.position);
            if (e == null || e.Grab == null) return false;
            e.transform.position = transform.position + Vector3.up * .02f;
            socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)e.Grab);
            EverFilled = true;
            return true;
        }

        private void Update()
        {
            if (outlineMat == null) return;
            bool ok = Filled || EverFilled;
            Color c = ok ? new Color(.2f, 1f, .55f, .55f) : new Color(1f, .85f, .25f, .35f + .3f * Mathf.Abs(Mathf.Sin(Time.time * 2.5f)));
            if (outlineMat.HasProperty("_BaseColor")) outlineMat.SetColor("_BaseColor", c); else outlineMat.color = c;
            outline.enabled = !Filled;
        }
    }
}
