# Images et cotes TCGplayer manquantes pour certaines cartes One Piece

Statut : À valider

## Objectif

- État initial : signalement du propriétaire, une carte sans image alors qu'une autre en a une.
  Faits vérifiés dans sa base et chez TCGplayer : la carte Sabo P-105 (promotionnelle) a ses neuf
  cotes Cardmarket mais ni image ni cote TCGplayer. L'application cherchait les cartes TCGplayer
  dans le groupe dont l'abréviation correspond au préfixe du numéro (« OP18 ») ; aucun groupe ne
  s'appelle « P », et P-105 se trouve dans d'autres groupes, sous plusieurs tirages.
- Résultat attendu : toute carte One Piece connue de TCGplayer est retrouvée par son numéro, quel
  que soit son groupe, avec image, versions et cotes. Critères : P-105 obtient une image et ses
  versions ; OP18-031 et OP01-001 donnent les mêmes résultats qu'avant ; le temps d'attente reste
  court ; une panne partielle du service ne cache pas de cartes durablement.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Catalogue/`, `tests/`, `decisions.md`, ce plan.

## Étapes

1. [x] Index de toutes les cartes TCGplayer du jeu par numéro, construit une fois par jour et gardé
   dans le cache ; les images restent téléchargées à l'affichage seulement.
2. [x] Tests : lecture d'exemples, puis construction réelle de l'index et fiche de P-105.
3. [x] Décision consignée.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé, l'application étant ouverte :
  - `dotnet build` : 0 erreur.
  - `dotnet test --filter "Categorie!=IA"` : 85 réussis sur 85 — 77 pour le cœur, 8 dans la fenêtre.
  - Appel réel : index construit à partir des 90 groupes en deux secondes environ, fichier de plus
    de 100 Ko écrit dans le cache ; P-105 obtient une image TCGplayer, au moins deux versions
    nommées avec chacune son image, et une extension réelle à la place de « P » ; OP01-001 et
    OP18-031 (parcours dans la fenêtre) inchangés.
- Bilan : corrigé pour les cartes présentes chez TCGplayer. Limites :
  - une carte absente de TCGplayer (exclusivité japonaise, par exemple) reste sans image ;
  - Pokémon : quelques cartes du catalogue TCGdex n'ont pas d'image, ce que ce changement ne traite pas ;
  - les tests marqués `IA` n'ont pas été relancés (code inchangé).
- Prochaine action : sur la carte Sabo déjà enregistrée, « Actualiser les cotes ».

## Complément du même jour : la carte est une version SP, pas une carte de tournoi

- Précision du propriétaire, confirmée sur sa photo : la carte porte le numéro P-105 et le logo SP.
  Avec l'index complet, TCGplayer connaît six versions de P-105 parues dans des séries différentes,
  dont « Sabo (P-105) (SP) » dans une série de boosters, vers 56 $ ; Cardmarket en liste neuf, de
  0,10 € à 61 €, sans les nommer.
- Corrections (chemins ajoutés : `src/AnnoncesCartes.Coeur/Modele/`, `Donnees/` et migration,
  `src/AnnoncesCartes.Bureau/`) :
  - le numéro entre parenthèses dans le nom d'un produit n'est plus pris pour une version
    (« P-105 · SP » devient « SP », « P-105 » devient « Normale ») ;
  - chaque version garde sa série (`ExtensionVersion`) : choisir la version met à jour l'extension ;
  - quand une source liste plusieurs prix sans nom de version, son prix le plus bas n'est gardé
    que pour la version la moins chère ; pour une autre version aucune de ses lignes n'est cochée
    d'office, l'utilisateur coche celle qui correspond ;
  - à défaut de choix connu, la version la moins chère est sélectionnée plutôt qu'aucune.
- Contrôles : `dotnet test --filter "Categorie!=IA"` : 88 réussis sur 88. Dans la vraie fenêtre, sur
  les données réelles : six versions, « SP » sélectionnable, série, image, titre et prix (environ
  51 €) qui suivent, aucune ligne Cardmarket cochée d'office. Chaîne IA rejouée d'un seul tenant
  avec la photo du propriétaire (carte japonaise) : numéro lu, carte trouvée, version SP désignée.
  Migration appliquée sur une copie de la base réelle : deux cartes conservées.
- Limites : les cotes sont celles des versions anglaises (TCGplayer) ; une carte japonaise peut
  valoir un prix différent. Les lignes Cardmarket restent à cocher à la main pour cette carte.

## Second complément : la plus chère d'abord

- Demande du propriétaire : présenter et retenir par défaut la version la plus chère, puisqu'on ne
  met pas en vente des cartes à quelques centimes. Fait : versions et lignes de cotes triées par
  prix décroissant, plus chère présélectionnée, prix Cardmarket le plus haut gardé pour elle seule
  quand l'appariement est impossible. Message et aide de l'écran adaptés.
- Contrôles : `dotnet test` complet, appels à l'IA compris : 92 réussis sur 92 — 81 pour le cœur,
  11 dans la fenêtre. Sur les données réelles : P-105 s'ouvre sur « SP » (série, image, titre,
  environ 51 € et plus avec Cardmarket), OP18-031 sur « Manga » ; la version normale reste
  accessible d'un clic et retrouve alors son petit prix.
- Limite : pour Pokémon, les variantes normale, reverse et holo ne sont pas concernées.
