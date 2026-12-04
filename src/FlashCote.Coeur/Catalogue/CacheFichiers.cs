using Microsoft.Extensions.Logging;

namespace FlashCote.Coeur.Catalogue;

/// <summary>Copie locale des fichiers de cotes publiés une fois par jour, pour ne pas les retélécharger.</summary>
public sealed class CacheFichiers(HttpClient http, string dossier, TimeSpan dureeValidite, ILogger<CacheFichiers> journal)
{
    public string Dossier => dossier;

    /// <summary>Durée pendant laquelle une copie locale est considérée à jour.</summary>
    public TimeSpan DureeValidite => dureeValidite;

    /// <summary>Renvoie le chemin local du fichier, téléchargé s'il est absent ou trop ancien.</summary>
    public async Task<string> ObtenirAsync(string url, string nomFichier, CancellationToken annulation)
    {
        Directory.CreateDirectory(dossier);
        var chemin = Path.Combine(dossier, nomFichier);
        var existant = new FileInfo(chemin);
        if (existant.Exists && DateTime.UtcNow - existant.LastWriteTimeUtc < dureeValidite)
        {
            return chemin;
        }

        var temporaire = chemin + ".tmp";
        try
        {
            using var reponse = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, annulation);
            reponse.EnsureSuccessStatusCode();
            await using (var flux = File.Create(temporaire))
            {
                await reponse.Content.CopyToAsync(flux, annulation);
            }

            File.Move(temporaire, chemin, overwrite: true);
        }
        catch (HttpRequestException erreur) when (existant.Exists)
        {
            // Mieux vaut une cote de la veille que pas de cote du tout.
            journal.LogWarning(erreur, "Téléchargement impossible, copie locale conservée : {Fichier}", nomFichier);
        }

        return chemin;
    }
}
