# Logs techniques

Toutes les briques produisent des logs structurés, API et scripts compris, avec ou sans licence.
Détail d'implémentation : README de `Grafe.Common.Logging` (client .NET) et de `Grafe.API.Logs`
(contrat HTTP, limites, conservation). Vérifier les valeurs dans ces dépôts plutôt que de les supposer.

## Palier 1 — dès le premier parcours

- Logs structurés locaux, niveaux configurables, sans doublon.
- Chaque événement porte : heure UTC, niveau, application, environnement, version, identifiant
  d'opération et contexte utile (code d'événement, résultat, durée). Environnement, version et
  identifiant d'opération ne sont pas automatiques : les ajouter en scope ou en propriété.
- Propager la corrélation entre appels, tâches et scripts.
- Hôte .NET : utiliser `Grafe.Common.Logging` (`GrafeLogSession.Open` au démarrage, `AddGrafeLogging`
  pour ASP.NET Core et Worker), sans second pipeline. Sans endpoint configuré, il écrit en local.
- Autres piles : logger structuré natif de la pile en JSON local.

## Palier 2 — avant la mise en production

- Collecte vers `Grafe.API.Logs` avec un GUID client réel (`ClientId`), fourni hors dépôt par
  `logging.json` ou les variables `GRAFE_LOG_*` et `GRAFE_AUTH_*`.
- Web et mobile : relais authentifié du BackEnd, qui fixe l'identité client depuis la session et
  borne taille et débit. Aucun identifiant Grafe.Auth dans un bundle.
- Desktop non .NET : les identifiants restent dans le processus natif, jamais dans le renderer.
- Script ou service non .NET : adaptateur au contrat `Grafe.API.Logs`, à écrire et tester dans le
  projet. Aucun SDK JavaScript, Python ou mobile n'existe : ne pas le présenter comme disponible.
- Prévoir rotation ou purge des fichiers locaux : la bibliothèque n'en gère pas.
- Vérifier un événement réel reçu par l'API pour chaque composant ; noter le résultat dans le plan.

## Interdits

- Jamais de mot de passe, jeton, clé d'activation, état de licence ni donnée métier sensible dans
  les logs ; filtrer aussi exceptions et URL. Le logger ne masque rien de lui-même.
- IA : exclure par défaut prompts, réponses et documents.
- Les logs ne sont ni une file durable ni une preuve exhaustive : l'export distant peut perdre des lots.
