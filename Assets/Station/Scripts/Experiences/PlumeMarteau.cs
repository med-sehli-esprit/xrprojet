using System.Collections;
using UnityEngine;

// Expérience d'Apollo 15 (David Scott, 1971) : plume et marteau lâchés ensemble.
// Dans l'air, la plume freine (Drag) ; dans le vide, les deux arrivent en même temps.
public class PlumeMarteau : Interactable
{
    [SerializeField] private Rigidbody prefabPlume;
    [SerializeField] private Rigidbody prefabMarteau;
    [SerializeField] private Transform pointPlume;
    [SerializeField] private Transform pointMarteau;
    [SerializeField] private float hauteurSol = 0f;          // hauteur du sol sous les points de lâcher
    [SerializeField] private AudioSource sonDeclic;

    private Rigidbody plume, marteau;
    private bool enCours;

    public override string Invite => "E : lâcher la plume et le marteau";
    public override bool Disponible => !enCours;

    public override void Interagir(JoueurInteraction joueur)
    {
        StartCoroutine(Lacher());
    }

    private IEnumerator Lacher()
    {
        enCours = true;
        if (sonDeclic != null) sonDeclic.Play();
        if (plume != null) Destroy(plume.gameObject);
        if (marteau != null) Destroy(marteau.gameObject);

        // Les deux objets apparaissent (Instantiate) et sont lâchés à la même frame physique
        plume = Instantiate(prefabPlume, pointPlume.position, pointPlume.rotation);
        marteau = Instantiate(prefabMarteau, pointMarteau.position, pointMarteau.rotation);
        ObjetChute chutePlume = plume.GetComponent<ObjetChute>();
        ObjetChute chuteMarteau = marteau.GetComponent<ObjetChute>();

        float air = ZoneGravite.AirEn(pointPlume.position);
        float g = ZoneGravite.GraviteEn(pointPlume.position);
        // Hauteur de chute : du bas du marteau jusqu'au sol
        float h = marteau.GetComponent<Collider>().bounds.min.y - hauteurSol;

        float limite = Time.time + 12f;
        while ((!chutePlume.Touche || !chuteMarteau.Touche) && Time.time < limite)
            yield return null;

        float tTheorie = Mathf.Sqrt(2f * h / g);
        string tP = chutePlume.Touche ? chutePlume.TempsChute.ToString("F2") + " s" : "> 12 s";
        string tM = chuteMarteau.Touche ? chuteMarteau.TempsChute.ToString("F2") + " s" : "> 12 s";
        string conclusion = air < 0.05f
            ? "Dans le vide, ils tombent ensemble : la chute ne dépend pas de la masse."
            : "L'air freine la plume (Drag) : elle arrive bien après le marteau.";

        GestionLabo.Instance.Interface.AfficherResultat(
            $"Plume et marteau — air {air * 100f:F0} %",
            $"Marteau : {tM}     Plume : {tP}\nThéorie sans air : t = √(2h/g) = {tTheorie:F2} s\n{conclusion}");
        enCours = false;
    }
}
