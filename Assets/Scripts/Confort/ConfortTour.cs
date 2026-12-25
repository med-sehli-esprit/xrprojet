using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ChemLab.Manip;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Confort
{
    /// <summary>
    /// Visite guidee sans casque : montre l'eclairage, la climatisation et les chaises avec la main du rig XR.
    /// Lancee par le menu "Tools/Chemistry Lab/Visite guidee du confort (Play)".
    /// </summary>
    public sealed class ConfortTour : MonoBehaviour
    {
        public static bool Finished { get; private set; }
        private XROrigin origin; private Transform cam, controller, tip, room; private DemoHand hand; private XRInteractionManager manager;
        private readonly List<Behaviour> disabled = new List<Behaviour>();
        private float eyeLocalHeight;
        private string caption = "", step = ""; private GUIStyle big, small;

        public static void Run() { Finished = false; new GameObject("Visite guidee").AddComponent<ConfortTour>(); }

        private IEnumerator Start()
        {
            yield return new WaitForSeconds(1.5f);
            Setup();
            WallSwitch lightSwitch = Find<WallSwitch>("eclairage"), airSwitch = Find<WallSwitch>("climatisation");
            WristKnob dimmer = Find<WristKnob>("intensite"), warmth = Find<WristKnob>("ambiance"), thermostat = Find<WristKnob>("thermostat");
            AirConditioning air = FindAnyObjectByType<AirConditioning>();

            Say("1 / 3  ECLAIRAGE", "Le pupitre mural, a cote de la porte du labo");
            yield return View(new Vector3(-.05f, 1.6f, -2.6f), new Vector3(-.05f, 1.9f, -4.8f), 0f); yield return new WaitForSeconds(2.5f);
            yield return View(new Vector3(-.05f, 1.55f, -3.95f), new Vector3(-.05f, 1.32f, -4.8f), 1.5f);
            Say(null, "On touche l'interrupteur du doigt : la lumiere s'eteint");
            yield return Touch(lightSwitch); yield return new WaitForSeconds(1f);
            yield return View(new Vector3(0f, 2.3f, 1.5f), new Vector3(0f, .9f, 12f), 0f); yield return new WaitForSeconds(3f);
            yield return View(new Vector3(-.05f, 1.55f, -3.95f), new Vector3(-.05f, 1.32f, -4.8f), 0f);
            Say(null, "On la rallume");
            yield return Touch(lightSwitch); yield return new WaitForSeconds(.8f);
            Say(null, "Molette Intensite : on la saisit et on tourne le poignet");
            yield return Turn(dimmer, 120f); yield return new WaitForSeconds(.5f);
            yield return Turn(dimmer, -130f);
            Say(null, "Molette Ambiance : blanc chaud ou blanc froid");
            yield return Turn(warmth, 95f);
            yield return View(new Vector3(0f, 2.3f, 1.5f), new Vector3(0f, .9f, 12f), 0f); yield return new WaitForSeconds(3f);
            yield return View(new Vector3(-.05f, 1.55f, -3.95f), new Vector3(-.05f, 1.32f, -4.8f), 0f);
            yield return Turn(warmth, -90f);

            Say("2 / 3  CLIMATISATION", "On touche l'interrupteur de la clim");
            yield return Touch(airSwitch);
            Say(null, "Thermostat : on tourne pour refroidir (regarde la temperature sur l'ecran)");
            yield return Turn(thermostat, 60f); yield return new WaitForSeconds(2.5f);
            yield return View(new Vector3(.9f, 1.8f, -2.4f), new Vector3(-.05f, 2.5f, -4.8f), 1.5f);
            Say(null, "Le volet s'ouvre, l'air froid est bleu"); yield return new WaitForSeconds(4f);
            yield return View(new Vector3(-.05f, 1.55f, -3.95f), new Vector3(-.05f, 1.32f, -4.8f), 1.2f);
            Say(null, "On tourne dans l'autre sens : chauffage");
            yield return Turn(thermostat, -170f);
            yield return View(new Vector3(.9f, 1.8f, -2.4f), new Vector3(-.05f, 2.5f, -4.8f), 1.5f);
            Say(null, "L'air chaud est orange, la salle se rechauffe"); yield return new WaitForSeconds(4f);
            Debug.Log($"[Visite] lumiere {lightSwitch.On}, clim {air.On}, consigne {air.Setpoint}, salle {air.RoomTemperature:0.0}");

            Say("3 / 3  CHAISES", "6 chaises a roulettes entre les paillasses");
            hand.transform.parent.gameObject.SetActive(true);
            RollingChair chair = Find<RollingChair>("Chaise 2");
            Vector3 c = Local(chair.transform.position);
            yield return View(c + new Vector3(1.6f, 1.7f, 3.2f), c + new Vector3(0f, .6f, -.8f), 0f); yield return new WaitForSeconds(2f);
            Say(null, "On attrape le dossier : la chaise roule avec la main");
            yield return Reach(chair.transform.TransformPoint(new Vector3(0f, 1f, -.25f)), 1f);
            Grab(chair); yield return new WaitForSeconds(.3f);
            yield return Drag(new Vector3(0f, 0f, -1.4f), 0f, 2.5f);
            Say(null, "On tourne la main : elle pivote");
            yield return Drag(Vector3.zero, 120f, 2f);
            yield return Drag(new Vector3(0f, 0f, 1.2f), -120f, 2.5f);
            Say(null, "Gachette en la tenant : on s'assoit"); yield return new WaitForSeconds(1.2f);
            ((IXRActivateInteractable)chair).OnActivated(new ActivateEventArgs { interactorObject = null, interactableObject = chair });
            Release(chair); yield return new WaitForSeconds(2f);
            Say(null, "Assis, on peut pivoter avec le siege");
            for (float t = 0f; t < 3f && chair.Occupied; t += Time.deltaTime) { origin.RotateAroundCameraUsingOriginUp(40f * Time.deltaTime); yield return null; }
            Debug.Log($"[Visite] assis {chair.Occupied}, regard {cam.position.y:0.00} m");
            Say(null, "Pour se lever : se deplacer, ou bouton B / Y"); yield return new WaitForSeconds(1f);
            chair.Stand(); yield return new WaitForSeconds(2.5f);

            Say("FIN DE LA VISITE", "A toi d'essayer (simulateur XR : clavier / souris)");
            // la camera a bouge sans le rig : on replace les deux ensemble devant le pupitre, sinon le joueur tombe hors de la salle
            cam.localPosition = Vector3.up * eyeLocalHeight; cam.localRotation = Quaternion.identity;
            FindAnyObjectByType<VRRig>().TeleportTo(room.TransformPoint(new Vector3(-.05f, 0f, -3.2f)), room.rotation * Quaternion.Euler(0f, 180f, 0f));
            yield return null;
            foreach (Behaviour b in disabled) if (b != null) b.enabled = true;
            Destroy(hand.gameObject);
            yield return new WaitForSeconds(1.5f);
            Debug.Log($"[Visite] joueur rendu en {room.InverseTransformPoint(cam.position)}");
            Finished = true; Debug.Log("[Visite] terminee");
            yield return new WaitForSeconds(8f);
            Destroy(gameObject);
        }

        // ------------------------------------------------------------------ prise de controle du rig
        private void Setup()
        {
            origin = FindAnyObjectByType<XROrigin>(); cam = origin.Camera.transform; eyeLocalHeight = cam.localPosition.y; manager = FindAnyObjectByType<XRInteractionManager>();
            room = GameObject.Find("ChemLab_Generated").transform;
            foreach (var d in origin.GetComponentsInChildren<UnityEngine.InputSystem.XR.TrackedPoseDriver>(true)) Off(d);
            foreach (var p in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider>(true)) Off(p);
            foreach (var m in origin.GetComponentsInChildren<UnityEngine.XR.Interaction.Toolkit.Inputs.XRInputModalityManager>(true)) Off(m);
            NearFarInteractor near = origin.GetComponentsInChildren<NearFarInteractor>(true).First(h => h.transform.parent.name.Contains("Right"));
            controller = near.transform.parent;
            for (Transform t = near.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            // le bout du doigt = la pointe de toucher de la manette, sinon la main
            XRPokeInteractor poke = controller.GetComponentInChildren<XRPokeInteractor>();
            tip = poke != null ? poke.GetAttachTransform(null) : near.transform;
            hand = new GameObject("Main de la visite").AddComponent<DemoHand>();
            hand.transform.SetParent(controller, false); hand.transform.position = tip.position;
            // l'assistante cacherait le pupitre pendant la visite
            foreach (LabAssistant a in FindObjectsByType<LabAssistant>(FindObjectsInactive.Exclude)) foreach (Renderer r in a.GetComponentsInChildren<Renderer>()) { r.enabled = false; hidden.Add(r); }
        }
        private readonly List<Renderer> hidden = new List<Renderer>();
        private void OnDestroy() { foreach (Renderer r in hidden) if (r != null) r.enabled = true; }
        private void Off(Behaviour b) { if (b.enabled) { b.enabled = false; disabled.Add(b); } }
        private static T Find<T>(string part) where T : MonoBehaviour => FindObjectsByType<T>(FindObjectsInactive.Exclude).First(x => x.name.Contains(part));
        private Vector3 Local(Vector3 w) => room.InverseTransformPoint(w);

        // ------------------------------------------------------------------ gestes
        private IEnumerator View(Vector3 from, Vector3 to, float duration)
        {
            Vector3 p0 = cam.position, p1 = room.TransformPoint(from); Quaternion q0 = cam.rotation, q1 = Quaternion.LookRotation(room.TransformPoint(to) - p1);
            for (float t = 0f; t < duration; t += Time.deltaTime) { float s = Mathf.SmoothStep(0f, 1f, t / duration); cam.SetPositionAndRotation(Vector3.Lerp(p0, p1, s), Quaternion.Slerp(q0, q1, s)); Rest(); yield return null; }
            cam.SetPositionAndRotation(p1, q1); Rest(); yield return null;
        }

        private Vector3 RestPoint => cam.position + cam.right * .2f - cam.up * .22f + cam.forward * .42f;
        private void Rest() { controller.rotation = cam.rotation; Aim(RestPoint); }
        private void Aim(Vector3 world) { controller.position += world - tip.position; }

        private IEnumerator Reach(Vector3 world, float duration)
        {
            Vector3 from = tip.position;
            for (float t = 0f; t < duration; t += Time.deltaTime) { Aim(Vector3.Lerp(from, world, Mathf.SmoothStep(0f, 1f, t / duration))); yield return null; }
            Aim(world); yield return null;
        }

        private IEnumerator Touch(WallSwitch s)
        {
            controller.rotation = Quaternion.LookRotation(s.transform.forward);
            yield return Reach(s.transform.position - s.transform.forward * .15f, .8f);
            yield return Reach(s.transform.position - s.transform.forward * .02f, .35f); yield return new WaitForSeconds(.25f);
            yield return Reach(s.transform.position - s.transform.forward * .15f, .35f);
            yield return Reach(RestPoint, .5f);
        }

        private IEnumerator Turn(WristKnob k, float degrees)
        {
            controller.rotation = Quaternion.LookRotation(k.transform.forward);
            yield return Reach(k.transform.position - k.transform.forward * .12f, .8f);
            yield return Reach(k.transform.position - k.transform.forward * .035f, .3f);
            Grab(k);
            float speed = Mathf.Sign(degrees) * 70f;
            for (float done = 0f; Mathf.Abs(done) < Mathf.Abs(degrees);) { float a = speed * Time.deltaTime; done += a; controller.RotateAround(tip.position, k.transform.forward, a); yield return null; }
            yield return new WaitForSeconds(.2f);
            Release(k);
            yield return Reach(k.transform.position - k.transform.forward * .15f, .3f);
        }

        private IEnumerator Drag(Vector3 localMove, float turn, float duration)
        {
            Vector3 from = tip.position, to = from + room.TransformVector(localMove);
            for (float t = 0f; t < duration; t += Time.deltaTime)
            {
                controller.RotateAround(tip.position, Vector3.up, turn * Time.deltaTime / duration);
                Aim(Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / duration))); yield return null;
            }
            yield return new WaitForSeconds(.4f);
        }

        private void Grab(XRBaseInteractable target) { hand.Target = target; hand.Hold = true; manager.SelectEnter((IXRSelectInteractor)hand, target); }
        private void Release(XRBaseInteractable target) { hand.Hold = false; hand.Target = null; if (target.isSelected) manager.SelectExit((IXRSelectInteractor)hand, target); }

        // ------------------------------------------------------------------ legende a l'ecran
        private void Say(string title, string text) { if (title != null) step = title; caption = text; Debug.Log($"[Visite] {step} : {text}"); }

        private void OnGUI()
        {
            if (caption == "") return;
            if (big == null)
            {
                big = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold }; big.normal.textColor = new Color(.5f, .95f, 1f);
                small = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = true }; small.normal.textColor = Color.white;
            }
            float h = Screen.height * .15f; big.fontSize = Mathf.RoundToInt(h * .26f); small.fontSize = Mathf.RoundToInt(h * .24f);
            Rect r = new Rect(0f, Screen.height - h, Screen.width, h);
            Color old = GUI.color; GUI.color = new Color(0f, 0f, 0f, .7f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = old;
            GUI.Label(new Rect(0f, r.y + h * .06f, r.width, h * .42f), step, big);
            GUI.Label(new Rect(0f, r.y + h * .48f, r.width, h * .45f), caption, small);
        }
    }
}
