using UnityEngine;

// Distributeur de balles (chapitre 2 : instanciation dynamique d'un Prefab).
// E : une nouvelle balle apparaît dans la main de la scientifique.
public class DistributeurBalles : Interactable
{
    [SerializeField] private BalleLancer prefabBalle;
    [SerializeField] private int maxBalles = 8;     // au-delà, la plus ancienne disparaît
    [SerializeField] private AudioSource sonDistributeur;

    private JoueurInteraction dernierJoueur;

    public override string Invite => "E : prendre une balle";
    public override bool Disponible => dernierJoueur == null || !dernierJoueur.Lanceur.Tient;

    public override void Interagir(JoueurInteraction joueur)
    {
        dernierJoueur = joueur;
        if (BalleLancer.Toutes.Count >= maxBalles) Destroy(BalleLancer.Toutes[0].gameObject);

        Transform main = joueur.Anim.MainDroite;
        BalleLancer balle = Instantiate(prefabBalle, main.position, Quaternion.identity);
        balle.Prendre(main, joueur.GetComponent<CharacterController>());
        joueur.Lanceur.Prendre(balle);
        if (sonDistributeur != null) sonDistributeur.Play();
    }
}
