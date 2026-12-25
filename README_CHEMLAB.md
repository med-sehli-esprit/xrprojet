# Laboratoire de chimie : titrage HCl / NaOH

## Ajouter la chimie a la station existante

1. Dans Unity, choisir **Tools > Chemistry Lab > Add to Station Scene**.
2. Le builder ouvre `Assets/Station/Scenes/Station.unity`, ouvre le mur vitre nord par une porte et construit une annexe de chimie au-dela. Il conserve le personnage, le robot, les controles et les experiences physiques, puis recuit le NavMesh pour permettre le trajet a pied.
3. Lancer Play. Depuis la station physique, marcher vers la porte avec ZQSD puis entrer dans l'annexe. Utiliser E pour saisir, poser et activer les objets proches.
4. Pour generer le laboratoire de chimie autonome dans `SampleScene.unity`, utiliser **Tools > Chemistry Lab > Build Scene** lorsque cette scene est ouverte.

Le builder de station remplace uniquement son objet `ChemLab_Generated`; les experiences physiques restent en place. Les prefabs de chimie sont crees dans `Assets/Prefabs/Chem`.

## Notions demandees

| Notion | Script / composant |
|---|---|
| Modele chimique et calcul du pH | `ChemistryModel` |
| Identifiants et objets laboratoire | `LabItem`, `ItemId` |
| Recherche de GameObjects | `LabInventory`, `PreparationManager` |
| Validation des prerequis | `RequirementSocket`, `PreparationManager`, `PreparationChecklist` |
| Instanciation | `ItemDispenser`, `Droplet`, builder et prefabs |
| Destruction et collisions | `TrashZone`, `Droplet` |
| Gouttes physiques / remplissage | `PourableFlask`, `Burette`, `Droplet`, `LiquidContainer` |
| Transformation geometrique | `LiquidContainer`, `MagneticStirrer`, `TitrationGraph` |
| Interface utilisateur | `PreparationChecklist`, `PhMeter`, `ResultsPanel`, Canvas uGUI |
| Navigation IA | `RobotAssistant.GuiderVers` dans Station ; `RobotGuide` dans la scene autonome |
| Export de donnees | `CsvExporter` |
| Couleur progressive, volume et animation du virage | `LiquidContainer`, `ReactionAnimation` |
| Securite EPI et ordre de preparation | `PreparationManager`, `RequirementSocket`, `PreparationChecklist` |
| Neutralisation goutte a goutte, dilution et echelle pH | `ChemistryDemoStation`, `ChemistryModel` |

Le builder genere une texture ceramique procedurale et utilise des modeles FBX de verrerie, tubes, pipettes, flacons, agitateur et EPI. Les modeles viennent du pack [Lab Assets de MilkAndBanana](https://opengameart.org/content/lab-assets), sous licence CC0 ; la licence est conservee dans `Assets/Imported/ChemLabModels/Lab Assets/License.txt`. Aucun package Unity supplementaire n'est requis.

## Demonstration de 3 a 5 minutes dans Station

1. Depuis le personnage existant, prendre le materiel range sur les etageres de l'armoire et le deposer sur les socles de preparation. Commencer par les lunettes et les gants. Essayer H2SO4 sur le socle HCl pour voir le refus.
2. Quand la fiche est complete, utiliser E pres de la commande de preparation. Le materiel valide est range sur le plateau de titrage.
3. Utiliser E sur les marqueurs de manipulation dans l'ordre indique sur le panneau. Ouvrir/fermer le robinet avec E et observer le pH, la couleur et la courbe.
4. Confirmer le virage, lire Veq, la concentration et l'erreur, puis exporter les donnees ou recommencer.
5. Dans l'annexe, essayer les paillasses complementaires : neutralisation goutte a goutte avec indicateur, dilution progressive de HCl et comparaison acide/neutre/basique sur l'echelle de pH. Les valeurs sont calculees avec le modele chimique.

## Preparation et experiences : deux taches reliees

L'annexe chimie est une seule salle partagee en deux taches :

| Preparation (avant le lancement) | Experiences chimiques (apres le lancement) |
|---|---|
| Poste EPI : blouse, lunettes, gants | 02 - Titrage colorimetrique HCl / NaOH |
| 06 - Solution de NaOH : pesee (NaOH hygroscopique), fiole jaugee, ajustement au trait, homogeneisation, etiquette | 02 - Titrage pH-metrique : Veq par la derivee de la courbe |
| 07 - Burette : rincage eau puis solution, remplissage, bulle d'air, zero lu au menisque (parallaxe) | 03 a 05 - Indicateur, dilution, echelle de pH |
| 08 - pH-metre : rincage de l'electrode, tampons pH 7 puis pH 4 | 09 - Calorimetrie : chaleur de neutralisation avec la NaOH preparee |

Le lien entre les deux est `SolutionRecord` (fiche de preparation) : la preparation y ecrit la masse pesee, le volume de la fiole, le rincage, le zero de la burette et l'etalonnage. Les experiences y lisent la concentration **etiquetee** (utilisee dans les calculs) et la concentration **reelle** (utilisee par la simulation). Une preparation imprecise donne donc un resultat de titrage ou de calorimetrie decale, comme au laboratoire. `PreparationManager` n'autorise le lancement que lorsque la fiche est complete, et les postes de preparation se verrouillent pendant l'experience.

Ajustement du zero (poste 07) : Haut/Bas (Z/S) pour la hauteur de l'oeil, Gauche (Q) maintenue pour ouvrir le robinet, Maj pour la goutte fine, E pour valider la lecture.

## Assets externes importes

Modeles 3D du pack [Lab Assets de MilkAndBanana](https://opengameart.org/content/lab-assets) (licence CC0), archive dans `Assets/Imported/LabAssets/lab_assets.zip` et extraits dans `Assets/Imported/ChemLabModels/Lab Assets/FBX/All` : balance de precision, verre de montre, spatule, pissette, entonnoir a burette, fiole jaugee, support et pince de burette, bechers, loupe, blouse pliee, thermometre electronique, agitateur en verre, flacons. Ils sont mis a l'echelle automatiquement par `ChemLabPreparationBuilder`.

Modeles et textures [Poly Haven](https://polyhaven.com) (licence CC0), dans `Assets/Imported/PolyHaven` : kit de chimie (`chemistry_set`), bec Bunsen (`bunsen_burner`), microscope (`industrial_microscope`), tabourets (`metal_stool_01`) et carrelage (`interior_tiles`).

## Habillage de la salle

`ChemLabDecor` est applique a la fin du builder. Il donne a l'annexe :
- le meme style que le hall de physique : murs a panneaux, plafond, plinthes lumineuses ;
- un sol carrele ;
- des paillasses a caissons blancs avec plan epoxy noir ;
- des dalles lumineuses, un spot par poste et une sonde de reflexion ;
- des boutons de commande poses sur les paillasses ;
- des panneaux suspendus a la meme hauteur ;
- une reserve de verrerie.

Pour verifier le rendu, lancer le mode Play puis **Tools > Chemistry Lab > Captures (Play)** : les vues sont enregistrees dans `Temp/ChemCaptures`.

## Tests EditMode

Dans Test Runner, selectionner EditMode et lancer `ChemLab.Tests`. Les cas du modele verifient les valeurs demandees avec une tolerance de 0,02. `PreparationChemistryTests` verifie la pesee (0,400 g pour 100 mL a 0,10 mol/L), la parallaxe, le rincage, l'etalonnage, la calorimetrie (dT = 0,68 K, -57,1 kJ/mol) et la methode de la derivee.

## Depannage

- **XR Origin absent** : ajouter GameObject > XR > XR Origin (VR) apres avoir installe XRI.
- **NavMesh inaccessible** : recuire le NavMesh depuis le composant NavMeshSurface apres modification des surfaces.
- **Tag manquant** : relancer Build Scene ; il ajoute `LabItem` et `Droplet` dans TagManager.
- **UI sans reaction** : verifier l'EventSystem ; en VR, utiliser XR UI Input Module, ajouter Tracked Device Graphic Raycaster au Canvas et activer Enable Mouse Input pour test souris.
- **XRI / OpenXR / TMP** : absents du manifeste initial. Les composants et modules correspondants ne peuvent pas etre references ou construits tant que les packages ne sont pas fournis au projet.

## Limites de cette version

Le projet detecte Unity 6000.6.4f1, Input System 1.20.0, AI Navigation 2.0.14 et URP 17.6.0. XRI, OpenXR et TextMeshPro sont absents. L'integration utilise donc le controleur et les interactions E du personnage existant; les interactions VR (grab/socket XRI, Activate, ray/poke) ne sont pas disponibles. Les echantillons d'acide et d'indicateur sont declenches avec E; le robinet instancie des gouttes physiques.
