# Initialisation du projet et premier parcours

Statut : À valider

## Objectif

- État initial : dossier `annonces-cartes` vide. Poste : SDK .NET 10.0.402 présent ; Node.js et Git
  absents (Git sera installé par le propriétaire). Socle documentaire lu dans `ia-template`.
- Résultat attendu : une application PC permettant de créer une carte Pokémon ou One Piece, de la
  retrouver par nom ou numéro, de voir ses cotes de plusieurs sources, d'obtenir un prix conseillé
  ajusté à l'état, de valider l'annonce, de copier la fiche Vinted et d'exporter un CSV pour eBay.
  Critères : le parcours fonctionne sur les vraies sources pour une carte de chaque jeu ; les
  données sont relues après redémarrage ; aucune clé ni secret dans le dépôt.
- Chemins autorisés : tout le dossier `annonces-cartes`. Le dépôt `ia-template` n'est pas modifié.

## Étapes

1. [x] Vérifier les outils du poste et l'accès réel aux sources de cotes.
2. [x] Copier les documents du socle utiles (AGENTS, CLAUDE, logs, plan, decisions, desktop, ia).
3. [x] Adapter le README ; consigner les décisions.
4. [x] Créer le cœur : modèle, catalogues Pokémon et One Piece, taux, calcul du prix, annonces,
   export eBay, stockage SQLite avec migration initiale.
5. [x] Créer l'application Avalonia : liste des cartes, identification, cotes, prix, annonce, export.
6. [x] Tester le cœur et le parcours complet dans la fenêtre.
7. [ ] Brancher une IA de vision après comparaison (hors de cette tâche).
8. [ ] Valider le CSV eBay par un import réel (demande un compte vendeur).

## Vérification

- Contrôles (27/11/2026) :
  - `dotnet build` : 0 erreur, 1 avertissement (`Bitmap.Save` obsolète, dans le test de capture).
  - `dotnet test` : 30 tests réussis sur 30 — 28 pour le cœur, dont 3 sur les vraies sources
    (TCGdex, Cardmarket, tcgcsv, Frankfurter), et 2 parcours complets dans la vraie fenêtre
    (Pokémon « Pikachu 025 », One Piece « OP01-001 ») en rendu sans écran.
  - `dotnet test --filter "Categorie!=Reseau"` : 25 réussis sur 25.
  - Lancement réel de `AnnoncesCartes.Bureau.exe` : fenêtre ouverte et réactive, base, réglages
    et log JSON créés dans `%LOCALAPPDATA%\AnnoncesCartes`, fermeture avec le code 0.
  - Captures d'écran des deux parcours relues : mise en page et textes corrects.
- Bilan : le premier parcours fonctionne de bout en bout. Limites :
  - le sélecteur de photos, le sélecteur d'export et le presse-papiers réels n'ont pas été
    exercés (remplacés par des doubles dans le test) ; l'ajout de photos n'a donc pas été vu à l'écran ;
  - le format du CSV eBay n'a pas été vérifié par un import réel ;
  - les pondérations et coefficients d'état sont des valeurs de départ, non calibrées ;
  - pas de reconnaissance par IA : l'identification est une recherche manuelle ;
  - pas de dépôt Git (commande absente du poste).
- Prochaine action : essai par le propriétaire sur quelques cartes réelles ; puis constituer le jeu
  de photos de comparaison des IA de vision.
