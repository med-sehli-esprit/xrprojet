using UnityEngine;

/// <summary>Anneau lumineux au sol + nom du poste : point de teleportation devant une paillasse.</summary>
public sealed class TeleportPadVisual : MonoBehaviour
{
    private const int Segments = 48;
    private LineRenderer ring;
    private Transform label;
    private float phase;

    public void Build(string title)
    {
        GameObject ringGo = new GameObject("Anneau");
        ringGo.transform.SetParent(transform, false);
        ring = ringGo.AddComponent<LineRenderer>();
        ring.useWorldSpace = false; ring.loop = true; ring.positionCount = Segments;
        ring.widthMultiplier = 0.035f;
        ring.material = new Material(Shader.Find("Sprites/Default"));
        ring.startColor = ring.endColor = new Color(0.3f, 0.95f, 1f, 0.85f);
        ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        for (int i = 0; i < Segments; i++)
        {
            float a = i * Mathf.PI * 2f / Segments;
            ring.SetPosition(i, new Vector3(Mathf.Cos(a) * 0.38f, 0.005f, Mathf.Sin(a) * 0.38f));
        }

        // fleche indiquant l'orientation apres teleportation (vers la paillasse)
        GameObject arrowGo = new GameObject("Direction");
        arrowGo.transform.SetParent(transform, false);
        LineRenderer arrow = arrowGo.AddComponent<LineRenderer>();
        arrow.useWorldSpace = false; arrow.positionCount = 3; arrow.widthMultiplier = 0.03f;
        arrow.material = ring.material; arrow.startColor = arrow.endColor = ring.startColor;
        arrow.SetPositions(new[] { new Vector3(-0.12f, 0.006f, 0.16f), new Vector3(0f, 0.006f, 0.3f), new Vector3(0.12f, 0.006f, 0.16f) });

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        GameObject textGo = new GameObject("Nom du poste");
        textGo.transform.SetParent(transform, false);
        textGo.transform.localPosition = new Vector3(0f, 0.03f, -0.52f);
        textGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        TextMesh text = textGo.AddComponent<TextMesh>();
        text.font = font; text.fontSize = 48; text.characterSize = 0.008f;
        text.anchor = TextAnchor.MiddleCenter; text.alignment = TextAlignment.Center;
        text.color = new Color(0.75f, 0.97f, 1f); text.text = title;
        textGo.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        label = textGo.transform;
    }

    private void Update()
    {
        if (ring == null) return;
        phase += Time.deltaTime;
        float glow = 0.55f + 0.35f * Mathf.Sin(phase * 2.2f);
        Color c = new Color(0.3f, 0.95f, 1f, glow);
        ring.startColor = ring.endColor = c;
        ring.widthMultiplier = 0.03f + 0.01f * Mathf.Sin(phase * 2.2f);
    }
}
