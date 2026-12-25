using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Manip
{
    /// <summary>
    /// Materiel range dans la reserve : l'eleve doit l'apporter sur la paillasse de l'experience.
    /// Garde sa place d'origine (bouton "Recommencer" = tout ranger).
    /// </summary>
    public sealed class Equipment : MonoBehaviour
    {
        [SerializeField] private string id;
        [SerializeField] private string displayName;
        private Vector3 homePos; private Quaternion homeRot;
        private XRGrabInteractable grab;
        public static readonly List<Equipment> All = new List<Equipment>();

        public string Id => id;
        public string DisplayName => displayName;
        public bool Held => grab != null && grab.isSelected && !(grab.firstInteractorSelecting is XRSocketInteractor);
        public bool InSlot => grab != null && grab.firstInteractorSelecting is XRSocketInteractor;
        public XRGrabInteractable Grab => grab;
        /// <summary>Rangé à sa place dans la réserve (posé, ni en main ni sur un emplacement).</summary>
        public bool AtHome => !Held && !InSlot && (transform.position - homePos).sqrMagnitude < .3f * .3f;

        public void Configure(string equipmentId, string name) { id = equipmentId; displayName = name; }

        private void Awake() { grab = GetComponent<XRGrabInteractable>(); homePos = transform.position; homeRot = transform.rotation; }
        private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        private void OnDisable() { All.Remove(this); }

        /// <summary>Retour a la reserve (relache la main ou l'emplacement qui le tient).</summary>
        public void ReturnHome()
        {
            if (grab != null && grab.isSelected && grab.interactionManager != null)
                grab.interactionManager.CancelInteractableSelection((IXRSelectInteractable)grab);
            Rigidbody rb = GetComponent<Rigidbody>();
            transform.SetPositionAndRotation(homePos, homeRot);
            if (rb != null) { rb.position = homePos; rb.rotation = homeRot; if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; } }
        }

        public static Equipment FindFree(string equipmentId, Vector3 near)
        {
            Equipment best = null; float bestD = float.MaxValue;
            foreach (Equipment e in All)
            {
                if (e == null || e.id != equipmentId || e.InSlot) continue;
                float d = (e.transform.position - near).sqrMagnitude;
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public static Equipment HeldItem()
        {
            foreach (Equipment e in All) if (e != null && e.Held) return e;
            return null;
        }
    }

    /// <summary>Halo lumineux pulse autour de l'objet a prendre (guide).</summary>
    public sealed class Halo : MonoBehaviour
    {
        private static Halo instance;
        private Transform target;
        private ParticleSystem ps;

        public static void Show(Transform t)
        {
            if (instance == null)
            {
                if (ManipFX.I == null) return;
                GameObject go = new GameObject("Halo du guide");
                instance = go.AddComponent<Halo>();
                instance.ps = ManipFX.Particles("Halo", go.transform, Vector3.zero, ManipFX.I.ParticleAdditive, false);
                var main = instance.ps.main; main.startLifetime = .6f; main.startSpeed = 0f; main.maxParticles = 4; main.loop = true;
                main.startColor = new Color(1f, .85f, .3f, .55f);
                var em = instance.ps.emission; em.rateOverTime = 5f;
                var sz = instance.ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, .7f, 1f, 1.15f));
                var col = instance.ps.colorOverLifetime; col.enabled = true;
                Gradient g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .4f), new GradientAlphaKey(0f, 1f) });
                col.color = g;
            }
            if (instance.target == t) return;
            instance.target = t;
            if (t == null) { instance.ps.Stop(); return; }
            float size = .18f;
            Renderer[] rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length > 0) { Bounds b = rs[0].bounds; foreach (Renderer r in rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds); size = Mathf.Clamp(b.size.magnitude * 1.3f, .12f, .9f); }
            var m = instance.ps.main; m.startSize = size;
            instance.ps.Play();
        }

        private void LateUpdate()
        {
            if (target == null) { if (ps != null && ps.isPlaying) ps.Stop(); return; }
            Renderer r = target.GetComponentInChildren<Renderer>();
            transform.position = r != null ? r.bounds.center : target.position;
        }
    }

    /// <summary>Sons generes par code (aucun fichier audio) : clic, erreur, reussite, pop, petillement.</summary>
    public static class ManipAudio
    {
        public enum Kind { Click, Error, Success, Pop, Fizz, Whoosh }
        private static readonly Dictionary<Kind, AudioClip> Clips = new Dictionary<Kind, AudioClip>();

        public static void Play(Kind k, Vector3 at, float volume = .8f)
        {
            AudioClip clip = Get(k);
            GameObject go = new GameObject("Son " + k);
            go.transform.position = at;
            AudioSource s = go.AddComponent<AudioSource>();
            s.clip = clip; s.volume = volume; s.spatialBlend = .85f; s.minDistance = 1f; s.maxDistance = 15f;
            s.Play();
            Object.Destroy(go, clip.length + .1f);
        }

        private static AudioClip Get(Kind k)
        {
            if (Clips.TryGetValue(k, out AudioClip c) && c != null) return c;
            const int rate = 44100;
            float len = k == Kind.Success ? .9f : k == Kind.Fizz ? 1.5f : k == Kind.Whoosh ? 2.5f : k == Kind.Pop ? .45f : .18f;
            int n = (int)(rate * len);
            float[] d = new float[n];
            System.Random rnd = new System.Random((int)k * 7919);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate, u = t / len, noise = (float)(rnd.NextDouble() * 2 - 1);
                switch (k)
                {
                    case Kind.Click: d[i] = Mathf.Sin(t * 2f * Mathf.PI * 1400f) * Mathf.Exp(-t * 40f) * .6f; break;
                    case Kind.Error: d[i] = (Mathf.Sin(t * 2f * Mathf.PI * 220f) + .5f * Mathf.Sin(t * 2f * Mathf.PI * 233f)) * (1f - u) * .35f; break;
                    case Kind.Success:
                    {
                        float f = t < .15f ? 523f : t < .3f ? 659f : 784f;
                        d[i] = (Mathf.Sin(t * 2f * Mathf.PI * f) + .3f * Mathf.Sin(t * 4f * Mathf.PI * f)) * Mathf.Exp(-(t % .15f) * 6f) * (1f - u * .6f) * .35f;
                        break;
                    }
                    case Kind.Pop: lp += (noise - lp) * .35f; d[i] = (lp * 1.6f + Mathf.Sin(t * 2f * Mathf.PI * 90f) * .8f) * Mathf.Exp(-t * 14f); break;
                    case Kind.Fizz: lp += (noise - lp) * .9f; d[i] = (noise - lp) * .5f * (rnd.NextDouble() < .3 ? 1f : .3f) * Mathf.Sin(u * Mathf.PI); break;
                    case Kind.Whoosh: lp += (noise - lp) * .08f; d[i] = lp * 2.2f * Mathf.Sin(u * Mathf.PI) * (1f - u * .5f); break;
                }
            }
            c = AudioClip.Create("Manip " + k, n, 1, rate, false);
            c.SetData(d, 0);
            Clips[k] = c;
            return c;
        }
    }

    /// <summary>Deplacement instantane du joueur (casque XR ou personnage clavier).</summary>
    public static class Teleport
    {
        public static void To(Vector3 feet, Vector3 facing)
        {
            facing.y = 0f; if (facing.sqrMagnitude < 1e-4f) facing = Vector3.forward;
            var origin = Object.FindAnyObjectByType<Unity.XR.CoreUtils.XROrigin>();
            if (origin != null && origin.isActiveAndEnabled && origin.Camera != null)
            {
                Transform cam = origin.Camera.transform;
                Vector3 camFlat = cam.forward; camFlat.y = 0f;
                if (camFlat.sqrMagnitude > 1e-4f) origin.RotateAroundCameraUsingOriginUp(Vector3.SignedAngle(camFlat, facing, Vector3.up));
                Vector3 offset = cam.position - origin.transform.position; offset.y = 0f;
                origin.transform.position = new Vector3(feet.x, feet.y, feet.z) - offset;
                return;
            }
            JoueurInteraction player = Object.FindAnyObjectByType<JoueurInteraction>();
            if (player == null) return;
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(feet, Quaternion.LookRotation(facing));
            if (cc != null) cc.enabled = true;
        }
    }
}
