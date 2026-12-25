using System.Collections.Generic;
using System.Text;
using ChemLab.Confort;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

namespace ChemLab.Manip
{
    /// <summary>
    /// Exercice des traces invisibles, comme dans les vraies formations : une poudre fluorescente est melee aux produits dangereux.
    /// Tenir un tel produit (ou toucher une flaque) salit le gant ; le gant sale marque ensuite tout ce qu'il touche, de moins
    /// en moins fort ; toucher un objet sali resalit un gant propre. Rien n'est annonce : la lampe UV le montre dans le noir.
    /// </summary>
    public sealed class Contamination : MonoBehaviour
    {
        private const float Transfer = .8f, MinLoad = .2f, NearTouch = .16f, FaceDistance = .15f, DarkLevel = .3f;
        private static readonly Color[] Palette = { new Color(.35f, 1f, .25f), new Color(1f, .5f, .1f), new Color(1f, .2f, .75f), new Color(.15f, .85f, 1f), new Color(1f, .95f, .2f), new Color(.75f, .45f, 1f) };

        public sealed class Glove
        {
            public Transform Root; public float Load; public string Product; public Color Tint; public bool Seen; public UvTraces Traces;
            public readonly HashSet<Object> Holding = new HashSet<Object>();
            public readonly Dictionary<Object, float> LastTouch = new Dictionary<Object, float>();
        }
        private struct Contact { public Glove Glove; public XRBaseInteractable Target; public Transform Hand; public float At; }

        [SerializeField] private Material traceMaterial;
        [SerializeField] private LabLighting lighting;
        [SerializeField] private UvLamp lamp;
        [SerializeField] private TMP_Text board;

        public static Contamination I { get; private set; }
        private readonly List<UvTraces> all = new List<UvTraces>();
        private readonly List<Glove> gloves = new List<Glove>();
        private readonly List<Contact> contacts = new List<Contact>();
        private readonly List<IXRInteractor> interactors = new List<IXRInteractor>();
        private readonly List<string> products = new List<string>();
        private XRInteractionManager manager;
        private float nextScan, nextLook, nextHint;
        private bool inspected, celebrated; private int cleaned;
        private float faceLoad; private bool faceSeen; private string faceProduct;

        public IReadOnlyList<Glove> Gloves => gloves;
        public bool Dark => lighting == null || lighting.CurrentLevel < DarkLevel;
        public bool FaceDirty => faceLoad > 0f;
        public int DirtyCount { get { int n = FaceDirty ? 1 : 0; foreach (UvTraces t in all) if (t != null && t.Dirty) n++; return n; } }
        public int FoundCount { get { int n = FaceDirty && faceSeen ? 1 : 0; foreach (UvTraces t in all) if (t != null && t.Dirty && t.Seen) n++; return n; } }
        public string BoardText => board != null ? board.text : "";

        public void Configure(Material material, LabLighting light, UvLamp uv, TMP_Text text) { traceMaterial = material; lighting = light; lamp = uv; board = text; }

        private void Awake() { I = this; }
        private void OnDestroy() { if (I == this) I = null; }
        private void OnEnable() { WallSwitch.Pressed += OnSwitch; RefreshBoard(); }
        private void OnDisable() { if (saved) SetDim(1f); WallSwitch.Pressed -= OnSwitch; }

        // ------------------------------------------------------------------ mains
        /// <summary>Une main = la manette (elle porte plusieurs interacteurs : doigt, saisie, rayon).</summary>
        public Glove GloveOf(Transform hand)
        {
            Transform key = hand;
            for (Transform t = hand; t != null; t = t.parent) if (t.name.EndsWith("Controller") || t.name.EndsWith("Hand")) { key = t; break; }
            foreach (Glove g in gloves) if (g.Root == key) return g;
            Glove made = new Glove { Root = key };
            gloves.Add(made);
            return made;
        }

        private void Update()
        {
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .5f;
                if (manager == null) manager = FindAnyObjectByType<XRInteractionManager>();
                if (manager != null) manager.GetRegisteredInteractors(interactors);
                gloves.RemoveAll(g => g.Root == null); all.RemoveAll(t => t == null);
            }
            foreach (Glove g in gloves) g.Holding.RemoveWhere(o => o == null || !(o is IXRSelectInteractable s) || !s.isSelected);
            foreach (IXRInteractor any in interactors)
            {
                if (!(any is XRBaseInteractor hand) || hand == null || hand is XRSocketInteractor || !hand.isActiveAndEnabled) continue;
                Glove glove = GloveOf(hand.transform);
                foreach (IXRSelectInteractable s in hand.interactablesSelected)
                    if (s is XRBaseInteractable x && !(x is BaseTeleportationInteractable) && glove.Holding.Add(x))
                        contacts.Add(new Contact { Glove = glove, Target = x, Hand = hand.transform, At = Time.time + .12f });   // le temps que l'objet arrive dans la main
            }
            for (int i = contacts.Count - 1; i >= 0; i--)
            {
                Contact c = contacts[i];
                if (Time.time < c.At) continue;
                contacts.RemoveAt(i);
                if (c.Target != null && c.Hand != null) Touch(c.Glove, c.Target, c.Hand);
            }
            foreach (Glove g in gloves) BodyAndPuddles(g);
            Dim();
            if (Time.time >= nextLook) { nextLook = Time.time + .1f; Inspect(); }
        }

        private void OnSwitch(WallSwitch s, Transform finger) { Touch(GloveOf(finger), s.transform, s.name, s.GetComponentsInChildren<Collider>(), finger.position); }

        private void Touch(Glove glove, XRBaseInteractable target, Transform hand)
        {
            if (target.GetComponentInParent<Sponge>() != null || target.GetComponentInParent<UvLamp>() != null || target.GetComponentInParent<EpiItem>() != null) return;
            string product = ProductOf(target);
            if (product != null) { Soil(glove, 1f, product); return; }
            Vector3 at = hand.position;
            if (!(target is XRGrabInteractable) && !(target is RollingChair) && Distance(target.colliders, at) > NearTouch) return;   // vise au rayon : rien n'est touche
            Transform root = target.transform;
            while (root.parent != null && root.GetComponentInChildren<MeshRenderer>() == null) root = root.parent;
            Equipment e = target.GetComponentInParent<Equipment>();
            Interactable button = target.GetComponentInParent<Interactable>();
            Touch(glove, root, e != null ? e.DisplayName : button != null ? button.name : target.name, target.colliders, at);
        }

        private static string ProductOf(Component target)
        {
            ProductLabel label = target.GetComponentInParent<ProductLabel>();
            if (label != null) return label.Product;
            ReagentSource source = target.GetComponentInChildren<ReagentSource>();
            return source != null ? source.Label : null;
        }

        private void Soil(Glove g, float load, string product)
        {
            if (load <= g.Load && g.Product != null) return;
            if (!products.Contains(product)) products.Add(product);
            g.Load = load; g.Product = product; g.Tint = Palette[products.IndexOf(product) % Palette.Length]; g.Seen = false;
        }

        /// <summary>Contact d'un gant avec un objet : le plus sale des deux marque l'autre.</summary>
        private void Touch(Glove glove, Transform root, string label, IReadOnlyList<Collider> colliders, Vector3 at)
        {
            if (glove.LastTouch.TryGetValue(root, out float last) && Time.time - last < 1f) return;
            glove.LastTouch[root] = Time.time;
            UvTraces t = root.GetComponent<UvTraces>();
            float present = t != null ? t.Strength : 0f;
            if (glove.Load < MinLoad)
            {
                if (present * .6f >= MinLoad) Soil(glove, present * .6f, t.Product);
                return;
            }
            if (t == null) { t = root.gameObject.AddComponent<UvTraces>(); t.Build(label.Split('(')[0].Trim(), traceMaterial); all.Add(t); }
            if (!t.Dirty) t.Seen = false;
            HandPrint(t, colliders, at, glove);
            glove.Load *= Transfer;
            if (glove.Load < MinLoad) glove.Load = 0f;
            celebrated = false;
        }

        /// <summary>Paume, quatre doigts et pouce, sur la surface de l'objet.</summary>
        private static void HandPrint(UvTraces t, IReadOnlyList<Collider> colliders, Vector3 at, Glove g)
        {
            Camera eyes = Camera.main;
            Vector3 toEyes = eyes != null ? (eyes.transform.position - at).normalized : Vector3.back;
            Vector3 palm = SurfacePoint.On(colliders, at, toEyes, out Vector3 outward);
            Vector3 right = Vector3.Cross(Mathf.Abs(outward.y) > .8f && eyes != null ? eyes.transform.forward : Vector3.up, -outward).normalized, up = Vector3.Cross(-outward, right).normalized;
            void Print(float x, float y, float radius) => t.Add(palm + right * x + up * y, outward, radius, g.Load, g.Tint, g.Product);
            Print(0f, 0f, .026f);
            for (int i = 0; i < 4; i++)
            {
                float length = i == 1 ? .068f : i == 2 ? .065f : i == 0 ? .06f : .052f, x = (i - 1.5f) * .018f;   // index, majeur, annulaire, auriculaire
                Print(x, length - .026f, .0115f); Print(x * 1.15f, length - .011f, .011f);
            }
            Print(-.035f, .006f, .0125f); Print(-.047f, .019f, .0115f);   // pouce
        }

        private static float Distance(IReadOnlyList<Collider> colliders, Vector3 p)
        {
            float best = float.MaxValue;
            foreach (Collider c in colliders) if (c != null) best = Mathf.Min(best, (SurfacePoint.Closest(c, p) - p).magnitude);
            return best;
        }

        private void BodyAndPuddles(Glove g)
        {
            Vector3 p = g.Root.position;
            foreach (SpillPuddle puddle in SpillPuddle.All) if (g.Load < .7f && g.Holding.Count == 0 && puddle.Touches(p, 0f)) Soil(g, .8f, "Liquide renverse");
            Camera eyes = Camera.main;
            if (eyes != null && g.Load >= MinLoad && !FaceDirty && (eyes.transform.position - p).sqrMagnitude < FaceDistance * FaceDistance)
            { faceLoad = g.Load; faceProduct = g.Product; faceSeen = false; g.Load *= Transfer; celebrated = false; }
        }

        // ------------------------------------------------------------------ nettoyage
        /// <summary>L'eponge frotte ici. Vrai si une trace a ete frottee.</summary>
        public bool Wipe(Vector3 at, float moved)
        {
            moved = Mathf.Min(moved, .02f);   // un frottement, pas un saut
            bool any = false;
            foreach (UvTraces t in all)
            {
                if (t == null || !t.Dirty || !t.Wipe(at, .1f, moved * 8f)) continue;
                any = true;
                if (!t.Dirty) Cleaned(t.Label, t.Seen);
            }
            Camera eyes = Camera.main;
            if (FaceDirty && eyes != null && (eyes.transform.position - at).magnitude < .22f)
            {
                any = true; faceLoad -= moved * 8f;
                if (faceLoad <= UvTraces.MinStrength) { faceLoad = 0f; Cleaned("tes lunettes", faceSeen); }
            }
            return any;
        }

        private void Cleaned(string what, bool wasSeen)
        {
            if (!wasSeen) return;
            cleaned++;
            int left = DirtyCount;
            VRHud.Confirm("Trace effacee : " + what + (left > 0 ? $" (reste {left})" : ""));
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .4f);
            RefreshBoard();
        }

        /// <summary>Gants neufs (boite de gants).</summary>
        public void NewGloves(Glove g) { g.Load = 0f; g.Product = null; g.Seen = false; if (g.Traces != null) g.Traces.Clear(); RefreshBoard(); }

        /// <summary>Bouton "Recommencer" : le poste et son materiel redeviennent propres.</summary>
        public void Clear(Transform item) { foreach (UvTraces t in all) if (t != null && (t.transform == item || t.transform.IsChildOf(item))) t.Clear(); }
        public void ClearNear(Transform area) { foreach (UvTraces t in all) if (t != null && SpillPuddle.InReach(t.transform.position, area)) t.Clear(); }

        // ------------------------------------------------------------------ inspection a la lampe UV
        private void Inspect()
        {
            bool on = lamp != null && lamp.On;
            foreach (UvTraces t in all) if (t != null) t.Show(on && t.Dirty && (t.transform.position - lamp.Lens.position).sqrMagnitude < 36f);
            foreach (Glove g in gloves) ShowGlove(g, on);
            if (!on) return;
            if (!Dark)
            {
                if (lamp.Held && Time.time > nextHint) { nextHint = Time.time + 12f; VRHud.Confirm("Eteins l'eclairage : les traces ne se voient que dans le noir"); }
                return;
            }
            if (!inspected) { inspected = true; RefreshBoard(); }
            foreach (UvTraces t in all)
            {
                if (t == null || !t.Dirty || t.Seen) continue;
                for (int i = 0; i < t.Count; i++)
                    if (lamp.Lights(t.World(i), t.transform) && InView(t.World(i))) { t.Seen = true; Found(t.Label, t.Product, t.World(i)); break; }
            }
            foreach (Glove g in gloves)
                if (g.Load >= MinLoad && !g.Seen && !lamp.IsHeldBy(g.Root) && lamp.Lights(g.Root.position, null) && InView(g.Root.position))
                { g.Seen = true; VRHud.Confirm("Ton gant brille (" + g.Product + ") : prends-en un propre dans une boite"); RefreshBoard(); }
            Camera eyes = Camera.main;
            if (FaceDirty && !faceSeen && eyes != null && (eyes.transform.position - lamp.Lens.position).magnitude < .8f && lamp.Lights(eyes.transform.position, null))
            { faceSeen = true; Found("tes lunettes", faceProduct, eyes.transform.position); }
            if (cleaned > 0 && DirtyCount == 0 && !celebrated)
            {
                celebrated = true; RefreshBoard();
                VRHud.Confirm("Bravo ! Plus aucune trace : le labo est propre");
                ManipAudio.Play(ManipAudio.Kind.Success, lamp.transform.position, .8f);
            }
        }

        private void ShowGlove(Glove g, bool on)
        {
            bool dirty = g.Load >= MinLoad;
            if (g.Traces == null)
            {
                if (!dirty || !on || g.Root.GetComponentInChildren<MeshRenderer>() == null) return;
                g.Traces = g.Root.gameObject.AddComponent<UvTraces>(); g.Traces.Build("Gant", traceMaterial);
            }
            g.Traces.Clear();
            if (dirty) g.Traces.Add(g.Root.position, Vector3.zero, .16f, g.Load, g.Tint, g.Product);
            g.Traces.Show(on);
        }

        private float dim = 1f; private float ambient, reflections; private Color sky, equator, ground; private bool saved;

        /// <summary>Lampe UV allumee dans le noir : l'eclairage de securite baisse encore, les traces ressortent. Tout est retabli ensuite.</summary>
        private void Dim()
        {
            float target = lamp != null && lamp.On && Dark ? .22f : 1f;
            if (Mathf.Approximately(dim, target)) return;
            if (!saved) { saved = true; ambient = RenderSettings.ambientIntensity; reflections = RenderSettings.reflectionIntensity; sky = RenderSettings.ambientSkyColor; equator = RenderSettings.ambientEquatorColor; ground = RenderSettings.ambientGroundColor; }
            SetDim(Mathf.MoveTowards(dim, target, Time.deltaTime * 1.5f));
        }

        private void SetDim(float k)
        {
            dim = k;
            RenderSettings.ambientIntensity = ambient * k; RenderSettings.reflectionIntensity = reflections * k;
            RenderSettings.ambientSkyColor = sky * k; RenderSettings.ambientEquatorColor = equator * k; RenderSettings.ambientGroundColor = ground * k;
        }

        private static bool InView(Vector3 p)
        {
            Camera eyes = Camera.main;
            if (eyes == null) return false;
            Vector3 d = p - eyes.transform.position;
            return d.magnitude < 3f && Vector3.Angle(d, eyes.transform.forward) < 42f;
        }

        private void Found(string what, string product, Vector3 at)
        {
            VRHud.Confirm($"Trace trouvee : {what} ({product})");
            ManipAudio.Play(ManipAudio.Kind.Pop, at, .4f);
            RefreshBoard();
        }

        private void RefreshBoard()
        {
            if (board == null) return;
            StringBuilder sb = new StringBuilder("<b><size=130%><color=#C9A6FF>TRACES INVISIBLES</color></size></b>\n<size=80%>Une poudre fluorescente est melee aux produits dangereux.</size>\n\n");
            if (!inspected)
                sb.Append("1. Fais une experience normalement\n2. Eteins l'eclairage (a gauche)\n3. Prends la lampe UV, gachette = allumer\n4. Eclaire ce que tu as touche !");
            else
            {
                int found = FoundCount, hidden = DirtyCount - found;
                if (found + hidden == 0) sb.Append(cleaned > 0 ? "<color=#7CF2C8><b>LABO PROPRE, BRAVO !</b></color>\n" : "Aucune trace pour l'instant : fais d'abord une experience.\n");
                else sb.Append($"<b>Trouvees : {found}</b>   Encore cachees : {hidden}   Effacees : {cleaned}\n");
                int lines = 0;
                foreach (UvTraces t in all)
                    if (t != null && t.Dirty && t.Seen && lines++ < 6) sb.Append($"<color=#{ColorUtility.ToHtmlStringRGB(t.Tint)}>- {t.Label}</color>  <size=80%>({t.Product})</size>\n");
                if (FaceDirty && faceSeen) sb.Append($"<color=#FF8A7A>- Tes lunettes !</color>  <size=80%>({faceProduct})</size>\n");
                if (hidden > 0) sb.Append("<size=85%>Pense aussi a ton visage : retourne la lampe vers toi.</size>\n");
                if (found > 0) sb.Append("<size=85%>Gants propres (boite), puis frotte avec une eponge.</size>");
            }
            board.text = sb.ToString();
        }
    }
}
