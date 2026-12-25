# Labo de chimie VR : état du travail et plan

*Mis à jour le 10/12/2026, avant le suivi S12 noté. Rien n'est commité.*

---

## 1. Ce qui existe aujourd'hui

### Annexe chimie (scène `Station.unity`, objet `ChemLab_Generated`)

| Zone | Contenu | État |
|---|---|---|
| Entrée | Poste **EPI** (blouse, lunettes, gants) | Fonctionne |
| Rangée 1 | **Préparation** : table de stockage et sockets « prérequis » (`PreparationManager`) | Fonctionne, mais impose un ordre |
| Rangée 1 | **Titrage HCl / NaOH** (burette, robinet, pH-mètre, courbe, export CSV) | Fonctionne |
| Mur est | **06** Solution NaOH, **07** Burette (rinçage, bulle, zéro), **08** Étalonnage pH-mètre | Fonctionne |
| Rangée 2 | **09** Calorimétrie | Fonctionne |
| Rangée 2 | **10** Tests de flamme, **11** Précipités, **12** Arbre d'argent | Nouveau, testé en Play (boutons auto) |
| Rangée 3 | **13** Horloge à iode, **14** Dentifrice d'éléphant, **15** Sodium dans l'eau | Nouveau, testé en Play (boutons auto) |
| — | Assistante **Olivia** (Mixamo) : suit le guide, montre, explique, applaudit | Fonctionne |
| — | Guide flèche vers l'étape suivante (`ChemistryGuide`) | Fonctionne |

Les anciennes démos à bouton **03 / 04 / 05** ont été supprimées : le prof a noté le travail 0, jugé « hez w hot ».

### Moteur de gestes (`Assets/Scripts/Manip/`)

| Geste | Fichier | Fonctionnement |
|---|---|---|
| Verser en inclinant (jet, gouttes) | `PourSpout.cs` | L'angle dépend du remplissage ; le liquide tombe dans le récipient en dessous, sinon il est renversé |
| Peser | `Tools.cs` (`Balance`, `Spatula`) | Tare, environ 0,5 g par prise, affichage qui se stabilise |
| Dissoudre | `Vessel.cs` | En agitant le récipient, ou plus vite à chaud |
| Flamme | `FlameTest.cs` | Le bec Bunsen et l'anse se contaminent (Na) et se nettoient au HCl |
| Pince, sodium, fil de cuivre | `Metals.cs` | — |
| Réactions sur le contenu réel | `Reactions.cs` | **Partie du binôme** (effets) |
| Fiches de protocole | `ManipStation.cs`, `Stations.cs` | Les étapes se cochent seulement quand elles sont vraiment faites |

### Outils éditeur (`Tools > Chemistry Lab`)

- `Experiences a gestes - Construire` : reconstruit les postes 10 à 15.
- `Experiences a gestes - Photos` : écrit des captures de contrôle dans `Temp/manip_shots`.
- `Fenetre de test` : boutons « Etape auto » et « Y aller » pour chaque poste.

---

## 2. Problèmes relevés par l'utilisateur

1. **Tout le matériel est déjà posé sur les tables.** Ce n'est pas réaliste, et l'étape « préparation » oblige à promener les lunettes et le reste d'une table à l'autre.
2. **Ordre imposé.** On doit faire des expériences avant de pouvoir atteindre celle qu'on veut.
3. **Certaines expériences sont ennuyeuses** (titrage, savon…). On veut des effets à la fin : changement de couleur, « boom », quelque chose de marquant.
4. **Numérotation trouée.** On passe de 01, 02 directement à 06, … 15, parce que 03/04/05 ont été supprimés. Il faut renuméroter en continu (1, 2, 3…) une fois la liste finale décidée : panneaux, fiches, titres et noms d'objets.
5. **Primitives.** Certains objets sont encore faits en cubes ou cylindres Unity : portoir, bac, chronomètre, pince, anse, écran, pupitres. Le prof a demandé « pas de primitives ».

---

## 3. Nouvelle conception proposée

### A. Liberté totale
- Les EPI se mettent **une seule fois** à l'entrée (sécurité réelle). Ensuite, **toutes les expériences sont ouvertes**.
- Il n'y a plus de chaîne d'objectifs. Le guide et Olivia aident **sur l'expérience choisie** (flèche vers la prochaine étape de ce poste seulement).
- Un **tableau d'accueil** liste les expériences : l'élève en choisit une et la flèche l'y conduit.

### B. Préparation = aller chercher son matériel
- Chaque paillasse démarre **vide**, avec seulement le panneau, la fiche de protocole et les **emplacements marqués** (contours lumineux : « bécher 250 mL », « balance »…).
- Le matériel et les produits sont rangés dans une **réserve commune** (armoire à verrerie, armoire à produits avec pictogrammes, étagère d'instruments).
- L'élève lit la liste sur la fiche, **va chercher** chaque objet et le pose sur son emplacement. C'est ça, la tâche de préparation. Ensuite viennent les gestes (peser, mesurer, dissoudre…), puis la réaction.
- Si on se trompe d'objet (mauvaise verrerie, mauvais produit), la fiche le signale avec la raison, par exemple « une éprouvette n'est pas assez précise ici, prends une pipette ».
- On peut **ranger** à la fin : remettre en réserve, déchets au bon bac (bonus).

### C. Des expériences qui récompensent
Chaque expérience se termine par un effet visible et une explication courte (équation et pourquoi).

| Garder | Effet final |
|---|---|
| 14 Dentifrice d'éléphant | Colonne de mousse, chaleur |
| 15 Sodium dans l'eau | Bille qui file, eau rose, petit « pop » |
| 10 Tests de flamme | Flammes colorées, sel inconnu à trouver |
| 13 Horloge à iode | Virage brutal bleu-noir, comparaison des temps |
| 11 Précipités | Couleurs, ion inconnu à trouver |
| 12 Arbre d'argent | Cristaux qui poussent (à accélérer) |

| Ajouter (candidats) | Effet final |
|---|---|
| Feu tricolore (glucose, NaOH, indigo carmin) | Vert → rouge → jaune, retour au vert quand on agite |
| Chou rouge, échelle de pH | Arc-en-ciel dans 6 tubes |
| Électrolyse de l'eau + test H₂ | Bulles, puis « POP » à l'allumette |
| Combustion du magnésium | Flash blanc aveuglant |
| Thermite (démo derrière écran) | Gerbe d'étincelles, métal en fusion |

| Revoir ou réduire | Raison |
|---|---|
| Titrage | Long : version plus courte avec virage rose spectaculaire et courbe ; reste au programme |
| 06 / 07 / 08 / 09 | À fusionner dans le titrage (préparer NaOH, burette, pH-mètre = sa préparation) |

### D. Plus de primitives
Remplacer portoir, pince, anse, chronomètre, écran et pupitres par des **modèles 3D** (Poly Haven ou Sketchfab CC0). Les téléchargements se font **avec l'accord de l'utilisateur**.

---

## 4. Plan de travail (ordre proposé)

| # | Tâche | Résultat attendu |
|---|---|---|
| 1 | Supprimer l'ordre imposé : guide par expérience, tableau d'accueil, EPI une seule fois | On va directement où on veut |
| 2 | Réserve commune et paillasses vides avec emplacements marqués | La préparation = aller chercher son matériel |
| 3 | Vérification du bon matériel et messages d'erreur pédagogiques | — |
| 4 | Effets finaux renforcés et écran « Bravo » avec l'équation | — |
| 5 | Ajouter 2 ou 3 expériences « wow » (feu tricolore, électrolyse + pop, magnésium) | — |
| 6 | Titrage raccourci, et 06/07/08/09 fusionnés dedans | — |
| 7 | Remplacer les primitives par des modèles | Accord nécessaire pour les téléchargements |
| 8 | Test complet à la main (casque ou simulateur) et correctifs | — |

## 5. Questions à trancher

- Garder le titrage ou le remplacer ?
- Combien d'expériences au total : 7 ou 8 ?
- Réserve **commune** ou **petit chariot** propre à chaque expérience ?
- Le binôme (réactions) est-il d'accord pour qu'on renforce les effets dans `Reactions.cs` ?

---

## 6. Décisions de l'utilisateur (10/12)

- **Titrage supprimé**, ainsi que tout ce qui le servait (06 NaOH, 07 burette, 08 pH-mètre, table « préparation » à prérequis). **Calorimétrie (09) supprimée** aussi (validé).
- **Expériences simples** : on doit comprendre ce qu'on fait sans être chimiste.
- **Tout atteignable depuis une seule position** devant la paillasse : on ne longe plus une table de 4 m.

### Règles pour chaque expérience
1. **4 à 5 étapes maximum**, une phrase simple par étape.
2. **Carte d'intro** en 2 lignes avant de commencer : « Tu vas voir… ». **Carte de fin** en 2 lignes : « Pourquoi ? » et une équation simple.
3. **L'objet à prendre brille.** Olivia le montre et dit l'étape à voix haute (texte et animation).
4. **Petite paillasse** (environ 1,6 m) : le matériel tient dans un arc de 80 cm devant le point de téléportation, à hauteur des mains.
5. **Moins d'objets** : seulement ce qui sert.
6. Bouton **« Recommencer »** sur chaque poste.
7. **Effet final marquant** : couleur, mousse, flash, « pop ». Ajouter un **son**.
8. **Préparation obligatoire avant chaque expérience** : la paillasse démarre vide (emplacements marqués). L'élève va chercher à la réserve le matériel et les produits listés sur la fiche, puis les pose. L'expérience ne démarre que quand tout est en place. Ensuite viennent les gestes (peser, mesurer), puis la réaction.

### Liste proposée (8 expériences, numérotées 1 à 8)

Chaque expérience se joue en **2 phases**.

- **Phase A – Préparation.** Aller chercher le matériel à la réserve et le poser sur les emplacements. 4 à 5 objets ; on peut en porter 2 à la fois, un par main.
- **Phase B – Expérience.** 3 à 4 gestes, puis l'effet final.

| # | Expérience | A – Matériel à apporter | B – Gestes | Effet final |
|---|---|---|---|---|
| 1 | Tests de flamme | Bec Bunsen, anse, bécher de HCl, boîte de 4 sels + 1 inconnu | Allumer → anse dans HCl → anse dans un sel → dans la flamme | Flammes rouge, jaune, verte, lilas |
| 2 | Dentifrice d'éléphant | Éprouvette 250 mL, flacon H₂O₂, savon, colorant, pot de KI + spatule (la balance est fixe sur la paillasse) | Verser H₂O₂ → savon + colorant → peser environ 2 g de KI → verser | Colonne de mousse chaude |
| 3 | Sodium dans l'eau | Cristallisoir, écran de protection, pince, phénolphtaléine (bocal de sodium sorti par Olivia, sécurité) | Eau + indicateur → poser l'écran → sodium à la pince | Bille qui file, eau rose, pop |
| 4 | Horloge à iode | Bécher, flacon A, flacon B, chronomètre | Verser A → verser B → attendre | Virage brutal bleu-noir |
| 5 | Précipités | Portoir de 3 tubes, 3 flacons (CuSO₄, FeCl₃, Pb(NO₃)₂), flacon compte-gouttes | Verser dans chaque tube → ajouter le réactif goutte à goutte | Bleu, rouille, jaune d'or |
| 6 | Chou rouge (pH) | Portoir de 5 tubes, jus de chou, 5 flacons (citron, vinaigre, eau, bicarbonate, savon) | Jus dans les tubes → un produit par tube | Arc-en-ciel |
| 7 | Feu tricolore | Erlenmeyer + bouchon, flacon de solution, flacon d'indicateur | Verser → ajouter l'indicateur → boucher et agiter | Vert → rouge → jaune, puis retour |
| 8 | Électrolyse + POP | Cuve, 2 tubes, générateur + fils, allumette | Remplir → brancher → allumette au tube | Bulles, puis « POP » |

L'arbre d'argent est retiré : il est lent et peu spectaculaire. On peut le remettre s'il manque une expérience.

### Réserve (proposition)
- **Une réserve commune** au centre ou au fond de l'annexe, à **3 ou 4 m maximum** de chaque paillasse :
  - une armoire à verrerie ;
  - une armoire à produits, avec étiquettes et pictogrammes de danger ;
  - une étagère d'instruments (bec, balance portable, générateur, pinces).
- Chaque objet porte une étiquette claire. La fiche de la paillasse montre la liste avec ✔ quand l'objet est posé.
- Si on apporte un mauvais objet : message d'explication, et l'objet est refusé sur l'emplacement.
- À la fin : bouton « Ranger » qui remet tout en réserve, avec rangement manuel en option.
- Question restante : réserve commune, ou petite étagère derrière chaque paillasse (moins de marche) ?

### Nouveau plan de travail

| # | Tâche |
|---|---|
| 1 | Supprimer titrage, 06, 07, 08, 09, la table de prérequis et l'ordre imposé. Garder les EPI à l'entrée, une seule fois |
| 2 | Tableau d'accueil (choix de l'expérience) ; guide et Olivia par expérience |
| 3 | Réserve et paillasses compactes vides avec emplacements marqués (phase A) |
| 4 | Reprendre les expériences 1 à 5 en version simple (phase B) |
| 5 | Ajouter 6 Chou rouge, 7 Feu tricolore, 8 Électrolyse |
| 6 | Cartes intro/fin, objet qui brille, sons, bouton Recommencer, numérotation 1 à 8 |
| 7 | Primitives → modèles 3D (téléchargements avec accord) |
| 8 | Test complet à la main et correctifs |

## 7. Avancement (10/12, v2 écrite, pas encore construite dans la scène)

Code écrit et **compilé sans erreur** (vérification hors Unity) ; la scène n'est pas encore reconstruite.

- **Moteur** : `Prep.cs` (Equipment, EquipmentSlot qui refuse le mauvais matériel avec une explication, EpiItem, Halo du guide, sons générés par code, boutons Recommencer / Aller, téléportation), `Electrolysis.cs` (générateur, cuve à 2 tubes, allumette → POP), chou rouge et feu tricolore dans `Reactions.cs`.
- **Postes** (`Stations.cs`) : 8 expériences numérotées 1 à 8. Chaque poste = EPI → « Apporter le matériel de la réserve » (liste cochée sur la fiche) → 3 ou 4 gestes → BRAVO + « Pourquoi ? » + confettis + son.
- **Guide** : EPI d'abord, puis l'expérience la plus proche (ou celle choisie au tableau d'accueil) ; plus d'ordre imposé.
- **Builder v2** (`Tools > Chemistry Lab > Experiences a gestes - Construire`) : ne garde que la salle (murs, sol, plafond, porte, lumières, panneau d'objectifs, assistante) puis construit poste EPI (entrée), tableau d'accueil (8 boutons), réserve commune (z 4,4) et 8 paillasses vides (rangées z 8,6 et 12,8).

Reste à faire : lancer le builder dans Unity, tester les 8 en Play (étape auto + photos), régler les positions, puis remplacer les dernières primitives (avec accord pour les téléchargements).

## 8. Avancement (10/12, soir)

- Scène reconstruite ; les 8 expériences testées en Play par un **joueur de démo** qui fait les vrais gestes (`DemoPlayer.cs`, commande `demo all`) : 8/8 terminées, 0 erreur.
- Corrigé : un objet posé sur son emplacement comptait comme « tenu » (le guide montrait la mauvaise cible).
- Nouveaux concepts ajoutés : **Olivia parle** (bulle avec l'étape + son), **rangement bonus** après BRAVO (« range le matériel à la réserve n/N »), **pictogrammes de danger** sur les produits (corrosif, toxique, nocif, irritant, inflammable).
- Modèles 3D (accord donné) : portoirs et pince pris dans le `chemistry_set` déjà présent ; téléchargés depuis Poly Haven (CC0) : `steel_frame_shelves_01` et `plastic_container` (2 étagères avec bacs à la réserve).
- Reste : allumette, anse, écran et chronomètre en formes simples (aucun modèle CC0 sans compte trouvé) ; pissette d'eau chaude qui se renverse toute seule (cause pas trouvée).
