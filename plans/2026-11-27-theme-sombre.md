# Thème sombre façon Discord

Statut : À valider

## Objectif

- État initial : le thème suit celui de Windows (`RequestedThemeVariant="Default"`). Sur l'ancien
  PC Windows était en sombre ; sur le nouveau il est en clair, donc l'application s'affiche en clair.
- Résultat attendu : l'application est toujours en sombre, quel que soit le réglage de Windows,
  avec les gris et le bleu-violet de Discord. Les avertissements orange et les mentions vertes
  restent lisibles sur fond sombre.
- Chemins autorisés : `src/AnnoncesCartes.Bureau/App.axaml`, `src/AnnoncesCartes.Bureau/Views/`,
  `decisions.md`, ce plan.

## Étapes

1. [x] Forcer le thème sombre et remplacer les couleurs du thème Fluent2 par une palette Discord.
2. [x] Adapter les couleurs écrites en dur dans les vues (orange, vert).
3. [x] Compiler, lancer les tests, relire des captures d'écran.

## Vérification

- Contrôles (27/11/2026), sur le nouveau PC (SDK .NET 11, cible .NET 10 inchangée) :
  - `dotnet build` : 0 erreur, 2 avertissements déjà connus (captures de test).
  - `dotnet test` hors réseau et hors IA : 91 réussis sur 91.
  - Captures relues (fenêtre principale, écran de connexion) et couleurs mesurées sur l'image :
    fond #313338, colonne de gauche #2B2D31, bouton principal #5865F2 avec texte blanc,
    avertissements en jaune #F0B232.
- Bilan : fait. Limites : seuls la fenêtre principale et l'écran de connexion ont été relus en
  capture ; l'écran Réglages et le panneau Vinted reprennent les mêmes couleurs sans avoir été
  regardés. Le thème ne suit plus Windows : pas de bascule clair/sombre dans les Réglages.
