# Export eBay : caractéristiques, lieu, retours et délai dans les brouillons

Statut : À valider

## Objectif

- État initial : le fichier de brouillons porte le titre, le prix, la quantité, l'état général et la
  description. Premier import réel par le propriétaire le 01/12/2026 : accepté (deux brouillons
  créés), mais chaque brouillon reste à compléter à la main — caractéristique obligatoire « Jeu »,
  état de la carte, lieu, retours, livraison, photos.
- Essais du propriétaire sur le vrai eBay (01/12/2026), un brouillon chacun :
  - format brouillons + colonnes `C:Jeu`, `C:Nom de la carte`, `C:Numéro de carte`, `C:Set`,
    `C:Langue`, `C:État de la carte`, `C:Finition` : accepté ;
  - le même + `Location`, `ReturnsAcceptedOption`, `DispatchTimeMax` : accepté ;
  - modèle de catégorie avec l'action `Draft` : refusé (« Unable to find Task Action Id for task
    Draft »). Ce modèle ne sait que publier, ce qui exige une photo déjà en ligne.
- Résultat attendu : l'export des brouillons porte ces colonnes, remplies depuis la fiche de la
  carte et depuis trois réglages nouveaux (lieu, retours acceptés, délai d'expédition).
- Hors périmètre : la livraison (colonnes à éprouver par un nouvel essai) et les photos
  (impossibles par fichier : il faut une adresse Internet ; ce sera fait par l'API eBay).
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Annonces/ExportEbay.cs`,
  `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`, `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`,
  `decisions.md`, ce plan.

## Étapes

1. [x] Colonnes de caractéristiques et correspondances (jeu, langue, état de la carte).
2. [x] Réglages : lieu, retours, délai d'expédition ; colonnes correspondantes.
3. [x] Tests, README, décisions.

## Vérification

- Contrôles (01/12/2026), compilés dans un dossier séparé, l'application étant ouverte :
  - `dotnet build` : 0 erreur.
  - `dotnet test` hors appels à l'IA : 229 réussis sur 229 — 200 pour le cœur (dont 14 nouveaux
    dans `ExportEbayTests`), 22 dans la fenêtre, 7 pour le serveur. Un test existant comparait la
    ligne entière à l'ancien format : il vérifie maintenant son début.
  - Les noms de colonnes et les valeurs sont ceux des fichiers d'essai acceptés par eBay.
- Bilan : fait. Limites :
  - le fichier produit par le nouvel export n'a pas encore été importé lui-même : seuls les
    fichiers d'essai écrits à la main l'ont été ; la colonne `C:Caractéristiques` n'y figurait pas ;
  - l'écran des Réglages a été relu sur capture lors de la tâche suivante (modèle HTML) ;
  - voir decisions.md pour les limites de fond (photos, livraison, autres catégories).
- Prochaine action : import d'un export réel par le propriétaire ; essai des colonnes de livraison.
