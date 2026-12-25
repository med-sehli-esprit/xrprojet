using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace ChemLab.Manip
{
    /// <summary>
    /// Spatule : plonger la pointe dans un pot charge une petite dose (visible sur la pointe) ;
    /// entrer dans un recipient la depose. Pointe vide dans un recipient : reprend 0,05 g (ajustement de pesee).
    /// </summary>
    public sealed class Spatula : HandTool, IResettable
    {
        public void ResetState() => Clean();
        [SerializeField] private Transform load;
        [SerializeField] private float doseG = .5f;
        private Sp loaded; private float loadedG;
        private Vector3 loadScale;

        public float LoadedG => loadedG;
        public void Configure(Transform loadVisual, float dose) { load = loadVisual; doseG = dose; }

        protected override void Awake()
        {
            base.Awake();
            if (load != null) { loadScale = load.localScale; load.gameObject.SetActive(false); }
        }

        protected override void Enter(Mouth m)
        {
            if (m.Source != null && Chem.IsSolid(m.Source.Species))
            {
                if (loadedG > 0f && loaded != m.Source.Species) { Say("Spatule sale : nettoyez-la avant de changer de produit."); return; }
                Load(m.Source.Species, doseG * Random.Range(.85f, 1.15f));
                Haptic(.2f);
            }
            else if (m.Vessel != null)
            {
                if (loadedG > 0f) { Deposit(m.Vessel); Haptic(.25f); }
                else if (m.Vessel.Contents.TotalUndissolved > .04f) { TakeBack(m.Vessel); Haptic(.15f); }
            }
        }

        /// <summary>Gachette, pointe chargee au-dessus d'un recipient : tapoter fait tomber une petite pincee (0,05 g).</summary>
        public override void Trigger()
        {
            if (loadedG <= 0f || tip == null) return;
            Mouth m = Mouth.Below(tip.position, null, out _);
            if (m == null) return;
            float g = Mathf.Min(.05f, loadedG);
            ManipFX.Burst(tip.position, new Color(.95f, .95f, .9f, .9f), 6, .03f, .003f, .4f, 1f, false);
            m.Vessel.Add(loaded, g);
            loadedG -= g;
            if (loadedG < .005f) Clean(); else load.localScale = loadScale * Mathf.Clamp(Mathf.Pow(loadedG / doseG, .33f), .4f, 1.3f);
            Haptic(.15f);
        }

        public void Load(Sp s, float g)
        {
            loaded = s; loadedG = Mathf.Min(loadedG + g, 1.2f);
            if (load != null) { load.gameObject.SetActive(true); load.localScale = loadScale * Mathf.Clamp(Mathf.Pow(loadedG / doseG, .33f), .4f, 1.3f); }
        }

        public void Deposit(Vessel v)
        {
            if (loadedG <= 0f) return;
            ManipFX.Burst(tip.position, new Color(.95f, .95f, .9f, .9f), 18, .05f, .004f, .5f, 1f, false);
            v.Add(loaded, loadedG);
            loadedG = 0f;
            if (load != null) load.gameObject.SetActive(false);
        }

        private void TakeBack(Vessel v)
        {
            foreach (var kv in new List<KeyValuePair<Sp, float>>(v.Contents.Amounts))
            {
                if (!Chem.IsSolid(kv.Key) || v.Contents.Undissolved(kv.Key) <= 0f) continue;
                float g = Mathf.Min(.05f, v.Contents.Undissolved(kv.Key));
                v.TakeSolid(kv.Key, g);
                Load(kv.Key, g);
                return;
            }
        }

        /// <summary>Remet la dose dans le pot (pointe dans le pot d'origine) ou l'essuie.</summary>
        public void Clean() { loadedG = 0f; if (load != null) load.gameObject.SetActive(false); }
    }
}
