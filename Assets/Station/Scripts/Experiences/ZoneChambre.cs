using System.Collections.Generic;
using UnityEngine;

// L'intérieur d'une chambre de gravité (Trigger). Une balle qui en sort est rangée tout de suite par le robot.
[RequireComponent(typeof(BoxCollider))]
public class ZoneChambre : MonoBehaviour
{
    private static readonly List<ZoneChambre> chambres = new List<ZoneChambre>();
    private BoxCollider boite;

    void Awake()
    {
        boite = GetComponent<BoxCollider>();
        boite.isTrigger = true;
    }

    void OnEnable() { chambres.Add(this); }
    void OnDisable() { chambres.Remove(this); }

    public static bool Contient(Vector3 p)
    {
        foreach (ZoneChambre c in chambres)
            if (c.boite.bounds.Contains(p)) return true;
        return false;
    }
}
