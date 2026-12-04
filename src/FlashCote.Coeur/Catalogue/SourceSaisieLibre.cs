using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Catalogue;

/// <summary>
/// Type de carte sans catalogue ni cote en ligne (Topps : cartes de sport et de licences, que ni
/// Cardmarket ni TCGplayer ne référencent). La carte est décrite à la main ou lue par l'IA, et son
/// prix est saisi par l'utilisateur.
/// </summary>
public sealed class SourceSaisieLibre(Jeu jeu) : ISourceCatalogue
{
    public Jeu Jeu => jeu;

    public bool AvecCatalogue => false;

    public string AideRecherche => jeu.EstPiece()
        ? "Pas de catalogue en ligne pour les pièces : renseignez la pièce, l'année et le pays, ou faites-les lire par l'IA à partir de vos photos (avers et revers). Le prix vient du relevé eBay ou se saisit à la main."
        : "Pas de catalogue ni de cote en ligne pour ce type de carte : renseignez le nom, le numéro et la collection, ou faites-les lire par l'IA à partir de vos photos. Le prix se saisit à la main.";

    public Task<IReadOnlyList<ResultatRecherche>> RechercherAsync(string texte, string? langue, CancellationToken annulation) =>
        Task.FromResult<IReadOnlyList<ResultatRecherche>>([]);

    public Task<FicheCarte?> ObtenirFicheAsync(string identifiant, CancellationToken annulation) =>
        Task.FromResult<FicheCarte?>(null);
}
