using UnityEngine;

// Satellite de l'expérience 2 : la seule force est l'attraction de la planète
// F = G·M·m / r²  (appliquée avec AddForce dans FixedUpdate, gravité de Unity désactivée).
[RequireComponent(typeof(Rigidbody))]
public class Satellite : MonoBehaviour, ILancable
{
    public enum Resultat { EnVol, Orbite, Crash, Fuite }

    private TableOrbite table;
    private Rigidbody rb;
    private bool lance;
    private float angleParcouru;
    private Vector3 radialPrecedent;

    public Transform Transform => this == null ? null : transform;
    public string InviteTenue => "Visez avec la souris (direction)     Clic maintenu : vitesse     E : reposer";
    public Resultat Etat { get; private set; } = Resultat.EnVol;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.useGravity = false;
        rb.isKinematic = true;
    }

    public void Initialiser(TableOrbite t)
    {
        table = t;
    }

    // Direction = où regarde la caméra, ramenée dans le plan de l'orbite (horizontal)
    public Vector3 VitesseLancer(float puissance, Transform camera)
    {
        Vector3 dir = camera.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) dir = camera.up;
        return dir.normalized * Mathf.Lerp(0.1f, table.VitesseMax, puissance);
    }

    public string InfoLancer(Vector3 v)
    {
        float r = table.Distance(transform.position);
        return $"v = {v.magnitude:F2}   v orbitale √(GM/r) = {table.VitesseOrbitale(r):F2}   v libération = {table.VitesseLiberation(r):F2}";
    }

    // Prédiction : même loi F = GMm/r², intégrée pas à pas
    public int Predire(Vector3 vitesse, Vector3[] points)
    {
        Vector3 p = transform.position;
        Vector3 v = vitesse;
        const float dt = 0.04f;
        points[0] = p;
        for (int i = 1; i < points.Length; i++)
        {
            v += table.Acceleration(p) * dt;
            p += v * dt;
            points[i] = p;
            float r = table.Distance(p);
            if (r < table.RayonPlanete || r > table.RayonMax) return i + 1;
        }
        return points.Length;
    }

    public void Lancer(Vector3 vitesse)
    {
        rb.isKinematic = false;
        rb.linearVelocity = Vector3.zero;
        rb.AddForce(vitesse * rb.mass, ForceMode.Impulse);   // impulsion = m.v
        lance = true;
        angleParcouru = 0f;
        radialPrecedent = transform.position - table.Centre;
        table.SatelliteLance(this, vitesse.magnitude);
    }

    public void Poser()
    {
        table.SatelliteRepose(this);
    }

    void FixedUpdate()
    {
        if (!lance || rb.isKinematic) return;

        // Attraction vers le centre de la planète : F = G.M.m / r²
        // (elle continue après la réussite : le satellite reste en orbite)
        rb.AddForce(table.Acceleration(rb.position) * rb.mass, ForceMode.Force);
        if (Etat != Resultat.EnVol) return;

        // Angle parcouru autour de la planète : un tour complet = orbite réussie
        Vector3 radial = rb.position - table.Centre;
        angleParcouru += Vector3.SignedAngle(radialPrecedent, radial, Vector3.up);
        radialPrecedent = radial;

        if (radial.magnitude > table.RayonMax) Terminer(Resultat.Fuite);
        else if (Mathf.Abs(angleParcouru) >= 360f) Terminer(Resultat.Orbite);
    }

    void OnCollisionEnter(Collision collision)
    {
        if (lance && Etat == Resultat.EnVol) Terminer(Resultat.Crash);
    }

    private void Terminer(Resultat r)
    {
        Etat = r;
        if (r == Resultat.Crash)
        {
            rb.isKinematic = true;
        }
        table.ResultatSatellite(this, r);
    }
}
