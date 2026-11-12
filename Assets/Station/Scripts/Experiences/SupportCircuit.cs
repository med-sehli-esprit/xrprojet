using UnityEngine;

// Supports devant la plaque du circuit : on y prend une pile, une lampe, un interrupteur ou un fil.
// La console rouge démonte tout le circuit.
public class SupportCircuit : Interactable
{
    [SerializeField] private CircuitElectrique circuit;
    [SerializeField] private Composant composant;      // Aucun = console de démontage
    [SerializeField] private AudioSource son;

    public override string Invite => composant == Composant.Aucun
        ? "E : démonter le circuit (recommencer)"
        : "E : prendre " + CircuitElectrique.NomComposant(composant);

    public override void Interagir(JoueurInteraction joueur)
    {
        if (composant == Composant.Aucun) circuit.Demonter();
        else circuit.PrendreComposant(joueur, composant);
        if (son != null) son.Play();
    }
}
