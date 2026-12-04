using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Prix;

/// <summary>Prix d'une source, ramené en euros, à partir des cotes retenues.</summary>
public sealed record PrixSource(SourceCote Source, decimal PrixEuros, decimal Poids);

public sealed record ResultatPrix(decimal? PrixConseille, IReadOnlyList<PrixSource> ParSource, bool AVerifier, string Explication);

/// <summary>
/// Prix conseillé : moyenne pondérée des sources, en euros, ajustée selon l'état de la carte.
/// Calcul local et instantané ; ses seules entrées sont les cotes, l'état, la gradation, les réglages et le taux.
/// </summary>
public static class CalculateurPrix
{
    /// <param name="gradation">« PSA 10 » pour une carte gradée, vide sinon.</param>
    public static ResultatPrix Calculer(IEnumerable<Cote> cotes, EtatCarte etat, Reglages reglages, decimal tauxUsdEur, string gradation = "")
    {
        var toutes = cotes.ToList();
        var gradee = !string.IsNullOrWhiteSpace(gradation);
        if (gradee)
        {
            // Les catalogues cotent la carte brute ; une carte gradée vaut ce que valent les cartes de
            // même note. Seul le relevé eBay, fait pour cette note, la cote ; l'état n'a plus cours.
            var catalogue = toutes.Any(c => c.Source != SourceCote.Ebay);
            toutes = toutes.Where(c => c.Source == SourceCote.Ebay).ToList();
            if (!toutes.Any(c => c.Retenue && c.PrixMarche is > 0))
            {
                var raison = catalogue ? " les cotes du catalogue sont celles de la carte non gradée et ne comptent pas." : "";
                return new ResultatPrix(null, [], AVerifier: false,
                    $"Carte gradée {gradation} :{raison} Relevez les prix eBay pour cette note, ou saisissez le prix.");
            }
        }

        if (toutes.Count == 0)
        {
            // Type de carte sans cote en ligne : rien à vérifier, le prix se saisit à la main.
            return new ResultatPrix(null, [], AVerifier: false, "Pas de cote disponible pour cette carte : saisissez le prix à la main.");
        }

        var parSource = toutes
            .Where(c => c.Retenue && c.PrixMarche is > 0)
            .GroupBy(c => c.Source)
            .Select(g => new PrixSource(
                g.Key,
                g.Average(c => EnEuros(c.PrixMarche!.Value, c.Devise, tauxUsdEur)),
                reglages.PoidsSources.GetValueOrDefault(g.Key)))
            .OrderBy(p => p.Source)
            .ToList();

        if (parSource.Count == 0)
        {
            return new ResultatPrix(null, parSource, AVerifier: true, "Aucune cote retenue : cochez au moins une cote ou saisissez le prix.");
        }

        // Si toutes les sources présentes ont un poids nul, elles comptent à parts égales.
        var poidsTotal = parSource.Sum(p => p.Poids);
        var moyenne = poidsTotal > 0
            ? parSource.Sum(p => p.PrixEuros * p.Poids) / poidsTotal
            : parSource.Average(p => p.PrixEuros);

        var coefficient = gradee ? 1m : reglages.CoefficientsEtat.GetValueOrDefault(etat, 1m);
        var prix = Math.Max(Math.Round(moyenne * coefficient, 2, MidpointRounding.AwayFromZero), reglages.PrixMinimum);

        var bas = parSource.Min(p => p.PrixEuros);
        var haut = parSource.Max(p => p.PrixEuros);
        var ecart = bas > 0 ? (haut - bas) / bas * 100m : 0m;
        var divergent = parSource.Count > 1 && ecart > reglages.EcartMaxPourcent;

        var explication = gradee
            ? $"Carte gradée {gradation} : annonces eBay de même note uniquement, sans coefficient d'état."
            : parSource.Count == 1
            ? $"Une seule source ({parSource[0].Source.Nom()}), coefficient d'état {coefficient:0.##}."
            : divergent
                ? $"Écart de {ecart:0} % entre les sources : vérifiez la variante cochée."
                : $"Moyenne pondérée de {parSource.Count} sources, coefficient d'état {coefficient:0.##}.";
        return new ResultatPrix(prix, parSource, divergent, explication);
    }

    private static decimal EnEuros(decimal prix, string devise, decimal tauxUsdEur) =>
        string.Equals(devise, "USD", StringComparison.OrdinalIgnoreCase) ? prix * tauxUsdEur : prix;
}
