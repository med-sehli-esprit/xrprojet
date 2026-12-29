using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Etiquette de securite d'un produit : il faut prendre le flacon, tourner l'etiquette vers soi et
    /// l'approcher des yeux pour la lire. Une fiche s'affiche alors a cote (danger, protection, precaution).
    /// </summary>
    [RequireComponent(typeof(Equipment))]
    public sealed class ProductLabel : MonoBehaviour, IResettable
    {
        private const float ReadDistance = .38f, ReadSeconds = .8f;

        [SerializeField] private string product;
        [SerializeField] private bool required;
        [SerializeField] private Transform anchor;   // face imprimee : regarde vers -Z local
        [SerializeField] private GameObject card;

        private Equipment equipment;
        private float looking;

        public string Product => product;
        public bool Required => required;
        public bool Read { get; private set; }
        public Transform Anchor => anchor;
        /// <summary>Direction du regard quand on lit l'etiquette de face.</summary>
        public Vector3 Front => anchor.forward;

        public void Configure(string name, bool mustRead, Transform label, GameObject infoCard) { product = name; required = mustRead; anchor = label; card = infoCard; }

        private void Awake()
        {
            equipment = GetComponent<Equipment>();
            card.SetActive(false);
            card.transform.SetParent(null, true);   // detachee de l'objet : une fois fermee, son texte n'a plus de maillage et l'emplacement XR, qui redessine l'objet et ses enfants, plantait
        }

        private void LateUpdate()
        {
            Camera eyes = Camera.main;
            Vector3 to = eyes != null ? anchor.position - eyes.transform.position : Vector3.zero;
            bool reading = eyes != null && equipment.Held && to.magnitude < ReadDistance
                && Vector3.Angle(to, anchor.forward) < 40f && Vector3.Angle(to, eyes.transform.forward) < 30f;
            looking = reading ? looking + Time.deltaTime : 0f;
            if (looking >= ReadSeconds && !Read) MarkRead();
            bool show = reading && Read;
            if (card.activeSelf != show) card.SetActive(show);
            if (!show) return;
            Vector3 right = eyes.transform.right;
            card.transform.SetPositionAndRotation(anchor.position + right * .15f, Quaternion.LookRotation(anchor.position + right * .15f - eyes.transform.position));
        }

        public void MarkRead()
        {
            Read = true;
            VRHud.Confirm("Etiquette lue : " + product);
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .4f);
        }

        public void ResetState() { Read = false; looking = 0f; }
    }
}
