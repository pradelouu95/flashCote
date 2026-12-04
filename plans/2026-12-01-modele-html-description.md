# Modèle HTML pour la description des annonces eBay

Statut : À valider

## Objectif

- État initial : la description part vers eBay en texte simple, les retours à la ligne remplacés
  par `<br>`.
- Demande du propriétaire (01/12/2026) : un modèle HTML à champs, avec une zone réservée à la
  description de l'objet. La livraison est laissée pour la connexion par le compte développeur.
- Résultat attendu :
  - un modèle HTML écrit une fois dans les Réglages, où des champs entre accolades sont remplacés
    par les valeurs de chaque article ; `{description}` reçoit la description de la fiche ;
  - un modèle par défaut, un bouton pour y revenir, la liste des champs sous la zone de saisie ;
  - un aperçu dans le navigateur depuis la fiche d'un article ;
  - l'export eBay envoie le modèle rempli ; modèle vide : texte simple, comme avant.
- Chemins autorisés : `src/AnnoncesCartes.Coeur/Annonces/`, `src/AnnoncesCartes.Coeur/Prix/Reglages.cs`,
  `src/AnnoncesCartes.Bureau/`, `tests/`, `README.md`, `decisions.md`, ce plan.

## Étapes

1. [x] Cœur : champs, remplacement, mise en forme de la description, modèle par défaut.
2. [x] Export : description HTML sur une seule ligne.
3. [x] Fenêtre : zone de saisie et aide dans les Réglages, bouton « Aperçu eBay ».
4. [x] Tests, README, décisions.

## Vérification

- Contrôles (01/12/2026), compilés dans un dossier séparé, l'application étant ouverte :
  - `dotnet build` : 0 erreur.
  - `dotnet test` hors appels à l'IA : 236 réussis sur 236 — 206 pour le cœur, 23 dans la fenêtre,
    7 pour le serveur.
  - Cœur (`ModeleDescriptionTests`) : remplacement de chaque champ, tableau pour les lignes
    « Libellé : valeur », valeurs protégées, champ inconnu laissé visible, règle CSS non prise pour
    un champ, état selon la nature de l'article, export sur une seule ligne, modèle vide.
  - Fenêtre (`ExportEbayTests`) : modèle saisi dans les Réglages et relu depuis `reglages.json`,
    aperçu écrit et ouvert, fichier exporté avec le modèle rempli, le lieu, les retours et le
    délai ; modèle vidé puis remis par défaut.
  - Capture de l'écran des Réglages relue : section « Annonces eBay », zone du modèle, liste des champs.
- Défauts trouvés par les tests et corrigés : les lettres accentuées étaient converties en codes
  (`&#233;`) ; une phrase contenant deux-points était prise pour un champ.
- Bilan : fait. Limites :
  - aucun brouillon portant une description HTML n'a encore été importé sur le vrai eBay : le
    rendu dans l'annonce reste à constater ;
  - l'aperçu n'a pas été regardé dans un navigateur : seul son contenu est vérifié ;
  - eBay refuse les scripts et le contenu actif dans une description : le modèle doit rester du
    HTML et du style simples ;
  - le modèle ne sert qu'à eBay : Vinted n'accepte que du texte.
- Prochaine action : aperçu et import d'un brouillon par le propriétaire.
