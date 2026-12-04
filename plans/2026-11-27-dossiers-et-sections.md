# Sections par type de carte, dossiers et cartes Topps

Statut : À valider

## Objectif

- État initial : toutes les cartes sont dans une seule liste ; le jeu se choisit carte par carte ;
  seuls Pokémon et One Piece existent.
- Résultat attendu :
  - en haut de la liste, une section par type de carte : Pokémon, One Piece, Topps ;
  - dans chaque section, des dossiers créés par l'utilisateur (créer, renommer, supprimer), avec
    « Toutes les cartes » et « Sans dossier » ; une carte se range dans un dossier depuis sa fiche ;
    une nouvelle carte est créée dans la section et le dossier affichés ;
  - Topps à l'essai : pas de catalogue ni de cote gratuits connus pour ces cartes, donc saisie
    libre du nom, du numéro et de la collection, lecture possible par l'IA, prix saisi à la main.
  Critères : supprimer un dossier ne supprime aucune carte ; les dossiers et le rangement sont
  conservés après redémarrage ; la base existante est migrée sans perte ; l'export eBay porte
  toujours sur toutes les annonces validées, toutes sections confondues.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (modèle, données et migration, catalogue,
  prix, identification), `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Cœur : type Topps, dossiers, rangement des cartes, migration, catalogue en saisie libre.
2. [x] Écran : sections, dossiers, rangement depuis la fiche, saisie libre pour Topps.
3. [x] Tests et capture d'écran.
4. [x] README et décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (`--artifacts-path`), l'application
  étant ouverte par le propriétaire :
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (`Bitmap.Save` obsolète, captures de test).
  - `dotnet test` complet, appels à l'IA compris (la consigne a changé pour Topps) : 74 réussis
    sur 74 — 66 pour le cœur, 8 dans la fenêtre. Hors IA après les dernières retouches : 71 sur 71.
  - Parcours dans la vraie fenêtre, sans réseau : trois sections ; création d'un dossier (nom vide
    et doublon refusés) ; carte Topps créée dans le dossier affiché, décrite à la main, annonce
    rédigée au fil de la saisie, pas de mention « à vérifier », validée avec un prix saisi ; carte
    rangée depuis sa fiche ; compteurs justes ; filtre par dossier ; renommage ; les autres
    sections ne voient ni ces cartes ni ce dossier ; export eBay incluant une carte d'une autre
    section que celle affichée ; relecture en base ; suppression du dossier sans perte de carte.
    Capture d'écran relue.
  - Migration appliquée sur une copie de la base réelle du propriétaire : la carte existante est
    retrouvée avec sa version et ses six cotes.
- Bilan : fonctionne. Limites :
  - Topps n'a ni catalogue ni cote : c'est voulu, faute de source gratuite connue. La lecture d'une
    carte Topps par l'IA n'a pas été essayée sur une vraie photo (aucune disponible) ;
  - la catégorie eBay des réglages est unique et vaut pour les cartes à jouer ; les cartes de sport
    relèvent d'une autre catégorie, à régler avant un export de cartes Topps ;
  - pas de glisser-déposer : une carte se range par la liste « Rangée dans » de sa fiche, une à la
    fois ; pas de sous-dossiers ;
  - le jeu d'une carte ne se change plus après création (il suit la section) ;
  - la numérotation des étapes saute de 3 à 5 pour Topps, l'étape des cotes étant masquée ;
  - dans le projet de tests de la fenêtre, le filtre combiné `Categorie!=Reseau&Categorie!=IA` ne
    sélectionne aucun test : utiliser `--filter "Categorie=Local"` pour le test hors réseau.
- Prochaine action : essai par le propriétaire avec de vraies cartes Topps.
