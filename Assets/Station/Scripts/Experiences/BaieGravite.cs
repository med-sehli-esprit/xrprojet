using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Une chambre de gravité (Terre, Lune, Mars, Jupiter) de l'expérience 1.
// Affiche son panneau (UI Toolkit en espace monde) et reçoit les mesures des lancers.
[RequireComponent(typeof(ZoneGravite))]
public class BaieGravite : MonoBehaviour
{
    [SerializeField] private UIDocument panneau;
    [SerializeField] private Color couleur = Color.cyan;

    // Chambres déjà testées : l'expérience est réussie quand les 4 ont reçu un lancer
    private static readonly HashSet<BaieGravite> testees = new HashSet<BaieGravite>();
    private const int NombreBaies = 4;

    private ZoneGravite zone;
    private Label labelMesure;

    void Awake()
    {
        zone = GetComponent<ZoneGravite>();
        testees.Clear();
    }

    void Start()
    {
        if (panneau == null) return;
        VisualElement root = panneau.rootVisualElement;
        root.Q<Label>("titre").text = zone.NomZone.ToUpper();
        root.Q<Label>("valeur").text = $"g = {zone.Gravite:F2} m/s²";
        root.Q<Label>("titre").style.color = couleur;
        labelMesure = root.Q<Label>("mesure");
        labelMesure.text = "Lancez une balle ici";
    }

    public void EnregistrerLancer(float tMesure, float tTheorie, float rMesure, float rTheorie, float hMax)
    {
        float ecart = Mathf.Abs(tMesure - tTheorie) / tTheorie * 100f;
        string texte =
            $"Temps de vol : {tMesure:F2} s   (théorie {tTheorie:F2} s)\n" +
            $"Distance : {rMesure:F1} m   (théorie {rTheorie:F1} m)\n" +
            $"Hauteur max : {hMax:F1} m      Écart : {ecart:F1} %";
        GestionLabo.Instance.Interface.AfficherResultat($"Lancer — {zone.NomZone} (g = {zone.Gravite:F2} m/s²)", texte);

        if (labelMesure != null) labelMesure.text = $"Vol : {tMesure:F1} s   {rMesure:F1} m";

        testees.Add(this);
        int reste = NombreBaies - testees.Count;
        if (reste > 0)
            GestionLabo.Instance.Interface.Message($"Chambre testée. Encore {reste} chambre(s) pour comparer les gravités.", 3f);
        else
            GestionLabo.Instance.Terminer(Experience.Gravite);
    }
}
