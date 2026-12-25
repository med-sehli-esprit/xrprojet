using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>
    /// Poste d'experience : phase A (EPI + aller chercher le materiel a la reserve et le poser sur les
    /// emplacements marques), phase B (3 a 4 gestes reels), puis effet final et explication.
    /// La fiche affiche l'intro, les etapes cochees quand elles sont vraiment faites, et le "pourquoi" a la fin.
    /// </summary>
    public abstract class ManipStation : MonoBehaviour
    {
        protected sealed class Step
        {
            public string Text; public Func<bool> Done; public Func<Transform> Target;
            public Step(string text, Func<bool> done, Func<Transform> target) { Text = text; Done = done; Target = target; }
        }

        [SerializeField] protected TMPro.TextMeshPro board;
        [SerializeField] protected ChemistryRoomObjectives objectives;
        [SerializeField] protected ChemistryRoomObjectives.Experiment experiment;
        [SerializeField] protected Transform area;
        [SerializeField] protected EquipmentSlot[] slots = new EquipmentSlot[0];
        [SerializeField] protected Transform[] fixedParts = new Transform[0];   // materiel fixe a remettre a zero
        [SerializeField, TextArea] protected string intro;
        [SerializeField, TextArea] protected string why;

        public static ManipStation Selected;
        public static readonly List<ManipStation> All = new List<ManipStation>();

        protected readonly List<Step> steps = new List<Step>();
        protected readonly List<string> notes = new List<string>();
        private readonly HashSet<int> doneLatch = new HashSet<int>();
        private float nextBoard;
        private bool completed;
        private int prepIndex = -1, epiIndex = -1, labelIndex = -1, firstGesture;

        public abstract string Title { get; }
        public bool Completed => completed;
        public ChemistryRoomObjectives.Experiment Experiment => experiment;
        public Transform Area => area != null ? area : transform;
        public bool Prepared => prepIndex < 0 || IsDone(prepIndex);

        public void ConfigureBase(TMPro.TextMeshPro text, ChemistryRoomObjectives roomObjectives, ChemistryRoomObjectives.Experiment exp, Transform zone)
        { board = text; objectives = roomObjectives; experiment = exp; area = zone; }

        public void ConfigureCards(string introText, string whyText, EquipmentSlot[] equipmentSlots, Transform[] parts)
        { intro = introText; why = whyText; slots = equipmentSlots; fixedParts = parts; }

        /// <summary>Gestes de l'experience (phase B), apres les EPI et le materiel.</summary>
        protected abstract void BuildSteps();
        /// <summary>Test sans casque : realise le geste i de la phase B.</summary>
        protected abstract void AutoGesture(int i);
        /// <summary>Etat propre au poste a remettre a zero.</summary>
        protected virtual void OnReset() { }

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        protected virtual void Start()
        {
            if (objectives == null) objectives = GetComponentInParent<ChemistryRoomObjectives>();
            Rebuild();
        }

        private void Rebuild()
        {
            steps.Clear(); doneLatch.Clear();
            epiIndex = steps.Count;
            steps.Add(new Step("Enfiler blouse, lunettes et gants : les amener sur soi", () => EpiItem.AllWorn, () => EpiItem.NextToWear() != null ? EpiItem.NextToWear().transform : null));
            prepIndex = -1;
            if (slots != null && slots.Length > 0)
            {
                prepIndex = steps.Count;
                steps.Add(new Step("Apporter le materiel de la reserve", AllSlotsFilled, PrepTarget));
            }
            labelIndex = -1;
            ProductLabel label = RequiredLabel();
            if (label != null)
            {
                labelIndex = steps.Count;
                steps.Add(new Step("Lire l'etiquette de danger (" + label.Product + ") : prendre le flacon et l'approcher des yeux", () => label == null || label.Read, () => label.transform));
            }
            firstGesture = steps.Count;
            BuildSteps();
        }

        /// <summary>Produit dangereux de ce poste dont il faut lire l'etiquette avant de s'en servir.</summary>
        private ProductLabel RequiredLabel()
        {
            foreach (EquipmentSlot s in slots)
                foreach (Equipment e in Equipment.All)
                    if (s != null && e != null && e.Id == s.Id && e.TryGetComponent(out ProductLabel l) && l.Required) return l;
            foreach (Transform t in fixedParts) if (t != null && t.TryGetComponent(out ProductLabel f) && f.Required) return f;
            return null;
        }

        private bool AllSlotsFilled()
        {
            foreach (EquipmentSlot s in slots) if (s != null && !s.EverFilled && !s.Filled) return false;
            return true;
        }

        private int SlotsDone() { int n = 0; foreach (EquipmentSlot s in slots) if (s != null && (s.EverFilled || s.Filled)) n++; return n; }

        private Transform PrepTarget()
        {
            Equipment held = Equipment.HeldItem();
            if (held != null)
                foreach (EquipmentSlot s in slots)
                    if (s != null && !s.Filled && !s.EverFilled && s.Id == held.Id) return s.transform;
            foreach (EquipmentSlot s in slots)
            {
                if (s == null || s.Filled || s.EverFilled) continue;
                Equipment e = Equipment.FindFree(s.Id, Area.position);
                if (e != null) return e.transform;
            }
            return null;
        }

        /// <summary>Une etape faite le reste (on ne decoche pas si le materiel bouge ensuite) ; dans l'ordre.</summary>
        protected bool IsDone(int i)
        {
            if (doneLatch.Contains(i)) return true;
            for (int k = 0; k < i; k++) if (!doneLatch.Contains(k)) return false;
            if (steps[i].Done()) { doneLatch.Add(i); OnStepDone(i); return true; }
            return false;
        }

        protected virtual void OnStepDone(int i)
        {
            VRHud.Confirm("Fait : " + steps[i].Text);
            if (i != epiIndex) ManipAudio.Play(ManipAudio.Kind.Click, Area.position + Vector3.up, .35f);
        }

        public int CurrentStep { get { for (int i = 0; i < steps.Count; i++) if (!IsDone(i)) return i; return -1; } }
        public int StepCount => steps.Count;
        public string StepText(int i) => steps[i].Text;

        /// <summary>Cible et texte de l'etape en cours (guide et assistante).</summary>
        public bool NextTarget(out Transform target, out string text)
        {
            target = null; text = null;
            int i = CurrentStep;
            if (i < 0) return false;
            target = steps[i].Target?.Invoke();
            text = steps[i].Text;
            return target != null;
        }

        protected void Note(string line)
        {
            if (string.IsNullOrEmpty(line) || notes.Contains(line)) return;
            notes.Add(line);
            if (notes.Count > 4) notes.RemoveAt(0);
        }

        protected virtual string Readings => null;

        protected virtual void Update()
        {
            if (Time.time < nextBoard) return;
            nextBoard = Time.time + .25f;
            int current = CurrentStep;
            if (current < 0 && !completed) { completed = true; Celebrate(); }
            if (board == null) return;
            StringBuilder sb = new StringBuilder();
            sb.Append("<b><size=120%>").Append(Title.ToUpperInvariant()).Append("</size></b>\n");
            if (!string.IsNullOrEmpty(intro) && !completed) sb.Append("<color=#9FE8FF><i>").Append(intro).Append("</i></color>\n\n");
            for (int i = 0; i < steps.Count; i++)
            {
                bool d = IsDone(i);
                string colour = d ? "#7CF2C8" : i == current ? "#FFFFFF" : "#7F93A0";
                sb.Append("<color=").Append(colour).Append(">").Append(d ? "[x] " : i == current ? ">>  " : "[  ] ").Append(steps[i].Text);
                if (i == prepIndex && !d) sb.Append($"  ({SlotsDone()}/{slots.Length})");
                sb.Append("</color>\n");
                if (i == prepIndex && i == current)
                    foreach (EquipmentSlot s in slots)
                        if (s != null) sb.Append(s.EverFilled || s.Filled ? "<color=#7CF2C8>      [x] " : "<color=#FFD37A>      [  ] ").Append(s.Label).Append("</color>\n");
            }
            string r = Readings;
            if (!string.IsNullOrEmpty(r)) sb.Append("\n<color=#FFD37A>").Append(r).Append("</color>\n");
            bool dirty = SpillPuddle.Near(Area);
            if (dirty) sb.Append("\n<color=#FFB070><b>Liquide renverse !</b> Prends l'eponge et essuie la paillasse</color>\n");
            if (notes.Count > 0 && !completed)
            {
                sb.Append("\n<b>Ce que tu observes</b>\n");
                foreach (string n in notes) sb.Append("- ").Append(n).Append('\n');
            }
            if (completed)
                sb.Append("\n<color=#FFE066><b><size=130%>BRAVO !</size></b></color>\n<color=#FFFFFF><b>Pourquoi ?</b> ").Append(why).Append("</color>\n");
            if (completed && Contamination.I != null && Contamination.I.DirtyCount > 0)
                sb.Append("<color=#C9A6FF><b>Et tes gants ?</b> Eteins l'eclairage et prends la lampe UV pres de l'entree</color>\n");
            if (completed && slots.Length > 0)
            {
                int tidy = TidyCount();
                if (tidy >= slots.Length && !dirty)
                {
                    sb.Append("\n<color=#7CF2C8><b>Paillasse rangee, bravo !</b></color>\n");
                    if (!tidied) { tidied = true; ManipAudio.Play(ManipAudio.Kind.Success, Area.position + Vector3.up, .6f); VRHud.Confirm("Paillasse rangee !"); }
                }
                else sb.Append($"\n<color=#9FE8FF>Bonus : range le materiel a la reserve ({tidy}/{slots.Length})</color>\n");
            }
            board.text = sb.ToString();
        }

        private bool tidied;

        /// <summary>Nombre d'emplacements dont le materiel est revenu a sa place dans la reserve.</summary>
        private int TidyCount()
        {
            int n = 0;
            foreach (EquipmentSlot s in slots)
            {
                if (s == null) continue;
                bool home = true;
                foreach (Equipment e in Equipment.All) if (e != null && e.Id == s.Id && !e.AtHome) { home = false; break; }
                if (home) n++;
            }
            return n;
        }

        private void Celebrate()
        {
            if (objectives != null) objectives.Complete(experiment);
            VRHud.Confirm("Bravo ! " + Title + " terminee");
            ManipAudio.Play(ManipAudio.Kind.Success, Area.position + Vector3.up, .9f);
            Vector3 at = board != null ? board.transform.position + Vector3.up * .35f : Area.position + Vector3.up * 1.6f;
            Color[] confetti = { new Color(1f, .3f, .3f), new Color(.3f, .9f, 1f), new Color(1f, .85f, .2f), new Color(.5f, 1f, .4f) };
            foreach (Color c in confetti) ManipFX.Burst(at, c, 30, 1.1f, .015f, 1.4f, .6f);
        }

        /// <summary>Bouton "Recommencer" : tout le materiel retourne a la reserve, contenus d'origine, fiche remise a zero.</summary>
        public void ResetStation()
        {
            var ids = new HashSet<string>();
            // les emplacements sont coupes un instant : sinon ils re-attrapent le materiel avant qu'il ait quitte leur zone
            foreach (EquipmentSlot s in slots) if (s != null) { ids.Add(s.Id); s.ResetSlot(); if (s.Socket != null) s.Socket.socketActive = false; }
            StartCoroutine(ReactivateSlots());
            foreach (Equipment e in new List<Equipment>(Equipment.All))
            {
                if (e == null || !ids.Contains(e.Id)) continue;
                e.ReturnHome();
                ResetUnder(e.transform);
            }
            foreach (Transform t in fixedParts)
            {
                if (t == null) continue;
                ResetUnder(t);
                if (t.TryGetComponent(out Equipment e)) e.ReturnHome();
            }
            foreach (SodiumPiece p in FindObjectsByType<SodiumPiece>(FindObjectsSortMode.None)) Destroy(p.gameObject);
            SpillPuddle.ClearNear(Area);
            if (Contamination.I != null) Contamination.I.ClearNear(Area);
            foreach (Sponge sponge in FindObjectsByType<Sponge>(FindObjectsSortMode.None)) if (SpillPuddle.InReach(sponge.HomePosition, Area)) sponge.ReturnHome();
            notes.Clear();
            completed = false; tidied = false;
            OnReset();
            Rebuild();
            VRHud.Confirm(Title + " : tout est range, tu peux recommencer");
            ManipAudio.Play(ManipAudio.Kind.Click, Area.position + Vector3.up, .5f);
        }

        private System.Collections.IEnumerator ReactivateSlots()
        {
            yield return new WaitForSeconds(.6f);
            foreach (EquipmentSlot s in slots) if (s != null) { s.ResetSlot(); if (s.Socket != null) s.Socket.socketActive = true; }
            Rebuild();
        }

        private static void ResetUnder(Transform t)
        {
            if (Contamination.I != null) Contamination.I.Clear(t);
            foreach (Vessel v in t.GetComponentsInChildren<Vessel>(true)) v.ResetAll();
            foreach (IResettable r in t.GetComponentsInChildren<IResettable>(true)) if (!(r is Component c && c.GetComponent<Vessel>() != null)) r.ResetState();
        }

        /// <summary>Test sans casque : realise l'etape en cours (EPI, materiel, ou geste).</summary>
        public void AutoStep()
        {
            int c = CurrentStep;
            if (c < 0) return;
            if (c == epiIndex) { EpiItem.WearAll(); return; }
            if (c == prepIndex) { foreach (EquipmentSlot s in slots) if (s != null && !s.AutoFill()) Debug.LogWarning("[Manip] pas de " + s.Label + " libre dans la reserve"); return; }
            if (c == labelIndex) { RequiredLabel().MarkRead(); return; }
            AutoGesture(c - firstGesture);
        }

        protected static Vector3 Above(Transform t, float h = .25f) => t.position + Vector3.up * h;

        /// <summary>Deplace un objet physique (le corps rigide interpole ecraserait un simple changement de transform).</summary>
        protected static void Place(Component c, Vector3 position, Quaternion rotation)
        {
            Rigidbody rb = c.GetComponent<Rigidbody>();
            c.transform.SetPositionAndRotation(position, rotation);
            if (rb == null) return;
            rb.position = position; rb.rotation = rotation;
            if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            rb.WakeUp();
        }
    }
}
