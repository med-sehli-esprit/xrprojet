using UnityEngine;
using UnityEngine.UIElements;

// Le sas (expérience 3, partie 2) : il est dans le vide tant qu'on n'a pas remis la pression.
// Observations dans le vide : ballon gonflé (loi de Boyle P.V = constante), eau qui bout à 20 °C,
// plume et marteau qui tombent ensemble, porte bloquée par la force F = ΔP x A.
[RequireComponent(typeof(ZoneGravite))]
public class Sas : MonoBehaviour
{
    public const float PressionAtmosphere = 101.3f;   // kPa
    private const float PressionVapeurEau20 = 2.34f;  // kPa : sous cette pression, l'eau bout à 20 °C
    private const float PressionFermetureBallon = 15f; // le ballon a été fermé à 15 kPa avec le volume V0

    [SerializeField] private float pressionInitiale = 1f;  // kPa (presque le vide)
    [SerializeField] private float surfacePorte = 2f;      // m²
    [SerializeField] private Transform ballon;
    [SerializeField] private ParticleSystem bulles;
    [SerializeField] private Transform aiguilleManometre;
    [SerializeField] private Animator porte;               // paramètre Bool "IsOpen" (animation enregistrée)
    [SerializeField] private UIDocument panneau;
    [SerializeField] private Renderer voyantNavette;
    [SerializeField] private Material materiauVoyantRouge;
    [SerializeField] private Material materiauVoyantVert;
    [SerializeField] private AudioSource sonPorte;
    [SerializeField] private AudioSource sonAir;
    [SerializeField] private Light lumiereSas;           // rouge dans le vide, blanche avec l'air

    private static readonly int IsOpenHash = Animator.StringToHash("IsOpen");

    public float Pression { get; private set; }
    public bool PorteOuverte { get; private set; }
    public bool Pleine => Pression >= PressionAtmosphere - 0.05f;

    private ZoneGravite zone;
    private Vector3 echelleBallon;
    private float debitRecent;
    private Label lPression, lBallon, lEau, lPorte, lNavette;

    void Awake()
    {
        zone = GetComponent<ZoneGravite>();
        Pression = pressionInitiale;
        echelleBallon = ballon.localScale;
    }

    void Start()
    {
        VisualElement root = panneau.rootVisualElement;
        lPression = root.Q<Label>("sas-pression");
        lBallon = root.Q<Label>("sas-ballon");
        lEau = root.Q<Label>("sas-eau");
        lPorte = root.Q<Label>("sas-porte");
        lNavette = root.Q<Label>("sas-navette");
        GestionLabo.Instance.NavetteAmarreeEvent += OnNavetteAmarree;
        voyantNavette.sharedMaterial = materiauVoyantRouge;
    }

    void OnDestroy()
    {
        if (GestionLabo.Instance != null) GestionLabo.Instance.NavetteAmarreeEvent -= OnNavetteAmarree;
    }

    private void OnNavetteAmarree()
    {
        voyantNavette.sharedMaterial = materiauVoyantVert;
    }

    // Appelé par la valve : renvoie faux si on ne peut pas remettre l'air
    public bool AjouterAir(float kPa)
    {
        if (!GestionLabo.Instance.NavetteAmarree) return false;
        Pression = Mathf.Min(PressionAtmosphere, Pression + kPa);
        debitRecent = kPa / Mathf.Max(Time.deltaTime, 0.001f);
        return true;
    }

    void Update()
    {
        // Air dans le sas : 0 = vide, 1 = air normal (frottement de la plume)
        zone.FacteurAir = Pression / PressionAtmosphere;

        // Loi de Boyle : P.V = constante  =>  V = V0 . P0 / P, et le rayon varie comme la racine cubique
        float volumeRelatif = PressionFermetureBallon / Pression;
        float rayonRelatif = Mathf.Clamp(Mathf.Pow(volumeRelatif, 1f / 3f), 0.45f, 2.4f);
        ballon.localScale = Vector3.Lerp(ballon.localScale, echelleBallon * rayonRelatif, 5f * Time.deltaTime);

        // L'eau bout quand la pression est sous la pression de vapeur saturante (2,34 kPa à 20 °C)
        bool ebullition = Pression < PressionVapeurEau20;
        var emission = bulles.emission;
        emission.enabled = ebullition;

        // Manomètre : 0 kPa à gauche, 101 kPa à droite
        aiguilleManometre.localRotation = Quaternion.Euler(0f, 0f, 120f - 240f * Pression / PressionAtmosphere);

        // Son de l'air qui entre
        sonAir.volume = Mathf.Lerp(sonAir.volume, Mathf.Clamp01(debitRecent / 20f), 6f * Time.deltaTime);
        debitRecent = Mathf.MoveTowards(debitRecent, 0f, 60f * Time.deltaTime);
        if (sonAir.volume > 0.02f && !sonAir.isPlaying) sonAir.Play();
        if (sonAir.volume <= 0.02f && sonAir.isPlaying) sonAir.Stop();

        // Éclairage d'alerte : rouge tant que le sas est vide
        lumiereSas.color = Color.Lerp(new Color(1f, 0.2f, 0.15f), new Color(1f, 0.92f, 0.85f), Pression / PressionAtmosphere);

        // Force sur la porte : F = ΔP x A
        float deltaP = PressionAtmosphere - Pression;
        float force = deltaP * 1000f * surfacePorte;
        if (!PorteOuverte && Pleine && GestionLabo.Instance.NavetteAmarree)
        {
            PorteOuverte = true;
            porte.SetBool(IsOpenHash, true);
            sonPorte.Play();
            GestionLabo.Instance.Interface.Message("Pression égalisée : ΔP ≈ 0, la porte du sas s'ouvre. Entrez dans le sas.", 5f);
        }

        // Panneau du sas
        lPression.text = $"{Pression:F1} kPa";
        lPorte.text = PorteOuverte ? "Porte OUVERTE" : $"Porte bloquée : {force:N0} N";
        lBallon.text = $"Ballon : volume × {volumeRelatif:F1}  (P × V = constante)";
        lEau.text = ebullition ? "Eau : elle BOUT à 20 °C !" : "Eau : calme";
        lNavette.text = GestionLabo.Instance.NavetteAmarree ? "Navette amarrée ✔" : "Navette NON amarrée";
    }

    // La scientifique entre dans le sas : l'expérience 3 est terminée
    void OnTriggerEnter(Collider other)
    {
        if (PorteOuverte && other.CompareTag("Player"))
            GestionLabo.Instance.Terminer(Experience.Amarrage);
    }
}
