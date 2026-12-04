# Produits scellés et quantité

Statut : À valider

## Objectif

- État initial : l'outil ne connaît que des cartes à l'unité, en un exemplaire. Les produits neufs
  scellés (boosters, displays, ETB, coffrets, tins, decks) ne peuvent être ni cherchés ni cotés.
- Vérifié par téléchargement (27/11/2026) : Cardmarket publie aussi la liste des produits scellés
  (`products_nonsingles_6.json` pour Pokémon, 5 199 produits ; `products_nonsingles_18.json` pour
  One Piece, 835 produits), et leurs prix figurent dans les mêmes fichiers de cotes que les cartes
  (ETB 151 : tendance 370 € ; display Paramount War : 351 €).
- Résultat attendu :
  - un article est une carte ou un produit scellé, et porte une quantité (cartes comprises) ;
  - un produit scellé Pokémon ou One Piece se cherche par son nom dans le catalogue Cardmarket des
    produits scellés et reçoit sa cote ; pas d'état ni de gradation, pas de lecture par l'IA ;
  - titre, description, fiche Vinted et export eBay adaptés (« Neuf scellé », quantité) ; le relevé
    eBay sait chercher un produit scellé.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (Modele, Catalogue, Annonces, Ebay, Donnees),
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Modèle et migration : nature, quantité (1 pour les articles existants).
2. [x] Catalogue des produits scellés (Cardmarket), recherche et fiche.
3. [x] Annonce, fiche Vinted, export eBay, relevé eBay.
4. [x] Fenêtre : création d'un produit scellé, type d'article, quantité, champs propres aux cartes masqués.
5. [x] Tests, README, décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (application ouverte) :
  - `dotnet ef migrations add ProduitsScellesQuantite` : colonnes `Nature` et `Quantite` (1 par
    défaut pour les articles existants). Piège corrigé avant validation : un remplacement de texte
    avait ajouté ces champs à la classe `Dossier` aussi ; migration retirée et refaite.
  - `dotnet build` : 0 erreur.
  - `dotnet test` complet, appels réseau et IA compris : 176 réussis, 2 ignorés — 147 pour le cœur,
    22 dans la fenêtre, 7 pour le serveur. Les deux ignorés sont les tests sur les photos réelles
    du propriétaire (Edward.Newgate, Thanos), retirées de l'application depuis ; ils avaient réussi.
  - Cœur : lecture des produits et des seules cotes utiles, recherche (tous les mots, nom le plus
    proche puis le plus cher), types en français, titre et description « neuf scellé » avec
    quantité, quantité d'une carte dans sa description, export (quantité, état 1000), relevé eBay
    (nom complet exigé, produits vides, ouverts ou en lot écartés, mention « (Non-English) » retirée).
  - Fenêtre, vrais fichiers Cardmarket : « 151 Elite Trainer Box » trouvée, cotée (370,34 € ce
    jour), quantité 3 saisie dans le vrai champ, titre, sous-titre « Scellé · × 3 », export
    (quantité 3, état 1000), relu depuis la base ; « Paramount War Booster Box » (One Piece) trouvée
    et cotée en cochant la case après coup. Capture relue.
- Bilan : fait. Limites :
  - pas d'image pour les produits scellés (Cardmarket n'en fournit pas) ;
  - pas de lecture par l'IA d'une photo de produit scellé : recherche par nom uniquement ;
  - Topps : pas de catalogue de produits scellés, saisie à la main ;
  - export eBay : même catégorie que les cartes (non vérifiée pour les produits scellés), état
    1000 écrit de mémoire ;
  - Vinted ne gère pas de quantité par annonce : la quantité n'apparaît que dans la description.
- Prochaine action : essai par le propriétaire sur ses produits scellés.

## Suite : reconnaissance par l'IA (27/11/2026)

- Retour du propriétaire : pas de lecture par l'IA pour les produits, et une fiche de produit
  vide affichait « Carte à identifier ».
- Fait : l'IA dit si la photo montre une carte ou un produit scellé (consigne `2026-11-27.8`) et,
  pour un produit, donne son nom commercial anglais ; la fiche suit (une carte reconnue comme
  produit devient produit, et inversement), puis la recherche se fait dans le catalogue des
  produits, à la lecture manuelle comme dans un lot. La recherche de produits tolère un nom écrit
  autrement (deux tiers des mots suffisent quand aucun produit ne les porte tous), ignore
  « Pokémon », « One Piece », « TCG », et comprend « ETB » et « Display ». Fiche vide :
  « Produit à identifier ».
- Contrôles : vraie IA sur deux images réelles de produits (TCGplayer) : l'ETB 151, créée comme une
  carte, devient un produit et se retrouve dans le catalogue ; la display Paramount War, déposée
  dans un lot depuis la section Pokémon, devient un produit One Piece coté (351,47 €). Suite
  complète : 181 réussis, 2 ignorés (photos du propriétaire retirées). Capture relue.
- Finitions (vérifiées le 28/11/2026) : la remarque « plusieurs produits correspondaient » n'est
  plus faite quand le premier porte exactement le nom lu ; la zone de recherche indique « Nom du
  produit » pour un produit. Tests hors IA : 189 réussis ; vraie IA (fenêtre) : 4 réussis,
  2 ignorés (photos du propriétaire absentes).
