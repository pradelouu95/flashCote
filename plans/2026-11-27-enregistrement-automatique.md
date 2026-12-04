# Enregistrement automatique et suppression rapide des cartes

Statut : À valider

## Objectif

- État initial : une carte n'est enregistrée qu'à certaines actions ou par le bouton « Enregistrer le
  brouillon » ; l'export eBay ne prend que les annonces passées par « Valider l'annonce » ; une
  carte se supprime en la sélectionnant puis par le bouton en haut de la liste. Vérifié dans les
  logs : les suppressions existantes aboutissent.
- Résultat attendu (demande du propriétaire) :
  - tout changement est enregistré automatiquement, sans bouton ; plus d'étape de validation ;
  - chaque carte de la liste porte son propre bouton de suppression, avec confirmation ;
  - l'export eBay prend toutes les cartes complètes (titre et prix) pas encore exportées, puis les
    marque « exportée » pour ne pas créer de doublons au prochain export ; la marque se retire
    depuis la fiche.
  Critères : une modification est en base moins de deux secondes après la dernière frappe, et à la
  fermeture de la fenêtre ; une carte vide n'est pas enregistrée ; deux enregistrements simultanés
  ne créent pas de doublon ; supprimer demande une confirmation.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Modele/`, `src/AnnoncesCartes.Bureau/`, `tests/`,
  `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Enregistrement différé par carte (0,8 s après la dernière modification), sérialisé, immédiat
   au changement de carte, vidé à la fermeture ; état affiché en bas à droite.
2. [x] Statut « exportée » à la place de la validation ; export des cartes non encore exportées.
3. [x] Bouton de suppression par carte, avec confirmation.
4. [x] Tests, README, décisions.
5. [x] Défaut découvert en chemin et corrigé : la liste affichait deux fois la nouvelle carte.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé, l'application étant ouverte :
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (`Bitmap.Save` obsolète, captures de test).
  - `dotnet test` complet, appels à l'IA compris : 96 réussis sur 96 — 83 pour le cœur, 13 dans la
    fenêtre. Un premier passage avait un échec sur une recherche Pokémon ; rejouée, la recherche et
    le test passent : aléa du catalogue en ligne, pas un défaut du changement.
  - Dans la vraie fenêtre, sans appeler aucune action d'enregistrement : carte vide non écrite ;
    saisie caractère par caractère donnant une seule carte en base avec la dernière valeur ; prix,
    état et titre retouché enregistrés ; carte précédente enregistrée dès qu'on en change ; rien de
    perdu à la fermeture ; suppression d'une carte non sélectionnée par le bouton de sa ligne ; un
    enregistrement en attente ne recrée pas une carte supprimée.
  - Export : sans prix, rien n'est écrit ; une carte exportée est marquée et ne repart pas ;
    décocher la marque la remet dans l'export suivant.
  - Défaut d'affichage reproduit puis corrigé : après création d'une carte, la ligne de la carte
    précédente affichait la nouvelle (données justes, écran faux). Cause : le panneau à recyclage
    de lignes des listes, quand on sélectionne une ligne tout juste insérée en tête. Les listes de
    cartes, de dossiers et de résultats utilisent maintenant un panneau simple. Un test compare
    désormais, ligne par ligne, ce que l'écran montre à ce que contient la liste. Capture relue.
  - Aucune nouvelle migration : le statut est stocké comme un nombre.
- Bilan : fait. Limites :
  - la bulle de confirmation du bouton de suppression n'a pas été cliquée à l'écran : le test
    appelle directement la commande qu'elle déclenche ;
  - l'enregistrement à la fermeture est branché dans le démarrage de l'application, que les tests
    n'exécutent pas : seule la méthode appelée a été vérifiée ;
  - sans recyclage des lignes, une liste de plusieurs milliers de cartes dans un même dossier
    serait plus lente à afficher ;
  - les anciennes annonces « validées » redeviennent de simples brouillons, donc exportables.
- Prochaine action : essai par le propriétaire.
