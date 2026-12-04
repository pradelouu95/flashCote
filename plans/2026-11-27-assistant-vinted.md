# Assistant de saisie pour Vinted

Statut : À valider

## Objectif

- État initial : pour Vinted, l'application copie toute la fiche d'un bloc ; l'utilisateur doit la
  redécouper champ par champ dans le formulaire et retrouver les photos de la carte dans un dossier
  où celles de toutes les cartes sont mélangées sous des noms illisibles.
- Résultat attendu : un bouton « Préparer pour Vinted » ouvre un petit panneau, toujours au premier
  plan, avec un bouton de copie par champ (titre, description, prix), l'état et la catégorie à
  choisir, un bouton pour ouvrir la page de vente de Vinted dans le navigateur et un bouton pour
  ouvrir un dossier ne contenant que les photos de cette carte. Aucune action n'est faite sur le
  site de Vinted à la place de l'utilisateur (pas d'API, robots interdits par ses conditions).
  Critères : chaque bouton copie exactement son champ ; le dossier contient les photos de la carte
  et elles seules ; sans titre ou sans prix, un message l'indique.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Annonces/`, `src/AnnoncesCartes.Bureau/`, `tests/`,
  `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Cœur : champs de la fiche Vinted séparés.
2. [x] Panneau d'assistance, dossier de photos par carte, ouverture du navigateur et du dossier.
3. [x] Tests et capture d'écran.
4. [x] README et décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (`--artifacts-path`) parce que
  l'application était ouverte par le propriétaire et verrouillait `bin/` :
  - `dotnet build` : 0 erreur, 2 avertissements (`Bitmap.Save` obsolète, dans les deux captures de test).
  - `dotnet test --filter "Categorie!=IA"` : 50 réussis sur 50 — 45 pour le cœur, 5 dans la fenêtre.
  - `dotnet test --filter "Categorie!=Reseau&Categorie!=IA"` : 42 réussis sur 42.
  - Parcours de l'assistant : carte sans titre ni prix refusée avec message ; chaque bouton copie
    exactement son champ ; prix sans symbole (« 12,50 ») ; dossier `vinted/carte-<id>` contenant
    les deux photos de la carte renommées dans l'ordre, sans la photo d'une autre carte ; dossier
    de la carte précédente retiré. Capture du panneau relue.
- Bilan : l'assistant fonctionne. Limites :
  - l'ouverture réelle du navigateur, de l'explorateur de fichiers et du presse-papiers passe par
    des doubles dans le test : à constater à l'écran ;
  - l'adresse de la page de vente (`vinted.fr/items/new`) et le nom de la catégorie sont donnés de
    mémoire, non vérifiés sur le site ;
  - les tests marqués `IA` n'ont pas été relancés (code de l'IA inchangé par cette tâche) ;
  - l'application ouverte doit être fermée et recompilée pour disposer du nouveau bouton.
- Prochaine action : essai réel d'une annonce Vinted par le propriétaire.
