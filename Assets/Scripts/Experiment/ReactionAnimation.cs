using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ChemLab
{
    /// <summary>Anime doucement le virage avec une impulsion et des microbulles visuelles.</summary>
    public sealed class ReactionAnimation : MonoBehaviour
    {
        [SerializeField] private Transform vessel;
        [SerializeField] private Renderer liquidRenderer;
        [SerializeField, Range(3, 12)] private int bubbleCount = 7;
        private readonly List<GameObject> bubbles = new List<GameObject>(12);
        private Coroutine animationRoutine;

        public void Configure(Transform target, Renderer liquid)
        {
            vessel = target;
            liquidRenderer = liquid;
        }

        public void Play(Color color)
        {
            if (vessel == null || liquidRenderer == null) return;
            if (animationRoutine != null) StopCoroutine(animationRoutine);
            ClearBubbles();
            animationRoutine = StartCoroutine(Animate(color));
        }

        private IEnumerator Animate(Color color)
        {
            Vector3 originalScale = vessel.localScale;
            for (int i = 0; i < bubbleCount; i++)
            {
                GameObject bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bubble.name = "Bulle reaction chimie";
                Collider bubbleCollider = bubble.GetComponent<Collider>();
                if (bubbleCollider != null) bubbleCollider.enabled = false;
                bubble.transform.SetParent(vessel, false);
                bubble.transform.localPosition = new Vector3(Random.Range(-.12f,.12f), Random.Range(-.18f,-.05f), Random.Range(-.12f,.12f));
                bubble.transform.localScale = Vector3.one * Random.Range(.12f,.18f);
                Renderer renderer = bubble.GetComponent<Renderer>();
                renderer.sharedMaterial = liquidRenderer.sharedMaterial;
                renderer.material.color = color;
                bubbles.Add(bubble);
            }

            const float duration = 1.1f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                float pulse = 1f + Mathf.Sin(progress * Mathf.PI) * .035f;
                vessel.localScale = originalScale * pulse;
                for (int i = 0; i < bubbles.Count; i++)
                {
                    GameObject bubble = bubbles[i];
                    if (bubble == null) continue;
                    Vector3 position = bubble.transform.localPosition;
                    position.y += Time.deltaTime * (.18f + i * .012f);
                    bubble.transform.localPosition = position;
                    Color bubbleColor = color;
                    bubbleColor.a = color.a * (1f - progress);
                    bubble.GetComponent<Renderer>().material.color = bubbleColor;
                }
                yield return null;
            }
            vessel.localScale = originalScale;
            ClearBubbles();
            animationRoutine = null;
        }

        private void ClearBubbles()
        {
            foreach (GameObject bubble in bubbles) if (bubble != null) Destroy(bubble);
            bubbles.Clear();
        }

        private void OnDisable()
        {
            if (animationRoutine != null) StopCoroutine(animationRoutine);
            animationRoutine = null;
            ClearBubbles();
        }
    }
}
