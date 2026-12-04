# Desktop — Application installée

Application installée sur le poste, quand le besoin exige des capacités locales : fichiers,
périphériques, calcul local, hors ligne. Le README du projet justifie cette installation.

**Pile :** Avalonia (C#, .NET 10), compatible avec les composants Grafe. Autre framework
(Tauri, Electron, Flutter) seulement sur contrainte explicite, consignée dans `decisions.md`.

## Règles

- Fixer avant de créer le projet : systèmes et architectures cibles, intégrations natives,
  besoin hors ligne, mode de distribution et de mise à jour.
- Séparer interface (MVVM), opérations natives, client API et stockage local.
- Accès aux fichiers limité aux ressources dont le parcours a besoin.
- Opérations partagées : via l'API du [BackEnd](backend.md). Un calcul local précise ses entrées,
  sa consommation et son annulation.
- Hors ligne seulement si demandé. Définir d'abord : source de vérité, identifiants stables,
  opérations en attente, déduplication, conflits, suppressions, expiration de session.
  Une action non confirmée n'est jamais appliquée deux fois.
- Autre framework : Tauri, capacités limitées aux fenêtres et ressources voulues ; Electron,
  isolation de contexte, sandbox, pas de Node dans le renderer. Interface Vue : [frontend.md](frontend.md).

## Grafe

- Logs : `Grafe.Common.Logging` dans l'hôte, diagnostics locaux conservés en cas de panne réseau.
- Licence pour un produit ou connecteur distribué : contrôle avant les effets métier, en interface,
  CLI et tâche planifiée, même `ClientId` et même racine ([licences.md](licences.md)).

**Plan :** vues, commandes natives, contrats, stockage et configuration d'installation touchés ;
plateformes non vérifiées.
