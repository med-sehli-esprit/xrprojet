using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Pilotage de la navette pour l'amarrage (expérience 3, partie 1).
// Q/D : rotation (roulis) avec AddTorque, Z/S : poussée avec AddForce (chapitre 3, FixedUpdate).
// Pour s'amarrer il faut tourner à la MÊME vitesse que le module (Δω ≈ 0) et arriver lentement (< 0,5 m/s).
[RequireComponent(typeof(Rigidbody))]
public class NavetteControle : MonoBehaviour, ICommande
{
    [SerializeField] private ModuleRotatif module;
    [SerializeField] private Transform portNavette;        // avant de la navette
    [SerializeField] private Transform portModule;         // anneau d'amarrage du module
    [SerializeField] private Camera cameraCockpit;
    [SerializeField] private Camera cameraPrincipale;
    [SerializeField] private InterfaceLabo interfaceLabo;
    [SerializeField] private float accelerationRoulis = 18f;   // degrés / s²
    [SerializeField] private float accelerationPoussee = 0.5f; // m / s²
    [SerializeField] private float toleranceOmega = 3f;        // degrés / s
    [SerializeField] private float vitesseMaxAmarrage = 0.8f;  // m / s
    [SerializeField] private float vitesseMaxNavette = 1.5f;   // limiteur de vitesse
    [SerializeField] private ZoneConsigne consignes;

    [Header("Sons")]
    [SerializeField] private AudioSource sonMoteur;
    [SerializeField] private AudioSource sonAlarme;
    [SerializeField] private AudioSource sonChoc;
    [SerializeField] private AudioSource sonAmarrage;
    [SerializeField] private AudioSource musique;               // "No Time For Caution", à partir de 1:45
    [SerializeField] private float debutMusique = 105f;

    public string InviteCommande => actif ? "Q / D : rotation     Z / S : avancer / freiner     E : quitter le cockpit" : "";

    private Rigidbody rb;
    private InputAction moveAction;
    private JoueurInteraction joueur;
    private Vector2 entree;
    private bool actif;
    private Vector3 positionDepart;
    private Quaternion rotationDepart;
    private Coroutine fondu;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.linearDamping = 0f;
        rb.angularDamping = 0f;
        // Seuls l'avance (z) et le roulis (rotation autour de z) sont libres
        rb.constraints = RigidbodyConstraints.FreezePositionX | RigidbodyConstraints.FreezePositionY |
                         RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
        positionDepart = transform.position;
        rotationDepart = transform.rotation;
        cameraCockpit.enabled = false;
        cameraCockpit.GetComponent<AudioListener>().enabled = false;
    }

    void Start()
    {
        moveAction = InputSystem.actions.FindAction("Move");
    }

    public void Commencer(JoueurInteraction j)
    {
        joueur = j;
        Reinitialiser();
        actif = true;
        ChangerCamera(true);
        interfaceLabo.AfficherHudAmarrage(true);
        if (consignes != null) consignes.Afficher();

        sonMoteur.Play();
        musique.time = debutMusique;
        musique.volume = 0f;
        musique.Play();
        Fondu(0.9f, 3f);
    }

    public void MajCommande()
    {
        entree = actif ? moveAction.ReadValue<Vector2>() : Vector2.zero;
        if (actif) AfficherHud();
    }

    void FixedUpdate()
    {
        if (!actif) return;

        // Roulis : D = tourner dans le sens du module, Q = sens inverse
        rb.AddTorque(Vector3.forward * (entree.x * accelerationRoulis * Mathf.Deg2Rad), ForceMode.Acceleration);
        // Aide au pilotage : quand la rotation est presque égale, on la verrouille sur celle du module
        if (Mathf.Abs(entree.x) < 0.1f && Mathf.Abs(DeltaOmega()) < toleranceOmega * 0.6f)
            rb.angularVelocity = new Vector3(0f, 0f, module.Omega * Mathf.Deg2Rad);

        // Poussée le long de l'axe d'approche (avec un limiteur de vitesse)
        float vz = rb.linearVelocity.z;
        if (!(entree.y > 0f && vz > vitesseMaxNavette) && !(entree.y < 0f && vz < -vitesseMaxNavette))
            rb.AddForce(Vector3.forward * (entree.y * accelerationPoussee), ForceMode.Acceleration);

        sonMoteur.pitch = 0.8f + 0.5f * Mathf.Abs(entree.y) + 0.2f * Mathf.Abs(entree.x);

        float distance = Distance();
        float vitesse = rb.linearVelocity.z;
        bool danger = distance < 8f && vitesse > vitesseMaxAmarrage;
        if (danger && !sonAlarme.isPlaying) sonAlarme.Play();
        if (!danger && sonAlarme.isPlaying) sonAlarme.Stop();

        // Contact avec l'anneau d'amarrage
        if (distance <= 0.05f)
        {
            if (Mathf.Abs(DeltaOmega()) < toleranceOmega && vitesse < vitesseMaxAmarrage) StartCoroutine(Reussir());
            else Choc();
        }
    }

    private float Distance() => portModule.position.z - portNavette.position.z;
    private float OmegaNavette() => rb.angularVelocity.z * Mathf.Rad2Deg;
    private float DeltaOmega() => OmegaNavette() - module.Omega;

    private void AfficherHud()
    {
        float d = Mathf.Max(0f, Distance());
        float v = rb.linearVelocity.z;
        float dw = DeltaOmega();
        bool rotationOk = Mathf.Abs(dw) < toleranceOmega;
        bool vitesseOk = v < vitesseMaxAmarrage;
        bool synchro = Mathf.Abs(dw) < toleranceOmega * 0.6f;
        interfaceLabo.MajHudAmarrage(d, v, OmegaNavette(), module.Omega, dw, rotationOk, vitesseOk, synchro);
    }

    private void Choc()
    {
        sonChoc.Play();
        sonAlarme.Stop();
        // Rebond : la navette repart en arrière et se met à tourner de travers
        rb.linearVelocity = new Vector3(0f, 0f, -1.2f);
        rb.angularVelocity = new Vector3(0f, 0f, Random.Range(-0.6f, 0.6f));
        StartCoroutine(Secousse(0.5f, 0.25f));
        float dw = DeltaOmega();
        interfaceLabo.Message($"CHOC ! La navette ne tournait pas comme le module (Δω = {dw:F1} °/s) ou arrivait trop vite. Réessayez.", 4f);
    }

    private IEnumerator Reussir()
    {
        actif = false;
        sonAlarme.Stop();
        sonMoteur.Stop();
        sonAmarrage.Play();
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        transform.SetParent(module.transform, true);   // la navette tourne maintenant avec le module

        interfaceLabo.Message("AMARRAGE RÉUSSI ! La navette est amarrée au sas du laboratoire.", 6f);
        GestionLabo.Instance.SignalerAmarrage();
        yield return new WaitForSeconds(5f);
        Retour();
        interfaceLabo.Message("Allez au sas : tournez la valve pour remettre la pression.", 6f);
    }

    public void Quitter()
    {
        Retour();
    }

    private void Retour()
    {
        actif = false;
        sonMoteur.Stop();
        sonAlarme.Stop();
        Fondu(0f, 2.5f);
        ChangerCamera(false);
        interfaceLabo.AfficherHudAmarrage(false);
        if (consignes != null) consignes.Cacher();
        if (!GestionLabo.Instance.NavetteAmarree) Reinitialiser();
        joueur.TerminerCommande();
    }

    private void Reinitialiser()
    {
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.position = positionDepart;
        rb.rotation = rotationDepart;
        transform.SetPositionAndRotation(positionDepart, rotationDepart);
    }

    private void ChangerCamera(bool cockpit)
    {
        cameraCockpit.enabled = cockpit;
        cameraCockpit.GetComponent<AudioListener>().enabled = cockpit;
        cameraPrincipale.enabled = !cockpit;
        cameraPrincipale.GetComponent<AudioListener>().enabled = !cockpit;
    }

    private void Fondu(float volumeFinal, float duree)
    {
        if (fondu != null) StopCoroutine(fondu);
        fondu = StartCoroutine(FonduMusique(volumeFinal, duree));
    }

    private IEnumerator FonduMusique(float volumeFinal, float duree)
    {
        float depart = musique.volume;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            musique.volume = Mathf.Lerp(depart, volumeFinal, t / duree);
            yield return null;
        }
        musique.volume = volumeFinal;
        if (volumeFinal <= 0f) musique.Stop();
    }

    private IEnumerator Secousse(float duree, float force)
    {
        Transform cam = cameraCockpit.transform;
        Vector3 origine = cam.localPosition;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            cam.localPosition = origine + Random.insideUnitSphere * force * (1f - t / duree);
            yield return null;
        }
        cam.localPosition = origine;
    }
}
