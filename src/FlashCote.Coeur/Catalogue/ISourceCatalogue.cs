using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Catalogue;

/// <summary>Carte trouvée par une recherche, avant chargement de sa fiche.</summary>
public sealed record ResultatRecherche(Jeu Jeu, string Identifiant, string Nom, string Numero, string? UrlImage)
{
    public string Affichage => string.IsNullOrEmpty(Numero) ? $"{Nom} — {Identifiant}" : $"{Nom} — n° {Numero} — {Identifiant}";
}

/// <summary>Carte identifiée, avec les cotes relevées au moment de la consultation.</summary>
public sealed record FicheCarte(
    Jeu Jeu,
    string Identifiant,
    string Nom,
    string Numero,
    string Extension,
    string? UrlImage,
    IReadOnlyList<Cote> Cotes);

/// <summary>Catalogue d'un jeu : recherche d'une carte et lecture de ses cotes.</summary>
public interface ISourceCatalogue
{
    Jeu Jeu { get; }

    /// <summary>Faux quand aucun catalogue n'existe pour ce type de carte : la carte se décrit alors à la main.</summary>
    bool AvecCatalogue => true;

    /// <summary>Aide affichée sous la zone de recherche.</summary>
    string AideRecherche { get; }

    /// <param name="langue">Langue de la carte cherchée (« Japonais »…), quand le catalogue en dépend ; null sinon.</param>
    Task<IReadOnlyList<ResultatRecherche>> RechercherAsync(string texte, string? langue, CancellationToken annulation);

    Task<IReadOnlyList<ResultatRecherche>> RechercherAsync(string texte, CancellationToken annulation) =>
        RechercherAsync(texte, null, annulation);

    Task<FicheCarte?> ObtenirFicheAsync(string identifiant, CancellationToken annulation);
}

internal static class LectureJson
{
    public static string? Texte(this System.Text.Json.JsonElement element, string propriete) =>
        element.ValueKind == System.Text.Json.JsonValueKind.Object
        && element.TryGetProperty(propriete, out var valeur)
        && valeur.ValueKind == System.Text.Json.JsonValueKind.String
            ? valeur.GetString()
            : null;

    public static decimal? Nombre(this System.Text.Json.JsonElement element, string propriete) =>
        element.ValueKind == System.Text.Json.JsonValueKind.Object
        && element.TryGetProperty(propriete, out var valeur)
        && valeur.ValueKind == System.Text.Json.JsonValueKind.Number
        && valeur.TryGetDecimal(out var nombre)
            ? nombre
            : null;

    /// <summary>Prix exploitable : les sources renvoient null ou 0 quand il n'y a pas de cote.</summary>
    public static decimal? Prix(this System.Text.Json.JsonElement element, string propriete) =>
        element.Nombre(propriete) is { } prix && prix > 0 ? prix : null;

    public static System.Text.Json.JsonElement? Objet(this System.Text.Json.JsonElement element, string propriete) =>
        element.ValueKind == System.Text.Json.JsonValueKind.Object
        && element.TryGetProperty(propriete, out var valeur)
        && valeur.ValueKind == System.Text.Json.JsonValueKind.Object
            ? valeur
            : null;

    public static DateTime? DateUtc(this System.Text.Json.JsonElement element, string propriete) =>
        element.Texte(propriete) is { } texte
        && DateTimeOffset.TryParse(texte, System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.AssumeUniversal, out var date)
            ? date.UtcDateTime
            : null;
}
