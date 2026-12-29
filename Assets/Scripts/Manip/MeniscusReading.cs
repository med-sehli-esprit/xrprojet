using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Lecture d'une eprouvette graduee comme au vrai labo : la valeur lue depend de la position des yeux.
    /// Trop haut, on lit trop ; trop bas, pas assez (erreur de parallaxe). La lecture est validee quand les yeux
    /// restent au niveau du menisque, eprouvette bien droite.
    /// </summary>
    [RequireComponent(typeof(Vessel))]
    public sealed class MeniscusReading : MonoBehaviour, IResettable
    {
        private const float MaxDistance = .75f, MaxAngle = 8f, HoldSeconds = 1f;

        [SerializeField] private Transform display;            // suit le niveau du liquide, face au joueur
        [SerializeField] private TMPro.TMP_Text text;
        [SerializeField] private float tubeRadius = .02f;

        private Vessel vessel;
        private float aligned;

        /// <summary>Le joueur est en train de lire : le guide s'efface pour ne pas gener.</summary>
        public bool Reading => display.gameObject.activeSelf;
        public bool ReadOk { get; private set; }
        public float ReadMl { get; private set; }
        /// <summary>Volume que le joueur lit d'ou il est (parallaxe comprise).</summary>
        public float ApparentMl { get; private set; }
        /// <summary>Angle du regard par rapport a l'horizontale du menisque (positif = yeux trop hauts).</summary>
        public float EyeAngle { get; private set; }
        public Vector3 Surface => new Vector3(transform.position.x, vessel.SurfaceY, transform.position.z);

        public void Configure(Transform reading, TMPro.TMP_Text label, float radius) { display = reading; text = label; tubeRadius = radius; }

        private void Awake() { vessel = GetComponent<Vessel>(); display.gameObject.SetActive(false); display.SetParent(null, true); }   // detachee : voir ProductLabel

        private void LateUpdate()
        {
            Camera eyes = Camera.main;
            if (eyes == null || vessel.Volume < 1f) { Hide(); return; }
            Vector3 surface = Surface, to = surface - eyes.transform.position;
            if (to.magnitude > MaxDistance || Vector3.Angle(eyes.transform.forward, to) > 30f) { Hide(); return; }

            Vector3 flat = to; flat.y = 0f;
            float slope = -to.y / Mathf.Max(.05f, flat.magnitude);
            EyeAngle = Mathf.Atan(slope) * Mathf.Rad2Deg;
            // le regard passe par le menisque (au centre) et coupe la graduation sur la paroi avant
            float mlPerMetre = vessel.Volume / Mathf.Max(.001f, surface.y - vessel.BottomCenter.y);
            ApparentMl = Mathf.Clamp(vessel.Volume + tubeRadius * slope * mlPerMetre, 0f, vessel.CapacityMl);

            bool upright = Vector3.Angle(transform.up, Vector3.up) < 8f;
            bool ok = upright && Mathf.Abs(EyeAngle) <= MaxAngle;
            aligned = ok ? aligned + Time.deltaTime : 0f;
            if (aligned >= HoldSeconds && !ReadOk) MarkRead();

            display.gameObject.SetActive(true);
            Vector3 side = Vector3.Cross(Vector3.up, flat.normalized);
            display.SetPositionAndRotation(surface + side * (tubeRadius + .065f) - flat.normalized * tubeRadius, Quaternion.LookRotation(to));
            string hint = !upright ? "Tiens l'eprouvette droite" : ok ? "Bonne lecture" : EyeAngle > 0f ? "Trop haut : baisse-toi" : "Trop bas : releve-toi";
            text.text = $"<b>{ApparentMl:0} mL</b>\n<size=55%>{hint}</size>";
            text.color = ok ? new Color(.45f, 1f, .7f) : new Color(1f, .72f, .35f);
        }

        private void Hide() { aligned = 0f; if (display.gameObject.activeSelf) display.gameObject.SetActive(false); }

        public void MarkRead()
        {
            ReadOk = true; ReadMl = vessel.Volume;
            VRHud.Confirm($"Volume lu au menisque : {ReadMl:0} mL");
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .4f);
        }

        public void ResetState() { ReadOk = false; ReadMl = 0f; aligned = 0f; }
    }
}
