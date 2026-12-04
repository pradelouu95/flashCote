# Numérotation et parallèle des cartes Topps

Statut : À valider

## Objectif

- État initial : sur une carte Topps Chrome Marvel 2025 (Thanos n° 158), l'IA lit bien le nom, le
  numéro et la collection, mais ni la numérotation tamponnée (« 040/100 ») ni le parallèle (bordure
  rouge à motif). La consigne ne les demande pas et la fiche n'a pas de champ pour eux.
- Résultat attendu :
  - la fiche porte la numérotation (tirage limité) ; le parallèle va dans le champ « Version »
    existant, qui alimente déjà titre, description et relevé eBay, et devient saisissable pour les
    cartes sans catalogue ;
  - l'IA lit la numérotation (recto et verso) et propose le parallèle, signalé comme à vérifier ;
  - titre et description citent parallèle et numérotation ; le relevé eBay cherche le tirage
    (« /100 ») et ne retient que les annonces qui le portent.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/` (Modele, Identification, Annonces, Ebay, Donnees),
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Modèle et migration : numérotation.
2. [x] IA : numérotation et parallèle (consigne, schéma, lecture).
3. [x] Annonce et relevé eBay.
4. [x] Fenêtre : champs, application de la lecture (manuelle et par lot).
5. [x] Tests (dont la vraie IA sur la photo du propriétaire), README, décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (application ouverte) :
  - `dotnet ef migrations add NumerotationTirage` : colonne `Numerotation` ajoutée.
  - `dotnet build` : 0 erreur.
  - `dotnet test` complet, appels réseau et IA compris : 161 réussis, 1 ignoré, 1 échec passager
    puis réussi seul — 132 pour le cœur, 22 dans la fenêtre, 7 pour le serveur. L'ignoré est le
    test de la carte gradée Edward.Newgate, dont la photo n'est plus dans l'application (il avait
    réussi plus tôt). L'échec passager est le test des Réglages, qui interroge `claude auth status`.
  - Vraie IA sur les deux photos réelles du Thanos (recto, verso) : numéro 158, numérotation
    040/100, parallèle proposé (« Red Refractor », « Red Iron Man Refractor » ou « Red Refractor
    (motif Iron Man) » selon les essais : le nom varie, d'où la mention « à vérifier »). Titre
    « Carte Topps Thanos - 158 - Red Refractor - 040/100 - Topps Chrome Marvel 2025 ». Capture relue.
  - Cœur : numérotations « #12/25 », « 12 of 25 », « 1 / 1 » ramenées à « 12/25 », « 1/1 » ; un
    simple numéro n'est pas une numérotation ; taille du tirage ; titre qui garde la collection
    (précision entre parenthèses retirée, « Carte Topps » retiré en dernier recours) ; recherche
    eBay « … /100 » et annonces retenues seulement si elles citent « /100 » (pas « /50 » ni « /1000 »).
  - Fenêtre, IA simulée : numérotation et parallèle repris dans un lot, remarque « à vérifier »,
    relus depuis la base.
- Bilan : fait. Limites :
  - le nom du parallèle est une supposition de l'IA d'après les couleurs : il change d'un essai à
    l'autre et doit être vérifié (checklist de la collection) ;
  - la numérotation tamponnée est souvent minuscule et brillante : une photo floue ou avec reflet
    peut la faire manquer, d'où le champ saisissable ;
  - recherche eBay longue (nom, numéro, parallèle, collection, tirage) : risque de peu de
    résultats ; non éprouvé faute de clés eBay.
- Prochaine action : essai par le propriétaire sur d'autres cartes numérotées.
