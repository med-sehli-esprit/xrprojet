using UnityEngine;
using UnityEngine.UIElements;

// Interface de l'expérience (UI Toolkit) : choix de la planète, bouton de lâcher et affichage des mesures.
[RequireComponent(typeof(UIDocument))]
public class InterfaceGravite : MonoBehaviour
{
    [SerializeField] private GestionGravite gestion;

    private Label labelPlanete;
    private Label labelGravite;
    private Label labelCapteur;
    private Label labelTemps;
    private Button boutonTerre;
    private Button boutonLune;
    private Button boutonMars;
    private Button boutonJupiter;
    private Button boutonLacher;
    private Button[] boutonsPlanetes;

    void OnEnable()
    {
        var root = GetComponent<UIDocument>().rootVisualElement;

        labelPlanete = root.Q<Label>("label-planete");
        labelGravite = root.Q<Label>("label-gravite");
        labelCapteur = root.Q<Label>("label-capteur");
        labelTemps = root.Q<Label>("label-temps");

        boutonTerre = root.Q<Button>("btn-terre");
        boutonLune = root.Q<Button>("btn-lune");
        boutonMars = root.Q<Button>("btn-mars");
        boutonJupiter = root.Q<Button>("btn-jupiter");
        boutonLacher = root.Q<Button>("btn-lacher");
        boutonsPlanetes = new Button[] { boutonTerre, boutonLune, boutonMars, boutonJupiter };

        boutonTerre.clicked += ChoisirTerre;
        boutonLune.clicked += ChoisirLune;
        boutonMars.clicked += ChoisirMars;
        boutonJupiter.clicked += ChoisirJupiter;
        boutonLacher.clicked += Lacher;
    }

    void OnDisable()
    {
        boutonTerre.clicked -= ChoisirTerre;
        boutonLune.clicked -= ChoisirLune;
        boutonMars.clicked -= ChoisirMars;
        boutonJupiter.clicked -= ChoisirJupiter;
        boutonLacher.clicked -= Lacher;
    }

    void ChoisirTerre() { gestion.ChangerPlanete(0); }
    void ChoisirLune() { gestion.ChangerPlanete(1); }
    void ChoisirMars() { gestion.ChangerPlanete(2); }
    void ChoisirJupiter() { gestion.ChangerPlanete(3); }
    void Lacher() { gestion.LacherBalle(); }

    public void AfficherPlanete(string nom, float g, int index)
    {
        labelPlanete.text = "Planète : " + nom;
        labelGravite.text = "g = " + g.ToString("F2") + " m/s²";
        labelCapteur.text = "Capteur : -";
        labelTemps.text = "Chute : -";

        // Le bouton de la planète choisie reçoit la classe USS "selected"
        for (int i = 0; i < boutonsPlanetes.Length; i++)
        {
            if (i == index) boutonsPlanetes[i].AddToClassList("selected");
            else boutonsPlanetes[i].RemoveFromClassList("selected");
        }
    }

    public void AfficherCapteur(float mesure, float theorie)
    {
        labelCapteur.text = "Capteur : " + mesure.ToString("F2") + " s  (théorie " + theorie.ToString("F2") + " s)";
    }

    public void AfficherTemps(float mesure, float theorie)
    {
        labelTemps.text = "Chute : " + mesure.ToString("F2") + " s  (théorie " + theorie.ToString("F2") + " s)";
    }
}
