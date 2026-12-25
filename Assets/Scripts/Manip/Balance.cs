using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemLab.Manip
{
    /// <summary>Balance de precision : somme des recipients poses sur le plateau, touche tare.</summary>
    public sealed class Balance : Interactable
    {
        [SerializeField] private Transform pan;
        [SerializeField] private Vector3 panHalfExtents = new Vector3(.08f, .1f, .08f);
        [SerializeField] private TMPro.TextMeshPro display;
        private float tareG;
        private float shown;
        private readonly Collider[] hits = new Collider[16];

        public Transform Pan => pan;
        public float GrossG { get; private set; }
        public float NetG => GrossG - tareG;
        public float Displayed => shown;
        public override string Invite => "E : tarer la balance (" + shown.ToString("0.00") + " g)";

        public void Configure(Transform plate, Vector3 halfExtents, TMPro.TextMeshPro screen) { pan = plate; panHalfExtents = halfExtents; display = screen; }

        public override void Interagir(JoueurInteraction joueur) => Tare();
        public void Tare() { tareG = GrossG; ManipFX.Burst(display != null ? display.transform.position : transform.position, new Color(.3f, 1f, .8f), 6, .03f, .004f, .3f, 0f); }

        private void FixedUpdate()
        {
            if (pan == null) return;
            var seen = new HashSet<Vessel>();
            float total = 0f;
            int n = Physics.OverlapBoxNonAlloc(pan.position + Vector3.up * panHalfExtents.y, panHalfExtents, hits, pan.rotation, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                Vessel v = hits[i] != null ? hits[i].GetComponentInParent<Vessel>() : null;
                if (v == null || v.Held || !seen.Add(v)) continue;
                total += v.MassG;
            }
            GrossG = total;
        }

        private void Update()
        {
            float target = NetG;
            // lecture qui se stabilise (comme une vraie balance), resolution 0,01 g
            shown = Mathf.Abs(target - shown) > .5f ? Mathf.Lerp(shown, target, .25f) : Mathf.MoveTowards(shown, target, Time.deltaTime * 2f);
            if (display != null) display.text = (Mathf.Round(shown * 100f) / 100f).ToString("0.00") + " g";
        }
    }
}
