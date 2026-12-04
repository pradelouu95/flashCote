# Prix eBay comme source de cote (étape 3 sur 3, faite avant la publication)

Statut : À valider

## Objectif

- État initial : les cotes viennent de Cardmarket et de TCGplayer ; Topps n'a aucune cote. La
  section « Compte eBay » existe, sans clés réelles pour l'instant.
- Résultat attendu : un bouton relève sur eBay les annonces en cours pour la carte affichée et en
  tire une cote (prix le plus bas, prix de référence) affichée avec les autres et intégrée au prix
  conseillé selon un poids réglable. Seules les clés de l'application sont nécessaires, pas la
  connexion au compte vendeur. Critères : les annonces sans rapport (lots, cartes gradées, autre
  numéro) sont écartées ; les prix aberrants ne faussent pas la cote ; sans clés ou sans résultat,
  un message l'explique ; la cote eBay survit à une actualisation des autres cotes.
- Limite connue d'avance : ce sont des prix demandés, pas des prix de vente (API des ventes
  réservée à des partenaires). Aucune clé réelle disponible : mise au point sur réponses simulées.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Ebay/`, `src/AnnoncesCartes.Coeur/Modele/`,
  `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`, `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`,
  `decisions.md`, ce plan.

## Étapes

1. [x] Cœur : source « eBay », jeton d'application, recherche d'annonces, tri et résumé des prix.
2. [x] Écran : bouton de relevé, cote affichée, poids eBay dans les Réglages.
3. [x] Tests sur réponses simulées.
4. [x] README et décisions.
5. [ ] Mise au point sur de vraies annonces, avec les clés de production du propriétaire.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (`--artifacts-path`), l'application
  étant ouverte par le propriétaire :
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (`Bitmap.Save` obsolète, captures de test).
  - `dotnet test --filter "Categorie!=IA"` : 85 réussis sur 85 — 77 pour le cœur, 8 dans la fenêtre.
  - Sur réponses simulées : recherche construite pour Pokémon, One Piece (avec la version) et Topps
    (avec la collection) ; titres triés (lot, carte gradée, copie, autre numéro, autre carte
    écartés ; accents et graphies du numéro tolérés) ; prix aberrants écartés ; référence prise
    dans la moitié la moins chère ; jeton d'application demandé une fois puis réutilisé ; en-tête
    `X-EBAY-C-MARKETPLACE-ID: EBAY_FR` envoyé ; sans clés, aucun appel.
  - Dans la vraie fenêtre, serveur simulé : carte Topps sans cote, relevé, cote eBay affichée et
    cochée, prix conseillé égal à la référence, tableau des cotes qui apparaît, relecture en base.
    Capture d'écran relue.
  - Aucune nouvelle migration : la source est stockée comme un nombre.
- Bilan : la chaîne est en place mais **n'a jamais interrogé le vrai eBay**. Écrits de mémoire et
  non confirmés : l'adresse `/buy/browse/v1/item_summary/search`, le filtre
  `buyingOptions:{FIXED_PRICE}`, la forme de la réponse (`itemSummaries`, `price.value`,
  `price.currency`), l'en-tête de place de marché. Les règles de tri des titres et les seuils
  d'écart sont des choix de départ, à ajuster sur de vraies annonces. Les frais de port ne sont pas
  ajoutés au prix. Les tests marqués `IA` n'ont pas été relancés (code inchangé).
- Prochaine action : avec les clés de production, relever quelques cartes connues et comparer la
  cote obtenue à ce que montre le site.
