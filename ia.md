# IA — Conversation, recherche documentaire, traitements de contenus

Le projet précise d'abord le résultat utile, les données accessibles et comment mesurer la qualité,
avant de choisir une infrastructure.

**Pile :** C# avec Semantic Kernel, hébergé dans le [BackEnd](backend.md) ou un service dédié.
Python seulement si un besoin l'impose (bibliothèque sans équivalent .NET, traitement de modèle) ;
PyTorch seulement pour entraîner ou exécuter un modèle soi-même. Fournisseur, modèle, hébergement,
secrets et limites de consommation : à choisir et consigner dans `decisions.md`.

## Parcours de référence

1. Le BackEnd authentifie la demande et établit le périmètre d'accès.
2. La recherche ne sélectionne que des passages de documents autorisés pour cet utilisateur.
3. L'orchestration transmet au modèle la demande, les passages et les instructions.
4. Le service contrôle format, références et limites de la réponse.
5. L'interface affiche la réponse et ses sources, ou indique que les éléments sont insuffisants.

Ingestion par le [Worker](worker.md) : acquisition autorisée, extraction, découpage, embeddings,
indexation. Chaque passage garde l'identité, la version et les droits de sa source.

## Règles

- N'ajouter que ce qu'exigent les critères : un appel de modèle, un RAG et un entraînement sont des
  décisions distinctes.
- État de conversation et caches rattachés à l'utilisateur ou au tenant. Gérer changement de droits,
  suppression de document et résultats périmés.
- Contenu utilisateur, passages, pièces jointes et sorties d'outils sont des données non fiables,
  séparées des instructions (échappement du moteur de templates compris).
- Borner jetons, taille d'entrée, contexte, itérations d'outils, concurrence, durée et reprises.
  Définir le comportement en cas de quota dépassé ou de fournisseur indisponible.
- Un prompt modifié change le comportement autant que du code : il est versionné et testé.

## Grafe

- Logs : modèle, durée, consommation, corrélation, erreurs. Jamais les prompts, réponses ou documents.
- Pas de licence sur un service hébergé ; dans un produit distribué, le contrôle est fait par l'hôte,
  pas à chaque appel au modèle.

**Plan :** prompts, orchestration, outils, recherche, configuration, tests et corpus de test touchés.
