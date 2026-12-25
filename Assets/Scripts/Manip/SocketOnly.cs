using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>Un emplacement (XR Socket) qui n'accepte que les objets dont le nom commence par un prefixe (tubes, ecran).</summary>
    [RequireComponent(typeof(XRSocketInteractor))]
    public sealed class SocketOnly : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
    {
        [SerializeField] private string prefix = "Tube";
        public void Configure(string namePrefix) { prefix = namePrefix; }

        public bool canProcess => isActiveAndEnabled;

        private void Awake()
        {
            XRSocketInteractor socket = GetComponent<XRSocketInteractor>();
            socket.selectFilters.Add(this);
            socket.hoverFilters.Add(this);
        }

        private bool Ok(IXRInteractable interactable) => interactable is Component c && c.gameObject.name.StartsWith(prefix);
        public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable) => Ok(interactable);
        public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable) => Ok(interactable);
    }
}
