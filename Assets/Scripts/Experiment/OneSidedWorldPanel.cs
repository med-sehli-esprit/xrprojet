using UnityEngine;
using UnityEngine.UIElements;

namespace ChemLab
{
    /// <summary>Masque le contenu d'un panneau 3D lorsque la camera se trouve derriere lui.</summary>
    [DisallowMultipleComponent]
    public sealed class OneSidedWorldPanel : MonoBehaviour
    {
        private UIDocument document;
        private Canvas canvas;
        private VisualElement documentRoot;
        private Camera targetCamera;
        private bool lastVisibility = true;

        private void Awake()
        {
            document = GetComponent<UIDocument>();
            canvas = GetComponent<Canvas>();
        }

        private void LateUpdate()
        {
            if (targetCamera == null)
            {
                targetCamera = Camera.main;
                if (targetCamera == null) targetCamera = FindFirstObjectByType<Camera>();
                if (targetCamera == null) return;
            }

            Vector3 toCamera = targetCamera.transform.position - transform.position;
            // UI Toolkit world panels and uGUI world canvases are both read from the local -Z side.
            Vector3 front = -transform.forward;
            bool visibleFromFront = Vector3.Dot(front, toCamera) > 0.01f;
            if (visibleFromFront == lastVisibility) return;
            lastVisibility = visibleFromFront;

            if (canvas != null) canvas.enabled = visibleFromFront;
            if (document != null)
            {
                if (documentRoot == null) documentRoot = document.rootVisualElement;
                if (documentRoot != null)
                    documentRoot.style.display = visibleFromFront ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }
    }
}
