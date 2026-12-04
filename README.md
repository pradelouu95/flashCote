# FlashCote — Préparer des annonces de cartes à collectionner

Outil personnel, installé sur le PC, qui prépare les annonces eBay et Vinted de cartes Pokémon et
One Piece : il retrouve la carte, récupère ses cotes sur plusieurs places de marché, propose un prix
et rédige l'annonce. L'utilisateur relit, corrige et valide.

- Règles et cycle de tâche, lus par l'agent à chaque tâche : [AGENTS.md](AGENTS.md).
- Décisions du projet : [decisions.md](decisions.md). Plans : dossier `plans/`.

## Besoin

Créer une annonce par carte, avec son prix, est la partie la plus longue de la vente. L'outil doit
ramener ce travail à une relecture.

- **Utilisateurs :** des vendeurs, chacun sur son PC Windows avec ses propres cartes. Un compte par
  utilisateur (voir « Comptes utilisateurs ») ; pas de droits ni de partage entre comptes.
- **Jeux :** Pokémon et One Piece.
- **Plateformes de vente :** eBay (fichier CSV à importer) et Vinted (fiche à copier-coller, Vinted
  n'ayant pas d'API publique).

## Organisation

En haut de la liste, une section par type d'article : Pokémon, One Piece, Topps, Numismatique. Dans chaque section,
des dossiers à créer, renommer ou supprimer ; « Toutes les cartes » et « Sans dossier » sont
toujours présents. Une nouvelle carte naît dans la section et le dossier affichés ; elle se déplace
ensuite en la glissant sur un dossier de la liste (plusieurs à la fois en les sélectionnant avec
Ctrl ou Maj ; « Sans dossier » la retire de son dossier), ou par la liste « Rangée dans » de sa
fiche. Supprimer un dossier ne supprime pas ses cartes.

Topps est à l'essai : il n'existe ni catalogue ni cote en ligne pour ces cartes, donc le nom, le
numéro, la collection, la numérotation (« 040/100 ») et le parallèle (« Gold Refractor ») se
saisissent à la main ou sont lus par l'IA, et le prix aussi. Le parallèle proposé par l'IA est une
supposition d'après les couleurs : il est toujours signalé à vérifier.

## Numismatique

La section « Numismatique » range des pièces de monnaie. Il n'existe pas de catalogue ouvert pour
les pièces : la fiche se remplit à la main ou par l'IA, à partir d'une photo de l'avers et d'une
du revers (cocher « 2 photos par pièce » pour un lot). La fiche d'une pièce comporte :
- le nom : valeur faciale et désignation, par exemple « 10 francs Génie de la Bastille » ;
- l'année, avec la lettre d'atelier s'il y en a une ;
- le pays ;
- la qualité de frappe : BE (belle épreuve), BU, ou vide pour une pièce courante ;
- l'état, dans l'échelle française : FDC, SPL, SUP, TTB, TB, B ;
- la gradation PCGS ou NGC, avec sa note, par exemple « MS 65 ».

Une pièce déposée par erreur dans une autre section est reconnue par l'IA et rangée dans
Numismatique. Le prix vient de « Relever les prix eBay » ou se saisit à la main. Avant d'envoyer
une pièce vers eBay, choisir sa catégorie eBay dans sa fiche (voir « Catégories eBay ») : sans
elle, la pièce ne part pas.

## Catégories eBay

La catégorie eBay se choisit dans la fiche de chaque article, sous l'annonce : « Chercher une
catégorie » propose, parmi toutes les catégories d'eBay France, celles qui contiennent les mots
saisis, et un clic sur une proposition la donne à la fiche. La liste complète est téléchargée
depuis eBay à la première recherche, avec les clés de la rubrique « Compte eBay », puis gardée sur
le poste ; les Réglages permettent de la mettre à jour.

Une fiche sans catégorie prend la catégorie par défaut des Réglages, celle des cartes à l'unité.
Une pièce de monnaie doit toujours avoir la sienne : sans elle, elle ne part ni dans l'export ni
dans la mise en vente directe.

## Produits scellés

« Nouveau produit scellé » (ou la case « Produit neuf scellé » d'une fiche) crée un article pour
un booster, une display, une Elite Trainer Box, un coffret, un tin ou un deck. Pokémon et One Piece :
il se cherche par son nom anglais, comme sur Cardmarket (« 151 Elite Trainer Box »), et reçoit la
cote Cardmarket. Indiquer la quantité à vendre : elle passe dans la description et dans l'export
eBay. La quantité existe aussi pour les cartes vendues en plusieurs exemplaires.

## Premier parcours

1. Choisir la section, créer une carte, y joindre ses photos.
2. Chercher la carte par son nom ou son numéro et choisir la bonne dans les résultats.
3. L'outil affiche les cotes de chaque source côte à côte ; cocher celles qui correspondent à la
   variante possédée.
   Quand un même numéro existe sous plusieurs illustrations (art alternatif, manga…), choisir la
   sienne parmi les vignettes : l'image, les cotes et l'annonce suivent.
4. Indiquer l'état, ou pour une carte gradée la société, la note et le numéro de certificat (l'IA
   les lit sur l'étiquette du boîtier). L'outil calcule un prix conseillé et signale les écarts
   entre sources. Une carte gradée ne se cote qu'avec « Relever les prix eBay », qui cherche les
   annonces de la même note : les cotes du catalogue sont celles de la carte non gradée.
   Pour une carte Pokémon ancienne (Wizards), la case « 1ère édition » apparaît quand le catalogue
   cote les deux éditions : à cocher seulement si la carte porte le tampon « Édition 1 » sous
   l'illustration (l'IA le cherche aussi). Elle change la cote retenue et l'annonce.
5. Fixer le prix retenu, relire le titre et la description.
   Chaque photo porte un bouton ✕ pour la retirer (l'original n'est pas touché). Pour une carte
   Pokémon japonaise, choisir la langue Japonais puis chercher par le numéro complet (« 025/165 ») :
   la recherche se fait alors dans le catalogue japonais, avec la cote de l'édition japonaise.
   Tout est enregistré automatiquement au fil de la saisie : il n'y a ni bouton d'enregistrement
   ni étape de validation. Chaque ligne de la liste porte un bouton ✕ pour supprimer la carte.
6. Exporter le fichier CSV pour eBay, à importer dans le Seller Hub (Rapports > Envois) : chaque
   brouillon porte le jeu, le nom, le numéro, la série, la langue et l'état de la carte, ainsi que
   le lieu, les retours et le délai d'expédition saisis dans Réglages > « Annonces eBay ». Les
   photos et la livraison se complètent dans eBay. La description suit le modèle HTML saisi au même
   endroit : des champs entre accolades (`{titre}`, `{etat}`…) y sont remplacés par les valeurs de
   la carte, et `{description}` marque la zone de la description de l'objet ; « Aperçu eBay », dans
   une fiche, montre le résultat dans le navigateur. Il contient les cartes qui ont un titre et un prix et n'ont
   pas encore été exportées ; elles sont ensuite marquées « exportée ». Pour Vinted, « Préparer pour Vinted » ouvre un panneau qui
   reste au premier plan : il ouvre la page de vente, donne un dossier avec les seules photos de
   la carte et copie chaque champ d'un clic. La publication reste faite par l'utilisateur.

À l'étape 2, le bouton « Reconnaître avec l'IA » peut faire lire les photos par Claude Code pour
remplir la recherche à votre place : voir « Reconnaissance par IA ».

## Traiter un dossier de photos

Pour créer beaucoup de cartes d'un coup, sans passer par le parcours ci-dessus :

1. Déposer les photos dans un dossier, un seul type de carte par dossier.
2. Afficher la section de ce type de carte (et le dossier de rangement voulu), puis cliquer
   « Traiter un dossier de photos » et désigner le dossier.
3. L'application crée une carte par photo, dans l'ordre des noms de fichiers : lecture par l'IA,
   recherche au catalogue, choix de la version, cotes, prix conseillé, titre et description.
   Cocher « 2 photos par carte » si chaque carte est photographiée recto puis verso.
4. Relire les cartes marquées « à vérifier » : un encadré orange dit ce que l'application n'a pas
   pu trancher seule. « J'ai vérifié » retire la marque.

Les photos traitées sont déplacées dans un sous-dossier « Traitées » : on peut redéposer des photos
et relancer sans recréer les mêmes cartes. « Arrêter le traitement » ou une panne (IA non
connectée, réseau) arrête le lot ; les photos restantes ne bougent pas, et relancer reprend.
Chaque carte consomme un appel à l'IA, deux si son numéro existe en plusieurs versions.

## Briques retenues

| Brique | Rôle | Choix |
| --- | --- | --- |
| [Desktop](desktop.md) | Application PC : saisie, relecture, export | Avalonia (C#, .NET 10), MVVM |
| Cœur | Catalogue, cotes, calcul du prix, annonces, stockage | Bibliothèque C# .NET 10, EF Core, SQLite |
| [IA](ia.md) | Reconnaissance des cartes sur photo | À choisir après comparaison ; point d'extension prévu |
| [BackEnd](backend.md) | Comptes des utilisateurs et validité de leur accès | ASP.NET Core (.NET 10), Identity, EF Core, SQLite |

L'application est installée parce qu'elle travaille sur des fichiers locaux (photos, base, exports).
Les cartes, photos et prix restent sur le PC de chaque utilisateur : le cœur est appelé directement,
sans passer par un serveur. Le BackEnd ne connaît que les comptes : il dit qui peut ouvrir
l'application. Le cœur est séparé de l'interface pour être réutilisé par une future application mobile.

```mermaid
flowchart LR
    PC[Application PC Avalonia] --> Coeur[Cœur]
    Coeur --> DB[(SQLite locale)]
    Coeur -. cartes et cotes Pokémon .-> TCGdex[API TCGdex]
    Coeur -. cotes One Piece en euros .-> CM[Fichiers Cardmarket]
    Coeur -. cotes One Piece en dollars .-> TCG[tcgcsv / TCGplayer]
    Coeur -. taux de change .-> Taux[Frankfurter / BCE]
    Coeur -. à venir .-> IA[IA de vision]
    PC -. connexion et validité de l'accès .-> API[Serveur de comptes]
    API --> Comptes[(Base des comptes)]
```

## Structure

| Dossier | Contenu |
| --- | --- |
| `src/FlashCote.Coeur` | Modèle, sources de cotes, calcul du prix, annonces, export, données |
| `src/FlashCote.Bureau` | Application PC Avalonia |
| `src/FlashCote.Serveur` | Serveur de comptes : inscription, connexion, validité de l'accès |
| `tests/FlashCote.Coeur.Tests` | Tests du cœur |
| `tests/FlashCote.Bureau.Tests` | Parcours complet dans la fenêtre, sur les vraies sources |
| `tests/FlashCote.Serveur.Tests` | Serveur de comptes appelé par HTTP, et service de compte de l'application |

## Lancer et vérifier

```powershell
dotnet run --project src/FlashCote.Bureau
```

```powershell
dotnet test
```

Les tests marqués `Reseau` interrogent les vraies sources de cotes et ceux marqués `IA` appellent
Claude Code (ils consomment l'abonnement connecté) ; pour les exclure :

```powershell
dotnet test --filter "Categorie!=Reseau&Categorie!=IA"
```

Ce filtre ne retient rien dans le projet de tests de la fenêtre ; pour son test hors réseau :

```powershell
dotnet test tests/FlashCote.Bureau.Tests --filter "Categorie=Local"
```

Si l'application est ouverte, la compilation échoue sur des fichiers verrouillés : ajouter
`--artifacts-path <dossier>` à `dotnet build` et `dotnet test` pour compiler ailleurs.

## Publier une version

Pour produire le fichier à distribuer (un seul exécutable, sans .NET à installer) :

```powershell
dotnet publish src/FlashCote.Bureau -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o publication/FlashCote-<version>-win-x64
```

Le numéro de version se change dans `src/FlashCote.Bureau/FlashCote.Bureau.csproj`
(`<Version>`). Supprimer les fichiers `.pdb` du dossier produit, y joindre `LISEZMOI.txt` (repris
de la version précédente), puis compresser le dossier. `publication/` n'est pas versionné.
Le programme n'est pas signé : Windows avertit au premier lancement.

## Reconnaissance par IA

Solution d'essai : l'application lance Claude Code en ligne de commande, avec le compte auquel il
est connecté. Aucune clé d'API n'est utilisée ni stockée. L'IA lit le nom, le numéro et la langue ;
la carte n'est appliquée qu'après votre confirmation.

- Prérequis : Claude Code installé sur le poste.
- Tout se règle dans l'application, bouton « Réglages » : compte utilisé, modèle, délai, seuil
  de doute, ainsi que les pondérations et coefficients du prix.
- Compte : celui de Claude Code sur le poste, ou un compte réservé à l'outil (par exemple un
  compte personnel). Le bouton « Se connecter ou changer de compte » ouvre la connexion dans le
  navigateur ; « Vérifier le compte » affiche le compte connecté.

Les données (base, photos, cache des cotes, logs, réglages) sont dans
`%LOCALAPPDATA%\AnnoncesCartes`. Les réglages se modifient dans l'application (bouton « Réglages »)
et sont enregistrés dans `reglages.json` de ce dossier.

## Comptes utilisateurs

Pour le moment l'outil sert à son propriétaire et à quelques amis, gratuitement, sans connexion.
Ce qui suit est prêt pour une distribution plus large : un serveur tient les comptes, et l'application ne
s'ouvre qu'à un compte connecté dont l'accès est en cours de validité (essai de 14 jours à la
création, puis date de fin d'accès par compte).

Tant qu'aucune adresse de serveur n'est configurée, **aucune connexion n'est demandée** : c'est
l'état par défaut, pour continuer à utiliser l'outil avant que le serveur soit hébergé.

Pour essayer la connexion sur le poste :

1. Lancer le serveur : `dotnet run --project src/FlashCote.Serveur` (il écoute sur
   `http://localhost:5080` et crée `comptes.db` dans son dossier).
2. Fermer l'application, puis dans `%LOCALAPPDATA%\AnnoncesCartes\reglages.json`, renseigner
   `"Compte": { "AdresseServeur": "http://localhost:5080" }`.
3. Rouvrir l'application : l'écran de connexion propose « Se connecter » et « Créer un compte ».
   Remettre l'adresse à vide pour revenir au fonctionnement sans compte.

Prolonger ou terminer l'accès d'un compte (en attendant le paiement) : démarrer le serveur avec la
variable d'environnement `Serveur__CleAdministration`, puis appeler `PUT /administration/acces` avec
l'en-tête `X-Cle-Administration` et le corps `{ "adresse": "…", "jusquAuUtc": "2027-12-31T00:00:00Z" }`.
Sans cette variable, l'opération n'existe pas.

Le mot de passe n'est conservé que haché, côté serveur. Sur le PC, seuls des jetons sont gardés,
dans `secrets.dat` chiffré par Windows. Serveur injoignable : l'application reste utilisable sept
jours après la dernière vérification réussie.

Avant toute vente, il manque : le paiement, les courriels (confirmation d'adresse, mot de passe
oublié), les conditions d'utilisation et le RGPD, l'hébergement en HTTPS, et la vérification des
conditions d'utilisation des sources de prix pour un usage commercial.

## Compte eBay

La section « Compte eBay » des Réglages relie l'application à un compte vendeur, pour mettre les
annonces en vente directement au lieu de passer par le fichier CSV.

1. Créer une application sur le portail développeur d'eBay (developer.ebay.com) et relever, page
   « Application Keysets », son identifiant (App ID) et sa clé secrète (Cert ID). Pour les clés de
   production, eBay demande d'abord de régler les notifications de suppression de compte : choisir
   l'exemption, l'application ne conservant aucune donnée d'autres utilisateurs d'eBay.
2. Page « User Tokens », relever le nom de redirection (RuName), lui donner une adresse de retour
   en `https` et cocher « OAuth Enabled ». Les jetons affichés sur cette page ne servent pas.
3. Saisir les trois valeurs dans Réglages, puis « Tester les clés ».
4. « Se connecter à eBay » : accepter dans le navigateur, puis coller dans l'application l'adresse
   de la page affichée.

### Mettre en vente depuis l'application

1. Dans eBay, créer ses règles de vente (livraison, retours, paiement) si ce n'est pas fait.
2. Réglages > « Compte eBay » > « Lire mes règles de vente », puis choisir une règle par rubrique.
   Le lieu de l'objet se saisit dans « Annonces eBay ».
3. Sur une fiche avec titre, prix et au moins une photo : « Vérifier sur eBay » soumet l'annonce
   sans rien mettre en vente (eBay dit ce qu'il refuserait, et ses frais) ; « Mettre en vente sur
   eBay » crée l'annonce, après confirmation, avec les photos de la fiche, les caractéristiques,
   l'état et la description au modèle HTML. La carte est alors marquée « exportée ».

L'annonce reste modifiable dans eBay. Limites : eBay France seulement ; une carte à la fois ; les
caractéristiques propres aux cartes de sport et aux pièces ne sont pas encore transmises, eBay peut
donc refuser ces annonces en disant ce qui manque.

Dès que les clés sont renseignées, sans même connecter le compte, le bouton « Relever les prix
eBay » d'une fiche cherche les annonces en cours pour cette carte et en tire une cote. Ce sont des
prix demandés, pas des prix de vente ; son poids dans le prix conseillé se règle dans Réglages.
Les prix du bac à sable sont fictifs : il faut les clés de production pour des prix réels.

La clé secrète et les jetons sont chiffrés par Windows dans `secrets.dat` ; ils ne figurent ni dans
`reglages.json` ni dans le dépôt.

## Suite

- Reconnaissance des photos par IA : mesurer la qualité sur de vraies photos, comparer plusieurs
  modèles, puis passer à l'API pour l'outil définitif (voir [decisions.md](decisions.md)).
- Mise en vente directe sur eBay : à éprouver sur le vrai eBay ; puis mise en vente de plusieurs
  cartes à la fois, caractéristiques des cartes de sport et des pièces.
- Application mobile réutilisant le cœur.
- Distribution à des clients : voir « Comptes utilisateurs » pour ce qui manque avant la vente.
