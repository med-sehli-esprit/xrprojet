using UnityEngine;

namespace ChemLab
{
    /// <summary>Suit les experiences de chimie et leur liste propre dans le HUD.</summary>
    public sealed class ChemistryRoomObjectives : MonoBehaviour
    {
        public enum Experiment { Titration, Indicator, Dilution, PhScale, SolutionNaOH, Burette, PhMeterCalibration, Calorimetry, FlameTest, Precipitates, SilverTree, IodineClock, ElephantToothpaste, SodiumWater, Cabbage, TrafficLight, Electrolysis }
        private static readonly string[] Names =
        {
            "Titrage (retire)",
            "Indicateur (retire)",
            "Dilution (retiree)",
            "Echelle de pH (retiree)",
            "0 - Preparer une solution de KI",
            "Burette (retiree)",
            "pH-metre (retire)",
            "Calorimetrie (retiree)",
            "1 - Tests de flamme : le sel mystere X",
            "5 - Precipites colores",
            "Arbre d'argent (retire)",
            "4 - Horloge a iode",
            "2 - Dentifrice d'elephant",
            "3 - Sodium dans l'eau",
            "6 - Arc-en-ciel au chou rouge",
            "7 - Feu tricolore",
            "8 - Electrolyse de l'eau (POP !)"
        };
        [SerializeField] private bool[] completed = new bool[17];
        private bool[] shown;
        private InterfaceLabo interfaceLabo;
        private bool playerInside;

        private void Awake()
        {
            // Les scenes construites avant l'ajout des postes de preparation n'ont que 4 cases.
            if (completed == null || completed.Length != Names.Length) System.Array.Resize(ref completed, Names.Length);
        }

        // n'afficher que les experiences presentes dans la scene, dans l'ordre de leur numero
        private System.Collections.Generic.List<int> order = new System.Collections.Generic.List<int>();
        private void Start()
        {
            shown = new bool[Names.Length];
            var list = new System.Collections.Generic.List<ChemLab.Manip.ManipStation>(GetComponentsInChildren<ChemLab.Manip.ManipStation>(true));
            list.Sort((x, y) => string.CompareOrdinal(x.Title.PadLeft(3), y.Title.PadLeft(3)));
            order.Clear();
            foreach (var m in list) { int i = (int)m.Experiment; if (!shown[i]) { shown[i] = true; order.Add(i); } }
        }

        public bool PlayerInside => playerInside;
        public bool IsComplete(Experiment experiment) { int i = (int)experiment; return completed != null && i >= 0 && i < completed.Length && completed[i]; }

        public void Complete(Experiment experiment)
        {
            int index = (int)experiment;
            if (index < 0 || index >= completed.Length || completed[index]) return;
            completed[index] = true;
            RefreshIfInside();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.GetComponentInParent<JoueurInteraction>() == null) return;
            playerInside = true;
            if (interfaceLabo == null && GestionLabo.Instance != null) interfaceLabo = GestionLabo.Instance.Interface;
            RefreshIfInside();
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<JoueurInteraction>() == null) return;
            playerInside = false;
            if (GestionLabo.Instance != null) GestionLabo.Instance.ReafficherObjectifsPhysiques();
        }

        private void OnDisable()
        {
            if (playerInside && GestionLabo.Instance != null) GestionLabo.Instance.ReafficherObjectifsPhysiques();
            playerInside = false;
        }

        private void RefreshIfInside()
        {
            if (!playerInside || interfaceLabo == null) return;
            var names = new System.Collections.Generic.List<string>(); var done = new System.Collections.Generic.List<bool>();
            foreach (int i in order) { names.Add(Names[i]); done.Add(completed[i]); }
            interfaceLabo.AfficherObjectifsChimie(names.ToArray(), done.ToArray());
        }
    }
}
