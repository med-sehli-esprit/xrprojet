using UnityEngine;

// Poste de pilotage du laboratoire : E pour prendre les commandes de la navette.
public class PostePilotage : Interactable
{
    [SerializeField] private NavetteControle navette;

    public override string Invite => "E : piloter la navette (amarrage)";
    public override bool Disponible => !GestionLabo.Instance.NavetteAmarree;

    public override void Interagir(JoueurInteraction joueur)
    {
        joueur.CommencerCommande(navette);
        navette.Commencer(joueur);
    }
}
