# Déplacer les cartes et produits dans les dossiers

Statut : À valider

## Objectif

- État initial : un article ne change de dossier que par la liste « Rangée dans » de sa fiche, un
  par un. Après un traitement par lot, ranger des dizaines de cartes est fastidieux.
- Résultat attendu :
  - glisser une carte ou un produit de la liste vers un dossier de la liste des dossiers le range
    dans ce dossier ; « Sans dossier » le retire de son dossier ; « Toutes les cartes » n'est pas
    une cible ;
  - plusieurs articles sélectionnés (Ctrl + clic, Maj + clic) se déplacent ensemble ;
  - le dossier survolé est mis en évidence ; le déplacement est enregistré automatiquement.
- Chemins autorisés : `src/AnnoncesCartes.Bureau/`, `tests/AnnoncesCartes.Bureau.Tests/`,
  `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Vue-modèle : déplacement d'une liste d'articles vers un dossier (partagé avec « Rangée dans »).
2. [x] Fenêtre : sélection multiple, glisser depuis la liste, déposer sur un dossier, mise en évidence.
3. [x] Tests (dépôt simulé dans la vraie fenêtre), README, décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (application ouverte) :
  - `dotnet build` : 0 erreur.
  - `dotnet test` hors appels à l'IA : 176 réussis sur 176 (149 cœur, 20 fenêtre, 7 serveur).
  - Vraie fenêtre, vrais clics : un clic simple ne garde qu'une carte, Ctrl + clic en ajoute une.
  - Dépôts simulés sur la liste des dossiers : deux cartes sélectionnées rangées ensemble dans un
    dossier, dossier survolé mis en évidence puis rendu normal, compteurs à jour, message ;
    « Toutes les cartes » refusé ; « Sans dossier » retire du dossier ; tout relu depuis la base.
  - Départ d'un glisser (appui, déplacement de 40 points) : ne casse rien, la sélection reste.
- Bilan : fait. Limites :
  - **le geste complet n'a pas été fait sous Windows** : la plateforme sans écran des tests sait
    simuler le dépôt, pas mener un glisser réel de la liste jusqu'au dossier ;
  - on ne glisse que vers un dossier de la section affichée (les dossiers sont propres à un jeu) ;
  - pas de « Déplacer vers » au clic droit.
- Prochaine action : essai par le propriétaire.
