# Section Numismatique (pièces de monnaie)

Statut : À valider

## Objectif

- État initial : trois sections (Pokémon, One Piece, Topps), toutes de cartes. Topps n'a pas de
  catalogue (`SourceSaisieLibre`) : l'IA remplit la fiche, le prix vient du relevé eBay ou de la
  saisie. L'état suit l'échelle des cartes (Neuf… Abîmé) ; titre, description, Vinted et export
  parlent de « carte ».
- Choix du propriétaire (28/11/2026) : pièces seulement (ni billets, ni médailles, ni coffrets) ;
  prix par le relevé eBay seul ; échelle d'état française (B, TB, TTB, SUP, SPL, FDC).
- Résultat attendu :
  - une quatrième section « Numismatique », sans catalogue ;
  - fiche d'une pièce : Nom (valeur et désignation), Année (millésime, lettre d'atelier),
    Pays, Qualité de frappe (BU, BE), état en échelle française, gradation PCGS / NGC ; ni langue,
    ni numérotation, ni produit scellé ;
  - l'IA lit une pièce (avers et revers) avec une consigne propre, et reconnaît une pièce déposée
    dans une autre section ;
  - titre, description et fiche Vinted propres aux pièces ; relevé eBay par nom, année, qualité
    et gradation ;
  - export eBay : catégorie des pièces à saisir dans les Réglages (aucun identifiant n'a pu être
    vérifié) ; sans elle, les pièces ne sont pas exportées et le message le dit.
- Correspondance des états (même valeur stockée, coefficients de prix partagés) : Neuf = FDC,
  Quasi neuf = SPL, Excellent = SUP, Bon = TTB, Joué = TB, Abîmé = B.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (Modele, Catalogue, Identification, Annonces,
  Ebay, Prix), `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Modèle : `Jeu.Numismatique`, libellés d'état des pièces, sociétés PCGS et NGC.
2. [x] IA : consigne des pièces (« 2026-11-28.1 »), lecture du jeu « pièce de monnaie », relecture
   avec la bonne consigne quand l'IA voit une pièce parmi les cartes (ou l'inverse).
3. [x] Annonce, Vinted, relevé eBay, export.
4. [x] Fenêtre : section (sections sur deux lignes), libellés et champs propres aux pièces ; Réglages.
5. [x] Tests, README, décisions.

## Vérification

- Contrôles (28/11/2026) :
  - `dotnet build` : 0 erreur ; les 2 avertissements étaient déjà là.
  - `dotnet test` complet, vraie IA comprise : 222 réussis, 2 ignorés (photos du propriétaire
    absentes : carte gradée, carte Topps), 0 échec.
  - Nouveaux tests : `NumismatiqueTests` du cœur (27 cas : états, titre et description, IA, relevé
    eBay, export) et deux tests de la fenêtre.
  - Vraie IA sur deux photos libres d'une 10 francs Génie de la Bastille 1988 (Wikimedia
    Commons), déposées dans un lot de la section Pokémon : pièce reconnue, rangée dans
    Numismatique ; nom, année 1988 et pays France justes ; aucune qualité de frappe inventée.
    Premier essai en échec, la consigne des cartes effaçant le jeu lu : corrigé.
  - Captures relues : fiche d'une pièce, puis pièce lue par l'IA.
- Bilan : fait. Limites :
  - le relevé eBay des pièces n'a pas été essayé sur le vrai eBay (clés absentes) ;
  - la catégorie eBay des pièces reste à saisir par le propriétaire ;
  - l'état n'est pas estimé par l'IA, il se choisit à la main ;
  - le bilan d'un lot compte une pièce trouvée dans une section de cartes comme « carte(s)
    créée(s) dans Pokémon », mais la remarque de la pièce dit où elle a été rangée.
- Prochaine action : aucune ; validation par le propriétaire.
