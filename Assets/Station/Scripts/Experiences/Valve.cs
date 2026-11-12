using UnityEngine;
using UnityEngine.InputSystem;

// Valve de remise en pression du sas : la scientifique la prend à deux mains (E)
// et la tourne en maintenant le clic. Chaque tour fait entrer de l'air dans le sas.
public class Valve : Interactable, ICommande
{
    [SerializeField] private Sas sas;
    [SerializeField] private Transform roue;            // tourne autour de son axe local Z
    [SerializeField] private Transform pointJoueur;     // où se place la scientifique
    [SerializeField] private float vitesseRotation = 140f;   // degrés / s
    [SerializeField] private float kPaParTour = 25f;
    [SerializeField] private AudioSource sonGrincement;

    private JoueurInteraction joueur;
    private InputAction attackAction;

    public override string Invite => "E : prendre la valve";
    public override bool Disponible => !sas.Pleine;
    public string InviteCommande => "Clic maintenu : tourner la valve     E : lâcher";

    void Start()
    {
        attackAction = InputSystem.actions.FindAction("Attack");
    }

    public override void Interagir(JoueurInteraction j)
    {
        if (!GestionLabo.Instance.NavetteAmarree)
        {
            j.Interface.Message("Valve verrouillée : la navette n'est pas amarrée, le sas est ouvert sur l'espace.", 4f);
            return;
        }
        joueur = j;
        j.CommencerCommande(this);
        j.Motor.Teleport(pointJoueur.position, pointJoueur.rotation);
        j.Cam.Regarder(pointJoueur.eulerAngles.y, 12f);
        j.Cam.Visee = true;
    }

    public void MajCommande()
    {
        bool tourne = attackAction.IsPressed() && !sas.Pleine;
        joueur.Anim.SetTourne(tourne);

        if (tourne)
        {
            float degres = vitesseRotation * Time.deltaTime;
            roue.Rotate(0f, 0f, -degres, Space.Self);
            sas.AjouterAir(kPaParTour * degres / 360f);
            if (!sonGrincement.isPlaying) sonGrincement.Play();
        }
        else if (sonGrincement.isPlaying) sonGrincement.Stop();

        if (sas.Pleine) Quitter();
    }

    public void Quitter()
    {
        if (sonGrincement.isPlaying) sonGrincement.Stop();
        joueur.TerminerCommande();
    }
}
