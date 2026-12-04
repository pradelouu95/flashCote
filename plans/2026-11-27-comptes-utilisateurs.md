# Comptes utilisateurs et connexion

Statut : À valider

## Objectif

- État initial : outil pour une seule personne, sans compte ni serveur. Le propriétaire veut le
  distribuer à des clients payants.
- Choix du propriétaire (27/11/2026) : clients payants ; chaque utilisateur connecte son propre
  compte Claude ; le serveur ne garde que les comptes, les cartes restent sur le PC de chacun ;
  pas d'hébergement pour l'instant, le serveur se développe et se teste sur le poste.
- Résultat attendu :
  - un serveur (API) qui crée les comptes, vérifie les mots de passe, délivre des jetons et dit
    si l'accès d'un compte est en cours de validité ;
  - dans l'application, un écran de connexion (se connecter, créer un compte) qui précède tout le
    reste quand une adresse de serveur est configurée ; sans adresse, l'application s'ouvre comme
    avant, pour que le propriétaire continue de s'en servir tant qu'aucun serveur n'est hébergé.
- Hors périmètre, à faire avant toute vente : paiement, courriel de confirmation et de mot de passe
  oublié (demande un service d'envoi), conditions d'utilisation et RGPD, hébergement en HTTPS.
- Chemins autorisés : `src/AnnoncesCartes.Serveur/`, `src/AnnoncesCartes.Coeur/Compte/`,
  `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`, `src/AnnoncesCartes.Bureau/`, `tests/`,
  `AnnoncesCartes.slnx`, `README.md`, `backend.md`, `decisions.md`, ce plan.

## Conception

- Serveur : ASP.NET Core (.NET 10), ASP.NET Core Identity pour les comptes (hachage des mots de
  passe, verrouillage après échecs, jetons d'accès et de renouvellement) plutôt qu'un mécanisme
  maison ; EF Core et SQLite ; limitation du nombre de tentatives par adresse IP.
- Endpoints : `/comptes/register`, `/comptes/login`, `/comptes/refresh` (fournis par Identity) ;
  `GET /compte` (compte connecté et validité de son accès) ; `PUT /administration/acces`
  (prolonger un accès, protégé par une clé fournie hors dépôt, en attendant le paiement) ;
  `GET /sante`.
- Accès : période d'essai à l'inscription (durée configurable), puis date de fin d'accès par compte.
- Application : jetons dans le coffre chiffré de Windows, jamais dans `reglages.json` ni les logs ;
  serveur injoignable : l'application reste utilisable quelques jours après la dernière
  vérification réussie.

## Étapes

1. [x] Serveur : comptes, jetons, validité de l'accès, administration, logs.
2. [x] Cœur : service de compte (inscription, connexion, renouvellement, état, hors ligne).
3. [x] Application : écran de connexion, compte affiché, déconnexion.
4. [x] Tests du serveur, du service et de la fenêtre contre le vrai serveur en mémoire.
5. [x] README, brique BackEnd, décisions.

## Vérification

- Contrôles (27/11/2026), compilés dans un dossier séparé :
  - `dotnet ef migrations add Initiale` sur le serveur : base des comptes créée.
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (captures de test).
  - `dotnet test` complet, appels à l'IA compris : 114 réussis sur 114 — 88 pour le cœur, 19 dans
    la fenêtre, 7 pour le serveur.
  - Serveur appelé par HTTP en mémoire : inscription, connexion, mauvais mot de passe refusé,
    essai de 14 jours, motifs de refus d'inscription, administration (sans clé, mauvaise clé,
    compte inconnu, prolongation, fin d'accès, clé non configurée), quota de tentatives (429).
  - Service de l'application contre ce serveur : refus traduits, jetons au coffre, mot de passe
    conservé nulle part, renouvellement du jeton expiré, tolérance hors ligne de sept jours puis
    refus, déconnexion.
  - Fenêtre contre ce serveur : écran de connexion à l'ouverture, saisies refusées sur place,
    création de compte, réouverture sans ressaisie, accès terminé puis prolongé, déconnexion et
    reconnexion. Deux captures d'écran relues.
  - Serveur lancé comme un vrai processus sur `http://localhost:5080` : `/sante`, inscription,
    connexion et `/compte` répondent ; les logs JSON portent application, environnement, version,
    identifiant d'opération et durée, sans mot de passe ni jeton.
- Bilan : fait pour le périmètre annoncé. Limites :
  - l'application réelle n'a pas été lancée à la main contre le serveur lancé à la main : les deux
    moitiés sont éprouvées, et leur raccordement l'est par le serveur en mémoire ;
  - la connexion est un contrôle d'accès contournable par un utilisateur décidé (voir decisions.md) ;
  - rien de ce qui est listé « hors périmètre » n'est fait : paiement, courriels, conditions
    d'utilisation et RGPD, hébergement en HTTPS ;
  - le verrouillage du compte après cinq échecs est celui d'Identity, non couvert par un test du projet.
- Prochaine action : essai par le propriétaire (README, « Comptes utilisateurs »), puis choix du
  prestataire de paiement et du service d'envoi de courriels.
