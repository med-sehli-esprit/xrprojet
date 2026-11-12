using System.Collections.Generic;
using UnityEngine;

// La balle de l'expérience 1 : tenue dans la main, lancée avec AddForce (Impulse),
// puis mesurée à l'impact (OnCollisionEnter) et comparée à la théorie.
[RequireComponent(typeof(Rigidbody))]
public class BalleLancer : MonoBehaviour, ILancable
{
    [SerializeField] private float vitesseMin = 2f;
    [SerializeField] private float vitesseMax = 11f;
    [SerializeField] private float angleSupplementaire = 12f;   // on lance un peu au-dessus du viseur
    [SerializeField] private LayerMask masqueCollision = ~0;    // décors (pas le joueur)
    [SerializeField] private AudioSource sonImpact;

    // Toutes les balles de la scène : le robot les cherche pour ranger
    public static readonly List<BalleLancer> Toutes = new List<BalleLancer>();

    public Transform Transform => this == null ? null : transform;
    public string InviteTenue => "Clic maintenu : viser et lancer     E : poser la balle";
    public bool Tenue { get; private set; }
    public bool Reservee { get; set; }            // le robot vient la chercher
    public bool Libre => !Tenue && !rb.isKinematic;
    public bool DansChambre => ZoneChambre.Contient(transform.position);
    public bool AuRepos => !Tenue && !rb.isKinematic && tempsRepos > 0.6f;

    private Rigidbody rb;
    private Collider col;
    private Collider colJoueur;
    private float tempsRepos;

    // Mesure du vol
    private bool enVol;
    private float t0;
    private Vector3 p0, v0;
    private ZoneGravite zoneLancer;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        col = GetComponent<Collider>();
    }

    void OnEnable() { Toutes.Add(this); }
    void OnDisable() { Toutes.Remove(this); }

    void Update()
    {
        if (!Tenue && !rb.isKinematic && rb.linearVelocity.sqrMagnitude < 0.09f) tempsRepos += Time.deltaTime;
        else tempsRepos = 0f;
    }

    // Dans la main : plus de physique, la balle suit l'os de la main
    public void Prendre(Transform main, Collider joueur)
    {
        Tenue = true;
        colJoueur = joueur;
        rb.isKinematic = true;
        col.enabled = false;
        transform.SetParent(main, false);
        transform.localPosition = new Vector3(0f, 0.09f, 0.04f);
    }

    public Vector3 VitesseLancer(float puissance, Transform camera)
    {
        Vector3 dir = Quaternion.AngleAxis(-angleSupplementaire, camera.right) * camera.forward;
        return dir.normalized * Mathf.Lerp(vitesseMin, vitesseMax, puissance);
    }

    public string InfoLancer(Vector3 v)
    {
        float angle = Mathf.Atan2(v.y, new Vector2(v.x, v.z).magnitude) * Mathf.Rad2Deg;
        ZoneGravite z = ZoneGravite.ZoneEn(transform.position);
        string lieu = z != null ? z.NomZone : "Station";
        return $"v = {v.magnitude:F1} m/s   angle = {angle:F0}°   g = {ZoneGravite.GraviteEn(transform.position):F2} m/s² ({lieu})";
    }

    // Même calcul que la physique : on avance pas à pas avec la gravité de la zone
    public int Predire(Vector3 vitesse, Vector3[] points)
    {
        Vector3 p = transform.position;
        Vector3 v = vitesse;
        const float dt = 0.03f;
        points[0] = p;
        for (int i = 1; i < points.Length; i++)
        {
            v += Vector3.down * ZoneGravite.GraviteEn(p) * dt;
            Vector3 suivant = p + v * dt;
            if (Physics.Linecast(p, suivant, out RaycastHit hit, masqueCollision, QueryTriggerInteraction.Ignore))
            {
                points[i] = hit.point;
                return i + 1;
            }
            points[i] = suivant;
            p = suivant;
        }
        return points.Length;
    }

    public void Lancer(Vector3 vitesse)
    {
        Liberer();
        // Impulsion = masse x vitesse : la balle part exactement à la vitesse voulue
        rb.AddForce(vitesse * rb.mass, ForceMode.Impulse);

        enVol = true;
        t0 = Time.time;
        p0 = transform.position;
        v0 = vitesse;
        zoneLancer = ZoneGravite.ZoneEn(p0);
    }

    public void Poser()
    {
        Liberer();
        enVol = false;
    }

    private void Liberer()
    {
        Tenue = false;
        transform.SetParent(null, true);
        rb.isKinematic = false;
        col.enabled = true;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        if (colJoueur != null) Physics.IgnoreCollision(col, colJoueur);   // ne pas toucher la lanceuse
    }

    // Le robot l'attrape avec sa pince
    public void EtreRamassee(Transform pince)
    {
        enVol = false;
        Tenue = true;
        rb.isKinematic = true;
        col.enabled = false;
        transform.SetParent(pince, false);
        transform.localPosition = Vector3.zero;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (sonImpact != null && collision.relativeVelocity.magnitude > 1f)
        {
            sonImpact.volume = Mathf.Clamp01(collision.relativeVelocity.magnitude / 8f);
            sonImpact.Play();
        }

        if (!enVol) return;
        enVol = false;

        // Mesure : temps de vol et portée réels
        float tMesure = Time.time - t0;
        Vector3 p1 = transform.position;
        float porteeMesuree = Vector2.Distance(new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z));

        // Théorie (sans air) : y0 + vy.t - g.t²/2 = y1  =>  t = (vy + racine(vy² + 2g(y0 - y1))) / g
        float g = zoneLancer != null ? zoneLancer.Gravite : ZoneGravite.GraviteStation;
        float vy = v0.y;
        float h = p0.y - p1.y;
        float tTheorie = (vy + Mathf.Sqrt(Mathf.Max(0f, vy * vy + 2f * g * h))) / g;
        float porteeTheorie = new Vector2(v0.x, v0.z).magnitude * tTheorie;
        float hauteurMax = vy > 0f ? (vy * vy) / (2f * g) : 0f;

        BaieGravite baie = zoneLancer != null ? zoneLancer.GetComponent<BaieGravite>() : null;
        if (baie != null)
            baie.EnregistrerLancer(tMesure, tTheorie, porteeMesuree, porteeTheorie, hauteurMax);
    }
}
