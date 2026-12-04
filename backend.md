# BackEnd — API et règles métier

Expose les opérations du projet, applique les règles métier, contrôle les accès et gère la persistance.
Contrat commun aux interfaces web, desktop et mobile.

**Pile :** C# ASP.NET Core sur une version .NET supportée, API REST décrite en OpenAPI, EF Core.
SQLite pour démarrer, SQL Server ensuite ; PostgreSQL seulement si le projet le décide.

## Règles

- Enchaînement : valider la forme de la requête et établir l'identité → cas d'usage (règles métier
  et droits sur la ressource) → persistance, en transaction si l'opération doit être atomique →
  réponse conforme au contrat, sans détail technique.
- Règles métier indépendantes de HTTP, sans projet ni interface supplémentaire par classe. Pas de
  bibliothèque médiateur si l'existant n'en a pas.
- Injection de dépendances avec les bonnes durées de vie ; contrôleurs ou endpoints minces.
- Autoriser chaque opération et chaque ressource. En multi-tenant, le tenant vient de l'identité
  de confiance et s'applique aux lectures comme aux écritures.
- Une seule couche de persistance. EF Core : `DbContext` par unité de travail, projection des seuls
  champs utiles, `AsNoTracking` en lecture, ordre déterministe, résultats bornés.
- Traitement long : l'enregistrer durablement pour le [Worker](worker.md) ; le plan précise la
  cohérence entre enregistrement et déclenchement, et le contrat de suivi.
- Une évolution de l'API peut toucher plusieurs consommateurs : relever l'impact avant de coder.

## Grafe

- Logs : raccorder les `ILogger<T>` injectés, diagnostics HTTP et erreurs métier, avec corrélation
  et durée. Relais des logs web et mobile : authentifié, borné, séparé des opérations métier ; le
  client ne choisit pas son GUID.
- Jamais de licence sur l'API.

**Plan :** endpoints, cas d'usage, contrats, migrations et tests touchés.
