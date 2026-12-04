using System.Text.Json;
using FlashCote.Coeur.Catalogue;
using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Prix;

/// <summary>Taux dollar vers euro du jour (taux de référence BCE, via l'API Frankfurter).</summary>
public sealed class ServiceTauxChange(HttpClient http, Reglages reglages, ILogger<ServiceTauxChange> journal)
{
    private const string Url = "https://api.frankfurter.dev/v1/latest?base=USD&symbols=EUR";
    private decimal? _taux;

    /// <summary>Renvoie le taux du jour, gardé pour la session ; le taux de secours si le service ne répond pas.</summary>
    public async Task<decimal> ObtenirUsdEurAsync(CancellationToken annulation)
    {
        if (_taux is { } connu)
        {
            return connu;
        }

        try
        {
            if (LireTaux(await http.GetStringAsync(Url, annulation)) is { } taux)
            {
                _taux = taux;
                return taux;
            }

            journal.LogWarning("Réponse de taux de change illisible, taux de secours utilisé");
        }
        catch (Exception erreur) when (erreur is HttpRequestException or JsonException)
        {
            journal.LogWarning(erreur, "Taux de change indisponible, taux de secours utilisé");
        }

        return reglages.TauxUsdEurSecours;
    }

    public static decimal? LireTaux(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Objet("rates")?.Prix("EUR");
    }
}
