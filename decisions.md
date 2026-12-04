# Décisions du projet

Décisions durables et pièges résolus, utiles aux tâches suivantes. L'avancement reste dans les plans.

- L'agent ajoute une entrée datée avec le statut **proposée**. Le propriétaire du projet la passe à
  **validée** ou la rejette (projet personnel : pas de revue par le pôle dev, voir 2026-11-27).
- Remplacer une décision : nouvelle entrée qui cite l'ancienne, marquée **remplacée**.
- Tenir la synthèse à jour : uniquement ce qui s'applique encore, avec un lien vers l'entrée.
- Au-delà de 10 Ko, déplacer les anciennes entrées dans `archives/decisions-AAAA.md`.
- Aucune donnée client privée ni extrait sensible.

## Synthèse

- Projet personnel : pas de composants Grafe, pas de licence, pas de revue par le pôle dev.
- Application PC Avalonia ; toute la logique est dans `FlashCote.Coeur`, appelé sans serveur.
- Usage actuel : personnel et amis, gratuit ; la vente est une piste, pas l'objectif du moment.
- Un serveur de comptes (ASP.NET Core Identity) existe pour une distribution future ; il est en
  sommeil : connexion demandée seulement si une adresse de serveur est configurée. Les cartes
  restent sur le PC de chacun, chaque utilisateur connecte son propre compte Claude.
- Cartes japonaises : Pokémon dans le catalogue japonais de TCGdex (cote japonaise) ; One Piece
  sans source propre, avec mise en garde.
- Cotes : TCGdex (Pokémon), fichiers Cardmarket et tcgcsv (One Piece), annonces en cours d'eBay
  sur demande (seule source pour Topps, non éprouvée sur le vrai eBay). Pas Vinted.
- Rangement : sections par type d'article (Pokémon, One Piece, Topps, Numismatique), dossiers à
  plat par section ; supprimer un dossier garde ses cartes. Topps et Numismatique : saisie libre
  ou lecture par l'IA, sans catalogue ; prix par le relevé eBay ou à la main.
- Prix conseillé : moyenne pondérée des sources en euros, puis coefficient d'état.
- Versions d'une carte (One Piece) : portées par les cotes, chacune avec sa série, listées de la
  plus chère à la moins chère, la plus chère par défaut ; Cardmarket apparié par rang de prix
  quand c'est possible ; l'utilisateur vérifie toujours la sienne.
- IA de vision : non choisie, à comparer sur photos réelles ; aucune clé dans le projet. En
  attendant, essai par Claude Code en ligne de commande (abonnement), sur PC uniquement.
- Enregistrement automatique de toute modification ; pas d'étape de validation.
- Traitement par lot : un dossier de photos devient des cartes complètes sans intervention ; les
  doutes sont écrits dans une remarque par carte, les photos traitées sont déplacées dans
  « Traitées », une panne arrête le lot.
- Export eBay : fichier de brouillons des cartes complètes pas encore exportées, accepté par un
  import réel (01/12/2026), avec caractéristiques, lieu, retours et délai d'expédition. Photos et
  livraison ne passent pas par le fichier. La description suit un modèle HTML à champs, saisi
  dans les Réglages.
- Mise en vente directe sur eBay : API Trading (`AddFixedPriceItem`) pour l'annonce, API Media pour
  les photos, règles de vente du compte pour la livraison, les retours et le paiement. Écrite
  d'après la documentation, pas encore éprouvée sur le vrai eBay (04/12/2026).
- Catégories eBay : choisies dans la fiche de chaque article parmi toutes celles d'eBay France
  (API Taxonomy, liste gardée sur le poste) ; à défaut, la catégorie par défaut des Réglages, sauf
  pour les pièces. Téléchargement et recherche éprouvés sur le vrai eBay (04/12/2026).
- Version 0.3.0 publiée le 04/12/2026 : `FlashCote.exe`, catégorie eBay par article.
- Compte eBay : autorisation OAuth, secrets chiffrés par Windows hors de `reglages.json`, bac à
  sable par défaut ; connexion non encore éprouvée avec de vraies clés.
- Cible .NET 10 : épingler les paquets en 10.0.x, le modèle Avalonia vise .NET 11 par défaut.

## Historique

### 2026-11-27 — Projet personnel : écarts assumés par rapport au socle Grafe

- Statut : proposée
- Contenu : l'outil est personnel et non distribué. Sont écartés : la revue de PR par le pôle dev,
  `Grafe.Common.Logging` et l'export vers `Grafe.API.Logs`, `Grafe.Common.Licensing`. Les logs
  suivent le palier 1 de `logs.md` avec Serilog (JSON local, un fichier par jour, 14 jours),
  portant application, environnement, version et identifiant d'opération
  (`src/FlashCote.Bureau/App.axaml.cs`). Git n'est pas encore en place : le propriétaire s'en charge.

### 2026-11-27 — Application PC sans BackEnd, cœur séparé de l'interface

- Statut : proposée
- Contenu : un seul utilisateur et des données locales, donc pas d'API. L'application Avalonia
  appelle directement `FlashCote.Coeur` (catalogue, cotes, prix, annonces, EF Core SQLite).
  Le cœur ne dépend pas d'Avalonia pour être repris par une future application mobile. Données
  dans `%LOCALAPPDATA%\AnnoncesCartes`. Cible : Windows x64, sans installeur pour l'instant
  (`dotnet run`). Si le mobile doit partager les cartes avec le PC, une synchronisation sera à décider.

### 2026-11-27 — Sources de cotes retenues et écartées

- Statut : proposée
- Contenu : accès vérifiés par appel réel le 27/11/2026.
  - Pokémon : API TCGdex (`api.tcgdex.net/v2/fr`), cartes en français avec cotes Cardmarket (EUR)
    et TCGplayer (USD) dans la même réponse.
  - One Piece : fichiers quotidiens Cardmarket (`products_singles_18.json`, `price_guide_18.json`),
    mis en cache 20 h ; le numéro de carte n'existe que dans le nom du produit. Complément
    TCGplayer via tcgcsv (catégorie 68), l'extension étant déduite du préfixe du numéro.
  - Taux dollar/euro : API Frankfurter, avec un taux de secours dans les réglages.
  - Écartés : Vinted (pas d'API, extraction interdite par ses conditions) ; API Cardmarket et API
    TCGplayer (fermées aux nouveaux comptes) ; eBay (prix de vente réels réservés aux partenaires,
    annonces en cours possibles plus tard avec un compte développeur).
  - Limite : Cardmarket ne nomme pas les versions d'une carte One Piece (normale, art alternatif) ;
    elles sont listées par prix croissant et c'est l'utilisateur qui coche la sienne.

### 2026-11-27 — Calcul du prix conseillé

- Statut : proposée
- Contenu : moyenne des cotes cochées par source, conversion en euros, moyenne pondérée entre
  sources (Cardmarket 0,7 ; TCGplayer 0,3), coefficient d'état (1 à 0,3), minimum 1 €. Un écart de
  plus de 40 % entre sources marque la carte « à vérifier ». Valeurs par défaut choisies sans
  données de vente : à ajuster dans `reglages.json`. Les frais de plateforme ne sont pas pris en
  compte (`src/FlashCote.Coeur/Prix`).

### 2026-11-27 — IA de vision : choix reporté, comparaison à faire sur photos réelles

- Statut : proposée
- Contenu : aucun fournisseur ni clé pour l'instant ; l'identification est manuelle (recherche par
  nom ou numéro). `IIdentificateurCarte` est le point d'extension. Méthode de choix prévue : un
  jeu de 30 à 50 photos de cartes réelles dont la bonne réponse est connue (faciles, holo, anciennes,
  One Piece), soumis à chaque modèle candidat avec le même prompt ; mesurer le taux de cartes
  exactement identifiées (nom et numéro), la qualité du niveau de doute annoncé, le coût et la
  durée par carte. Écart au socle possible : un seul appel de vision ne justifie pas forcément
  Semantic Kernel ; à trancher au moment du branchement.

### 2026-11-27 — Essai de l'IA de vision par Claude Code, sans clé d'API

- Statut : proposée
- Contenu : complète l'entrée « IA de vision : choix reporté ». Pour essayer sans clé,
  `IdentificateurClaudeCode` lance `claude --print` (abonnement de l'utilisateur) avec l'outil Read
  seul, une réponse imposée par `--json-schema` et un délai borné ; l'IA propose, l'utilisateur
  confirme. Écart au socle : pas de Semantic Kernel, c'est un processus local et non un appel de
  modèle. Solution d'essai uniquement : limitée au PC, dépendante de Claude Code installé et
  connecté, soumise aux quotas de l'abonnement, donc inadaptée au mobile et à une diffusion ;
  l'outil définitif passera par l'API. Les conditions d'utilisation de l'abonnement pour cet
  usage sont à vérifier par le propriétaire. Réglages dans `reglages.json`, section `Ia` : modèle
  (`sonnet` par défaut), délai, seuil de doute, et `DossierConnexion` pour utiliser un autre compte
  que celui du poste (variable `CLAUDE_CONFIG_DIR`). La consigne est versionnée dans le code
  (`VersionConsigne`) et n'est jamais écrite dans les logs
  (`src/FlashCote.Coeur/Identification/IdentificateurClaudeCode.cs`).

### 2026-11-27 — Consommation de l'IA : journalisée à chaque appel, mesures de référence

- Statut : proposée
- Contenu : chaque appel à Claude Code journalise les jetons (entrée, cache, sortie), le nombre de
  tours et le coût estimé que Claude Code rapporte lui-même, sans la consigne ni la réponse
  (`ConsommationIa`, `IdentificateurClaudeCode.LireConsommation`). Mesures réelles du 27/11/2026,
  une photo par carte : identification, environ 10 000 à 12 600 jetons en 3 à 4 tours ; choix
  d'une version parmi six images, environ 16 700 jetons en 9 tours. L'essentiel est de l'entrée
  mise en cache (consigne, outil de lecture, images relues d'un tour à l'autre) ; la sortie pèse
  quelques centaines de jetons. Coût estimé par Claude Code au tarif de l'API : 0,03 à 0,04 $ par
  identification et 0,06 $ par choix de version avec Sonnet ; 0,001 à 0,004 $ avec Haiku, dont la
  justesse n'a pas été comparée. Le passage par un agent multiplie les tours : un appel direct à
  l'API ferait le même travail en un seul.

### 2026-11-27 — Réglages modifiables dans l'application, compte Claude au choix

- Statut : proposée
- Contenu : l'écran « Réglages » édite une copie et n'applique qu'à l'enregistrement, après
  contrôle ; `reglages.json` reste la seule source, l'édition à la main reste possible. Le compte
  Claude est soit celui du poste, soit un compte réservé à l'outil, dans
  `%LOCALAPPDATA%\AnnoncesCartes\claude` (`CLAUDE_CONFIG_DIR`). L'application ne manipule aucun
  identifiant : elle ouvre un terminal sur `claude auth login` et lit `claude auth status`.
  L'adresse du compte est affichée à l'écran mais jamais écrite dans les logs
  (`src/FlashCote.Bureau/ViewModels/ReglagesViewModel.cs`,
  `src/FlashCote.Coeur/Identification/ServiceCompteClaudeCode.cs`).

### 2026-11-27 — Versions d'une même carte : portées par les cotes, choisies par l'utilisateur

- Statut : proposée
- Contenu : en One Piece, un numéro peut désigner plusieurs illustrations aux prix sans commune
  mesure (OP18-031 : d'environ 2 € à plus de 950 €). Chaque produit TCGplayer est une version ;
  son nom vient des parenthèses du nom du produit, son image du catalogue. La version est portée
  par les cotes (`CleVersion`, `LibelleVersion`, `UrlImageVersion`) et l'article garde le nom de
  celle retenue : pas de table supplémentaire. Cardmarket ne nomme pas ses versions : ses cotes
  sont appariées par rang de prix, uniquement quand les deux sources en comptent autant ; c'est
  une heuristique, signalée dans le libellé (« appariée par le prix »). La version par défaut est
  la moins chère, pour ne jamais surévaluer sans confirmation. L'IA peut désigner la version en
  comparant la photo aux images de référence (deuxième appel), mais le choix reste à confirmer.
  Remplace la limite notée dans « Sources de cotes retenues et écartées » sur les versions
  One Piece (`src/FlashCote.Coeur/Catalogue/SourceOnePiece.cs`).

### 2026-11-27 — Vinted : aide à la saisie, jamais d'action sur le site

- Statut : proposée
- Contenu : Vinted n'a pas d'API pour les particuliers et interdit les robots ; le site est protégé
  contre l'automatisation. L'application n'agit donc jamais sur le site : elle ouvre la page de
  vente dans le navigateur de l'utilisateur, prépare un dossier ne contenant que les photos de la
  carte (`%LOCALAPPDATA%\AnnoncesCartes\vinted`, refait à chaque préparation) et copie les champs
  un par un à la demande. Ne pas ajouter de remplissage automatique du formulaire ni de pilotage
  du navigateur. Seule voie automatique légitime connue : l'API réservée aux vendeurs
  professionnels (Vinted Pro), à étudier si le statut du propriétaire change
  (`src/FlashCote.Bureau/ViewModels/AssistantVintedViewModel.cs`).
- Piège : pendant que l'application tourne (lancée depuis Visual Studio), `dotnet build` échoue
  sur des fichiers verrouillés. Pour vérifier sans la fermer : `dotnet build --artifacts-path <dossier>`
  puis `dotnet test --artifacts-path <dossier> --no-build`.

### 2026-11-27 — Connexion eBay par autorisation OAuth, secrets chiffrés sur le poste

- Statut : proposée
- Contenu : première des trois étapes eBay (connexion, publication, cotes). L'utilisateur consent
  dans son navigateur ; l'application échange le code reçu contre des jetons. eBay imposant une
  adresse de retour qu'une application PC ne peut pas écouter simplement, l'utilisateur colle
  l'adresse de la page de retour dans l'application ; un état aléatoire vérifie qu'elle correspond
  à la demande. Rien de secret dans `reglages.json` : la clé secrète et les jetons sont dans
  `secrets.dat`, chiffré par Windows (DPAPI, compte utilisateur courant) derrière l'interface
  `ICoffreSecrets` du cœur, pour qu'une autre plateforme fournisse son propre coffre. Clés et
  compte sont séparés entre bac à sable et production ; le bac à sable est l'environnement par
  défaut. Seul le code d'erreur d'eBay est journalisé, jamais un jeton ni une description d'erreur.
  Application personnelle non distribuée : la clé secrète est saisie par son propriétaire et ne
  figure dans aucun exécutable. Points de protocole écrits de mémoire, à confirmer à la première
  connexion réelle (voir le plan) (`src/FlashCote.Coeur/Ebay/ServiceCompteEbay.cs`,
  `src/FlashCote.Bureau/Services/CoffreWindows.cs`).

### 2026-11-27 — Sections par type de carte, dossiers à plat, Topps sans catalogue

- Statut : proposée
- Contenu : la liste est organisée par section (un type de carte à la fois), puis par dossiers
  créés par l'utilisateur. Un dossier appartient à une section ; pas de sous-dossiers. Supprimer un
  dossier ne supprime jamais ses cartes : le service les détache explicitement, sans s'en remettre
  à la seule règle de clé étrangère (SQLite ne l'applique que si la connexion l'active). Le jeu
  d'une carte est fixé par la section où elle est créée. Topps est ajouté à l'essai sans catalogue
  ni cote : Cardmarket et TCGplayer ne référencent pas ces cartes et aucune source gratuite n'est
  connue ; `SourceSaisieLibre` déclare `AvecCatalogue = false`, l'écran masque alors recherche,
  image de référence et cotes, et l'IA remplit directement la fiche au lieu de proposer une
  recherche. Une carte sans aucune cote n'est pas marquée « à vérifier ». La seule piste de cote
  pour Topps est eBay, une fois le compte connecté
  (`src/FlashCote.Bureau/ViewModels/MainViewModel.Rangement.cs`,
  `src/FlashCote.Coeur/Catalogue/SourceSaisieLibre.cs`).
- Piège : dans le projet de tests xunit v3, un test sans catégorie n'est pas retenu par un filtre
  `Categorie!=…`, et le filtre combiné `Categorie!=Reseau&Categorie!=IA` n'y retient rien. Les
  tests sans réseau y portent la catégorie `Local`.

### 2026-11-27 — eBay comme source de cote : annonces en cours, bas du marché

- Statut : proposée
- Contenu : remplace, pour eBay, l'exclusion notée dans « Sources de cotes retenues et écartées ».
  Le relevé est manuel (bouton), par carte, via la recherche d'annonces de l'API Browse avec le
  jeton de l'application seule : pas besoin du compte vendeur. Ce sont des prix demandés, les prix
  de vente restant réservés à des partenaires. La cote vise donc le bas du marché : annonces à
  prix fixe en euros, titres triés (lots, cartes gradées, copies, autre numéro écartés), prix
  hors de la plage [médiane ÷ 4 ; médiane × 4] retirés, référence égale à la médiane de la moitié
  la moins chère (dix annonces au plus). Poids par défaut 0,2 ; un `reglages.json` antérieur n'a
  pas cette entrée, donc poids 0 jusqu'à réglage, sauf si eBay est la seule source (cas de Topps).
  Le relevé eBay est conservé quand les cotes de catalogue sont actualisées. Protocole écrit de
  mémoire, à confirmer avec de vraies clés de production (le bac à sable ne contient que des
  annonces fictives) (`src/FlashCote.Coeur/Ebay/ServiceCotesEbay.cs`).

### 2026-11-27 — One Piece : index quotidien de tout TCGplayer, pas de bibliothèque d'images

- Statut : proposée
- Contenu : remplace la recherche par préfixe notée dans « Sources de cotes retenues et écartées ».
  Le numéro d'une carte ne dit pas dans quel groupe TCGplayer elle se trouve (promotions comme
  P-105, rééditions dans une extension ultérieure). L'application construit donc une fois par jour
  un index de toutes les cartes du jeu par numéro, à partir des 90 groupes de tcgcsv (quatre à la
  fois, environ deux secondes), gardé dans le cache à côté des fichiers Cardmarket. Un index
  incomplet (groupe illisible) sert pour la session mais n'est pas écrit. Les images ne sont pas
  téléchargées d'avance : l'index ne garde que leur adresse, et seule l'image affichée est
  chargée. Télécharger toutes les images serait lourd, inutile pour l'identification (c'est le
  numéro qui identifie) et à refaire à chaque extension
  (`src/FlashCote.Coeur/Catalogue/SourceOnePiece.cs`).
- Complément : un numéro peut couvrir des versions parues dans des séries différentes (P-105 :
  cartes de tournoi, deck de démarrage, version SP d'un booster). Chaque version porte donc sa
  propre série. Quand Cardmarket ne peut pas être apparié (nombre de versions différent), ses
  lignes ne sont pas cochées d'office pour une version autre que la moins chère : une cote
  absente vaut mieux qu'une cote d'une autre carte.

### 2026-11-27 — Cartes japonaises : catalogue japonais pour Pokémon, mise en garde pour One Piece

- Statut : proposée
- Contenu : une carte Pokémon japonaise se cherche dans le catalogue japonais de TCGdex
  (`/v2/ja/`), qui a ses propres séries, ses images et la cote Cardmarket de l'édition japonaise.
  Le catalogue est choisi par la langue de la carte ou par la présence de caractères japonais dans
  la recherche ; l'identifiant porte le préfixe `ja:`. La recherche s'y fait par numéro et taille
  de série, un nom en alphabet latin n'y trouvant rien. Pour une annonce lisible, le nom français
  du Pokémon est retrouvé par son numéro de Pokédex et placé devant le nom imprimé (« Pikachu
  ピカチュウ ») ; à défaut, c'est le nom latin lu par l'IA (champ `nom_latin` de la consigne). One
  Piece n'a aucune source de cote propre au japonais : la fiche affiche une mise en garde plutôt
  que de laisser croire à une cote exacte.
- Piège : dans TCGdex, un filtre comme `dexId=25` est une recherche « contient » (il ramène aussi
  252) ; l'égalité s'écrit `dexId=eq:25` (`src/FlashCote.Coeur/Catalogue/SourceTcgdex.cs`).

### 2026-11-27 — Enregistrement automatique, plus de validation ; « exportée » évite les doublons

- Statut : proposée (demande du propriétaire)
- Contenu : remplace l'enregistrement par bouton et l'étape « Valider l'annonce ». Chaque
  modification d'une carte est écrite 0,8 s après la dernière saisie, tout de suite quand on change
  de carte, et à la fermeture de la fenêtre. Les écritures passent une à une (verrou) pour qu'une
  carte nouvelle ne soit jamais créée deux fois, et une carte encore vide n'est pas écrite.
  L'export eBay prend toute carte ayant un titre et un prix et pas encore exportée, puis la marque
  « exportée » ; c'est cette marque, et non plus une validation, qui évite de recréer les mêmes
  brouillons. `StatutArticle.Valide` subsiste pour relire les anciennes données et vaut brouillon.
  Supprimer une carte reste une action confirmée (bulle sur le bouton de la ligne)
  (`src/FlashCote.Bureau/ViewModels/MainViewModel.Enregistrement.cs`).
- Piège : avec le panneau à recyclage de lignes par défaut des `ListBox` (Avalonia 12.2),
  sélectionner une ligne tout juste insérée en tête d'une liste déjà affichée fait porter la
  nouvelle carte par deux lignes ; les données restent justes, seul l'écran est faux, et un test
  qui ne lit que les données ne le voit pas. Les listes de l'application utilisent un `StackPanel`
  simple, et `ListeAfficheeTests` compare l'écran aux données ligne par ligne.

### 2026-11-27 — Distribution à des clients : serveur de comptes, données locales

- Statut : proposée (choix du propriétaire, qui remplace « outil pour une seule personne » et
  « sans BackEnd »)
- Contenu :
  - Choix du propriétaire : clients payants ; chaque utilisateur paie son IA en connectant son
    propre compte Claude (l'abonnement du propriétaire ne peut pas servir à d'autres) ; le serveur
    ne garde que les comptes ; pas d'hébergement pour l'instant.
  - Comptes par ASP.NET Core Identity (`AddIdentityApiEndpoints`, `MapIdentityApi`) plutôt qu'un
    mécanisme écrit pour le projet : hachage des mots de passe, verrouillage après cinq échecs,
    jetons d'accès (une heure) et de renouvellement. S'y ajoutent un quota de requêtes de compte
    par adresse IP et une règle d'accès : essai de 14 jours, puis date de fin par compte
    (`src/FlashCote.Serveur`).
  - L'accès se prolonge par `PUT /administration/acces`, protégé par une clé fournie en variable
    d'environnement et jamais dans le dépôt ; sans clé, l'opération répond comme si elle
    n'existait pas. C'est un pis-aller en attendant le paiement.
  - Côté application : jetons dans le coffre chiffré de Windows, mot de passe jamais conservé,
    tolérance de sept jours quand le serveur est injoignable
    (`src/FlashCote.Coeur/Compte/ServiceCompteUtilisateur.cs`).
  - Sans adresse de serveur dans `reglages.json`, aucune connexion n'est demandée. C'est voulu
    tant que rien n'est hébergé ; la version distribuée devra porter l'adresse en dur.
- Limites connues :
  - **la connexion est un contrôle d'accès, pas une protection** : toute la logique et les données
    étant sur le PC, un utilisateur décidé peut modifier l'application ou `reglages.json` pour s'en
    passer. Une protection réelle demande qu'une partie utile (prix, IA) passe par le serveur ;
  - pas de courriel : ni confirmation d'adresse, ni mot de passe oublié (les routes d'Identity
    existent mais aucun service d'envoi n'est branché) ;
  - pas de paiement, pas de conditions d'utilisation, pas de traitement RGPD (adresses
    électroniques conservées), pas d'hébergement ni de HTTPS ;
  - les conditions d'utilisation des sources de prix (Cardmarket, TCGplayer via tcgcsv, eBay) et
    de Claude Code pour un outil commercial ne sont pas vérifiées ;
  - SQLite convient à un seul serveur ; le socle prévoit SQL Server ensuite.
- Pièges :
  - `dotnet ef` exige une restauration des paquets dans le dossier du projet : compiler avec
    `--artifacts-path` ne suffit pas (`dotnet restore` d'abord) ;
  - un identifiant placé dans le chemin d'une requête finit dans les logs (chemin journalisé par
    ASP.NET Core) : l'adresse du compte est passée dans le corps de la requête d'administration.

### 2026-11-27 — Usage personnel et amis pour le moment, pas de version payante

- Statut : proposée (précision du propriétaire, après lecture des conditions des sources)
- Contenu : l'outil reste gratuit, pour le propriétaire et quelques amis. Le serveur de comptes et
  l'écran de connexion sont conservés mais restent en sommeil (adresse de serveur vide). Aucune
  source de prix n'est retirée. Les blocages relevés dans « Conditions d'utilisation des sources »
  valent pour une vente ; ils redeviennent à traiter le jour où l'outil est vendu ou publié sur un
  magasin d'applications. Chaque ami utilise son propre abonnement Claude et, s'il veut eBay, ses
  propres clés développeur : rien n'est partagé entre utilisateurs.

### 2026-11-27 — Conditions d'utilisation des sources, lues en vue d'une vente

- Statut : proposée. Lecture des textes publics faite le 27/11/2026 ; ce n'est pas un avis
  juridique, et plusieurs pages n'ont pas pu être ouvertes (voir « Non lu »).
- Contenu, pour un produit vendu :
  - TCGplayer (via tcgcsv) : interdit sans autorisation écrite. Les conditions réservent les prix à
    TCGplayer, interdisent de les distribuer à des utilisateurs à des fins commerciales, de les
    combiner à d'autres prix et de les obtenir d'un tiers ; plus aucun accès API n'est accordé.
    tcgcsv demande en outre de ne pas l'appeler depuis une application installée chez l'utilisateur.
  - Cardmarket (fichiers publics) : non tranché. L'annonce officielle de mars 2024 dit « use them
    however you see fit », mais l'article 9 des conditions générales exigerait un accord écrit pour
    présenter cartes et prix. À lire dans un navigateur, puis à faire confirmer par écrit.
  - eBay : le contrat d'API (art. 9.5) interdit, sans accord écrit, d'utiliser les annonces pour
    suggérer des prix d'objets mis en vente sur eBay : c'est exactement le relevé de prix. La
    Browse API en production est réservée aux partenaires (eBay Partner Network). Les clés ne
    doivent pas être communiquées aux utilisateurs : une application de l'éditeur demande un relais
    serveur, et un point d'accès HTTPS pour les notifications de suppression de compte.
  - Anthropic : lancer le Claude Code non modifié de l'utilisateur, connecté par lui avec son
    abonnement, est prévu par la page « Legal and compliance » de Claude Code, à condition que
    l'éditeur accepte les conditions commerciales, ne paie ni n'intermédie l'usage, ne touche pas
    aux identifiants et n'utilise pas le nom « Claude Code » dans le nom du produit. Risques : la
    frontière avec « router des requêtes par un abonnement » n'est pas définie, les conditions
    grand public (EEE) interdisent l'usage professionnel de l'abonnement, et `claude -p` pourrait
    cesser d'utiliser l'abonnement dans une version future. Confirmation écrite à demander.
  - Vinted : automatisation et lecture du site interdites ; l'assistant actuel (ouvrir la page,
    copier du texte) n'agit pas sur le site, mais ne doit jamais remplir ni soumettre le formulaire.
  - Images et noms : aucune autorisation générale de The Pokémon Company (qui dit refuser les
    demandes) ni de Bandai ; TCGdex ne concède de droits que sur sa base (licence MIT), pas sur les
    images ni sur les cotes qu'il relaie.
  - Taux de change : autorisé. L'appel `v1` sert les taux de la BCE : citer la BCE et informer que
    ces taux sont gratuits sur son site.
- Non lu : conditions générales Cardmarket (403), pages eBay sur les limites d'appels et
  l'« Application Growth Check » (403), fin des conditions Vinted et conditions Vinted Pro, article
  d'aide Pokémon sur l'usage des images (403), conditions de Topps.
- Conséquence : en usage personnel, rien ne change. La vente demande d'abord des accords écrits
  (Cardmarket, TCGplayer ou son retrait, eBay, Anthropic) ; aucune source n'est retirée du code tant
  que le propriétaire n'a pas décidé.

### 2026-11-28 — Numismatique : pièces seulement, sans catalogue, état en échelle française

- Statut : proposée
- Contenu :
  - Quatrième section `Jeu.Numismatique` (pièces de monnaie ; ni billets, ni médailles, ni
    coffrets, choix du propriétaire). Pas de catalogue : aucune source ouverte et gratuite
    équivalente à Cardmarket. Numista en serait une, mais demande une clé d'API par utilisateur ;
    écartée pour l'instant. Prix : relevé eBay ou saisie.
  - Pas de nouvelles colonnes : les champs d'une carte changent de sens. `Numero` = année (avec
    la lettre d'atelier), `Extension` = pays, `Version` = qualité de frappe (BE, BU), `Etat` =
    même valeur stockée lue dans l'échelle française (Neuf = FDC, Quasi neuf = SPL, Excellent =
    SUP, Bon = TTB, Joué = TB, Abîmé = B), avec les mêmes coefficients de prix. La langue est
    masquée. Sociétés de gradation ajoutées : PCGS et NGC.
  - IA : consigne propre aux pièces. Une pièce lue avec la consigne des cartes (ou l'inverse) est
    relue avec la bonne consigne. C'est un second appel, réservé à ce cas. Piège corrigé : la
    consigne des cartes demandait de tout mettre à null pour une non-carte, si bien que le jeu
    « pièce » se perdait.
  - Relevé eBay d'une pièce : même valeur faciale, deux mots distinctifs du nom, même année, et
    même qualité de frappe (une belle épreuve ne cote pas une pièce courante, ni l'inverse).
  - Export eBay : la catégorie des pièces est un réglage, vide par défaut (aucun identifiant
    vérifié). Sans elle, les pièces ne sont pas exportées et le message le dit. État eBay laissé
    vide pour une pièce, l'état numismatique étant dans le titre et la description.
  - Fichiers : `src/FlashCote.Coeur/Modele/Article.cs`,
    `src/FlashCote.Coeur/Identification/IdentificateurClaudeCode.cs`,
    `src/FlashCote.Coeur/Annonces/`, `src/FlashCote.Coeur/Ebay/ServiceCotesEbay.cs`,
    `src/FlashCote.Bureau/`.

### 2026-11-27 — Première édition des cartes Pokémon anciennes

- Statut : proposée (retour du propriétaire : Typhlosion Neo Genesis coté en première édition)
- Contenu : jamais la variante TCGplayer « Première édition » par défaut quand une autre existe ;
  l'IA cherche le tampon « Édition 1 » (consigne `2026-11-27.9`) ; case « 1ère édition » dans la
  fiche, qui échange la cote retenue avec son équivalent et passe dans le titre ; le relevé eBay
  sépare les deux éditions. Une carte déjà enregistrée reprend la case de sa cote cochée.

### 2026-11-27 — Ranger par glisser-déposer

- Statut : proposée (demande du propriétaire)
- Contenu : une carte ou un produit se glisse de la liste vers un dossier de la liste des
  dossiers ; plusieurs articles sélectionnés (Ctrl, Maj) partent ensemble ; « Sans dossier » retire
  du dossier, « Toutes les cartes » n'est pas une cible. Le glisser-déposer reste dans la fenêtre
  (`MainWindow.axaml.cs`, format interne `DataFormat.CreateInProcessFormat`) ; le rangement passe
  par `MainViewModel.DeplacerVersDossier`, que la liste « Rangée dans » utilise aussi.
- Pièges (Avalonia 12) : l'ancien `DataObject`/`DoDragDrop` est remplacé par `DataTransfer` et
  `DragDrop.DoDragDropAsync(PointerPressedEventArgs, …)` ; les lignes d'une liste traitent le clic
  elles-mêmes, d'où des gestionnaires inscrits avec `handledEventsToo` ; dans les tests sans écran,
  un dépôt n'atteint sa cible qu'après un survol (`DragOver`), comme dans un vrai geste.

### 2026-11-27 — Produits scellés et quantité

- Statut : proposée (demande du propriétaire)
- Contenu : un article est une carte ou un produit scellé (`NatureArticle`) et porte une quantité,
  cartes comprises. Les produits scellés Pokémon et One Piece viennent des fichiers publics de
  Cardmarket (`products_nonsingles_6` et `_18`), cotés par le même guide de prix que les cartes
  (`CatalogueScelle`) ; leurs identifiants commencent par `scelle:` pour aller au bon catalogue. Un
  produit scellé n'a ni état (calculé comme neuf), ni gradation, ni numérotation, ni lecture par
  l'IA. Annonce « Neuf scellé », Vinted « Neuf avec étiquette », export eBay avec la quantité et
  l'état 1000. Relevé eBay : tout le nom exigé, produits vides, ouverts ou en lot écartés.
  L'IA reconnaît aussi un produit scellé sur photo et la fiche suit (consigne `2026-11-27.8`) ;
  la recherche de produits tolère un nom écrit autrement, utile pour ce que lit l'IA.
- Piège : `string.Replace` remplace toutes les occurrences ; un bloc commun à deux classes
  (`Id` puis `Jeu`) a modifié `Dossier` en plus d'`Article`. Les scripts de modification vérifient
  désormais qu'un texte remplacé n'apparaît qu'une fois.

### 2026-11-27 — Numérotation et parallèle des cartes Topps

- Statut : proposée (demande du propriétaire)
- Contenu : l'article porte la numérotation d'un tirage limité (« 040/100 »), lue par l'IA sur le
  recto et le verso (consigne `2026-11-27.7`). Le parallèle d'une carte sans catalogue (Topps) va
  dans le champ `Version` existant, saisissable dans la fiche ; pour les jeux à catalogue, la version
  reste celle des fiches. Le parallèle proposé par l'IA est toujours signalé « à vérifier » : son nom
  varie d'un essai à l'autre sur la même carte. Le relevé eBay cherche la taille du tirage (« /100 »)
  et n'en retient que les annonces qui la citent. Titre : précisions entre parenthèses retirées, et
  « Carte Topps » retiré avant la collection quand la place manque.

### 2026-11-27 — Cartes gradées : note lue par l'IA, prix par les annonces de même note

- Statut : proposée (demande du propriétaire)
- Contenu :
  - L'article porte la société de gradation, la note et le numéro de certificat ; une société vide
    signifie « non gradée ». La note reste un texte (« 10 », « 9.5 ») : c'est ce qui est imprimé et
    cherché sur eBay.
  - L'IA lit l'étiquette quand la carte est dans un boîtier scellé (consigne `2026-11-27.5`) ; le
    nom de la société est ramené à son nom usuel (« Beckett » donne « BGS »).
  - Prix : les catalogues cotent la carte brute, sans rapport avec le prix d'une carte gradée. Pour
    une carte gradée, seules les cotes eBay comptent et le coefficient d'état ne s'applique pas ; le
    relevé cherche « … PSA 10 » et ne retient que les titres portant la même société suivie de la
    même note. Une carte non gradée écarte toujours les annonces gradées.
  - Annonce : la note tient lieu d'état dans le titre et n'est jamais coupée ; la description cite
    le certificat. Export eBay : condition 2750 (gradée), non vérifiée par un import réel.
  - La liste « Gradation » de la fiche garde une liste de choix stable : une liste remplacée remet
    la sélection à vide, ce qui effaçait la gradation.
- Le jeu reconnu par l'IA l'emporte sur la section où la carte a été créée : la carte change de jeu
  et quitte son dossier. Constaté sur une carte One Piece gradée créée dans la section Pokémon, dont
  la recherche partait dans le mauvais catalogue.
- Vérifié sur une vraie photo (One Piece, Collect Aura 9.5) : jeu, gradation, langue, fiche et
  version reconnus.
- Piège : une archive décompressée garde la marque Windows « provient d'un autre ordinateur » ;
  `dotnet` refuse alors `dotnet-tools.json` (débloquer le fichier, puis `dotnet tool restore`).

### 2026-11-27 — Thème sombre imposé, palette Discord

- Statut : proposée (demande du propriétaire)
- Contenu : l'application est toujours en sombre (`RequestedThemeVariant="Dark"`), avec les gris et
  le bleu-violet de Discord, définis une fois dans `src/FlashCote.Bureau/App.axaml` ; les vues
  utilisent les pinceaux `PinceauAvertissement` et `PinceauSucces` au lieu de couleurs en dur.
- Piège : les ressources de l'application remplacent bien les fonds et textes du thème Fluent2,
  mais pas le texte des boutons `accent`, que le thème sombre écrit en noir : leurs couleurs sont
  posées par un style sur le `ContentPresenter` du modèle.
### 2026-11-27 — Traitement par lot d'un dossier de photos

- Statut : proposée (demande du propriétaire)
- Contenu : « Traiter un dossier de photos » crée une carte par photo (ou par paire recto-verso,
  dans l'ordre naturel des noms de fichiers) dans la section et le dossier affichés, puis enchaîne
  seul lecture par l'IA, recherche au catalogue, choix de la version, prix et annonce
  (`src/FlashCote.Bureau/ViewModels/MainViewModel.Lot.cs`,
  `src/FlashCote.Coeur/Identification/LotPhotos.cs`).
  - Cela lève, pour le lot seulement, la règle « l'IA propose, l'utilisateur confirme » : en
    contrepartie, tout ce que le lot n'a pas pu trancher est écrit dans `Article.Remarque`
    (lecture hésitante, carte introuvable, plusieurs résultats, version incertaine, aucune cote).
    La carte est marquée « à vérifier » jusqu'à ce que l'utilisateur clique « J'ai vérifié ».
  - Une photo traitée est déplacée dans le sous-dossier « Traitées » du dossier choisi : c'est ce
    qui évite de recréer les mêmes cartes au lancement suivant. C'est le seul cas où l'application
    touche aux photos d'origine ; elle les déplace sans jamais en supprimer ni en écraser.
  - Une panne de l'IA, du réseau ou du disque arrête le lot au lieu de passer à la photo suivante :
    la suite échouerait de même en consommant l'abonnement. La carte en cours n'est pas créée et
    sa photo reste en place ; relancer reprend là où le lot s'est arrêté.
  - Un nombre impair de photos en recto-verso est refusé avant tout appel : une photo manquante
    décalerait toutes les paires suivantes.
- Limite : le jeu n'est pas deviné, c'est la section affichée qui le donne ; un dossier ne doit
  donc contenir que des cartes d'un même jeu. Coût : un appel à l'IA par carte, deux quand le
  numéro existe en plusieurs versions (voir « Consommation de l'IA »).

### 2026-11-27 — Pokémon : chercher par numéro complet, tolérer la graphie du nom

- Statut : proposée
- Contenu : piège rencontré sur « Feunard d'Alola GX 225/214 », lu correctement par l'IA mais
  introuvable. Le catalogue TCGdex compare les noms caractère par caractère et écrit « d’Alola »
  avec une apostrophe typographique ; une apostrophe droite ne donne aucun résultat. La recherche
  procède maintenant ainsi : si la saisie contient le numéro complet (« 225/214 »), elle interroge
  par numéro et taille d'extension (`localId` et `set.cardCount.official`), sans le nom, qui ne
  sert plus qu'à départager les quelques extensions de même taille ; sinon elle essaie le nom tel
  quel, puis avec l'autre apostrophe, puis son mot le plus long. L'IA transmet désormais le numéro
  complet à la recherche. Sans rapport avec eBay, qui fournira des prix et non des références de
  catalogue (`src/FlashCote.Coeur/Catalogue/SourceTcgdex.cs`).

### 2026-11-27 — Versions : la plus chère d'abord et par défaut

- Statut : proposée (demande du propriétaire)
- Contenu : remplace, dans « Versions d'une même carte », le choix par défaut de la version la
  moins chère. Le propriétaire met en vente des cartes de valeur, pas des cartes à quelques
  centimes : les versions sont donc listées de la plus chère à la moins chère, la plus chère est
  présélectionnée, et les lignes de cotes d'une source suivent le même ordre. Quand Cardmarket ne
  peut pas être apparié, son prix le plus haut n'est gardé que pour cette version par défaut.
  Risque assumé : une carte courante dont on oublie de corriger la version est affichée trop cher
  et ne se vend pas, ce qui coûte moins qu'une carte rare bradée ; l'écran rappelle de vérifier la
  version, et l'IA la désigne quand une photo est fournie. Ne concerne que les versions à
  illustrations distinctes (One Piece) ; pour Pokémon, les variantes normale, reverse et holo
  gardent la version standard par défaut (`src/FlashCote.Coeur/Catalogue/SourceOnePiece.cs`,
  `src/FlashCote.Bureau/ViewModels/ArticleViewModel.cs`).

### 2026-12-01 — Distribution : un exécutable autonome, sans installateur

- Statut : proposée
- Contenu : la version 0.1.0 est un seul fichier `FlashCote.exe` (autonome, Windows 64 bits),
  livré dans une archive avec un mode d'emploi. Pas d'installateur : pour quelques amis, copier un
  fichier suffit, et une mise à jour consiste à le remplacer, les données restant dans
  `%LOCALAPPDATA%\AnnoncesCartes`. L'assembly du projet Bureau s'appelle `FlashCote` pour que
  l'exécutable porte le nom du produit (projet et espaces de noms renommés à leur tour le
  04/12/2026).
- À revoir si la diffusion s'élargit : signature du programme (avertissement de Windows),
  installateur et mise à jour automatique.
- Piège : la publication laisse à côté de l'exécutable 100 Mo de fichiers `.pdb` des
  bibliothèques natives, malgré `DebugType=none` : les retirer avant de compresser.

### 2026-12-01 — Nom et logo : FlashCote

- Statut : proposée (choix du propriétaire parmi quatre pistes, `identite/propositions.html`)
- Contenu : l'application s'appelle FlashCote (« flash » pour la photo, « cote » pour le prix), nom
  qui ne l'enferme pas dans les cartes. Logo : une carte traversée par un éclair, violet `#4f46e5`
  et ambre `#f59e0b` (`identite/logo.svg`, icône dans `src/FlashCote.Bureau/Assets/`).
  Seul ce qui se voit change : titre de la fenêtre, icône, écran de connexion, README. Les noms
  techniques restent « FlashCote » (solution, projets, espaces de noms, exécutable, dossier
  `%LOCALAPPDATA%\AnnoncesCartes`) : les renommer casserait l'accès aux données existantes sans
  rien apporter à l'utilisateur.
- Limite : aucune recherche de marque (INPI) ni de nom de domaine n'a été faite ; une recherche
  sur Internet n'a simplement trouvé aucun logiciel de ce nom.

### 2026-12-01 — Description eBay : modèle HTML à champs, saisi par le vendeur

- Statut : proposée (demande du propriétaire)
- Contenu : la description envoyée à eBay est un modèle HTML conservé dans `reglages.json`
  (`AnnonceEbay.ModeleDescription`), où `{titre}`, `{nom}`, `{etat}`… sont remplacés par les
  valeurs de l'article et où `{description}` reçoit la description de la fiche
  (`src/FlashCote.Coeur/Annonces/ModeleDescription.cs`).
  - La description de la fiche reste un texte simple, modifiable et commun à Vinted : c'est à
    l'export seulement qu'elle est mise en forme, ses lignes « Libellé : valeur » consécutives
    devenant un tableau. Une seule source, pas de seconde description à tenir à jour.
  - Champs par simple remplacement de texte plutôt qu'un moteur de modèles : rien à apprendre
    pour le vendeur, et aucune dépendance. Un champ inconnu est laissé tel quel pour qu'une faute
    de frappe se voie dans l'aperçu.
  - Modèle vide : description en texte simple, comme avant.
- Pièges : `WebUtility.HtmlEncode` convertit aussi les lettres accentuées en codes numériques ;
  seuls `& < > " '` sont neutralisés. Une phrase contenant « : » ressemble à un champ : il faut deux
  lignes de champ consécutives pour faire un tableau.

### 2026-12-01 — Export eBay : ce que l'import réel accepte dans un brouillon

- Statut : proposée. Complète « Export eBay sous forme de brouillons, format à valider », dont le
  format est désormais confirmé.
- Contenu, d'après les imports faits par le propriétaire sur eBay France le 01/12/2026 :
  - le format de brouillons de l'application est accepté tel quel (catégorie `183454`, états
    `4000`) ;
  - il accepte en plus des colonnes de caractéristiques `C:…` (sans astérisque) et les colonnes
    `Location`, `ReturnsAcceptedOption`, `DispatchTimeMax` ; l'export les remplit depuis la fiche
    et depuis les réglages « Annonces eBay » (`src/FlashCote.Coeur/Annonces/ExportEbay.cs`) ;
  - valeurs d'eBay France reprises du modèle de la catégorie : jeu « Pokémon JCC » et « One Piece
    (JCC) » ; état de la carte en cinq niveaux, de « Presque Neuf » à « Endommagé » ; langues
    « Italienne » et « Espagnole » au féminin ;
  - le modèle de catégorie (`fx_category_template`) refuse l'action `Draft` (« Unable to find Task
    Action Id for task Draft ») : il ne sait que publier, ce qui exige une photo déjà en ligne.
- Piège d'usage corrigé le 01/12/2026 : une carte sans prix n'est pas exportable, mais le message
  disait seulement « les cartes complètes l'ont déjà été », ce qui la faisait croire exportée et
  rendait la case « Déjà exportée » sans effet apparent. L'export nomme désormais les cartes
  laissées de côté faute de prix ou de titre, et leur fiche le dit sous la case.
- Second piège d'usage, corrigé le même jour : l'export proposait le même nom de fichier toute la
  journée ; l'export du matin étant resté ouvert dans un tableur, le nouveau n'a pas pu l'écraser,
  l'erreur est passée inaperçue et c'est l'ancien fichier qui a été importé (brouillons en double
  sur eBay). Le nom proposé porte désormais l'heure, et un fichier impossible à écrire donne un
  message sans ambiguïté, sans rien marquer « exportée ».
- Limites :
  - photos : la colonne n'accepte qu'une adresse Internet ; elles s'ajoutent dans eBay, en
    attendant l'envoi par l'API (compte développeur) ;
  - livraison : absente du fichier ; colonnes à éprouver, sinon règles de vente du compte eBay ;
  - Topps, pièces et produits scellés : leur catégorie a d'autres caractéristiques, non relevées ;
    seules les colonnes communes sont remplies ;
  - une seule valeur dans « Caractéristiques » : l'écriture de plusieurs valeurs n'est pas éprouvée ;
  - les retours acceptés (`ReturnsAccepted`) n'ont pas été essayés, seulement le refus.

### 2026-11-27 — Export eBay sous forme de brouillons, format à valider

- Statut : proposée
- Contenu : le CSV crée des brouillons (`Action = Draft`) car un import ne peut pas envoyer des
  photos locales ; elles s'ajoutent ensuite dans eBay. Les colonnes, la catégorie `183454` et l'état
  `4000` (non gradée) sont écrits de mémoire du modèle officiel : **non vérifiés par un import
  réel**. Comparer avec le modèle téléchargeable dans le Seller Hub avant de s'y fier
  (`src/FlashCote.Coeur/Annonces/ExportEbay.cs`).

### 2026-11-27 — Pièges rencontrés à l'initialisation

- Statut : proposée
- Contenu :
  - Le modèle `avalonia.mvvm` 12.2 cible `net11.0` ; seul le SDK .NET 10 est installé : cible ramenée
    à `net10.0`.
  - `dotnet add package` prend la version 11.x, incompatible .NET 10 pour EF Core : épingler en
    `10.0.x` (EF Core, Microsoft.Extensions, Serilog.Extensions.Logging).
  - `Avalonia.Headless.XUnit` 12 exige xunit v3 (`xunit.v3`, `OutputType` Exe) ; le projet de tests
    du cœur reste en xunit v2.
  - Windows PowerShell 5.1 : `Get-Content` puis `Set-Content` sur un fichier UTF-8 sans BOM corrompt
    les accents. Modifier les sources avec l'éditeur, ou lire et écrire explicitement en UTF-8.

### 2026-12-04 — Mise en vente directe sur eBay : API Trading, photos par l'API Media

- Statut : proposée
- Contenu :
  - L'annonce est créée par l'API Trading (`AddFixedPriceItem`, XML, jeton OAuth dans l'en-tête
    `X-EBAY-API-IAF-TOKEN`) et non par l'API Inventory : la documentation d'eBay dit qu'une annonce
    créée par l'API Inventory ne peut plus être modifiée dans eBay, seulement par l'API. L'API
    Trading offre aussi `VerifyAddFixedPriceItem`, qui contrôle l'annonce sans la mettre en vente.
  - Les photos partent par l'API Media (`createImageFromFile`, hôte `apim.ebay.com`, portée
    `sell.inventory` déjà demandée) : `UploadSiteHostedPictures` est retiré depuis le 30/09/2026.
  - La livraison, les retours et le paiement sont les règles de vente du compte (« business
    policies »), lues par l'API Account et choisies dans les Réglages : rien à ressaisir dans
    l'application, et le vendeur les modifie dans eBay. Un compte sans règles de vente ne peut pas
    mettre en vente depuis l'application.
  - État des cartes : `ConditionID` 4000 avec le descripteur 40001 (non gradée), 2750 avec les
    descripteurs 27501 à 27503 (gradée) ; identifiants repris de la documentation d'eBay pour la
    catégorie 183454.
  - Aucune colonne ajoutée à la base : la carte mise en vente est marquée « exportée », le numéro
    d'annonce est affiché et journalisé.
  - Non confirmé par la documentation, à constater au premier essai réel : les portées OAuth
    acceptées par l'API Trading, le niveau de compatibilité (1423), le numéro de certification dans
    `AdditionalInfo`, l'hôte de l'API Media au bac à sable, l'erreur renvoyée à un compte sans
    règles de vente.
  - Compte développeur : les clés de production ne s'activent qu'après le choix sur les
    notifications de suppression de compte (exemption, l'application ne gardant aucune donnée
    d'autres utilisateurs) ; le RuName doit avoir « OAuth Enabled » coché.

### 2026-12-04 — Catégorie eBay par article, liste complète d'eBay

- Statut : proposée
- Contenu :
  - Chaque article porte sa catégorie eBay (`Article.CategorieEbay`, et `CategorieEbayNom` pour
    l'afficher ; migration `CategorieEbayParArticle`). Sans catégorie, il prend
    `Reglages.CategorieEbay`, la catégorie par défaut (183454, cartes à l'unité, éprouvée). Une
    pièce n'a pas de défaut : sans catégorie dans sa fiche, elle ne part pas. L'export et la mise
    en vente directe passent tous deux par `Reglages.CategoriePour`.
  - La liste des catégories vient de l'API Taxonomy (`get_category_tree`, arbre 71 d'eBay France,
    jeton de l'application, réponse demandée en gzip). Seules les catégories finales sont gardées,
    avec leur chemin : eBay refuse une annonce dans une catégorie intermédiaire. La liste est
    écrite dans le dossier de cache (`categories-ebay-71.json`) et n'est retéléchargée que sur
    demande, depuis les Réglages ; la recherche se fait ensuite sans réseau.
  - Abandonné le jour même, à la demande du propriétaire : une catégorie par type d'article dans
    les Réglages (table `CategoriesEbay`) et la recherche par `get_category_suggestions`. L'ancien
    réglage `CategorieEbayPieces` disparaît aussi ; il n'avait jamais été renseigné.
  - Éprouvé sur le vrai eBay le 04/12/2026 par le propriétaire : 10 674 catégories finales
    téléchargées en 1,3 s, liste de 1,5 Mo sur le poste.
  - Les caractéristiques envoyées (jeu, nom, numéro…) restent celles des cartes de jeu : une
    catégorie de cartes de sport ou de pièces peut en exiger d'autres, qu'eBay nommera au refus.
  - `dotnet-tools.json` est bloqué par Windows sur ce poste (fichier venu d'un autre ordinateur) :
    la migration a été créée avec `dotnet-ef` installé à part (`dotnet tool install --tool-path`).

### 2026-12-04 — Renommage du projet en FlashCote

- Statut : proposée (demande du propriétaire)
- Contenu :
  - Le nom s'écrit « FlashCote », avec un C majuscule, à l'écran comme dans le code. La solution
    (`FlashCote.slnx`), les projets (`FlashCote.Coeur`, `.Bureau`, `.Serveur` et leurs tests), les
    assemblies et les espaces de noms remplacent `AnnoncesCartes`. Cela remplace la décision du
    01/12/2026 qui laissait leur ancien nom au projet et aux espaces de noms.
  - Restent inchangés, volontairement : le dossier de données `%LOCALAPPDATA%\AnnoncesCartes`
    (cartes, réglages, secrets et connexions y sont rattachés), la variable `ANNONCES_CAPTURE`,
    les versions déjà publiées (`publication/Flashcote-0.1.0…`, `0.2.0…`) et les anciens plans,
    gardés comme historique.
  - Le dossier `annonces-cartes` n'existe plus : le propriétaire a déplacé le projet dans un dépôt
    git, dossier `flashCote`, branche `main` (premier commit le 04/12/2026).
  - Les entrées antérieures de ce fichier ont été réécrites avec le nouveau nom pour que leurs
    chemins restent justes.