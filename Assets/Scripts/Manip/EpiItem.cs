using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>
    /// Equipements de protection individuelle, enfiles par un geste reel : saisir l'EPI puis l'amener
    /// sur soi (lunettes devant les yeux, blouse et gants contre le torse). Une seule fois, a l'entree.
    /// </summary>
    public sealed class EpiItem : MonoBehaviour
    {
        public enum Kind { Blouse, Lunettes, Gants }
        [SerializeField] private Kind kind;
        [SerializeField] private float eyesDistance = .25f;   // lunettes : distance aux yeux
        [SerializeField] private float chestDistance = .45f;  // blouse / gants : distance au torse
        private static readonly bool[] worn = new bool[3];
        private XRGrabInteractable grab;
        private float heldSince;
        public static bool AllWorn => worn[0] && worn[1] && worn[2];
        public static bool IsWorn(Kind k) => worn[(int)k];
        public static string Missing => !worn[0] ? "la blouse" : !worn[1] ? "les lunettes" : !worn[2] ? "les gants" : null;
        public Kind Type => kind;

        public void Configure(Kind k) { kind = k; }

        private void Awake()
        {
            grab = GetComponent<XRGrabInteractable>();
            if (grab != null) grab.selectEntered.AddListener(args =>
            {
                if (args.interactorObject is XRSocketInteractor) return;
                heldSince = Time.time;
                VRHud.Confirm(kind == Kind.Lunettes ? "Amene les lunettes devant tes yeux pour les mettre"
                    : kind == Kind.Blouse ? "Amene la blouse contre ton torse pour l'enfiler"
                    : "Amene les gants contre ton torse pour les mettre");
            });
        }

        // geste : l'EPI tenu en main est amene a sa place sur le corps
        private void Update()
        {
            if (grab == null || !grab.isSelected || grab.firstInteractorSelecting is XRSocketInteractor || worn[(int)kind]) return;
            if (Time.time < heldSince + .3f) return;   // evite d'enfiler en le saisissant deja pres du corps par erreur
            Camera cam = Camera.main;
            if (cam == null) return;
            Vector3 head = cam.transform.position;
            Vector3 chest = head + Vector3.down * .4f;
            Vector3 p = transform.position;
            bool onBody = kind == Kind.Lunettes ? (p - head).sqrMagnitude < eyesDistance * eyesDistance
                                                : (p - chest).sqrMagnitude < chestDistance * chestDistance;
            if (onBody)
            {
                foreach (var interactor in grab.interactorsSelecting) VRHud.Pulse(interactor, .5f, .12f);
                Wear();
            }
        }

        private void OnEnable() { if (worn[(int)kind]) gameObject.SetActive(false); }

        public void Wear()
        {
            if (worn[(int)kind]) return;
            worn[(int)kind] = true;
            string name = kind == Kind.Blouse ? "Blouse enfilee" : kind == Kind.Lunettes ? "Lunettes de protection mises" : "Gants mis";
            VRHud.Confirm(AllWorn ? name + " : EPI complets, tu peux commencer !" : name);
            ManipAudio.Play(AllWorn ? ManipAudio.Kind.Success : ManipAudio.Kind.Click, transform.position, .5f);
            if (grab != null && grab.isSelected && grab.interactionManager != null) grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            gameObject.SetActive(false);
        }

        public static void WearAll() { foreach (EpiItem e in FindObjectsByType<EpiItem>(FindObjectsInactive.Exclude)) e.Wear(); for (int i = 0; i < 3; i++) worn[i] = true; }

        public static EpiItem NextToWear()
        {
            foreach (EpiItem e in FindObjectsByType<EpiItem>(FindObjectsInactive.Exclude)) if (!worn[(int)e.kind]) return e;
            return null;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { for (int i = 0; i < 3; i++) worn[i] = false; Equipment.All.Clear(); }
    }
}
