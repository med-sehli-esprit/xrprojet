using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

// Interface du laboratoire (chapitre 3 : UI Toolkit, UXML + USS).
// Les autres scripts appellent ses méthodes ; elle ne connaît aucune expérience.
[RequireComponent(typeof(UIDocument))]
public class InterfaceLabo : MonoBehaviour
{
    private Label invite, puissanceInfo, resultatTitre, resultatTexte, message;
    // Écran dégagé : les consignes et résultats sont sur les écrans du labo (panneaux 3D) et dans la bulle du robot.
    // La liste des expériences s'affiche seulement en pause (Échap).
    [SerializeField] private bool textesEcran = false;

    private VisualElement puissance, puissanceRemplissage, resultat, hudAmarrage, cockpit, viseur, pause, listeObjectifs;
    private VisualElement objectifsChimie;
    private Label objectifsTitre;
    private readonly Label[] objectifs = new Label[GestionLabo.NomsExperiences.Length];
    private Label amDistance, amVitesse, amOmegaNavette, amOmegaModule, amDelta, amEtat;
    private VisualElement curseurOmega, remplissageVitesse, consignes;
    private Label consignesTitre, consignesTexte;
    private string consigneActuelle;
    private Coroutine coroutineMessage, coroutineResultat;
    private InputAction pauseAction;
    private bool pauseActive;
    private bool objectifsChimieActifs;

    void OnEnable()
    {
        VisualElement root = GetComponent<UIDocument>().rootVisualElement;
        invite = root.Q<Label>("invite");
        puissance = root.Q("puissance");
        puissanceRemplissage = root.Q("puissance-remplissage");
        puissanceInfo = root.Q<Label>("puissance-info");
        resultat = root.Q("resultat");
        resultatTitre = root.Q<Label>("resultat-titre");
        resultatTexte = root.Q<Label>("resultat-texte");
        message = root.Q<Label>("message");
        hudAmarrage = root.Q("hud-amarrage");
        cockpit = root.Q("cockpit");
        viseur = root.Q("viseur");
        pause = root.Q("pause");
        listeObjectifs = root.Q("objectifs");
        listeObjectifs.style.display = DisplayStyle.Flex;
        objectifsTitre = root.Q<Label>("objectifs-titre");
        for (int i = 0; i < objectifs.Length; i++) objectifs[i] = root.Q<Label>("obj-" + i);
        objectifsChimie = new VisualElement();
        objectifsChimie.name = "objectifs-chimie";
        objectifsChimie.style.display = DisplayStyle.None;
        listeObjectifs.Add(objectifsChimie);
        amDistance = root.Q<Label>("am-distance");
        amVitesse = root.Q<Label>("am-vitesse");
        amOmegaNavette = root.Q<Label>("am-omega-navette");
        amOmegaModule = root.Q<Label>("am-omega-module");
        amDelta = root.Q<Label>("am-delta");
        amEtat = root.Q<Label>("am-etat");
        curseurOmega = root.Q("curseur-omega");
        remplissageVitesse = root.Q("remplissage-vitesse");
        consignes = root.Q("consignes");
        consignesTitre = root.Q<Label>("consignes-titre");
        consignesTexte = root.Q<Label>("consignes-texte");
        consignes.style.display = DisplayStyle.None;

        CacherInvite();
        CacherPuissance();
        resultat.style.display = DisplayStyle.None;
        message.style.display = DisplayStyle.None;
        pause.style.display = DisplayStyle.None;
        AfficherHudAmarrage(false);
    }

    void Start()
    {
        pauseAction = InputSystem.actions.FindAction("Pause");
    }

    void Update()
    {
        // Échap : libère la souris (pause) ou la reprend
        if (pauseAction != null && pauseAction.WasPressedThisFrame())
        {
            bool enPause = UnityEngine.Cursor.lockState == CursorLockMode.Locked;
            UnityEngine.Cursor.lockState = enPause ? CursorLockMode.None : CursorLockMode.Locked;
            UnityEngine.Cursor.visible = enPause;
            Time.timeScale = enPause ? 0f : 1f;
            AudioListener.pause = enPause;
            pause.style.display = enPause ? DisplayStyle.Flex : DisplayStyle.None;
            pauseActive = enPause;
            listeObjectifs.style.display = DisplayStyle.Flex;
        }
    }

    // Textes actuellement visibles : recopies sur le panneau VR (l'interface ecran n'apparait pas dans le casque)
    public string TexteInvite => Visible(invite) ? invite.text : string.Empty;
    public string TexteMessage => Visible(message) ? message.text : string.Empty;
    public string TexteResultat => Visible(resultat) ? resultatTitre.text + "\n" + resultatTexte.text : string.Empty;
    private static bool Visible(VisualElement e) => e != null && e.resolvedStyle.display == DisplayStyle.Flex && e.style.display != DisplayStyle.None;

    public void AfficherInvite(string texte)
    {
        invite.text = texte;
        invite.style.display = string.IsNullOrEmpty(texte) ? DisplayStyle.None : DisplayStyle.Flex;
    }

    public void CacherInvite() { invite.style.display = DisplayStyle.None; }

    public void AfficherPuissance(float valeur, string info)
    {
        puissance.style.display = DisplayStyle.Flex;
        viseur.style.display = DisplayStyle.Flex;
        puissanceRemplissage.style.width = Length.Percent(valeur * 100f);
        puissanceInfo.text = info;
    }

    public void CacherPuissance()
    {
        puissance.style.display = DisplayStyle.None;
        viseur.style.display = DisplayStyle.None;
    }

    public void AfficherResultat(string titre, string texte)
    {
        if (!textesEcran) return;
        resultatTitre.text = titre;
        resultatTexte.text = texte;
        if (coroutineResultat != null) StopCoroutine(coroutineResultat);
        coroutineResultat = StartCoroutine(Afficher(resultat, 12f));
    }

    public void Message(string texte, float duree)
    {
        if (!textesEcran) return;
        message.text = texte;
        if (coroutineMessage != null) StopCoroutine(coroutineMessage);
        coroutineMessage = StartCoroutine(Afficher(message, duree));
    }

    private IEnumerator Afficher(VisualElement e, float duree)
    {
        e.style.display = DisplayStyle.Flex;
        yield return new WaitForSeconds(duree);
        e.style.display = DisplayStyle.None;
    }

    // Consignes de l'expérience proche (grand panneau à gauche)
    public void AfficherConsignes(string titre, string etapes)
    {
        consigneActuelle = titre;
        consignesTitre.text = titre;
        consignesTexte.text = etapes;
        if (textesEcran) consignes.style.display = DisplayStyle.Flex;
    }

    public void CacherConsignes(string titre)
    {
        if (titre != consigneActuelle) return;   // une autre zone a déjà pris la place
        consigneActuelle = null;
        consignes.style.display = DisplayStyle.None;
    }

    public void MajObjectifs(bool[] terminees)
    {
        for (int i = 0; i < objectifs.Length; i++)
        {
            if (objectifs[i] == null || i >= terminees.Length) continue;
            objectifs[i].text = (terminees[i] ? "✔  " : "○  ") + GestionLabo.NomsExperiences[i];
            objectifs[i].EnableInClassList("fait", terminees[i]);
        }
    }

    public void AfficherObjectifsChimie(string[] noms, bool[] terminees)
    {
        if (noms == null || terminees == null || objectifsChimie == null) return;
        objectifsChimie.Clear();
        objectifsChimie.style.display = DisplayStyle.Flex;
        objectifsChimieActifs = true;
        if (objectifsTitre != null) objectifsTitre.text = "CHIMIE - EXPERIENCES";
        foreach (Label objectif in objectifs) if (objectif != null) objectif.style.display = DisplayStyle.None;
        for (int i = 0; i < noms.Length; i++)
        {
            bool complete = i < terminees.Length && terminees[i];
            Label label = new Label((complete ? "[x]  " : "[ ]  ") + noms[i]);
            label.AddToClassList("objectif");
            if (complete) label.AddToClassList("fait");
            objectifsChimie.Add(label);
        }
        listeObjectifs.style.display = DisplayStyle.Flex;
    }

    public void AfficherObjectifsPhysiques(bool[] terminees)
    {
        objectifsChimieActifs = false;
        if (objectifsTitre != null) objectifsTitre.text = "EXPERIENCES";
        if (objectifsChimie != null) { objectifsChimie.Clear(); objectifsChimie.style.display = DisplayStyle.None; }
        for (int i = 0; i < objectifs.Length; i++) if (objectifs[i] != null) objectifs[i].style.display = DisplayStyle.Flex;
        MajObjectifs(terminees);
        listeObjectifs.style.display = DisplayStyle.Flex;
    }

    public void AfficherHudAmarrage(bool visible)
    {
        DisplayStyle d = visible ? DisplayStyle.Flex : DisplayStyle.None;
        hudAmarrage.style.display = d;
        cockpit.style.display = d;
    }

    public void MajHudAmarrage(float distance, float vitesse, float omegaNavette, float omegaModule,
                               float deltaOmega, bool rotationOk, bool vitesseOk, bool synchronise)
    {
        amDistance.text = $"DISTANCE   {distance:F1} m";
        amVitesse.text = $"VITESSE   {vitesse:F2} m/s   (max 0,8)";
        amOmegaNavette.text = $"NAVETTE   {omegaNavette:F1} °/s";
        amOmegaModule.text = $"MODULE   {omegaModule:F1} °/s";
        amDelta.text = synchronise ? "ROTATION SYNCHRONISÉE ✔" : $"ÉCART DE ROTATION  Δω = {deltaOmega:F1} °/s";
        amDelta.EnableInClassList("ok", rotationOk);
        amVitesse.EnableInClassList("ok", vitesseOk);

        // Barre Δω : le curseur doit être dans la zone verte au centre
        curseurOmega.style.left = Length.Percent(50f + Mathf.Clamp(deltaOmega * 2f, -48f, 48f));
        // Barre de vitesse : verte sous 0,6 m/s
        remplissageVitesse.style.width = Length.Percent(Mathf.Clamp01(Mathf.Max(0f, vitesse) / 1.6f) * 100f);
        remplissageVitesse.EnableInClassList("ok", vitesseOk);

        amEtat.text = !rotationOk ? (deltaOmega < 0 ? "MAINTENEZ D  →" : "←  MAINTENEZ Q")
                    : (!vitesseOk ? "TROP RAPIDE : S POUR FREINER" : (distance > 0.5f ? "Z : AVANCEZ DOUCEMENT" : "CONTACT"));
        amEtat.EnableInClassList("ok", rotationOk && vitesseOk);
    }
}
