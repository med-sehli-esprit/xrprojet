using System;
using ChemLab.Manip;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemLab.Confort
{
    /// <summary>
    /// Molette murale : on la saisit (grip) et on tourne le poignet, comme un vrai bouton rotatif.
    /// Sens horaire = augmenter. Chaque cran vibre dans la manette. Axe de la molette : Z local (vers le mur).
    /// </summary>
    public sealed class WristKnob : XRBaseInteractable
    {
        [SerializeField] private Transform dial;
        [SerializeField, Range(0f, 1f)] private float value = .5f;
        [SerializeField] private int notches = 10;
        [SerializeField] private float degreesForFullRange = 180f;
        [SerializeField] private string hint;
        private Transform hand; private Quaternion lastHand;

        public event Action<float> Changed;
        public float Value => value;
        public int Notches => notches;

        public void Configure(Transform dialVisual, float start, int notchCount, string help) { dial = dialVisual; value = start; notches = notchCount; hint = help; Show(); }

        protected override void Awake() { base.Awake(); Show(); }

        protected override void OnSelectEntered(SelectEnterEventArgs args)
        {
            base.OnSelectEntered(args);
            hand = args.interactorObject.GetAttachTransform(this); lastHand = hand.rotation;
            VRHud.Pulse(args.interactorObject, .3f, .05f);
            VRHud.Confirm(hint);
        }

        protected override void OnSelectExited(SelectExitEventArgs args) { base.OnSelectExited(args); hand = null; }

        private void Update()
        {
            if (hand == null || !isSelected) return;
            // vu de face, tourner dans le sens horaire est une rotation negative autour de l'axe qui entre dans le mur
            float turn = -Twist(hand.rotation * Quaternion.Inverse(lastHand), transform.forward);
            lastHand = hand.rotation;
            SetValue(value + turn / degreesForFullRange);
        }

        public void SetValue(float v)
        {
            v = Mathf.Clamp01(v);
            if (Mathf.Approximately(v, value)) return;
            bool click = Mathf.RoundToInt(v * notches) != Mathf.RoundToInt(value * notches);
            value = v; Show();
            if (click)
            {
                if (isSelected) VRHud.Pulse(firstInteractorSelecting, .25f, .03f);
                ManipAudio.Play(ManipAudio.Kind.Click, transform.position, .15f);
            }
            Changed?.Invoke(value);
        }

        private void Show() { if (dial != null) dial.localRotation = Quaternion.Euler(0f, 0f, 135f - 270f * value); }

        /// <summary>Angle (degres, -180..180) de la rotation q autour de l'axe donne.</summary>
        public static float Twist(Quaternion q, Vector3 axis)
        {
            float angle = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(q.x, q.y, q.z), axis), q.w) * Mathf.Rad2Deg;
            return Mathf.DeltaAngle(0f, angle);
        }
    }
}
