using UnityEngine;

// Les commandes autour du pont : support de poutres (bois / acier), support de masses, console de démontage.
public class SupportPont : Interactable
{
    public enum Type { PoutreBois, PoutreAcier, Masse, Demonter }

    [SerializeField] private ExperiencePont pont;
    [SerializeField] private Type type;
    [SerializeField] private Rigidbody prefabMasse;     // pour le support de masses
    [SerializeField] private AudioSource son;

    public override string Invite
    {
        get
        {
            switch (type)
            {
                case Type.PoutreBois: return "E : prendre une poutre en BOIS";
                case Type.PoutreAcier: return "E : prendre une poutre en ACIER";
                case Type.Masse: return $"E : poser une masse de {prefabMasse.mass:F0} kg sur le pont";
                default: return "E : démonter le pont (recommencer)";
            }
        }
    }

    public override void Interagir(JoueurInteraction joueur)
    {
        switch (type)
        {
            case Type.PoutreBois: pont.PrendrePoutre(joueur, MateriauPoutre.Bois); break;
            case Type.PoutreAcier: pont.PrendrePoutre(joueur, MateriauPoutre.Acier); break;
            case Type.Masse: pont.AjouterMasse(prefabMasse); joueur.Anim.Lancer(); break;
            default: pont.Demonter(); break;
        }
        if (son != null) son.Play();
    }
}
