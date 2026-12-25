using System;
using ChemLab.Manip;
using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace ChemLab.Confort
{
    /// <summary>
    /// Interrupteur mural a bascule : on l'enfonce du bout du doigt (la main touche la plaque).
    /// Reste utilisable a distance au rayon (VRInteractableBridge) et au clavier (touche E).
    /// </summary>
    public sealed class WallSwitch : Interactable
    {
        [SerializeField] private Transform rocker;
        [SerializeField] private bool on = true;
        [SerializeField] private string label = "la lumiere";
        [SerializeField] private Vector3 touchZone = new Vector3(.075f, .1f, .05f);   // devant la plaque (local)
        private const float Cooldown = .45f;
        private XROrigin origin; private XRBaseInteractor[] hands = Array.Empty<XRBaseInteractor>();
        private float nextScan, lastToggle = -1f; private bool touching;

        /// <summary>Un doigt a vraiment touche la plaque (pas le rayon).</summary>
        public static event Action<WallSwitch, Transform> Pressed;
        public event Action<bool> Toggled;
        public bool On => on;
        public override string Invite => (on ? "Eteindre " : "Allumer ") + label;

        public void Configure(Transform rockerVisual, bool startOn, string what) { rocker = rockerVisual; on = startOn; label = what; Show(); }

        private void Awake() { Show(); }
        public override void Interagir(JoueurInteraction joueur) { Toggle(null); }

        private void Update()
        {
            if (!VRInput.Active) return;
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + 1f;
                if (origin == null) origin = FindAnyObjectByType<XROrigin>();
                if (origin != null) hands = origin.GetComponentsInChildren<XRBaseInteractor>();
            }
            XRBaseInteractor finger = null;
            foreach (XRBaseInteractor h in hands)
            {
                // le bout du doigt (poke) ou la main elle-meme, si elle ne tient rien
                if (h == null || !h.isActiveAndEnabled || h.hasSelection || !(h is XRPokeInteractor || h is NearFarInteractor)) continue;
                if (Touches(h is XRPokeInteractor poke ? poke.GetAttachTransform(null).position : h.transform.position)) { finger = h; break; }
            }
            if (finger != null && !touching) Pressed?.Invoke(this, finger.transform);
            if (finger != null && !touching) Toggle(finger is XRBaseInputInteractor ? finger : finger.transform.parent.GetComponentInChildren<XRBaseInputInteractor>());   // le "poke" ne vibre pas : on fait vibrer la manette
            touching = finger != null;   // il faut retirer le doigt avant de rebasculer
        }

        public bool Touches(Vector3 world)
        {
            Vector3 p = transform.InverseTransformPoint(world);
            return Mathf.Abs(p.x) < touchZone.x * .5f && Mathf.Abs(p.y) < touchZone.y * .5f && p.z > -touchZone.z && p.z < .03f;
        }

        private void Toggle(object interactor)
        {
            if (lastToggle >= 0f && Time.time - lastToggle < Cooldown) return;
            lastToggle = Time.time;
            on = !on; Show();
            VRHud.Pulse(interactor, .5f, .06f);
            ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .5f);
            Toggled?.Invoke(on);
        }

        private void Show() { if (rocker != null) rocker.localRotation = Quaternion.Euler(on ? 9f : -9f, 0f, 0f); }
    }
}
