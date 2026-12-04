# Essai de reconnaissance des cartes par Claude Code

Statut : À valider

## Objectif

- État initial : identification manuelle uniquement ; `IIdentificateurCarte` existe sans
  implémentation. Claude Code 2.1.332 est installé (`~\.local\bin\claude.exe`) et connecté à un
  compte claude.ai. Options relevées dans `claude --help` : `--print`, `--output-format`,
  `--json-schema`, `--tools`, `--allowedTools`, `--model`, `--system-prompt`,
  `--no-session-persistence`.
- Résultat attendu : dans l'application, un bouton lance la lecture des photos de la carte par
  Claude Code (abonnement de l'utilisateur, sans clé d'API), remplit la recherche avec le nom et
  le numéro lus et affiche les cartes correspondantes ; l'utilisateur confirme toujours lui-même.
  Critères : une image de carte connue est correctement lue (nom et numéro) par un appel réel ;
  une absence de Claude Code, de connexion ou de photo donne un message clair ; aucune clé ni
  identifiant dans le dépôt ; ni consigne ni réponse dans les logs.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Identification/`, `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`,
  `src/AnnoncesCartes.Bureau/` (vue-modèle, fenêtre, démarrage), `tests/`, `README.md`,
  `decisions.md`, ce plan.

## Étapes

1. [x] Écrire `IdentificateurClaudeCode` : lancement borné de `claude -p`, outil Read seul,
   réponse imposée par schéma JSON, lecture du résultat.
2. [x] Ajouter les réglages de l'IA (modèle, délai, dossier de connexion séparé, seuil de doute).
3. [x] Ajouter le bouton « Reconnaître avec l'IA » et l'enchaînement vers la recherche.
4. [x] Tester : lecture de réponses d'exemple, puis un appel réel sur une image de carte connue.
5. [x] Mettre à jour README et décisions.
6. [ ] Essai par le propriétaire sur de vraies photos prises au téléphone (hors de cette tâche).

## Vérification

- Contrôles (27/11/2026) :
  - `dotnet build` : 0 erreur, 1 avertissement déjà connu (`Bitmap.Save` obsolète, test de capture).
  - `dotnet test` : 40 réussis sur 40 — 37 pour le cœur, 3 dans la fenêtre.
  - `dotnet test --filter "Categorie!=Reseau&Categorie!=IA"` : 33 réussis sur 33.
  - Deux appels réels à Claude Code (modèle `sonnet`, compte connecté sur le poste) sur l'image
    de catalogue du Pikachu 025/165 : nom, numéro et langue lus exactement, confiance ≥ 0,8,
    réponse en quelques secondes. Dans la fenêtre : la recherche est lancée, la bonne carte est
    présélectionnée, rien n'est appliqué avant « Utiliser cette carte ». Capture d'écran relue.
  - Sans photo : message « Ajoutez d'abord au moins une photo », sans appel à l'IA.
  - `CLAUDE_CONFIG_DIR` pointant sur un dossier vide : `claude auth status` répond
    `loggedIn: false`, donc le dossier de connexion séparé est bien pris en compte.
- Bilan : le raccordement fonctionne. Limites :
  - testé sur un seul scan net de catalogue, pas sur une photo au téléphone, ni sur une carte
    holo, ancienne ou One Piece : la qualité réelle reste à mesurer ;
  - la connexion à un compte séparé n'a pas été faite (elle demande le compte de l'utilisateur) ;
    seule la prise en compte du dossier a été vérifiée ;
  - les cas « Claude Code absent » et « quota atteint » sont couverts par la lecture de réponses
    d'exemple, pas reproduits réellement ;
  - le coût exact en quota d'abonnement par carte n'a pas été mesuré.
- Prochaine action : essai sur de vraies photos ; noter les erreurs par type de carte.
