using UnityEngine;

// Classe de base de tout ce que la scientifique peut utiliser avec E
// (distributeur de balles, valve, joystick, poste de pilotage...).
// Chaque objet décrit son invite et ce qu'il fait : JoueurInteraction ne connaît que cette classe.
public abstract class Interactable : MonoBehaviour
{
    public abstract string Invite { get; }
    public virtual bool Disponible => true;
    public abstract void Interagir(JoueurInteraction joueur);
}

// Une commande prend le contrôle des entrées tant qu'on l'utilise (valve, joystick, navette).
public interface ICommande
{
    string InviteCommande { get; }
    void MajCommande();      // appelé chaque frame par JoueurInteraction
    void Quitter();          // E pour lâcher la commande
}
