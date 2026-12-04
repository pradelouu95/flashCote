# Renommage du projet en FlashCote

Statut : À valider

## Objectif

- État initial : l'application s'affiche « Flashcote » ; la solution, les projets, les assemblies
  et les espaces de noms s'appellent `AnnoncesCartes`.
- Résultat attendu : « FlashCote » partout — nom affiché, `FlashCote.exe`, solution, projets,
  dossiers des projets, espaces de noms, documentation. Le dossier de données
  `%LOCALAPPDATA%\AnnoncesCartes` et le dossier du dépôt ne changent pas (choix du propriétaire).
- Chemins autorisés : `src/`, `tests/`, la solution, les fichiers `.md` de la racine,
  `identite/logo.svg`, ce plan. Non touchés : `plans/` antérieurs, `publication/`, `.vs/`.

## Étapes

1. [x] Remplacer `AnnoncesCartes` et `Flashcote` par `FlashCote` dans les sources et la
   documentation (112 fichiers), sauf le nom du dossier de données.
2. [x] Renommer les six fichiers de projet et la solution (`FlashCote.slnx`).
3. [x] Renommer les six dossiers de projet (`src/FlashCote.*`, `tests/FlashCote.*`) et remettre
   les chemins de la solution et des `ProjectReference` sur `FlashCote.*` (fait une fois la
   solution fermée dans Visual Studio, qui verrouillait les dossiers).
4. [x] Recompiler et relancer les tests après l'étape 3.
5. [x] Archive `FlashCote.zip` dans le dossier parent du dépôt : sources, documentation et plans,
   sans `bin`, `obj`, `.vs`, `publication`, ni les bases SQLite locales.
6. [x] Dossier du dépôt : le renommage de `annonces-cartes` a été refusé par Windows (dossier
   utilisé par la session de travail). Le propriétaire a ensuite déplacé le projet dans un dépôt
   git, dossier `flashCote` ; 254 tests réussis depuis ce nouvel emplacement.

## Vérification

- Contrôles : `dotnet test FlashCote.slnx --filter "Categorie!=IA"` le 04/12/2026, après
  l'étape 3 : 253 réussis, 0 échec (220 cœur, 26 fenêtre, 7 serveur). Tests IA non relancés.
  Recherche de `AnnoncesCartes` et `Flashcote` hors `bin`/`obj` : il ne reste que le dossier de
  données et les versions déjà publiées, gardés volontairement.
- Bilan : renommage terminé. Les dossiers `bin` et `obj` contiennent encore des fichiers au nom
  de l'ancien projet, sans effet sur la compilation. Le dossier `.vs` garde l'état de l'ancienne
  solution. Aucune version republiée : les exécutables 0.1.0 et 0.2.0 s'appellent « Flashcote ».
- Prochaine action : aucune.
