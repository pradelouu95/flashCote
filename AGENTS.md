# AGENTS — Règles du projet

À lire au début de chaque tâche.
Lire ensuite le fichier de chaque brique touchée ([README](README.md) pour la liste).

## Cycle d'une tâche

1. **Lire.** Ce fichier, les briques concernées, la synthèse de [decisions.md](decisions.md).
   Vérifier les faits dans le code, pas seulement dans la doc.
2. **Planifier.** Copier [plan.md](plan.md) en `plans/AAAA-MM-JJ-sujet.md` : chemins autorisés,
   étapes, critères d'acceptation. Un changement transversal a une seule liste de chemins.
3. **Implémenter.** Rester dans le périmètre. Préserver les modifications non liées de l'utilisateur.
4. **Vérifier.** Lancer le typage, la compilation et les tests disponibles ; noter les résultats réels
   dans le plan. Une configuration seule ne prouve pas qu'un raccordement fonctionne.
5. **Consigner.** Ajouter dans `decisions.md` les décisions durables et les pièges résolus, avec le
   statut « proposée ». Le pôle dev les passe à « validée » lors de la revue de PR.

## Règles communes

- Utiliser la pile de la brique (choix par défaut du README, sauf décision contraire). Vérifier la
  version installée avant d'utiliser une API.
- Faire la conception la plus simple qui satisfait les critères. Séparer règles métier, transport,
  interface et infrastructure, sans ajouter de couches inutiles.
- Réutiliser les composants Grafe listés au README avant d'écrire l'équivalent. Ne jamais inventer
  un paquet publié ni un SDK non .NET.
- Avant d'ajouter une dépendance : maintenue et sans vulnérabilité connue.
- Aucun secret dans le dépôt, ni mot de passe, clé d'API ou identifiant de service dans un bundle
  web, mobile ou desktop.
- Journaliser selon [logs.md](logs.md). Licence uniquement selon [licences.md](licences.md).
- Tout est écrit en français : code (identifiants, commentaires), docs, plans, décisions, commits.

## Git

- `main` contient du code vérifié, prêt à déployer (un projet existant peut garder `master`).
- Une branche par sujet, depuis `main` à jour : `feat/export-factures`, `fix/calcul-tva`. Courte, supprimée
  après intégration. Pas de branche `develop`, par développeur ou par environnement.
- En solo, une petite correction vérifiée peut aller directement sur `main` si les protections le permettent.
- Commits : un changement cohérent, format `type: description` avec un verbe d'action
  (`feat`, `fix`, `docs`, `refactor`). Ne pas mêler correction et remise en forme.
- PR obligatoire à la fin de la première itération et pour chaque fonctionnalité, même en solo :
  besoin, changements, vérifications faites. Revue par le pôle dev.
- Tag sur chaque version livrée (`v1.2.0`) ; ne jamais déplacer un tag partagé.
