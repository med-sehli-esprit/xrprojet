using System.Collections.Generic;
using UnityEngine;

namespace ChemLab
{
    /// <summary>Trace pH en fonction du volume de base ajoute.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class TitrationGraph : MonoBehaviour
    {
        [SerializeField] private LiquidContainer container;
        [SerializeField] private float width = 2f;
        [SerializeField] private float height = 1f;
        private readonly List<Vector3> points = new List<Vector3>(128);
        private LineRenderer line;
        private float lastVolume = -1f;
        private void Awake() { line = GetComponent<LineRenderer>(); line.positionCount = 0; }
        private void Update()
        {
            if (container == null || line == null || Mathf.Abs(lastVolume - container.BaseVolumeMl) < 0.0001f) return;
            lastVolume = container.BaseVolumeMl;
            Vector3 point = new Vector3(Mathf.Clamp01(lastVolume / 40f) * width, Mathf.Clamp01(container.Ph / 14f) * height, 0f);
            points.Add(point); line.positionCount = points.Count; line.SetPositions(points.ToArray());
        }
        public void Clear() { points.Clear(); if (line != null) line.positionCount = 0; lastVolume = -1f; }
        public void Configure(LiquidContainer liquid) { container = liquid; }
    }
}
