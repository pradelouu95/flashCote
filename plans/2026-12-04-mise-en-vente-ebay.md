# Mise en vente directe sur eBay

Statut : À valider

## Objectif

- État initial : le compte développeur eBay du propriétaire est actif, les clés de production sont
  acceptées et le compte vendeur est connecté (04/12/2026). Les annonces ne partent que par le
  fichier CSV de brouillons, sans photo ni livraison.
- Résultat attendu : depuis la fiche d'une carte, mettre l'annonce en vente sur eBay avec ses
  photos et la livraison du vendeur ; pouvoir la faire contrôler par eBay sans la mettre en vente.
  La livraison se paramètre : règles de vente du compte, choisies dans les Réglages.
- Hors périmètre : mise en vente de plusieurs cartes à la fois, caractéristiques des cartes de
  sport et des pièces, modification ou retrait d'une annonce en ligne, autres sites qu'eBay France.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Ebay/`, `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`,
  `src/AnnoncesCartes.Coeur/Annonces/ExportEbay.cs`, `src/AnnoncesCartes.Bureau/` (vues-modèles,
  vues, `App.axaml.cs`, version du projet), tests correspondants, `README.md`, `decisions.md`,
  `publication/`, ce plan.

## Étapes

1. [x] Vérifier dans la documentation d'eBay les API à employer (voir `decisions.md`, 04/12/2026).
2. [x] Cœur : `ServicePublicationEbay` (règles de vente, photos, annonce) et `AnnonceTrading`
   (contrôle, écriture XML, lecture de la réponse).
3. [x] Réglages : lecture et choix des règles de vente, section « Compte eBay ».
4. [x] Fiche : « Vérifier sur eBay » et « Mettre en vente sur eBay » (avec confirmation).
5. [x] Tests, README, décisions, version 0.2.0 publiée.
6. [ ] Essai réel par le propriétaire : lire ses règles, « Vérifier sur eBay » sur une carte.

## Vérification

- Contrôles (04/12/2026) :
  - `dotnet test --filter "Categorie!=IA"` : 247 réussis, 0 échec — 215 pour le cœur (dont 9
    nouveaux), 25 dans la fenêtre (dont 1 nouveau), 7 pour le serveur. Les tests appelant l'IA n'ont
    pas été relancés : rien de ce qu'ils couvrent n'a changé.
  - Captures de la fenêtre de test relues : listes des règles dans les Réglages, boutons et
    message de la fiche.
  - `dotnet publish` : `publication/Flashcote-0.2.0-win-x64` (108 Mo, archive de 45,5 Mo) ; exécutable lancé sur le poste, fenêtre « Flashcote » ouverte puis fermée proprement.
- Bilan : écrit et testé contre un eBay simulé seulement. Aucun appel au vrai eBay n'a été fait
  pour la mise en vente : les points non confirmés par la documentation sont listés dans
  `decisions.md`.
- Prochaine action : essai réel par le propriétaire (étape 6) ; corriger selon les messages d'eBay.