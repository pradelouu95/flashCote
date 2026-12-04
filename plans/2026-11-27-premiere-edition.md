# Première édition des cartes Pokémon anciennes

Statut : À valider

## Objectif

- État initial (cas du propriétaire : Typhlosion 18/111 Neo Genesis, sans tampon « Édition 1 ») :
  TCGplayer donne deux variantes, « Première édition holo » (599,99 $) et « Édition illimitée
  holo » (191,14 $). Faute de variante « normale » ou « holo », la première renvoyée est cochée :
  la Première édition, d'où un prix conseillé de 210 € au lieu d'environ 120 €. L'IA ne cherche pas
  le tampon, et rien dans la fiche ni dans l'annonce ne dit l'édition.
- Résultat attendu :
  - par défaut, jamais la Première édition quand une autre variante existe ;
  - l'IA dit si la carte porte le tampon « Édition 1 » / « 1st Edition » ;
  - une case « 1ère édition » dans la fiche, proposée quand le catalogue distingue les éditions :
    elle bascule la cote TCGplayer retenue entre première édition et édition illimitée ;
  - titre et description citent la première édition ; le relevé eBay sépare les deux éditions.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (Modele, Catalogue, Identification, Annonces,
  Ebay, Donnees), `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Choix par défaut des variantes TCGplayer.
2. [x] Modèle et migration : première édition.
3. [x] IA : tampon « Édition 1 ».
4. [x] Fiche : case, bascule des cotes ; annonce et relevé eBay.
5. [x] Tests, README, décisions.

## Vérification

- Contrôles (27/11/2026) : `dotnet build` 0 erreur ; `dotnet test` complet : 194 réussis, 2 ignorés,
  1 échec étranger au sujet (un test IA a reçu « quota atteint » de Claude Code, abonnement épuisé
  par les essais du jour). Relancé seul une fois le quota rétabli : réussi. Vrai catalogue : Typhlosion neo1-18 en édition illimitée
  par défaut ; la case bascule cote, prix et titre, et survit à l'enregistrement. Vraie IA sur la
  photo du propriétaire : pas de tampon vu (juste). Capture relue.
- Bilan : fait. Limites : la lecture d'un vrai tampon « Édition 1 » n'a pas été éprouvée (aucune
  photo de première édition) ; la cote Cardmarket de TCGdex ne distingue pas les éditions.
