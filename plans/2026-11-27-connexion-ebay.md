# Connexion au compte eBay (étape 1 sur 3)

Statut : À valider

## Objectif

- État initial : eBay n'est alimenté que par un fichier CSV de brouillons sans photo. Aucune
  connexion au compte. Le propriétaire crée son compte développeur eBay en parallèle : aucune clé
  n'est encore disponible.
- Résultat attendu : dans les Réglages, une section « Compte eBay » permet de saisir les clés de
  l'application (bac à sable ou production), de les tester, d'autoriser l'application sur le compte
  vendeur depuis le navigateur, puis affiche le compte connecté. Le jeton obtenu est conservé pour
  les étapes suivantes (publication, cotes). Critères : la clé secrète et les jetons sont chiffrés
  sur le poste et absents de `reglages.json`, du dépôt et des logs ; un mauvais jeu de clés donne
  un message clair ; le mot de passe eBay n'est jamais saisi dans l'application.
- Hors périmètre : publication d'annonces (étape 2) et cotes eBay (étape 3).
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Ebay/`, `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`,
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Cœur : réglages eBay, coffre de secrets (interface), service de connexion OAuth.
2. [x] Bureau : coffre chiffré par Windows, section « Compte eBay » des Réglages.
3. [x] Tests : lecture des réponses, échanges simulés, appel réel avec de fausses clés.
4. [x] README et décisions.
5. [ ] Connexion réelle au bac à sable avec les clés du propriétaire (dès qu'elles existent).

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé (`--artifacts-path`), l'application
  étant ouverte par le propriétaire :
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (`Bitmap.Save` obsolète, captures de test).
  - `dotnet test --filter "Categorie!=IA"` : 69 réussis sur 69 — 63 pour le cœur, 6 dans la fenêtre.
  - Constaté par appel réel aux serveurs d'eBay, sans clés valides : le service de jetons répond à
    `https://api.sandbox.ebay.com/identity/v1/oauth2/token` et à son équivalent de production, avec
    des erreurs au format `{"error", "error_description"}` ; de fausses clés donnent le message
    « eBay ne reconnaît pas ces clés » ; les hôtes d'autorisation (`auth.sandbox.ebay.com`,
    `auth.ebay.com`) et d'identité (`apiz…/commerce/identity/v1/user/`) existent.
  - Dans la vraie fenêtre : clés enregistrées dans `reglages.json`, clé secrète absente de ce
    fichier et illisible dans `secrets.dat`, relue par une nouvelle instance du coffre ; page de
    consentement ouverte avec l'identifiant, le nom de redirection et un état aléatoire ; adresse de
    retour d'une autre demande refusée ; clés séparées entre bac à sable et production. Capture relue.
- Bilan : la section est en place, mais **la connexion n'a jamais abouti réellement**, faute de clés.
  Écrits de mémoire, la documentation d'eBay refusant les lectures automatiques (HTTP 403), et donc
  non confirmés : les paramètres exacts de la page de consentement, le contenu de la réponse de
  jetons (`refresh_token`, durées), les noms des droits demandés, le champ `username` de l'API
  d'identité, la forme de l'adresse de retour. Si un de ces points est faux, il apparaîtra à la
  première connexion au bac à sable et se corrige dans `ServiceCompteEbay`.
  Les tests marqués `IA` n'ont pas été relancés (code inchangé).
- Prochaine action : le propriétaire crée son jeu de clés du bac à sable et un utilisateur de test,
  les saisit dans Réglages, puis essai de connexion ensemble.
