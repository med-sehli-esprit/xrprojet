using ChemLab.Manip;
using UnityEngine;

namespace ChemLab
{
    /// <summary>
    /// Guide du laboratoire de chimie (ordre libre) : EPI d'abord, puis l'experience la plus proche
    /// (ou celle choisie au tableau d'accueil). L'indicateur et le halo montrent l'objet a prendre / ou le poser.
    /// </summary>
    public sealed class ChemistryGuide : MonoBehaviour
    {
        [SerializeField] private Material markerMaterial;
        [SerializeField] private Color markerColor = new Color(.2f, .9f, 1f, 1f);
        [SerializeField] private float refreshInterval = .2f;

        private HintMarker marker;
        private ChemistryRoomObjectives objectives;
        private JoueurInteraction player;
        private float nextRefresh;

        public void Configure(Material material) { markerMaterial = material; }

        /// <summary>Objet de l'etape suivante (null si rien a faire) : suivi aussi par l'assistante de labo.</summary>
        public Transform CurrentTarget { get; private set; }
        public string CurrentText { get; private set; }
        public ManipStation CurrentStation { get; private set; }

        private void Start()
        {
            objectives = GetComponent<ChemistryRoomObjectives>();
            marker = HintMarker.Create(transform, markerMaterial, markerColor);
        }

        private void Update()
        {
            if (marker == null || Time.time < nextRefresh) return;
            nextRefresh = Time.time + refreshInterval;
            if (player == null) player = FindAnyObjectByType<JoueurInteraction>();

            bool inside = objectives == null || objectives.PlayerInside;
            if (!inside || (player != null && player.EnCommande)) { Clear(); return; }

            if (NextTarget(out Transform target, out string text)) { marker.Show(target, text); Halo.Show(target); CurrentTarget = target; CurrentText = text; }
            else Clear();
        }

        private void Clear() { marker.Hide(); Halo.Show(null); CurrentTarget = null; CurrentText = null; }

        private Vector3 PlayerPos()
        {
            Camera cam = Camera.main;
            if (cam != null) return cam.transform.position;
            return player != null ? player.transform.position : transform.position;
        }

        private bool NextTarget(out Transform target, out string text)
        {
            target = null; text = null;
            if (!EpiItem.AllWorn)
            {
                EpiItem e = EpiItem.NextToWear();
                if (e != null) { target = e.transform; text = "Mettre " + EpiItem.Missing; return true; }
            }
            // l'experience la plus proche (a moins de 3 m), sinon celle choisie au tableau d'accueil
            Vector3 p = PlayerPos(); p.y = 0f;
            ManipStation best = null; float bestD = 3f;
            foreach (ManipStation m in ManipStation.All)
            {
                if (m == null) continue;
                Vector3 a = m.Area.position; a.y = 0f;
                float d = Vector3.Distance(p, a);
                if (d < bestD) { bestD = d; best = m; }
            }
            // un objet de la reserve en main : rester sur le poste choisi
            if (ManipStation.Selected != null && (best == null || Equipment.HeldItem() != null)) best = ManipStation.Selected;
            if (best != null) ManipStation.Selected = best;
            CurrentStation = best;
            if (best == null || best.Completed) return false;
            if (!best.NextTarget(out target, out string step)) return false;
            text = best.Title + " : " + step;
            return true;
        }
    }
}
