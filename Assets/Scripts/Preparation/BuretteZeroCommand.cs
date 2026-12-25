using UnityEngine;
using UnityEngine.InputSystem;

namespace ChemLab
{
    /// <summary>
    /// Lecture du menisque pour ajuster le zero : une camera rapprochee suit la hauteur de l'oeil.
    /// La lecture affichee depend de cette hauteur (erreur de parallaxe), comme sur une vraie burette.
    /// Fleches haut/bas (Z/S) : hauteur de l'oeil. Fleche gauche (Q) maintenue : robinet ouvert. Maj : goutte fine.
    /// </summary>
    public sealed class BuretteZeroCommand : MonoBehaviour, ICommande
    {
        [SerializeField] private Camera readingCamera;
        [SerializeField] private float eyeSpeed = 0.25f;
        [SerializeField] private float drainMlPerSecond = 0.6f;
        [SerializeField] private float fineDrainMlPerSecond = 0.06f;
        [SerializeField] private float cameraDistance = 0.32f;

        private BuretteSetupStation station;
        private JoueurInteraction player;
        private Camera mainCamera;
        private float eyeOffset;   // hauteur de l'oeil par rapport au menisque (m)

        /// <summary>Affiche dans le HUD a chaque image par JoueurInteraction : lecture + commandes.</summary>
        public string InviteCommande
        {
            get
            {
                string eye = Mathf.Abs(eyeOffset) < 0.015f ? "oeil a hauteur du menisque" : eyeOffset > 0f ? "oeil au-dessus du menisque" : "oeil sous le menisque";
                if (VRInput.Active) return $"Lecture : {Apparent:0.00} mL ({eye})\nBaissez la tete au niveau du menisque  |  A : robinet, X : goutte fine  |  B : valider";
                return $"Lecture : {Apparent:0.00} mL ({eye})\nHaut/Bas (Z/S) : hauteur de l'oeil  |  Maintenir Gauche (Q) : robinet, Maj : goutte fine  |  E : valider";
            }
        }

        private float Apparent => station == null ? 0f :
            (float)PreparationChemistry.ApparentReadingMl(station.TrueReadingMl, station.MeniscusWorldY + eyeOffset, station.MeniscusWorldY);

        public void Configure(Camera closeUpCamera) { readingCamera = closeUpCamera; }

        private void Awake() { if (readingCamera != null) readingCamera.enabled = false; }

        public void Begin(BuretteSetupStation target, JoueurInteraction user)
        {
            station = target; player = user;
            eyeOffset = 0.18f;   // on commence l'oeil trop haut : c'est l'erreur la plus frequente
            mainCamera = Camera.main;
            // En VR on ne change pas de camera : l'utilisateur se penche vraiment (parallaxe reelle)
            if (VRInput.Active) { player.CommencerCommande(this); return; }
            if (readingCamera != null) { readingCamera.enabled = true; if (mainCamera != null && mainCamera != readingCamera) mainCamera.enabled = false; }
            player.CommencerCommande(this);
            PlaceCamera();
        }

        public void MajCommande()
        {
            if (VRInput.Active && station != null)
            {
                Camera head = Camera.main;
                if (head != null) eyeOffset = Mathf.Clamp(head.transform.position.y - station.MeniscusWorldY, -0.3f, 0.3f);
                if (VRInput.RightPrimary) station.Drain(drainMlPerSecond * Time.deltaTime);
                else if (VRInput.LeftPrimary) station.Drain(fineDrainMlPerSecond * Time.deltaTime);
                return;
            }
            Keyboard k = Keyboard.current;
            if (k == null || station == null) return;
            float dir = 0f;
            if (k.upArrowKey.isPressed || k.wKey.isPressed) dir += 1f;
            if (k.downArrowKey.isPressed || k.sKey.isPressed) dir -= 1f;
            eyeOffset = Mathf.Clamp(eyeOffset + dir * eyeSpeed * Time.deltaTime, -0.3f, 0.3f);
            if (k.leftArrowKey.isPressed || k.aKey.isPressed)
                station.Drain((k.shiftKey.isPressed ? fineDrainMlPerSecond : drainMlPerSecond) * Time.deltaTime);
            PlaceCamera();
        }

        public void Quitter()
        {
            float reading = Apparent;
            if (!VRInput.Active)
            {
                if (readingCamera != null) readingCamera.enabled = false;
                if (mainCamera != null) mainCamera.enabled = true;
            }
            JoueurInteraction user = player;
            BuretteSetupStation target = station;
            station = null; player = null;
            if (user != null) user.TerminerCommande();
            if (target != null) target.ValidateZero(reading, user);
        }

        private void PlaceCamera()
        {
            if (readingCamera == null || station == null || station.ZeroMark == null) return;
            Vector3 meniscus = new Vector3(station.ZeroMark.position.x, station.MeniscusWorldY, station.ZeroMark.position.z);
            Vector3 eye = meniscus - station.ZeroMark.forward * cameraDistance + Vector3.up * eyeOffset;
            readingCamera.transform.position = eye;
            readingCamera.transform.LookAt(meniscus);
        }
    }
}
