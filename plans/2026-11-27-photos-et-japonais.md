# Retirer une photo, et prise en charge des cartes japonaises

Statut : À valider

## Objectif

- État initial :
  - une photo ajoutée à une carte ne peut plus être retirée (demande mal comprise à la tâche
    précédente, où un bouton de suppression de carte a été ajouté à la place) ;
  - cartes japonaises : l'IA renvoie le nom en japonais (« サボ ») ; pour Pokémon la recherche se
    fait dans le catalogue français, où les séries japonaises n'existent pas ; les cotes affichées
    sont celles des éditions occidentales, sans que rien ne le signale. Vérifié par appel réel : le
    catalogue TCGdex existe en japonais (204 séries, images, cotes Cardmarket des cartes japonaises).
- Résultat attendu :
  - chaque vignette de photo porte un bouton pour la retirer ; la copie faite par l'application est
    supprimée, l'original de l'utilisateur n'est jamais touché ;
  - Pokémon en japonais : recherche dans le catalogue japonais (par numéro et taille de série),
    fiche avec la cote de la carte japonaise, nom lisible en français suivi du nom japonais ;
  - l'IA donne aussi le nom en alphabet latin quand le nom imprimé ne l'est pas ;
  - One Piece en japonais : pas de source de cote propre ; un avertissement le dit dans la fiche.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Catalogue/`, `src/AnnoncesCartes.Coeur/Identification/`,
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Bouton de retrait sur chaque photo.
2. [x] Catalogue Pokémon japonais : recherche, fiche, nom français par numéro de Pokédex.
3. [x] Consigne de l'IA : nom en alphabet latin ; repli sur le catalogue français.
4. [x] Avertissement de cote pour les cartes japonaises sans source propre.
5. [x] Tests, README, décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé, l'application étant ouverte :
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (`Bitmap.Save` obsolète, captures de test).
  - `dotnet test` complet, appels à l'IA compris : 100 réussis sur 100 — 85 pour le cœur, 15 dans
    la fenêtre.
  - Photos, dans la vraie fenêtre : trois photos ajoutées, celle du milieu retirée ; sa copie
    disparaît du disque, les originaux restent, la carte est enregistrée sans autre action ; une
    photo étrangère à la carte n'est ni retirée ni supprimée.
  - Japonais, par appels réels : « Pikachu 025/165 » avec la langue Japonais donne la carte
    `SV2a-025` du catalogue japonais ; le nom japonais seul suffit aussi ; fiche « Pikachu ピカチュウ »,
    série « SV2a ポケモンカード151 », image et cotes Cardmarket de l'édition japonaise, langue reportée
    dans le titre. Mises en garde affichées pour une carte japonaise restée sur une fiche française,
    et pour One Piece. Capture d'écran relue : les caractères japonais s'affichent.
  - IA, sur la photo réelle de la carte japonaise Sabo : nom imprimé « サボ », nom latin « Sabo »,
    numéro P-105, langue Japonais.
- Bilan : fait. Limites :
  - piège rencontré et corrigé : le filtre `dexId=25` du catalogue est une recherche « contient »
    (25 ramenait 252, « Arcko ») ; il faut `dexId=eq:25` ;
  - aucune photo réelle de carte Pokémon japonaise n'était disponible : la chaîne IA complète n'a
    été éprouvée en japonais que sur One Piece ;
  - une carte Dresseur ou Énergie japonaise n'a pas de numéro de Pokédex : son nom reste en
    japonais, sauf si l'IA l'a lue (le nom latin qu'elle donne est alors repris) ;
  - One Piece : aucune source ne donne la cote des éditions japonaises ; l'avertissement le dit,
    sans corriger le prix ;
  - le bouton ✕ des photos n'a pas été cliqué à l'écran : le test appelle la commande qu'il déclenche ;
  - le bouton de suppression par carte ajouté à la tâche précédente est conservé.
- Prochaine action : essai par le propriétaire sur ses cartes japonaises.
