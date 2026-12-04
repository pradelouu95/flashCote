# Distinguer les versions d'une même carte

Statut : À valider

## Objectif

- État initial : signalement du propriétaire sur la carte One Piece OP18-031 (Nico Robin). Faits
  vérifiés dans la base et chez TCGplayer : ce numéro existe en trois illustrations (normale, art
  alternatif, manga) cotées d'environ 2 € à plus de 950 € ; l'application affichait l'image de la
  première trouvée, sans lien avec la cote cochée, et l'IA ne lisait que le numéro.
- Résultat attendu : les versions d'un numéro sont présentées avec image, nom et prix ; choisir la
  sienne met à jour l'image de référence, les cotes retenues, le prix et l'annonce ; l'IA peut
  désigner la version en comparant la photo aux images de référence. Critères : sur OP18-031, la
  version manga est sélectionnable et retrouvée par l'IA à partir de la photo réelle ; la version
  est conservée après enregistrement ; la base existante est migrée sans perte.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (modèle, catalogue One Piece, annonces,
  identification, données et migration), `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`,
  `decisions.md`, ce plan.

## Étapes

1. [x] Modèle : version sur l'article, clé, nom et image de version sur chaque cote ; migration.
2. [x] One Piece : nom et image de chaque version TCGplayer ; cotes Cardmarket appariées par rang
   de prix quand le nombre de versions est le même.
3. [x] Annonce : la version (hors « Normale ») figure dans le titre et la description.
4. [x] Écran : vignettes des versions, choix au clic, image de référence qui suit.
5. [x] IA : comparaison de la photo aux images de référence ; enchaînement automatique après une
   reconnaissance sur photo, bouton sinon.
6. [x] Tests, README, décisions.

## Vérification

- Contrôles (27/11/2026) :
  - `dotnet build` : 0 erreur, 1 avertissement déjà connu (`Bitmap.Save` obsolète, test de capture).
  - `dotnet test` : 52 réussis sur 52 — 47 pour le cœur, 5 dans la fenêtre.
  - `dotnet test --filter "Categorie!=Reseau&Categorie!=IA"` : 42 réussis sur 42.
  - Dans la vraie fenêtre, sur les données réelles d'OP18-031 : trois versions affichées, « Normale »
    par défaut avec sa propre image ; le choix de « Manga » change l'image, retient les deux cotes
    manga, fait passer le prix conseillé d'environ 2 € à 992 € et ajoute « Manga » au titre ; relu
    après enregistrement. Capture d'écran relue.
  - Appel réel à Claude Code avec la photo du propriétaire (téléphone, carte holo sous pochette,
    tenue en main) et les trois images de référence : version « Manga » désignée. Même résultat
    avec l'image de catalogue.
  - Lancement réel de l'application sur la base existante : migration appliquée, chargement réussi.
- Bilan : le cas signalé est corrigé. Limites :
  - l'enchaînement complet dans la fenêtre (reconnaître, utiliser la carte, version choisie par
    l'IA) n'a pas été rejoué d'un seul tenant : chaque maillon l'a été séparément ;
  - une seule carte et une seule photo réelle testées pour le choix de version par l'IA ;
  - l'appariement Cardmarket repose sur le rang de prix : juste sur ce cas, non garanti ailleurs ;
    il n'est pas tenté quand les deux sources ne comptent pas le même nombre de versions ;
  - Pokémon n'est pas concerné : les variantes normale, reverse et holo partagent la même image
    et restent des cases à cocher ;
  - les images TCGplayer portent la mention « SAMPLE » et sont en anglais.
- Prochaine action : sur la carte déjà enregistrée, cliquer sur « Actualiser les cotes » pour faire
  apparaître ses versions.
