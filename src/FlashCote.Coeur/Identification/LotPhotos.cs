using System.Text.RegularExpressions;

namespace FlashCote.Coeur.Identification;

/// <summary>
/// Photos déposées dans un dossier pour être traitées en une fois : une carte par photo, ou par
/// paire recto-verso, dans l'ordre des noms de fichiers.
/// </summary>
public static partial class LotPhotos
{
    /// <summary>Sous-dossier où une photo est rangée une fois sa carte créée.</summary>
    public const string DossierTraitees = "Traitées";

    private static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>
    /// Photos du dossier, sans ses sous-dossiers, dans l'ordre où un explorateur de fichiers les
    /// montre : « IMG_2 » avant « IMG_10 ».
    /// </summary>
    public static List<string> Lister(string dossier) => Directory
        .EnumerateFiles(dossier)
        .Where(fichier => Extensions.Contains(Path.GetExtension(fichier), StringComparer.OrdinalIgnoreCase))
        .OrderBy(fichier => CleDeTri(Path.GetFileName(fichier)), StringComparer.OrdinalIgnoreCase)
        .ToList();

    /// <summary>Regroupe les photos par carte ; la dernière carte peut en avoir moins que les autres.</summary>
    public static List<IReadOnlyList<string>> Grouper(IReadOnlyList<string> photos, int photosParCarte)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(photosParCarte, 1);
        return photos.Chunk(photosParCarte).Select(IReadOnlyList<string> (groupe) => groupe).ToList();
    }

    /// <summary>
    /// Déplace une photo traitée dans le sous-dossier « Traitées » de son dossier, sans jamais
    /// écraser un fichier qui s'y trouve déjà. Renvoie son nouveau chemin.
    /// </summary>
    public static string Ranger(string photo)
    {
        var dossier = Path.Combine(Path.GetDirectoryName(photo)!, DossierTraitees);
        Directory.CreateDirectory(dossier);
        var nom = Path.GetFileNameWithoutExtension(photo);
        var extension = Path.GetExtension(photo);
        var destination = Path.Combine(dossier, nom + extension);
        for (var rang = 2; File.Exists(destination); rang++)
        {
            destination = Path.Combine(dossier, $"{nom} ({rang}){extension}");
        }

        File.Move(photo, destination);
        return destination;
    }

    /// <summary>Les suites de chiffres sont alignées pour être comparées comme des nombres.</summary>
    private static string CleDeTri(string nom) => Chiffres().Replace(nom, suite => suite.Value.PadLeft(12, '0'));

    [GeneratedRegex(@"\d+")]
    private static partial Regex Chiffres();
}
