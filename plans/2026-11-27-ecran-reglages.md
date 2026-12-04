# Écran de réglages dans l'application

Statut : À valider

## Objectif

- État initial : les réglages (prix, IA, compte Claude Code) ne se modifient qu'en éditant
  `reglages.json` à la main ; changer de compte demande une commande dans un terminal.
- Résultat attendu : un écran « Réglages » dans l'application permet de choisir le compte Claude
  utilisé (celui du poste ou un compte réservé à l'outil), de voir quel compte est connecté, de
  lancer la connexion, et de régler le modèle, le délai, le seuil de doute, les pondérations des
  sources, les coefficients d'état et les valeurs liées au prix. Critères : les valeurs
  enregistrées sont relues au redémarrage ; les prix conseillés sont recalculés à l'enregistrement ;
  une valeur invalide est refusée avec un message ; aucun identifiant n'est stocké ni journalisé.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Identification/`, `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`,
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Cœur : enregistrement des réglages ; lecture de l'état du compte Claude Code et lancement
   de la connexion.
2. [x] Vue-modèle et vue des réglages ; bouton d'accès dans la fenêtre principale.
3. [x] Tests : lecture de l'état du compte, aller-retour des réglages, parcours dans la fenêtre.
4. [x] Mettre à jour README et décisions.
5. [ ] Connexion du compte personnel par le propriétaire, depuis l'écran (hors de cette tâche).

## Vérification

- Contrôles (27/11/2026) :
  - `dotnet build` : 0 erreur, 1 avertissement déjà connu (`Bitmap.Save` obsolète, test de capture).
  - `dotnet test` : 43 réussis sur 43 — 39 pour le cœur, 4 dans la fenêtre (dont 2 appels réels à l'IA).
  - `dotnet test --filter "Categorie!=Reseau&Categorie!=IA"` : 35 réussis sur 35.
  - Parcours des réglages dans la vraie fenêtre : choix du compte réservé à l'outil, état « Aucun
    compte connecté » lu par un vrai `claude auth status`, saisie invalide refusée, enregistrement,
    prix conseillé recalculé sans autre action, fichier relu à l'identique, « Annuler » sans effet.
    Capture d'écran relue.
  - Lancement réel de l'application avec le `reglages.json` de l'utilisateur : fenêtre ouverte et
    réactive, fermeture avec le code 0.
- Bilan : l'écran fonctionne. Limites :
  - le bouton « Se connecter ou changer de compte » n'a pas été déclenché réellement : il ouvre
    un terminal et le navigateur de l'utilisateur ; seul le code a été relu ;
  - l'état « Connecté » avec adresse et abonnement est couvert par la lecture d'un exemple, pas
    constaté à l'écran ;
  - les réglages déjà ouverts ne se rafraîchissent pas seuls après la connexion : il faut cliquer
    sur « Vérifier le compte ».
- Prochaine action : connexion du compte personnel depuis l'écran, puis essai de reconnaissance.
