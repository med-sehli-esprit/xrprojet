# Laboratoire Scientifique Virtuel — Station spatiale

Scène : `Assets/Station/Scenes/Station.unity`. Thème : un laboratoire dans une station spatiale.

La scientifique Astra est jouée à la 3e personne, accompagnée du robot ARC-7.

## Commandes
| Touche | Action |
|---|---|
| ZQSD | se déplacer |
| Shift | courir |
| Espace | sauter |
| Souris | caméra |
| E | utiliser / prendre / lâcher |
| Clic maintenu | viser, choisir la puissance, lancer, tourner la valve |
| H | le robot guide vers l'expérience suivante |
| Échap | pause |

## Les 4 expériences (toutes faites à la main par le joueur)

### 1. Gravité et lancer (chapitres 2 et 3)
- **Objets.** 4 chambres : Terre (9,81 m/s²), Lune (1,62), Mars (3,71), Jupiter (24,79).
- **Gravité par chambre.** Une `ZoneGravite` (Trigger) donne la gravité de la chambre.
  - `ChampGravite` l'applique avec `AddForce(..., ForceMode.Acceleration)` dans `FixedUpdate`.
  - La gravité globale du Rigidbody est désactivée.
- **Lancer.**
  - E au distributeur : la balle est créée avec `Instantiate` dans la main.
  - Clic maintenu : la puissance monte et la trajectoire prédite s'affiche (`LineRenderer`).
  - Relâcher : `AddForce(m·v, ForceMode.Impulse)`.
- **Mesure.**
  - À l'impact (`OnCollisionEnter`), le jeu mesure le temps de vol et la distance.
  - Il les compare à la théorie t = (vy + √(vy² + 2gh)) / g.
- **Apollo 15.** Plume et marteau tombent ensemble dans le vide.
  - Dans l'air, la plume est freinée par le Drag (`linearDamping`).

### 2. Orbites (chapitre 3)
- **Lancer.**
  - E : prendre le satellite.
  - La caméra donne la direction, le clic maintenu donne la vitesse.
- **Physique.** La seule force est F = G·M·m / r², appliquée avec `AddForce` dans `FixedUpdate`.
- **Résultats possibles.**
  - Trop lent : il s'écrase (`OnCollisionEnter`).
  - Trop rapide (v ≥ √(2GM/r)) : il s'échappe.
  - Sinon : orbite (un tour complet).

### 3. Amarrage et sas (chapitre 3)
- **Amarrage.**
  - Poste de pilotage (E) : la caméra passe dans le cockpit de la navette.
  - Q / D tourne la navette (`AddTorque`), Z / S la fait avancer ou freiner (`AddForce`).
  - Il faut tourner comme le module (Δω ≈ 0) et arriver à moins de 0,8 m/s.
  - Sinon, c'est un choc.
  - Musique : « No Time For Caution » à partir de 1:45.
- **Sas.** Il est dans le vide (1 kPa). On observe :
  - le ballon gonflé (loi de Boyle P·V = constante) ;
  - l'eau qui bout à 20 °C ;
  - la porte bloquée (F = ΔP × A ≈ 200 000 N) ;
  - la lumière rouge d'alerte.
- **Valve.**
  - Clic maintenu : la pression monte jusqu'à 101 kPa.
  - La porte s'ouvre (Animator, Bool `IsOpen`) et le joueur entre.

### 4. Dilatation du temps (chapitre 3)
- **Commande.** Joystick (E) : Z / S approche ou éloigne la sonde du trou noir, Q / D tourne autour.
- **Horloges.** Deux horloges : LABORATOIRE et SONDE, avec t' = t·√(1 − rs/r).
- **Son.**
  - Un tic par seconde de la sonde : on entend son temps ralentir.
  - Musique « Tick-Tock ».
- **Visuel.**
  - Graphe du facteur en fonction de r.
  - La sonde devient rouge près de l'horizon (décalage vers le rouge).
- **Réussite.** Le temps de la sonde passe 2 fois plus lentement pendant 3 s.

## Personnage, caméra, robot
- **Chapitre 4.** `PlayerMotor` (CharacterController), `ThirdPersonCamera` (SphereCast, LateUpdate, visée au-dessus de l'épaule), `PlayerAnimator`.
  - Blend Tree Idle / Marche / Course.
  - Triggers Saut / Ramasser / Lancer, Bool Tourne.
  - Animations Mixamo « Bake Into Pose ».
- **Chapitre 3, AI Navigation.** Le robot (`NavMeshAgent`) :
  - suit le joueur ;
  - range les balles au repos ;
  - guide vers l'expérience suivante (H) ;
  - parle avec une bulle.
- **UI Toolkit.**
  - HUD : objectifs, consignes de chaque expérience, puissance, résultats, cockpit.
  - Panneaux en espace monde : chambres, horloges, sas, écrans.
- **Communication entre scripts (chapitre 2).** `GestionLabo` publie des événements C# (`ExperienceTerminee`, `NavetteAmarreeEvent`).

## Structure
- `Assets/Station/Scripts/Joueur` : déplacement, caméra, animation, interactions, lancer.
- `Assets/Station/Scripts/Experiences` : les 4 expériences.
- `Assets/Station/Scripts/Labo` : gestion, interface, robot, consignes, décor.
- `Assets/Station/UI` : UXML / USS / PanelSettings.
- `Assets/Station/Modeles`, `Personnages`, `Sons`, `Musique`, `Prefabs`, `Materiaux`, `Animations`.
