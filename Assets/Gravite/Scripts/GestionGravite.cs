using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Gère l'expérience de la gravité : choix de la planète, lâcher des balles et calcul des temps.
public class GestionGravite : MonoBehaviour
{
    [Header("Références")]
    [SerializeField] private GameObject prefabBalle;
    [SerializeField] private Transform pointDeLacher;
    [SerializeField] private Transform[] planetes; // Terre, Lune, Mars, Jupiter (même ordre que les tableaux)
    [SerializeField] private Transform capteur;
    [SerializeField] private InterfaceGravite interfaceGravite;
    [SerializeField] private RobotCollecteur robot;

    [Header("Réglages")]
    [SerializeField] private int nombreMaxBalles = 5;

    // Données des planètes (même index dans chaque tableau)
    private string[] noms = { "Terre", "Lune", "Mars", "Jupiter" };
    private float[] gravites = { 9.81f, 1.62f, 3.72f, 24.79f };

    private int indexPlanete = 0;
    private Vector3 graviteInitiale;
    private Vector3[] taillesDeBase;
    private Vector3[] positionsDeBase;
    private List<GameObject> balles = new List<GameObject>();

    private InputAction lacherAction;
    private InputAction suivanteAction;
    private InputAction precedenteAction;

    void Awake()
    {
        graviteInitiale = Physics.gravity;

        // On mémorise la taille et la position de chaque planète posée sur la table
        taillesDeBase = new Vector3[planetes.Length];
        positionsDeBase = new Vector3[planetes.Length];
        for (int i = 0; i < planetes.Length; i++)
        {
            taillesDeBase[i] = planetes[i].localScale;
            positionsDeBase[i] = planetes[i].position;
        }
    }

    void Start()
    {
        // Actions du New Input System (asset d'actions du projet)
        lacherAction = InputSystem.actions.FindAction("Jump");          // Espace
        suivanteAction = InputSystem.actions.FindAction("Next");        // touche 2
        precedenteAction = InputSystem.actions.FindAction("Previous");  // touche 1

        ChangerPlanete(0);
    }

    void Update()
    {
        if (lacherAction.WasPressedThisFrame())
        {
            LacherBalle();
        }
        if (suivanteAction.WasPressedThisFrame())
        {
            ChangerPlanete((indexPlanete + 1) % noms.Length);
        }
        if (precedenteAction.WasPressedThisFrame())
        {
            ChangerPlanete((indexPlanete + noms.Length - 1) % noms.Length);
        }
    }

    public void ChangerPlanete(int index)
    {
        indexPlanete = index;

        // La gravité de toute la simulation physique change
        Physics.gravity = new Vector3(0, -gravites[index], 0);

        // Transformations : la planète choisie grossit et se soulève au-dessus de son socle
        for (int i = 0; i < planetes.Length; i++)
        {
            if (i == index)
            {
                planetes[i].localScale = taillesDeBase[i] * 1.3f;
                planetes[i].position = positionsDeBase[i] + new Vector3(0, 0.25f, 0);
            }
            else
            {
                planetes[i].localScale = taillesDeBase[i];
                planetes[i].position = positionsDeBase[i];
            }
        }

        interfaceGravite.AfficherPlanete(noms[index], gravites[index], index);
        Debug.Log("Planète : " + noms[index] + " (g = " + gravites[index] + " m/s²)");
    }

    public void LacherBalle()
    {
        // On retire de la liste les balles déjà détruites (ramassées par le robot)
        balles.RemoveAll(b => b == null);

        // Trop de balles : on détruit la plus ancienne
        if (balles.Count >= nombreMaxBalles)
        {
            Destroy(balles[0]);
            balles.RemoveAt(0);
        }

        GameObject nouvelleBalle = Instantiate(prefabBalle, pointDeLacher.position, Quaternion.identity);
        nouvelleBalle.GetComponent<Balle>().gestion = this;
        balles.Add(nouvelleBalle);
    }

    // Appelée par la balle quand elle traverse le capteur (trigger)
    public void BallePasseCapteur(float temps)
    {
        // Le capteur détecte le bas de la balle : on retire son rayon (0.25)
        float hauteur = pointDeLacher.position.y - 0.25f - capteur.position.y;
        float theorie = Mathf.Sqrt(2f * hauteur / gravites[indexPlanete]);
        interfaceGravite.AfficherCapteur(temps, theorie);
    }

    // Appelée par la balle quand elle touche la table (collision)
    public void BalleAtterrie(Balle balle, float temps, float hauteurContact)
    {
        // Distance parcourue : du bas de la balle au départ jusqu'au point de contact (0.25 = rayon)
        float hauteur = pointDeLacher.position.y - 0.25f - hauteurContact;
        float theorie = Mathf.Sqrt(2f * hauteur / gravites[indexPlanete]);
        interfaceGravite.AfficherTemps(temps, theorie);
        robot.AjouterBalle(balle.transform);
    }

    void OnDestroy()
    {
        // On remet la gravité normale à la fin (sinon elle reste modifiée dans l'éditeur)
        Physics.gravity = graviteInitiale;
    }
}
