using System.Collections.Generic;
using UnityEngine;

// Objet que le robot ARC-7 vient ranger (masses tombées, morceaux du pont cassé...).
// Ajouté par script (AddComponent) au moment où l'objet est créé ou tombe.
[RequireComponent(typeof(Rigidbody))]
public class ObjetARanger : MonoBehaviour
{
    // Tous les objets à ranger de la scène : le robot parcourt cette liste
    public static readonly List<ObjetARanger> Tous = new List<ObjetARanger>();

    public bool Reservee { get; set; }          // le robot vient le chercher
    public bool Porte { get; private set; }      // déjà dans la pince
    public bool Forcer { get; set; }             // à ranger même s'il n'est pas au sol (pont effondré)

    private Rigidbody rb;

    void Awake() { rb = GetComponent<Rigidbody>(); }
    void OnEnable() { Tous.Add(this); }
    void OnDisable() { Tous.Remove(this); }

    // Au repos, libre, et tombé par terre (ou rangement forcé)
    public bool ARanger =>
        !Porte && !rb.isKinematic && rb.linearVelocity.magnitude < 0.3f &&
        (Forcer || transform.position.y < 0.5f);

    public void EtreRamasse(Transform pince)
    {
        Porte = true;
        rb.isKinematic = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
        transform.SetParent(pince, true);
        transform.localScale *= 0.6f;     // plus compact dans la pince
        transform.position = pince.position;
    }
}
