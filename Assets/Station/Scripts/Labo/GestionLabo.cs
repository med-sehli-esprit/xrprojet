using System;
using UnityEngine;

// Les 5 expériences du laboratoire (Orbites = le pont, nom historique)
public enum Experience { Gravite = 0, Orbites = 1, Amarrage = 2, Temps = 3, Circuit = 4 }

// Gestionnaire central du laboratoire (chapitre 2 : communication entre scripts).
// Il garde l'état des expériences et prévient les autres scripts par des événements C#.
public class GestionLabo : MonoBehaviour
{
    public static GestionLabo Instance { get; private set; }

    [SerializeField] private InterfaceLabo interfaceLabo;
    [SerializeField] private Transform[] pointsExperiences = new Transform[5]; // où le robot guide le joueur
    [SerializeField] private Transform pointSas;                               // étape 2 de l'amarrage
    [SerializeField] private AudioSource sourceSucces;

    public static readonly string[] NomsExperiences =
        { "Gravité et lancer", "Construire un pont", "Amarrage et sas", "Dilatation du temps", "Circuit électrique" };

    private readonly bool[] terminees = new bool[NomsExperiences.Length];

    public bool NavetteAmarree { get; private set; }
    public InterfaceLabo Interface => interfaceLabo;

    // Les abonnés (robot, sas, interface) réagissent sans que GestionLabo les connaisse
    public event Action<Experience> ExperienceTerminee;
    public event Action NavetteAmarreeEvent;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        interfaceLabo.MajObjectifs(terminees);
        interfaceLabo.Message("Bienvenue dans le laboratoire. Approchez une expérience (H : le robot vous guide).", 6f);
    }

    public bool EstTerminee(Experience e) => terminees[(int)e];
    public void ReafficherObjectifsPhysiques()
    {
        if (interfaceLabo != null) interfaceLabo.AfficherObjectifsPhysiques(terminees);
    }

    public void Terminer(Experience e)
    {
        if (terminees[(int)e]) return;
        terminees[(int)e] = true;
        interfaceLabo.MajObjectifs(terminees);
        interfaceLabo.Message("Expérience réussie : " + NomsExperiences[(int)e] + " !", 5f);
        if (sourceSucces != null) sourceSucces.Play();
        ExperienceTerminee?.Invoke(e);

        if (Array.TrueForAll(terminees, t => t))
            interfaceLabo.Message("Bravo ! Toutes les expériences du laboratoire sont terminées.", 8f);
    }

    public void SignalerAmarrage()
    {
        NavetteAmarree = true;
        NavetteAmarreeEvent?.Invoke();
    }

    // Prochaine expérience non terminée (pour le robot guide), null si tout est fini
    public Transform ProchainPoint(out string nom)
    {
        for (int i = 0; i < terminees.Length; i++)
        {
            if (!terminees[i])
            {
                // L'amarrage commence au poste de pilotage, puis le sas une fois la navette amarrée
                nom = NomsExperiences[i];
                if (i == (int)Experience.Amarrage && NavetteAmarree) return pointSas;
                return pointsExperiences[i];
            }
        }
        nom = "";
        return null;
    }
}
