using System.Collections.Generic;
using UnityEngine;

// Zone où la gravité (et l'air) sont différents : chambre de la Lune, de Mars, sas...
// Le BoxCollider est un Trigger (chapitre 3 : Collision vs Trigger) : on le traverse librement.
[RequireComponent(typeof(BoxCollider))]
public class ZoneGravite : MonoBehaviour
{
    public const float GraviteStation = 9.81f;   // gravité artificielle de la station (anneau en rotation)

    [SerializeField] private string nomZone = "Terre";
    [SerializeField] private float gravite = 9.81f;        // m/s²
    [Range(0f, 1f)]
    [SerializeField] private float facteurAir = 1f;        // 1 = air normal, 0 = vide

    public string NomZone => nomZone;
    public float Gravite => gravite;
    public float FacteurAir { get => facteurAir; set => facteurAir = Mathf.Clamp01(value); }

    private static readonly List<ZoneGravite> zones = new List<ZoneGravite>();
    private BoxCollider boite;

    void Awake()
    {
        boite = GetComponent<BoxCollider>();
        boite.isTrigger = true;
    }

    void OnEnable() { zones.Add(this); }
    void OnDisable() { zones.Remove(this); }

    public bool Contient(Vector3 p) => boite.bounds.Contains(p);

    // Zone qui contient ce point (null = station : 9,81 m/s² et air normal)
    public static ZoneGravite ZoneEn(Vector3 p)
    {
        for (int i = 0; i < zones.Count; i++)
            if (zones[i].Contient(p)) return zones[i];
        return null;
    }

    public static float GraviteEn(Vector3 p)
    {
        ZoneGravite z = ZoneEn(p);
        return z != null ? z.gravite : GraviteStation;
    }

    public static float AirEn(Vector3 p)
    {
        ZoneGravite z = ZoneEn(p);
        return z != null ? z.facteurAir : 1f;
    }
}
