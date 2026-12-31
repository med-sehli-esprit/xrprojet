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

## Annexe de chimie (réalité virtuelle)
Salle au nord de la station, dans la même scène. But : apprendre à préparer et à réaliser une manipulation de chimie avec de vrais gestes, sans risque.

C'est une simulation : une étape n'est validée que par le contenu réel du récipient (`Vessel`), pas par un bouton.

### Commandes VR
| Commande | Action |
|---|---|
| Stick gauche | se déplacer |
| Stick droit | tourner par crans, se téléporter |
| Grip | prendre / lâcher |
| Gâchette | utiliser l'objet tenu (spatule, pissette, allumette, lampe UV) |
| B / Y | valider, quitter, se lever de la chaise |

### Commandes sans casque (`PcMode`)
Si aucun casque ne répond au démarrage, on joue au clavier et à la souris (dans l'éditeur : après un premier clic dans la vue Game). Avec un casque, rien ne change.

| Commande | Action |
|---|---|
| Z Q S D (Maj) | marcher (courir) |
| Souris | regarder ; le point au centre vise |
| Clic gauche | prendre, poser, appuyer sur un bouton, s'asseoir |
| Molette | pencher un récipient ; monter ou descendre un outil |
| Maj + molette | monter ou descendre un récipient |
| Clic droit | gâchette de l'objet tenu (pissette : maintenir) |
| F | lire l'étiquette de l'objet tenu ; sinon, se pencher vers ce qu'on regarde (ménisque, trait de jauge) |
| R | agiter ; retourner la fiole bouchée |
| C / V | baisser / lever les yeux (lire un ménisque) |
| F1 | démo du poste devant soi (1 à 8) ; F1 l'arrête |
| Espace / E | se lever / machines de la station |

- **Gestes.** L'objet tenu va là où l'on regarde ; la main se place au-dessus du récipient visé. Verser, prélever, tremper et agiter passent par les mêmes objets et les mêmes règles qu'en VR.
- **Retour au simulateur XRI.** Décocher `pcModeWithoutHeadset` sur `VRRig`.
- **Test.** `Tools/Chemistry Lab/Test mode clavier-souris (Play)` ; postes à jouer dans `Temp/pcmode.txt` (ex. `1,2`).

### Confort et suivi
- **Confort.** Une vignette réduit le champ de vision pendant le déplacement.
- **Origine de suivi.** « Floor » : la hauteur vient du casque.

### Mains, corps et saisie en VR (chapitres 6 et 7)
- **Mains 3D (`VRHand`).** Elles remplacent le modèle des manettes.
  - Un Blend Tree 1D `Grip` (0 = ouverte, 1 = fermée) lit `XRI Left/Right Interaction/Select Value`.
  - Ce n'est pas du hand tracking. Une fois les gants enfilés, les mains portent des gants bleus.
- **Corps (`VRBody`).** Le corps d'Astra, sans tête, suit le casque.
  - Les bras rejoignent les mains (IK à deux os), les jambes marchent, les genoux plient quand on se baisse.
- **Saisie (`SolidGrabTransformer`).** L'objet tenu glisse sur les paillasses et les murs au lieu de les traverser.
  - On garde `Instantaneous` et non `Velocity Tracking` : le versement reste précis, et le bouchon ou l'entonnoir pris par un socket ne tremble pas.
- **Reconstruire / tester.** Menu `Tools > Chemistry Lab` : « VR - Mains 3D, corps et saisie solide » et « Test mains, corps et saisie (Play) ».

### Préparation (commune à tous les postes)
- **EPI.** Blouse, lunettes et gants : on les saisit et on les amène sur soi (`EpiItem`).
- **Matériel.**
  - On l'apporte de la réserve et on le pose sur les emplacements lumineux (`EquipmentSlot`, XR Socket).
  - Un mauvais objet est refusé, avec une explication et une vibration.
- **Étiquette de danger.** Prendre le flacon, tourner l'étiquette vers soi et l'approcher des yeux (`ProductLabel`, 7 produits).
- **Gestes de dosage.**
  - Verser en inclinant (`PourSpout`), peser à la spatule (`Spatula`, `Balance`).
  - Lire le volume les yeux au niveau du ménisque (`MeniscusReading`) : trop haut ou trop bas, la valeur lue est fausse (parallaxe).
- **Liquide renversé.** Il laisse une flaque, à essuyer en frottant avec l'éponge (`SpillPuddle`, `Sponge`).
- **Guide.**
  - Une flèche montre l'étape suivante (`ChemistryGuide`, `HintMarker`) et une fiche coche les étapes.
  - Une assistante animée se déplace avec le NavMesh et explique (`LabAssistant`).
  - « Recommencer » remet le poste à zéro.

### Les 9 postes
| Poste | Ce que fait le joueur | Ce qu'on observe |
|---|---|---|
| 0. Préparer une solution | peser 1,66 g de KI, dissoudre, rincer, compléter la fiole jaugée au trait, homogénéiser | 100 mL de KI à 0,10 mol/L : concentration obtenue et écart en % |
| 1. Tests de flamme | nettoyer l'anse dans HCl, la tremper dans un sel, la passer dans la flamme | une couleur par métal ; retrouver le sel mystère X |
| 2. Dentifrice d'éléphant | verser H₂O₂, savon et colorant, peser environ 2 g de KI, le dissoudre, tout verser | colonne de mousse chaude (réaction exothermique) |
| 3. Sodium dans l'eau | poser l'écran, verser l'eau et la phénolphtaléine, lâcher le sodium à la pince | 2 Na + 2 H₂O → 2 NaOH + H₂ ; l'eau devient rose |
| 4. Horloge à iode | verser la solution A puis la solution B | incolore, puis bleu-noir d'un coup (environ 10 s à 20 °C) |
| 5. Précipités colorés | ajouter quelques gouttes de réactif dans 3 tubes | bleu (cuivre), rouille (fer), jaune d'or (plomb) |
| 6. Chou rouge | verser le jus dans 4 tubes | une couleur par pH, de l'acide au basique |
| 7. Feu tricolore | mélanger, laisser reposer, puis agiter | vert → rouge → jaune, et retour au vert |
| 8. Électrolyse de l'eau | verser l'eau salée, allumer le générateur, approcher l'allumette du tube H₂ | 2 fois plus de H₂ que de O₂, puis « pop » |

La solution préparée au poste 0 peut servir au poste 5.

### Traces invisibles (lampe UV)
- Un produit dangereux salit le gant, et le gant salit ensuite ce qu'il touche (`Contamination`, `UvTraces`).
- Rien n'est annoncé : on éteint la lumière et la lampe UV montre les traces (`UvLamp`).
- On nettoie à l'éponge et on change de gants (`GloveBox`).

### Confort de la salle
- **Chaises.** 6 chaises à roulettes : les attraper, les faire rouler, s'asseoir (`RollingChair`).
- **Éclairage.** Interrupteur, intensité, blanc chaud ou froid (`LabLighting`, `WallSwitch`, `WristKnob`).
- **Climatisation.** Consigne de 16 à 30 °C ; la salle s'en rapproche selon la loi de refroidissement de Newton (`AirConditioning`).

### État au 29/12/2026
- **Tests automatiques (gestes simulés, sans casque).** Les 9 postes vont jusqu'au bout et « Recommencer » fonctionne.
  - Étiquettes, ménisque, flaques, solution, traces UV et confort : tous les contrôles passent.
  - Tests EditMode du modèle chimique : 13 sur 13.
  - Il reste 1 erreur console dans trois tests : Input System (test général, à revérifier avec un casque) et recherche de l'éditeur Unity (solution, traces UV), hors du jeu.
- **Reste à faire.**
  - Tester avec un vrai casque (jamais fait) : ce PC n'a pas de runtime OpenXR actif, il faut Quest Link ou SteamVR.
  - Alléger le rendu : 42 lumières en temps réel et environ 1,9 million de triangles. Mesure du 31/12 : la chimie n'en compte que 0,2 million ; le trou noir (0,53) et Neptune (0,24) pèsent le plus, côté physique.
  - Poste 0 (corrigé le 30/12) : si on perd plus de 12 % du KI, la fiche l'explique et la flèche montre « Recommencer ».
- **Ancienne version.** Le titrage HCl / NaOH décrit dans `README_CHEMLAB.md` n'est plus dans la scène ; son code est toujours dans le projet.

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
- `Assets/Scripts/Manip` : chimie, postes, récipients, réactions, outils, EPI.
- `Assets/Scripts/VR` : rig XR, manettes, panneau VR.
- `Assets/Scripts/Confort` : chaises, éclairage, climatisation.
- `Assets/Scripts/Common`, `Core`, `Experiment` : objets partagés, modèle chimique, guide.
- `Assets/Editor/ChemLab*.cs` : construction de l'annexe et tests (menu `Tools > Chemistry Lab`).
- `Assets/Tests/EditMode` : tests du modèle chimique.
