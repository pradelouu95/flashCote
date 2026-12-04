# Catégorie eBay par article

Statut : À valider

## Objectif

- État initial : l'application demande « la catégorie eBay des pièces dans les Réglages », mais ce
  réglage est un champ perdu dans « Prix et export » et le propriétaire ne le trouve pas. Il n'y a
  que deux catégories : une pour toutes les cartes et les produits scellés, une pour les pièces.
- Première version (abandonnée le jour même) : une catégorie par type d'article dans les Réglages,
  avec recherche par `get_category_suggestions`. Le propriétaire a demandé à la place de retrouver
  toutes les catégories par eBay developer, de choisir la catégorie dans l'annonce de chaque
  article, et de ne garder dans les Réglages qu'une catégorie générale par défaut.
- Résultat attendu : dans la fiche de chaque article, une recherche parmi toutes les catégories
  d'eBay France et le choix d'une catégorie ; dans les Réglages, une seule catégorie par défaut.
  L'export CSV et la mise en vente directe utilisent la catégorie de la fiche, sinon celle par
  défaut ; une pièce sans catégorie ne part pas.
- Chemins autorisés : `src/FlashCote.Coeur/Modele/Article.cs`, `src/FlashCote.Coeur/Donnees/`,
  `src/FlashCote.Coeur/Prix/Reglages.cs`, `src/FlashCote.Coeur/Annonces/ExportEbay.cs`,
  `src/FlashCote.Coeur/Ebay/`, `src/FlashCote.Bureau/ViewModels/`, `src/FlashCote.Bureau/Views/`,
  `src/FlashCote.Bureau/App.axaml.cs`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Article : `CategorieEbay` et `CategorieEbayNom`, migration `CategorieEbayParArticle`.
2. [x] Réglages : une seule catégorie par défaut ; `CategoriePour(article)`. Table par type et
   ancien réglage des pièces retirés.
3. [x] `ServiceCategoriesEbay` : arbre complet d'eBay France (`get_category_tree`), catégories
   finales avec leur chemin, gardées dans le dossier de cache ; recherche locale par mots.
4. [x] Fiche : catégorie affichée, recherche, propositions cliquables, retour à la catégorie par
   défaut. Réglages : catégorie par défaut, recherche, mise à jour de la liste.
5. [x] Export CSV et mise en vente directe : catégorie de la fiche ; messages qui renvoient à la
   fiche.
6. [x] Tests du cœur et parcours dans la fenêtre avec un eBay simulé.
7. [x] Essai réel par le propriétaire : première recherche avec ses clés. Le journal du
   04/12/2026 montre « Catégories eBay téléchargées : 10674 » en 1,3 s, puis des recherches
   réussies en moins de 30 ms ; la liste gardée sur le poste pèse 1,5 Mo.
8. [x] Publication : `publication/FlashCote-0.3.0-win-x64` (`FlashCote.exe` 108 Mo, mode d'emploi)
   et son archive de 45,5 Mo. Exécutable lancé sur le poste : fenêtre « FlashCote » ouverte,
   chargement réussi, fermeture propre. La base avait été copiée avant
   (`annonces-avant-0.3.0.db.sauvegarde`), la version ajoutant deux colonnes.

## Vérification

- Contrôles : `dotnet test FlashCote.slnx --filter "Categorie!=IA"` le 04/12/2026 : 254 réussis,
  0 échec (221 cœur, 26 fenêtre, 7 serveur) sur deux séries complètes de suite. Une série
  précédente avait donné 1 échec parmi les tests de la fenêtre, non identifié et non reproduit
  (le test des catégories, relancé seul, passait). Captures `parcours-fiche-categorie-ebay.png` et
  `parcours-reglages-categorie-par-defaut.png` produites ; la première relue. Tests IA non relancés.
- Bilan : le téléchargement et la recherche des catégories fonctionnent sur le vrai eBay. Non
  éprouvé : la mise en vente d'un article dans une catégorie choisie. Les caractéristiques propres
  aux cartes de sport et aux pièces ne sont toujours pas envoyées. Version 0.3.0 publiée.
- Prochaine action : surveiller l'échec intermittent des tests de la fenêtre s'il revient.
