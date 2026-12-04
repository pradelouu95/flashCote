# Cartes gradées

Statut : À valider

## Objectif

- État initial : une carte n'a qu'un état (Neuf à Abîmé). Une carte gradée (dans un boîtier scellé
  PSA, BGS, CGC…) est traitée comme une carte brute : l'IA ne lit pas l'étiquette, le prix vient des
  cotes de la carte brute avec le coefficient d'état, le relevé eBay écarte précisément les annonces
  gradées, et l'annonce ne mentionne pas la note.
- Résultat attendu :
  - la fiche porte la société de gradation, la note et le numéro de certificat ;
  - l'IA reconnaît une carte en boîtier de gradation et lit son étiquette ;
  - prix d'une carte gradée : seules les cotes eBay comptent, sans coefficient d'état ; le relevé
    eBay cherche et ne retient que les annonces de la même société et de la même note ;
  - titre et description citent la note ; l'export eBay utilise la condition « gradée ».
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (Modele, Identification, Prix, Annonces, Ebay,
  Donnees), `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Modèle et migration : société, note, certificat.
2. [x] IA : lecture de l'étiquette de gradation (consigne, schéma, lecture de la réponse).
3. [x] Prix, relevé eBay, annonce, export.
4. [x] Fenêtre : saisie de la gradation, application de la lecture de l'IA (manuelle et par lot).
5. [x] Tests, README, décisions.

## Vérification

- Contrôles (27/11/2026), sur le nouveau PC :
  - `dotnet ef migrations add CartesGradees` : trois colonnes ajoutées. Piège rencontré :
    `dotnet-tools.json`, venu d'une archive, était bloqué par Windows (« provient d'un autre
    ordinateur ») ; débloqué, puis `dotnet tool restore`.
  - `dotnet build` : 0 erreur.
  - `dotnet test` complet, appels réseau et IA compris : 138 réussis sur 138 — 111 pour le cœur,
    20 dans la fenêtre, 7 pour le serveur.
  - Cœur : lecture de l'étiquette dans la réponse de l'IA (« Beckett » ramené à « BGS », « 9,5 » à
    « 9.5 ») ; carte nue sans gradation ; prix d'une carte gradée sans catalogue ni coefficient
    d'état ; recherche eBay « … PSA 10 » ; titres retenus ou écartés (PSA 10 oui, PSA9 non, BGS 10
    non, lot non ; BGS 9,5 avec point ou virgule) ; carte non gradée qui écarte les annonces
    gradées ; titre et description avec note et certificat, note jamais coupée ; export en 2750.
  - Fenêtre, IA simulée : lot de trois cartes (PSA 10 avec certificat, BGS sans note, carte nue) ;
    champs, titre, sous-titre, remarques ; la liste « Gradation » garde son choix quand on change de
    carte ; tout relu depuis la base ; repasser en « Non gradée » remet l'état dans le titre.
    Capture relue.
  - Vraie IA, photo d'une carte nue : aucune gradation inventée.
- Bilan : fait. Limites :
  - **aucune photo réelle de carte gradée** n'a été lue par la vraie IA : la lecture de l'étiquette
    n'est éprouvée qu'avec une IA simulée. C'est le premier essai à faire ;
  - le prix d'une carte gradée dépend du relevé eBay, qui demande les clés eBay (non encore
    disponibles) ; sans elles, le prix se saisit à la main ;
  - export eBay : la condition 2750 est écrite de mémoire ; eBay demande probablement aussi la
    société et la note dans des champs dédiés, que le fichier ne contient pas. À vérifier au premier
    import réel ;
  - Vinted : rien de propre aux cartes gradées hormis le texte de l'annonce.
- Prochaine action : essai par le propriétaire sur une carte gradée réelle.

## Suite : premier essai réel (27/11/2026)

- Constat sur la photo du propriétaire (One Piece OP02-001 Edward.Newgate, Collect Aura 9.5) : l'IA
  a tout lu juste, mais la carte avait été créée dans la section Pokémon ; la recherche s'est faite
  dans le catalogue Pokémon, sans résultat. « Edward.Newgate », avec le point, est le nom officiel.
- Corrections : l'IA dit aussi le jeu de la carte (consigne `2026-11-27.6`) ; s'il diffère de la
  section, la carte change de jeu, quitte son dossier (propre à l'autre jeu) et la section affichée
  suit ; dans un lot, une remarque le signale. La recherche eBay écrit « Edward Newgate », sans le
  point, comme les annonces.
- Contrôles :
  - `dotnet test` complet, appels réseau et IA compris : 147 réussis sur 147 — 118 pour le cœur,
    22 dans la fenêtre, 7 pour le serveur.
  - Vraie IA sur la photo réelle, carte créée exprès dans la section Pokémon : passage dans One
    Piece, Collect Aura 9.5, Anglais, fiche OP02-001, version « Alternate Art » reconnue à 98 %,
    titre avec « Collect Aura 9.5 ». Capture relue. Test `La_vraie_ia_lit_une_carte_gradee_et_corrige_sa_section`,
    photo donnée par la variable `ANNONCES_PHOTO_GRADEE` (ignoré sans elle).
  - Sans réseau : lecture manuelle depuis un dossier Pokémon et lot depuis la section One Piece,
    tous deux rangés dans le jeu reconnu.
- Limite restante : le prix d'une carte gradée attend toujours les clés eBay.
