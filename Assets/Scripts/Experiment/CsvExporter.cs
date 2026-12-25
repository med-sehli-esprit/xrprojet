using System.IO;
using System.Text;
using UnityEngine;

namespace ChemLab
{
    /// <summary>Exporte les mesures du titrage dans un fichier CSV.</summary>
    public sealed class CsvExporter : MonoBehaviour
    {
        private readonly StringBuilder rows = new StringBuilder("Volume NaOH (mL),pH\n");
        public void AddRow(float volumeMl, float ph) { rows.Append(volumeMl.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).Append(',').Append(ph.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)).AppendLine(); }
        public string Export()
        {
            string path = Path.Combine(Application.persistentDataPath, "titrage.csv");
            File.WriteAllText(path, rows.ToString(), Encoding.UTF8); return path;
        }
        public void ResetRows() { rows.Length = 0; rows.Append("Volume NaOH (mL),pH\n"); }
    }
}
