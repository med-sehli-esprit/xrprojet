using UnityEngine;

namespace ChemLab.Manip
{
    /// <summary>Piece qui se pose sur le col de la fiole jaugee : entonnoir ou bouchon.</summary>
    public sealed class FlaskClosure : MonoBehaviour
    {
        public enum Kind { Funnel, Stopper }
        [SerializeField] private Kind kind;
        public Kind Type => kind;
        public void Configure(Kind k) { kind = k; }
    }
}
