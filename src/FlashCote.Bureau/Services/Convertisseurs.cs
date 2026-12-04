using System;
using System.Globalization;
using System.IO;
using FlashCote.Coeur.Modele;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;

namespace FlashCote.Bureau.Services;

/// <summary>Affiche le libellé français d'une valeur d'énumération du modèle.</summary>
public sealed class ConvertisseurLibelle : IValueConverter
{
    public static readonly ConvertisseurLibelle Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        Jeu jeu => jeu.Nom(),
        EtatCarte etat => etat.Nom(),
        SourceCote source => source.Nom(),
        StatutArticle.Exportee => "Exportée",
        StatutArticle.Brouillon or StatutArticle.Valide => "Brouillon",
        _ => value?.ToString(),
    };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Affiche l'état d'une pièce dans l'échelle numismatique française : « TTB (très très beau) ».</summary>
public sealed class ConvertisseurEtatPiece : IValueConverter
{
    public static readonly ConvertisseurEtatPiece Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is EtatCarte etat ? etat.NomPiece() : value?.ToString();

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Charge la vignette d'une photo locale ; rien si le fichier a disparu ou n'est pas une image.</summary>
public sealed class ConvertisseurVignette : IValueConverter
{
    public static readonly ConvertisseurVignette Instance = new();

    private const int LargeurVignette = 240;

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string chemin || !File.Exists(chemin))
        {
            return null;
        }

        try
        {
            using var flux = File.OpenRead(chemin);
            return Bitmap.DecodeToWidth(flux, LargeurVignette);
        }
        catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
