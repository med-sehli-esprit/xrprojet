using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>
    /// Main "fantome" de la demo : un vrai interacteur XR (saisie, prise dans les emplacements, inclinaison pour verser).
    /// </summary>
    public sealed class DemoHand : XRBaseInteractor
    {
        public IXRSelectInteractable Target;
        public bool Hold;

        protected override void Awake() { base.Awake(); attachTransform = transform; }
        public override bool isSelectActive => Hold;
        public override void GetValidTargets(List<IXRInteractable> targets) { targets.Clear(); if (Target != null) targets.Add(Target); }
        public override bool CanSelect(IXRSelectInteractable interactable) => Hold && interactable == Target && base.CanSelect(interactable);
        public override bool CanHover(IXRHoverInteractable interactable) => false;
    }

    /// <summary>
    /// Joueur automatique de demonstration : pilote la vraie camera et la main droite du rig XR et fait
    /// l'experience avec de vrais gestes (prendre, poser sur l'emplacement, incliner pour verser, plonger un outil,
    /// agiter), en suivant les cibles du guide. Sert a montrer et a tester le jeu sans casque.
    /// </summary>
    public sealed class DemoPlayer : MonoBehaviour
    {
        public static DemoPlayer Instance { get; private set; }
        public static string Status = "";
        public static bool Running => Instance != null && Instance.busy;

        /// <summary>Arrete la demo en cours : l'objet tenu retourne d'ou il vient, le joueur reprend la main.</summary>
        public static void Stop()
        {
            if (!Running) return;
            Instance.StopAllCoroutines();
            XRGrabInteractable g = Instance.held;
            if (Instance.demoHand != null)
            {
                IXRSelectInteractable s = g;
                Instance.Release();
                if (s != null && Instance.demoHand.IsSelecting(s)) Instance.demoHand.interactionManager.SelectExit((IXRSelectInteractor)Instance.demoHand, s);
            }
            if (g != null && g.gameObject.activeInHierarchy)
            {
                Rigidbody rb = g.GetComponent<Rigidbody>();
                g.transform.SetPositionAndRotation(Instance.heldHome, Instance.heldHomeRot); rb.position = Instance.heldHome; rb.rotation = Instance.heldHomeRot;
                if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; }
            }
            Instance.busy = false;
            Log("arretee");
        }

        private Transform cam, hand, room;
        private DemoHand demoHand;
        private readonly List<Behaviour> disabled = new List<Behaviour>();
        private XRGrabInteractable held;
        private Vector3 heldHome; private Quaternion heldHomeRot;
        private Vector3 heldLocalMouth, heldLocalTip;
        private bool busy;
        private readonly HashSet<Transform> useless = new HashSet<Transform>();   // cibles sur lesquelles l'objet tenu ne sert a rien

        public static void Run(string prefix)
        {
            if (Instance == null) Instance = new GameObject("Joueur de demo").AddComponent<DemoPlayer>();
            Instance.StartCoroutine(Instance.RunAll(prefix));
        }

        private IEnumerator RunAll(string prefix)
        {
            while (busy) yield return null;   // une demo a la fois : la suivante attend la fin de la precedente
            busy = true;
            if (!Setup()) { Log("pas de rig XR"); busy = false; yield break; }
            var list = new List<ManipStation>(ManipStation.All);
            list.Sort((a, b) => string.CompareOrdinal(a.Title, b.Title));
            foreach (ManipStation st in list)
            {
                if (st is SolutionStation) continue;   // gestes propres a ce poste : voir ChemLabSolutionTest
                if (prefix != "all" && !st.Title.StartsWith(prefix)) continue;
                yield return PlayStation(st);
            }
            if (!PcMode.On) yield return Walk(new Vector3(0f, 0f, 2.5f));   // au clavier, le joueur reste devant le poste
            busy = false;
        }

        private static void Log(string s) { Status = s; Debug.Log("[Demo] " + s); }

        // ------------------------------------------------------------------ prise de controle du rig
        private bool Setup()
        {
            if (cam != null) return true;
            var origin = FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin == null || origin.Camera == null) return false;
            cam = origin.Camera.transform;
            ChemistryRoomObjectives obj = FindAnyObjectByType<ChemistryRoomObjectives>();
            room = obj != null ? obj.transform : null;
            Transform right = null;
            foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true))
            {
                d.enabled = false; disabled.Add(d);
                if (d.transform != cam && d.name.ToLowerInvariant().Contains("right")) right = d.transform;
            }
            foreach (var p in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true)) { if (p.enabled) { p.enabled = false; disabled.Add(p); } }
            // sans casque, le gestionnaire de modalite XRI desactive les manettes non suivies : on garde la main droite active
            foreach (var m in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true)) { if (m.enabled) { m.enabled = false; disabled.Add(m); } }
            if (right == null) right = new GameObject("Main droite (demo)").transform;
            for (Transform t = right; t != null; t = t.parent) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
            hand = right;
            GameObject h = new GameObject("Main de demo");
            h.transform.SetParent(hand, false);
            demoHand = h.AddComponent<DemoHand>();
            if (!PcMode.On) cam.position = Room(new Vector3(2.4f, 1.6f, -4.3f));
            if (!PcMode.On) cam.rotation = Quaternion.LookRotation(Vector3.forward);
            hand.position = HandRest();
            return true;
        }

        private Vector3 Room(Vector3 local) => room != null ? room.TransformPoint(local) : local;
        private Vector3 Local(Vector3 world) => room != null ? room.InverseTransformPoint(world) : world;
        private Vector3 HandRest() => cam.position + cam.right * .18f - Vector3.up * .32f + Flat(cam.forward) * .35f;
        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }

        // ------------------------------------------------------------------ une experience
        private IEnumerator PlayStation(ManipStation st)
        {
            Log("Experience : " + st.Title);
            ManipStation.Selected = st;
            float start = Time.time;
            int lastStep = -1; float stepStart = Time.time; int attempts = 0; Transform lastTarget = null;
            while (!st.Completed && Time.time - start < 420f)
            {
                int step = st.CurrentStep;
                if (step != lastStep) { lastStep = step; stepStart = Time.time; attempts = 0; useless.Clear(); }
                if (Time.time - stepStart > 60f) { Log($"{st.Title} : BLOQUE a l'etape {step + 1}"); break; }
                if (!st.NextTarget(out Transform target, out string text) || target == null) { yield return Idle(.5f); continue; }
                if (target != lastTarget) { lastTarget = target; stepStart = Time.time; attempts = 0; }
                Log($"etape {step + 1} -> {target.name} : {text} (tenu : {(held != null ? held.name : "rien")})");
                yield return Act(st, target, text);
                if (st.CurrentStep == step && held != null && held.transform != target && st.NextTarget(out Transform again, out _) && again == target) useless.Add(target);
                if (++attempts > 12) { Log($"{st.Title} : trop d'essais a l'etape {step + 1}"); break; }
            }
            if (held != null) yield return PutDown();
            Log(st.Completed ? st.Title + " : TERMINEE" : st.Title + " : non terminee");
            yield return Idle(2.5f);
        }

        private IEnumerator Act(ManipStation st, Transform target, string text)
        {
            bool shake = text.ToLowerInvariant().Contains("agiter");
            // 1. EPI ou materiel a prendre
            if (target.GetComponent<EpiItem>() != null || (target.GetComponent<Equipment>() is Equipment eq && !eq.InSlot && held?.transform != target))
            {
                if (held != null && held.transform != target) yield return PutDown();
                yield return Walk(target.position);
                yield return Grab(target.GetComponent<XRGrabInteractable>());
                yield break;
            }
            // 2. emplacement de la paillasse : y poser l'objet tenu
            if (target.GetComponent<EquipmentSlot>() is EquipmentSlot slot)
            {
                if (held == null) { yield return Idle(.3f); yield break; }
                yield return Walk(slot.transform.position);
                yield return Place(slot.transform.position);
                yield break;
            }
            string low = text.ToLowerInvariant();
            bool watch = low.Contains("attend") || low.Contains("observ") || low.Contains("regard");
            // lire le volume : descendre les yeux au niveau du liquide
            if (low.Contains("menisque") && target.GetComponent<MeniscusReading>() is MeniscusReading meniscus)
            {
                if (held != null) yield return PutDown();
                yield return Walk(target.position);
                Vector3 from = cam.position, surface = meniscus.Surface;
                Vector3 to = surface - Flat(surface - from) * .42f;
                for (float k = 0f; k < 1f; k += Time.deltaTime / 1.4f) { cam.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, k)); cam.rotation = Quaternion.LookRotation(surface - cam.position); FollowHand(); yield return null; }
                yield return Idle(2.5f);
                yield break;
            }
            // lire l'etiquette : amener le flacon devant les yeux, etiquette vers soi
            if (low.Contains("etiquette") && held != null && held.transform == target && target.GetComponent<ProductLabel>() is ProductLabel label)
            {
                Vector3 look = Flat(cam.forward);
                yield return Reach(hand.position, .4f, Quaternion.FromToRotation(Flat(label.Front), look) * hand.rotation);
                yield return Look(cam.position + look);
                yield return Reach(hand.position + cam.position + look * .28f - label.Anchor.position, .8f, hand.rotation);
                yield return Idle(2.5f);
                yield break;
            }
            // 2b. un objet a prendre en main (outil, flacon) : le sortir de son emplacement
            if (!watch && held == null && target.GetComponent<XRGrabInteractable>() is XRGrabInteractable take && !shake)
            {
                yield return Walk(target.position);
                yield return Grab(take);
                yield break;
            }
            if (watch)
            {
                if (held != null) yield return PutDown();
                yield return Look(target.position);
                yield return Idle(1.5f);
                yield break;
            }
            // 3. commande (bec, generateur...)
            if (target.GetComponent<Interactable>() is Interactable it && target.GetComponent<XRGrabInteractable>() == null)
            {
                yield return Walk(target.position);
                yield return Reach(target.position + Vector3.up * .05f, .6f);
                it.Interagir(FindAnyObjectByType<JoueurInteraction>());
                yield return Idle(.8f);
                yield return Reach(HandRest(), .4f);
                yield break;
            }
            // l'objet tenu ne fait rien sur cette cible : c'est la cible qu'il faut prendre
            if (held != null && useless.Contains(target) && target.GetComponent<XRGrabInteractable>() is XRGrabInteractable other)
            {
                useless.Remove(target);
                yield return PutDown();
                yield return Walk(target.position);
                yield return Grab(other);
                yield break;
            }
            HandTool tool = held != null ? held.GetComponent<HandTool>() : null;
            Vessel source = held != null ? held.GetComponent<Vessel>() : null;
            Vessel dest = target.GetComponent<Vessel>();
            Mouth mouth = target.GetComponentInChildren<Mouth>();
            // 4. agiter / poser le recipient tenu
            if (held != null && held.transform == target)
            {
                if (shake) { yield return Shake(); yield break; }
                yield return PutDown(); yield return Idle(.5f); yield break;
            }
            if (shake && target.GetComponent<XRGrabInteractable>() != null)
            {
                yield return Walk(target.position);
                yield return Grab(target.GetComponent<XRGrabInteractable>());
                yield return Shake();
                yield break;
            }
            // 5. verser le recipient tenu dans la cible
            if (source != null && dest != null && held.GetComponent<PourSpout>() != null)
            {
                yield return Walk(target.position);
                yield return Pour(st, dest);
                yield break;
            }
            // 6. outil : la pointe dans une ouverture ou dans la flamme
            if (tool != null)
            {
                yield return Walk(target.position);
                if (tool is Match m && !m.Lit) { m.Trigger(); yield return Idle(.6f); }
                Vector3 point = mouth != null ? mouth.transform.position - Vector3.up * .01f : target.position;
                if (target.parent != null && target.parent.GetComponent<BunsenBurner>() != null) point = target.position + Vector3.up * .07f;
                yield return Dip(st, point);
                yield break;
            }
            // 7. rien a faire : observer
            if (held != null && dest == null && mouth == null) { yield return PutDown(); yield break; }
            yield return Look(target.position);
            yield return Idle(1f);
        }

        // ------------------------------------------------------------------ deplacements
        private float LaneZ(float z) => z < -1f ? -4.15f : z < 6.5f ? 3.6f : z < 11f ? 7.75f : 11.95f;

        private IEnumerator Walk(Vector3 worldTarget)
        {
            Vector3 t = Local(worldTarget), c = Local(cam.position);
            float laneT = LaneZ(t.z), laneC = LaneZ(c.z);
            var points = new List<Vector3>();
            if (Mathf.Abs(laneT - laneC) > .3f || Mathf.Abs(c.z - laneC) > .4f)
            {
                float aisle = Mathf.Abs(c.x - 4.4f) < Mathf.Abs(c.x + 4.4f) ? 4.4f : -4.4f;
                if (Mathf.Abs(c.x - aisle) > .3f) points.Add(new Vector3(aisle, 0f, Mathf.Abs(c.z - laneC) > .4f ? c.z : laneC));
                points.Add(new Vector3(aisle, 0f, laneT));
            }
            points.Add(new Vector3(Mathf.Clamp(t.x, -10f, 10f), 0f, laneT));
            foreach (Vector3 p in points)
            {
                Vector3 to = Room(p) + Vector3.up * 1.6f;
                to.y = Room(Vector3.zero).y + 1.6f;
                Vector3 from = cam.position;
                float d = Vector3.Distance(from, to);
                if (d < .05f) continue;
                Quaternion r0 = cam.rotation, r1 = Quaternion.LookRotation(Flat(to - from) + Vector3.down * .25f);
                for (float k = 0f; k < 1f; k += Time.deltaTime * 1.4f / Mathf.Max(.3f, d))
                {
                    float s = Mathf.SmoothStep(0f, 1f, k);
                    cam.position = Vector3.Lerp(from, to, s);
                    cam.rotation = Quaternion.Slerp(r0, r1, Mathf.Clamp01(k * 3f));
                    FollowHand();
                    yield return null;
                }
                cam.position = to;
            }
            yield return Look(worldTarget);
        }

        private IEnumerator Look(Vector3 at)
        {
            Quaternion r0 = cam.rotation, r1 = Quaternion.LookRotation(at - cam.position);
            for (float k = 0f; k < 1f; k += Time.deltaTime * 2.5f) { cam.rotation = Quaternion.Slerp(r0, r1, Mathf.SmoothStep(0f, 1f, k)); FollowHand(); yield return null; }
        }

        private void FollowHand()
        {
            if (hand == null) return;
            hand.position = Vector3.Lerp(hand.position, HandRest(), .2f);
            hand.rotation = Quaternion.Slerp(hand.rotation, HoldRot(), .2f);
        }

        private IEnumerator Reach(Vector3 p, float duration, Quaternion? rotation = null)
        {
            Vector3 p0 = hand.position; Quaternion r0 = hand.rotation, r1 = rotation ?? HoldRot();
            for (float k = 0f; k < 1f; k += Time.deltaTime / duration)
            {
                float s = Mathf.SmoothStep(0f, 1f, k);
                hand.position = Vector3.Lerp(p0, p, s); hand.rotation = Quaternion.Slerp(r0, r1, s);
                yield return null;
            }
            hand.position = p; hand.rotation = r1;
        }

        /// <summary>Orientation de main qui garde l'objet tenu droit (ou main a plat si rien en main).</summary>
        private Quaternion HoldRot() => held != null ? Quaternion.FromToRotation(held.transform.up, Vector3.up) * hand.rotation : Quaternion.LookRotation(Flat(cam.forward));

        private IEnumerator Idle(float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime) { if (held == null) FollowHand(); yield return null; }
        }

        // ------------------------------------------------------------------ gestes
        private IEnumerator Grab(XRGrabInteractable g)
        {
            if (g == null) yield break;
            Bounds b = Bounds(g.transform);
            yield return Reach(b.center, .6f);
            heldHome = g.transform.position; heldHomeRot = g.transform.rotation;
            demoHand.Target = g; demoHand.Hold = true;
            for (int i = 0; i < 15 && g.gameObject.activeInHierarchy && g.firstInteractorSelecting != (IXRSelectInteractor)demoHand; i++) yield return null;
            if (!g.gameObject.activeInHierarchy || !g.isSelected || g.firstInteractorSelecting != (IXRSelectInteractor)demoHand)
            {
                if (g.gameObject.activeInHierarchy)
                    Debug.LogWarning($"[Demo] saisie impossible de {g.name} : selectionne={g.isSelected} par={g.firstInteractorSelecting} canSelect={demoHand.CanSelect((IXRSelectInteractable)g)} selectable={g.IsSelectableBy((IXRSelectInteractor)demoHand)} couchesObjet={g.interactionLayers.value} couchesMain={demoHand.interactionLayers.value} manager={(demoHand.interactionManager != null)} actif={demoHand.isActiveAndEnabled}");
                demoHand.Hold = false; demoHand.Target = null; held = null;   // EPI enfile : l'objet disparait
                yield return Reach(HandRest(), .4f);
                yield break;
            }
            held = g;
            // EPI : le geste est de l'amener sur soi (lunettes devant les yeux, blouse et gants contre le torse)
            if (g.GetComponent<EpiItem>() is EpiItem epi)
            {
                yield return Idle(.5f);
                Vector3 onBody = epi.Type == EpiItem.Kind.Lunettes ? cam.position + Flat(cam.forward) * .08f
                                                                  : cam.position - Vector3.up * .4f + Flat(cam.forward) * .12f;
                yield return Reach(onBody, .9f);
                for (int i = 0; i < 30 && g.gameObject.activeInHierarchy; i++) yield return null;
                Release();
                yield return Reach(HandRest(), .4f);
                yield break;
            }
            Vessel v = g.GetComponent<Vessel>();
            heldLocalMouth = v != null && v.Mouth != null ? hand.InverseTransformPoint(v.Mouth.transform.position) : Vector3.zero;
            HandTool tool = g.GetComponent<HandTool>();
            heldLocalTip = tool != null && tool.Tip != null ? hand.InverseTransformPoint(tool.Tip.position) : Vector3.zero;
            // redresser l'objet dans la main (s'il etait couche)
            Quaternion fix = Quaternion.FromToRotation(g.transform.up, Vector3.up);
            yield return Reach(hand.position + Vector3.up * .15f, .35f, fix * hand.rotation);
        }

        private void Release()
        {
            demoHand.Hold = false; demoHand.Target = null; held = null;
        }

        private IEnumerator Place(Vector3 slotPos)
        {
            if (held == null) yield break;
            Bounds b = Bounds(held.transform);
            float bottomBelowHand = hand.position.y - b.min.y;
            Vector3 offsetXZ = hand.position - b.center; offsetXZ.y = 0f;
            Vector3 above = slotPos + offsetXZ + Vector3.up * (bottomBelowHand + .12f);
            yield return Reach(above, .6f, HoldRot());
            yield return Reach(above - Vector3.up * .1f, .35f, HoldRot());
            Release();
            yield return Idle(.4f);
            yield return Reach(HandRest(), .4f);
        }

        private IEnumerator PutDown()
        {
            if (held == null) yield break;
            Equipment e = held.GetComponent<Equipment>();
            Vector3 spot = heldHome;
            if (e != null)
            {
                EquipmentSlot best = null; float bd = float.MaxValue;
                foreach (EquipmentSlot s in FindObjectsByType<EquipmentSlot>(FindObjectsSortMode.None))
                    if (s.Id == e.Id && !s.Filled && (s.transform.position - cam.position).sqrMagnitude < bd) { bd = (s.transform.position - cam.position).sqrMagnitude; best = s; }
                if (best != null) spot = best.transform.position;
            }
            yield return Walk(spot);
            yield return Place(spot);
        }

        /// <summary>Incline le recipient tenu au-dessus de la cible jusqu'a ce que l'etape soit validee.</summary>
        private IEnumerator Pour(ManipStation st, Vessel dest)
        {
            int step = st.CurrentStep;
            Vector3 right = cam.right; right.y = 0f; right.Normalize();
            Vector3 fwd = Vector3.Cross(right, Vector3.up);
            Vector3 targetMouth = dest.Mouth != null ? dest.Mouth.transform.position : dest.transform.position + Vector3.up * .1f;
            Quaternion baseRot = Quaternion.FromToRotation(held.transform.up, Vector3.up) * hand.rotation;
            PourSpout spout = held.GetComponent<PourSpout>();
            bool drops = held.GetComponent<Vessel>().CapacityMl <= 30f;
            float maxTilt = drops ? 130f : 125f;
            // se placer au-dessus, a gauche de la cible
            Vector3 topAt = targetMouth + Vector3.up * (drops ? .07f : .16f) - right * spout.LipRadius;   // la levre basse au-dessus du centre de la cible
            yield return Reach(topAt - baseRot * LiveLocal(true) + Vector3.up * .05f, .7f, baseRot);
            for (float k = 0f; k < .6f; k += Time.deltaTime) { Vessel hv0 = held.GetComponent<Vessel>(); Vector3 m0 = hv0.Mouth != null ? hv0.Mouth.transform.position : held.transform.position; hand.position += (topAt - m0) * .25f; yield return null; }
            float tilt = 0f, t = 0f;
            while (t < 14f && st.CurrentStep == step && held != null)
            {
                t += Time.deltaTime;
                tilt = Mathf.MoveTowards(tilt, maxTilt, Time.deltaTime * 70f);
                Quaternion r = Quaternion.AngleAxis(-tilt, fwd) * baseRot;
                hand.rotation = r;
                Vessel hv = held.GetComponent<Vessel>();
                Vector3 mouthNow = hv.Mouth != null ? hv.Mouth.transform.position : held.transform.position;
                hand.position += (topAt - mouthNow) * .25f;   // corrige en direct : l'ouverture reste au-dessus de la cible
                if (hv.Volume < .05f) break;
                yield return null;
            }
            if (held != null)
            {
                Vessel hv1 = held.GetComponent<Vessel>();
                Vector3 m1 = hv1.Mouth != null ? hv1.Mouth.transform.position : held.transform.position;
                Log($"versement {held.name} -> {dest.name} : ecart {(m1 - topAt).magnitude * 100f:0.0} cm, inclinaison {Vector3.Angle(held.transform.up, Vector3.up):0}, reste {hv1.Volume:0.0} mL, perdu {spout.SpilledMl:0.0} mL, cible jet {(spout.Target != null ? spout.Target.name : "aucune")}, dest {dest.Volume:0.0} mL");
            }
            // redresser, un peu de marge pour voir le resultat
            for (float k = 0f; k < 1f; k += Time.deltaTime * 2f)
            {
                hand.rotation = Quaternion.AngleAxis(-tilt * (1f - k), fwd) * baseRot;
                hand.position += Vector3.up * Time.deltaTime * .1f;
                yield return null;
            }
            yield return Idle(.6f);
            yield return PutDown();
        }

        /// <summary>Amene la pointe de l'outil tenu sur un point (ouverture, flamme, sommet du tube).</summary>
        private IEnumerator Dip(ManipStation st, Vector3 point)
        {
            int step = st.CurrentStep;
            Quaternion r = hand.rotation;
            heldLocalTip = LiveLocal(false);
            // outil tenu pointe en haut (pince, anse) : le retourner, sinon son manche devrait traverser la paillasse
            if (held != null && held.GetComponent<HandTool>() is HandTool t0 && t0.Tip != null)
            {
                Vector3 axis = (t0.Tip.position - held.transform.position).normalized;
                if (axis.y > .5f) r = Quaternion.FromToRotation(axis, (Vector3.down + Flat(cam.forward) * .35f).normalized) * r;
            }
            Vector3 handFor(Vector3 p) => p - r * heldLocalTip;
            yield return Reach(handFor(point + Vector3.up * .1f), .6f, r);
            HandTool ht = held != null ? held.GetComponent<HandTool>() : null;
            bool carried = ht is Spatula s0 && s0.LoadedG > 0f;
            yield return Reach(handFor(point), .5f, r);
            bool wasLoaded = carried;
            for (float t = 0f; t < 3f && st.CurrentStep == step; t += Time.deltaTime)
            {
                if (ht is Spatula sp) { if (wasLoaded && sp.LoadedG <= 0f) break; wasLoaded = sp.LoadedG > 0f; }   // videe : ressortir, sinon elle reprend du solide
                Vector3 wobble = new Vector3(Mathf.Sin(t * 6f), 0f, Mathf.Cos(t * 6f)) * .004f;
                if (ht != null && ht.Tip != null) hand.position += (point + wobble - ht.Tip.position) * .25f;
                else hand.position = handFor(point) + wobble;
                yield return null;
            }
            yield return Reach(handFor(point + Vector3.up * .12f), .4f, r);
        }

        /// <summary>Position actuelle (dans le repere de la main) de l'ouverture ou de la pointe de l'objet tenu.</summary>
        private Vector3 LiveLocal(bool mouth)
        {
            if (held == null) return Vector3.zero;
            Transform p = null;
            if (mouth) { Vessel v = held.GetComponent<Vessel>(); if (v != null && v.Mouth != null) p = v.Mouth.transform; }
            else { HandTool t = held.GetComponent<HandTool>(); if (t != null) p = t.Tip; }
            return hand.InverseTransformPoint(p != null ? p.position : held.transform.position);
        }

        private IEnumerator Shake()
        {
            if (held == null) yield break;
            Vector3 c = cam.position + Flat(cam.forward) * .4f - Vector3.up * .25f;
            yield return Reach(c, .4f);
            Vector3 right = cam.right;
            for (float t = 0f; t < 2.5f; t += Time.deltaTime) { hand.position = c + right * Mathf.Sin(t * 26f) * .06f; yield return null; }
            yield return Reach(c, .3f);
            yield return Idle(1.5f);
            yield return PutDown();
        }

        private static Bounds Bounds(Transform t)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.one * .05f);
            Bounds b = rs[0].bounds;
            foreach (Renderer r in rs) if (!(r is ParticleSystemRenderer) && !(r is LineRenderer)) b.Encapsulate(r.bounds);
            return b;
        }

        private void OnDestroy() { foreach (Behaviour b in disabled) if (b != null) b.enabled = true; }
    }
}
