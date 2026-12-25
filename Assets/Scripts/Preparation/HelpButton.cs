using UnityEngine;

namespace ChemLab
{
    /// <summary>Guide le joueur vers le prochain prerequis manquant.</summary>
    public sealed class HelpButton : Interactable
    {
        [SerializeField] private RequirementSocket[] sockets = System.Array.Empty<RequirementSocket>();
        [SerializeField] private RobotGuide robot;
        [SerializeField] private RobotAssistant stationRobot;
        [SerializeField] private float pulseSpeed = 3f;
        private Renderer targetRenderer;
        private Color baseColor;
        public override string Invite => "E : demander de l'aide pour la preparation";
        public override void Interagir(JoueurInteraction player) => ShowHelp(player);
        public void Configure(RequirementSocket[] requirements, RobotGuide guide) { sockets = requirements; robot = guide; }
        public void ConfigureStation(RequirementSocket[] requirements, RobotAssistant guide) { sockets = requirements; stationRobot = guide; }
        public void ShowHelp() => ShowHelp(null);
        public void ShowHelp(JoueurInteraction player)
        {
            RequirementSocket next = null;
            foreach (RequirementSocket socket in sockets) if (socket != null && !socket.IsValid && PreparationManager.IsSafetyItem(socket.ExpectedItem)) { next = socket; break; }
            if (next == null) foreach (RequirementSocket socket in sockets) if (socket != null && !socket.IsValid) { next = socket; break; }
            if (next == null)
            {
                // plus rien a placer : on dit quand meme au joueur ou il en est
                SolutionRecord solutions = SolutionRecord.Instance;
                string done = solutions != null && !solutions.AllReady
                    ? "Materiel complet. Terminez les postes 06 (solution NaOH), 07 (burette) et 08 (pH-metre)."
                    : "Preparation complete : lancez l'experience au poste de preparation.";
                if (player != null && player.Interface != null) player.Interface.Message(done, 4f);
                return;
            }
            targetRenderer = next.GetComponent<Renderer>();
            if (targetRenderer != null) baseColor = targetRenderer.material.color;
            if (robot != null) robot.GuideTo(next.transform, "Placez : " + next.Label);
            if (stationRobot != null) stationRobot.GuiderVers(next.transform, "Placez : " + next.Label);
        }
        private void Update() { if (targetRenderer != null) targetRenderer.material.color = Color.Lerp(baseColor, Color.yellow, 0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed)); }
    }
}
