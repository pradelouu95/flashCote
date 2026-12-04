# Traiter un dossier de photos en une fois

Statut : À valider

## Objectif

- État initial : chaque carte se crée une à une — nouvelle carte, ajout des photos, « Reconnaître
  avec l'IA », « Utiliser cette carte », choix de la version.
- Résultat attendu : un bouton « Traiter un dossier de photos » ; l'utilisateur désigne un dossier
  où il a déposé ses photos, et pour chacune l'application crée la carte, la fait lire par l'IA, la
  cherche dans le catalogue, choisit la version, calcule le prix et rédige l'annonce, sans
  intervention. Les cartes sur lesquelles un doute subsiste portent une remarque visible.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Identification/`, `src/AnnoncesCartes.Coeur/Modele/`,
  `src/AnnoncesCartes.Coeur/Donnees/`, `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`,
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Choix de conception

- Les cartes naissent dans la section et le dossier affichés : c'est la section qui dit à l'IA de
  quel jeu il s'agit.
- Regroupement : 1 photo par carte, ou 2 (recto puis verso), dans l'ordre des noms de fichiers.
- Une photo traitée est déplacée dans le sous-dossier « Traitées » du dossier choisi : relancer le
  bouton ne recrée pas les mêmes cartes. Une photo non traitée (arrêt, panne) reste en place.
- Rien n'est demandé en cours de route : le premier résultat du catalogue est pris, la version
  est choisie par l'IA. Tout doute est écrit dans une remarque portée par la carte.
- Panne de l'IA ou du réseau : le lot s'arrête, plutôt que de consommer l'abonnement pour rien.

## Étapes

1. [x] Cœur : lister et regrouper les photos d'un dossier, les ranger une fois traitées.
2. [x] Remarque « à vérifier » sur l'article (migration), affichée dans la liste et la fiche.
3. [x] Traitement par lot dans la fenêtre : bouton, photos par carte, arrêt, avancement.
4. [x] Tests, README, décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé :
  - `dotnet ef migrations add RemarqueSurArticle` : migration créée (colonne `Remarque`).
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (`Bitmap.Save` obsolète, captures de test).
  - `dotnet test` complet, appels à l'IA compris : 106 réussis sur 106 — 88 pour le cœur, 18 dans
    la fenêtre.
  - Cœur : ordre naturel des fichiers (« IMG_2 » avant « IMG_10 »), autres fichiers et sous-dossier
    « Traitées » ignorés, regroupement par paire, rangement sans écrasement.
  - Fenêtre, IA simulée, sans réseau (Topps) : trois photos donnent trois cartes dans l'ordre des
    fichiers, avec remarque (sans catalogue, lecture hésitante, carte non reconnue) ; copies
    présentes, originaux déplacés dans « Traitées », tout relu depuis la base ; « J'ai vérifié »
    retire la marque ; relancer ne recrée rien ; nombre impair en recto-verso refusé sans appel à
    l'IA ; panne à la deuxième photo : première carte gardée, deux photos restées en place, copie
    supprimée.
  - Fenêtre, IA simulée, vrais catalogues : « Pikachu 025/165 » devient `sv03.5-025` avec cotes,
    prix et titre, sans remarque ; une carte inconnue du catalogue est créée avec le nom lu et une
    remarque ; « Sabo P-105 » reçoit la version SP désignée par l'IA.
  - De bout en bout avec la vraie IA : une photo de Pikachu déposée dans un dossier devient une
    carte identifiée, cotée et rédigée ; la photo est rangée.
  - Capture d'écran relue : bouton, case recto-verso, marques « à vérifier », encadré de remarque.
- Bilan : fait. Limites :
  - la vraie IA n'a traité qu'un lot d'une seule photo (image de catalogue, pas une photo de
    téléphone) ; aucun lot réel de plusieurs dizaines de photos n'a été lancé ;
  - le bouton « Arrêter le traitement » n'a pas été éprouvé pendant un appel réel à l'IA ; l'arrêt
    sur panne, qui suit le même chemin, l'est ;
  - le sélecteur de dossier de Windows n'est pas couvert par les tests (il y est simulé) ;
  - le jeu n'est pas deviné : un dossier mélangeant Pokémon et One Piece serait mal lu ;
  - les photos sont traitées une à une (environ 10 à 30 secondes par carte) ; pas de traitement
    en parallèle.
- Prochaine action : essai par le propriétaire sur un petit dossier de vraies photos.
