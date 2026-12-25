using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>Ecrit l'emprise au sol (repere de l'annexe) de chaque element de ChemLab_Generated.</summary>
internal static class ChemLabLayoutDump
{
    [MenuItem("Tools/Chemistry Lab/Plan de l'annexe (fichier)")]
    private static void Dump()
    {
        GameObject root = GameObject.Find("ChemLab_Generated");
        if (root == null) { Debug.LogError("ChemLab_Generated introuvable"); return; }
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("root " + root.transform.position);
        foreach (Transform t in root.transform)
        {
            Renderer[] rs = t.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { sb.AppendLine($"{t.name}\tpos {t.localPosition}"); continue; }
            Bounds b = rs[0].bounds; foreach (Renderer r in rs) b.Encapsulate(r.bounds);
            Vector3 min = root.transform.InverseTransformPoint(b.min), max = root.transform.InverseTransformPoint(b.max);
            sb.AppendLine($"{t.name}\tx {min.x:0.00}..{max.x:0.00}\tz {min.z:0.00}..{max.z:0.00}\ty {min.y:0.00}..{max.y:0.00}");
        }
        File.WriteAllText("Temp/chemlab_layout.txt", sb.ToString());
        Debug.Log("[Plan] Temp/chemlab_layout.txt ecrit (" + root.transform.childCount + " elements)");
    }
}
