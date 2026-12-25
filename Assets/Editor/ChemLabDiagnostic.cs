using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Outil de test : liste position, visibilite et taille des objets cles de la salle de chimie.</summary>
public static class ChemLabDiagnostic
{
    private static readonly string[] Keys = { "Erlenmeyer titrage", "Burette titrage", "Agitateur magnetique chimie", "Liquide titrage", "Robinet burette chimie" };

    [MenuItem("Tools/Chemistry Lab/Diagnostic objets")]
    private static void Run()
    {
        GameObject root = GameObject.Find("ChemLab_Generated");
        if (root == null) { Debug.LogWarning("ChemLab_Generated introuvable"); return; }
        var sb = new StringBuilder("DIAGNOSTIC CHIMIE\n");
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            bool key = Keys.Any(k => t.name.StartsWith(k));
            bool item = t.GetComponent<ChemLab.LabItem>() != null;
            if (!key && !item) continue;
            sb.Append(Describe(t)).Append('\n');
            if (key) foreach (Renderer r in t.GetComponentsInChildren<Renderer>(true))
                sb.Append("    r ").Append(r.name).Append(" on=").Append(r.enabled && r.gameObject.activeInHierarchy)
                  .Append(" b=").Append(r.bounds.center.ToString("F2")).Append(" s=").Append(r.bounds.size.ToString("F2"))
                  .Append(" mat=").Append(r.sharedMaterial != null ? r.sharedMaterial.name + " a=" + (r.sharedMaterial.HasProperty("_BaseColor") ? r.sharedMaterial.GetColor("_BaseColor").a.ToString("F2") : "?") : "null").Append('\n');
        }
        Debug.Log(sb.ToString());
        System.IO.File.WriteAllText("Temp/chem_diag.txt", sb.ToString());
    }

    private static string Describe(Transform t)
    {
        Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
        Bounds b = rs.Length > 0 ? rs[0].bounds : new Bounds(t.position, Vector3.zero);
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return $"{t.name} active={t.gameObject.activeInHierarchy} pos={t.position:F2} renderers={rs.Count(r => r.enabled)}/{rs.Length} size={b.size:F2}";
    }
}
