using UnityEngine;
using UnityEngine.UIElements;

// Écran de décor du laboratoire : affiche un titre et deux lignes (UI Toolkit en espace monde).
// La deuxième ligne peut afficher l'heure de la station qui défile.
[RequireComponent(typeof(UIDocument))]
public class EcranTexte : MonoBehaviour
{
    [SerializeField] private string titre = "STATION";
    [SerializeField] private string ligne1 = "";
    [SerializeField] private string ligne2 = "";
    [SerializeField] private bool horloge;

    private Label labelLigne2;

    void Start()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        root.Q<Label>("titre").text = titre;
        root.Q<Label>("valeur").text = ligne1;
        labelLigne2 = root.Q<Label>("mesure");
        labelLigne2.text = ligne2;
    }

    void Update()
    {
        if (horloge)
            labelLigne2.text = "Temps de mission : " + System.TimeSpan.FromSeconds(Time.time + 4 * 3600 + 1234).ToString(@"hh\:mm\:ss");
    }
}
