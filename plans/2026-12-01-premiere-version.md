# Première version à distribuer : Flashcote 0.1.0

Statut : À valider

## Objectif

- État initial : l'application ne se lance que depuis Visual Studio, sous le nom technique
  `AnnoncesCartes.Bureau.exe`, sans numéro de version.
- Résultat attendu : un paquet que le propriétaire peut donner à ses amis — un seul fichier
  `Flashcote.exe` qui fonctionne sans installer .NET, avec un mode d'emploi.
- Hors périmètre : installateur, signature du programme, mise à jour automatique, publication sur
  un site ou un magasin d'applications.
- Chemins autorisés : `src/AnnoncesCartes.Bureau/AnnoncesCartes.Bureau.csproj`, `publication/`
  (non versionné), `.gitignore`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Exécutable nommé `Flashcote.exe`, version 0.1.0.
2. [x] Publication autonome en un seul fichier pour Windows 64 bits.
3. [x] Mode d'emploi `LISEZMOI.txt`, archive zip.
4. [x] Essai de l'exécutable publié, README, décisions.

## Vérification

- Contrôles (01/12/2026) :
  - `dotnet test` complet, appels à l'IA compris : 244 réussis, 2 ignorés (photos du propriétaire
    absentes : carte gradée, carte Topps), 0 échec — 208 pour le cœur, 29 dans la fenêtre, 7 pour
    le serveur.
  - `dotnet publish` (commande dans le README) : `Flashcote.exe`, 108 Mo ; archive de 45,5 Mo.
  - Exécutable publié lancé sur le poste : fenêtre « Flashcote » ouverte, cartes chargées (journal :
    environnement « Production », version « 0.1.0 »), fermeture propre (code 0). Propriétés du
    fichier : produit « Flashcote », version 0.1.0.
- Bilan : fait. Limites :
  - essayé sur le seul poste de développement, où .NET et Claude Code sont installés : le
    lancement sur un PC vierge reste à constater ;
  - programme non signé : Windows affiche un avertissement au premier lancement (le mode d'emploi
    l'explique) ;
  - pas d'installateur ni de mise à jour automatique : une nouvelle version se distribue en
    remplaçant le fichier ;
  - l'adresse de la documentation de Claude Code citée dans le mode d'emploi n'a pas été ouverte
    pour vérification.
- Prochaine action : essai par le propriétaire sur un autre PC avant de le donner à ses amis.
