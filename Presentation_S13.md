# Suivi S13 – Réponse au mail du professeur + vidéo de 3 minutes

> Échéance : **jeudi 17/12 à 13 h**, **en réponse au mail** de M. Abdel Monem AISSA (bouton « Répondre » dans ta boîte Esprit, pas un nouveau mail).

## 0. La vidéo est prête

- `Recordings/Demo_LaboScientifiqueVirtuel_S13.mp4` : 2 min 47 s, 1280×720, 44 Mo (qualité haute, à mettre sur Drive)
- `Recordings/Demo_LaboScientifiqueVirtuel_S13_leger.mp4` : la même en 20 Mo, assez petite pour une pièce jointe
- `Recordings/Demo_LaboScientifiqueVirtuel_S13_long.mp4` : **version longue, 8 min 03 s, 121 Mo**. Elle montre la préparation des 8 postes (titre par poste, matériel en accéléré, gestes de dosage à vitesse presque normale). Le mail demande 3 min maximum : il vaut mieux envoyer le lien de la version courte et ajouter celle-ci en complément.
- `Recordings/Demo_LaboScientifiqueVirtuel_S13_long_leger.mp4` : version longue en 45 Mo (960x540)

Elle a été filmée automatiquement dans Unity par le joueur de démo : la vraie main XR fait les vrais gestes (prendre, amener l'EPI sur soi, poser sur les emplacements, incliner pour verser, peser, pince). Les titres à l'écran suivent le script ci-dessous. La vidéo est **muette** : tu peux enregistrer ta voix dessus avec le texte de la section 2 (Clipchamp, fourni avec Windows : glisser la vidéo, puis « Enregistrer » une voix off). Elle reste valable sans voix.

Pour la refaire : `Tools > Chemistry Lab > Enregistrer la video de demo (Play)` (images dans `Recordings/DemoFrames`), puis `python Recordings/build/montage.py`.

---

## 1. Texte de la réponse (à coller dans « Répondre »)

**Objet :** RE: (garder l'objet d'origine, ne pas le modifier)

Bonjour Monsieur,

Suite à votre email, je vous transmets les éléments demandés afin de bénéficier de vos conseils avant le dernier suivi noté (S13).

**Nom et prénom :** SEHLI Mohamed
**Classe :** 4SSA4
**Module :** XRA (Réalité étendue)
**Sujet du projet :** Laboratoire Scientifique Virtuel, une simulation VR réaliste d'un laboratoire de chimie (Unity 6, XR Interaction Toolkit 3.7, OpenXR, PC VR). Ma partie est la préparation des expériences scientifiques.

**Vidéo de présentation (2 min 47 s) :** [LIEN DRIVE DE LA VIDÉO COURTE]

**Objectif XR :** former l'étudiant aux étapes de préparation d'une manipulation de chimie (sécurité, choix du bon matériel, dosage), sans risque et sans consommer de produits. La VR permet de refaire les vrais gestes, ce qu'une vidéo ou un simulateur 2D ne permet pas.

**État d'avancement :**
- Les 8 postes du laboratoire ont une préparation complète, fonctionnelle et testée de bout en bout.
- Les EPI (blouse, lunettes, gants) s'enfilent par un geste réel : on les saisit et on les amène sur soi.
- Le matériel est apporté de la réserve et posé sur des emplacements (sockets XR) qui n'acceptent que le bon objet ; un mauvais objet est refusé avec une explication.
- Les gestes de dosage sont réels : verser en inclinant le flacon (volume calculé), peser à la spatule sur la balance, compte-gouttes, pince, agiter.
- Le guidage comprend une flèche vers l'étape suivante, une fiche d'étapes et un bouton Recommencer.
- Pour le confort et le retour : téléportation, rotation par crans, vignette de confort pendant le déplacement, et retours visuels, sonores et haptiques.
- Il reste à optimiser l'éclairage pour tenir 90 FPS dans le casque et à remplacer certaines formes simples du mobilier.

**Mes questions :**
1. La préparation guidée (flèche et fiche d'étapes) répond-elle bien à l'objectif d'une application XR présenté dans le premier chapitre du cours ?
2. Une partie du mobilier est modélisée à partir de formes simples texturées. Est-ce acceptable pour le S13, ou faut-il les remplacer par des modèles importés ?
3. Quelle amélioration prioritaire me conseillez-vous avant le dernier suivi ?

Je vous remercie par avance pour vos conseils.

Cordialement,
SEHLI Mohamed
4SSA4 – Module XRA

*(Facultatif, juste avant « Je vous remercie » : « Pour information, une version détaillée montrant la préparation des 8 postes (8 min) est disponible ici : [LIEN DRIVE DE LA VERSION LONGUE]. » La vidéo principale respecte la limite de 3 minutes.)*

---

## 2. Script de la vidéo (3:00 max, en français)

| Temps | Ce qu'on voit | Ce que tu dis (voix off) |
|---|---|---|
| **0:00 – 0:20** | Vue d'ensemble de l'annexe chimie, puis le panneau d'accueil | « Laboratoire Scientifique Virtuel, module XRA, 4SSA4. L'objectif de l'application est d'apprendre, en VR et sans risque, à **préparer** une expérience de chimie : se protéger, choisir le bon matériel et doser les réactifs avec de vrais gestes. Ma partie est la préparation des expériences. » |
| **0:20 – 0:45** | Déplacement au stick gauche (la vignette apparaît), rotation par crans, téléportation vers un point de poste | « Déplacement continu, rotation par crans et téléportation. Une vignette réduit le champ de vision pendant le mouvement pour éviter le mal des transports. » |
| **0:45 – 1:10** | Table EPI : saisir les lunettes, les amener devant les yeux (vibration + message), puis la blouse et les gants contre le torse | « Avant toute manipulation : les EPI. On ne clique pas, on saisit chaque équipement et on l'amène sur soi : lunettes devant les yeux, blouse et gants contre le torse. Tant que les EPI ne sont pas mis, la flèche du guide reste sur eux. » |
| **1:10 – 1:45** | Réserve : prendre l'éprouvette, la poser sur l'emplacement lumineux (elle s'ancre, la manette vibre). Montrer un mauvais objet refusé avec le message d'explication | « Deuxième étape : apporter le matériel de la réserve. Chaque emplacement de la paillasse n'accepte que le bon objet, c'est un socket XR. Un mauvais objet est refusé avec une explication et une vibration plus forte. La fiche coche chaque élément. » |
| **1:45 – 2:20** | Gestes de préparation (dentifrice d'éléphant) : verser H2O2 en inclinant le flacon, peser ~2 g de KI à la spatule sur la balance, ajouter l'eau chaude | « Ensuite les gestes de préparation : on verse en inclinant le flacon, le volume est calculé à partir du contenu réel. On pèse 2 grammes d'iodure de potassium avec la spatule et la balance. Chaque étape n'est validée que si la quantité est correcte. » |
| **2:20 – 2:35** | Fiche : « BRAVO » / préparation terminée, puis bouton « Recommencer » | « La préparation est validée : l'expérience peut commencer. La réaction elle-même est la partie de mon binôme. Le bouton Recommencer remet tout le poste à zéro. » |
| **2:35 – 3:00** | Plan large des postes (flammes, sodium, horloge à iode) | « État d'avancement : six postes ont une préparation complète avec des gestes réels, un guide et des retours visuels, sonores et haptiques. Il reste à optimiser l'éclairage et à remplacer certaines formes simples du mobilier. Ma question : ce niveau de guidage répond-il bien à l'objectif XR attendu ? Merci. » |

Si tu dépasses 3:00, raccourcis le passage 1:45–2:20 (garde seulement « verser en inclinant » et la pesée).

---

## 3. Comment enregistrer la vidéo

**Avec le casque (le mieux) :** lance Play dans Unity avec le casque branché (Quest Link / Air Link ou SteamVR). La Game View affiche l'œil gauche. Enregistre la fenêtre Unity avec **Win + Alt + R** (Xbox Game Bar) ou avec OBS.

**Sans casque :** Play lance automatiquement le **XR Device Simulator** (clavier et souris, l'aide des touches s'affiche à l'écran). Enregistre de la même façon.

Conseils :
- Mets la Game View en 16:9, ferme la console et maximise la fenêtre (Maj + Espace).
- Fais des gestes lents : la vidéo doit montrer les gestes, pas la vitesse.
- Envoie le fichier sur Google Drive, mets le partage sur « Toute personne disposant du lien », puis colle le lien dans la réponse.

---

## 4. À tester avant d'enregistrer (Play Mode)

1. Play sans erreur rouge dans la console. Le message « [VR] Teleportation : N sols, M points » s'affiche.
2. Stick gauche : déplacement avec la **vignette** de confort. Stick droit : rotation par crans et téléportation.
3. EPI : le saisir ne suffit plus, il faut l'amener à la tête ou au torse. Message + vibration, puis l'objet disparaît.
4. Réserve → paillasse : le bon objet s'ancre (vibration légère). Un mauvais objet est refusé (message + vibration forte).
5. Pour chaque poste : la flèche cyan suit toujours l'étape suivante, la fiche coche les étapes, « Recommencer » remet le poste à zéro.
6. Le panneau VR (texte qui suit doucement le regard) reste lisible à environ 1 m.

---

## 5. Ce qui a été fait / ce qui reste

**Modifié aujourd'hui :**
- **Bug bloquant corrigé : les gants n'avaient plus de script à l'exécution**, donc l'étape EPI ne pouvait jamais se terminer dans le casque. Même cause pour l'anse du test de flamme. 16 composants (EpiItem, EquipmentSlot, FlameLoop, Spatula, Balance, les postes…) étaient déclarés dans des fichiers qui ne portent pas leur nom. Chacun a maintenant son propre fichier (`Assets/Scripts/Manip/<Classe>.cs`) et les 57 références de la scène pointent vers ces vrais scripts.
- **« Recommencer » corrigé** : les emplacements ré-attrapaient le matériel renvoyé à la réserve. Ils sont maintenant coupés 0,6 s pendant le rangement.
- Joueur de démo : il réactive la main droite (XRI la désactive sans casque) et fait le nouveau geste EPI.
- **Test automatique** : `Tools > Chemistry Lab > Test automatique (Play)` (rapport dans `Logs/PlayTest.txt`). Résultat : rig, vignette, téléportation, les 3 EPI par le geste, **les 8 postes terminés** et Recommencer, tout est OK. Une seule erreur console reste : l'interface du XR Device Simulator, qui n'apparaît qu'en mode sans écran (batchmode).
- EPI enfilés par un **geste réel** (amener l'objet sur soi) au lieu de « saisir = enfiler » : `Assets/Scripts/Manip/Prep.cs`, plus le texte de la fiche et du panneau EPI.
- **Retour haptique** : vibration légère quand le bon matériel arrive sur son emplacement, vibration forte quand l'objet est refusé (`EquipmentSlot`).
- **Vignette de confort** (Tunneling Vignette XRI) pendant le déplacement et la rotation continus : `VRRig.cs`, reliée dans la scène. Le builder `ChemLabVRSetup` la garde après une reconstruction.
- Nouvel outil **Tools > Chemistry Lab > Audit XR (rapport)** (`ChemLabXRAudit.cs`), qui écrit `Logs/XRAudit.txt`.
- Compilation vérifiée (Unity 6000.6.4f1 en batchmode) : 0 erreur, 0 script manquant.

**Audit (état vérifié) :** XR Origin, XR Interaction Manager, Input Action Manager, déplacement continu, rotation par crans et continue, téléportation (sols + points devant chaque poste, créés au lancement), 32 objets saisissables, 26 sockets, NavMesh + 2 agents (assistante, robot). Station.unity est dans les Build Settings (Windows 64). OpenXR est configuré pour Standalone.

**Reste à faire / risques :**
- Environ 640 primitives Unity visibles (murs du hall, mobilier composé de cubes, niveaux de liquide). Le prof interdit les placeholders : il faut au moins remplacer les objets de *ma* zone qu'on saisit, ou le justifier (question n° 2 dans la réponse).
- Performance : 41 lumières temps réel, environ 1,8 M de triangles. Il faut cuire (bake) l'éclairage ou passer des lumières en Mixed pour tenir 90 FPS en PC VR.
- Pas de bouton « Quitter » dans le casque (on ferme avec la touche menu ou Échap sur PC).

**Les 3 choses à montrer en priorité au S13 :**
1. L'objectif XR, annoncé dès les 20 premières secondes.
2. La chaîne de préparation complète avec de vrais gestes (EPI amenés sur soi → sockets du matériel → verser et peser).
3. Les bonnes pratiques XR : téléportation et rotation par crans, vignette, retours visuels, sonores et haptiques, guide vers l'étape suivante.

---

## 6. Suite au retour du professeur (24/12) : interactions avec l'environnement

| Demande du prof | Ce qui a été ajouté | Le geste |
|---|---|---|
| Interagir avec les chaises | 6 chaises à roulettes entre les paillasses de l'annexe chimie | Attraper (grip) et faire rouler ; tourner la main la fait pivoter. Gâchette en la tenant : s'asseoir. Se déplacer ou B / Y : se lever |
| Contrôler l'éclairage | Pupitre mural à gauche de la porte (en entrant, se retourner) : interrupteur, intensité, blanc chaud / froid | Toucher l'interrupteur du doigt ; saisir la molette et tourner le poignet |
| Régler la climatisation | 2 climatiseurs, interrupteur et thermostat 16-30 °C, température de la salle simulée | Même pupitre. Le volet s'ouvre, l'air est visible (bleu = froid, orange = chaud) et on l'entend |

**À montrer (1 min) :** éteindre la lumière puis faire un test de flamme (les couleurs ressortent mieux), rallumer en tournant l'intensité, mettre la clim à 18 °C et regarder la température baisser, rouler une chaise jusqu'à une paillasse et s'asseoir.

**À savoir si le prof demande :** la température se rapproche de la consigne selon la loi de refroidissement de Newton, accélérée pour être visible en quelques secondes. La salle de physique garde son propre éclairage.

Reconstruire : `Tools > Chemistry Lab > Confort - Chaises, eclairage, climatisation`. Tester : `Tools > Chemistry Lab > Test confort (Play)`.
