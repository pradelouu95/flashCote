using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using FlashCote.Bureau.ViewModels;
using FlashCote.Bureau.Views;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace FlashCote.Bureau.Services;

/// <summary>Opérations natives demandées par les vues-modèles : sélecteurs de fichiers et presse-papiers.</summary>
public interface IInteractions
{
    Task<IReadOnlyList<string>> ChoisirPhotosAsync();

    /// <summary>Fait choisir un dossier, en partant de celui indiqué s'il existe ; null si l'utilisateur renonce.</summary>
    Task<string?> ChoisirDossierAsync(string? depart);

    Task<string?> ChoisirFichierCsvAsync(string nomPropose);

    Task CopierAsync(string texte);

    /// <summary>Ouvre une page dans le navigateur par défaut ; faux si le système a refusé.</summary>
    Task<bool> OuvrirLienAsync(Uri lien);

    /// <summary>Ouvre un dossier dans l'explorateur de fichiers.</summary>
    void OuvrirDossier(string dossier);

    /// <summary>Affiche le panneau d'aide à la saisie Vinted, à la place du précédent s'il y en a un.</summary>
    void AfficherAssistantVinted(AssistantVintedViewModel assistant);
}

public sealed class InteractionsFenetre(Window fenetre) : IInteractions
{
    public async Task<IReadOnlyList<string>> ChoisirPhotosAsync()
    {
        var fichiers = await fenetre.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Photos de la carte",
            AllowMultiple = true,
            FileTypeFilter = [FilePickerFileTypes.ImageAll],
        });
        return fichiers.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }

    public async Task<string?> ChoisirDossierAsync(string? depart)
    {
        var debut = string.IsNullOrWhiteSpace(depart) || !System.IO.Directory.Exists(depart)
            ? null
            : await fenetre.StorageProvider.TryGetFolderFromPathAsync(depart);
        var dossiers = await fenetre.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = "Dossier des photos à traiter",
            AllowMultiple = false,
            SuggestedStartLocation = debut,
        });
        return dossiers.Select(d => d.TryGetLocalPath()).OfType<string>().FirstOrDefault();
    }

    public async Task<string?> ChoisirFichierCsvAsync(string nomPropose)
    {
        var fichier = await fenetre.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Exporter les brouillons eBay",
            SuggestedFileName = nomPropose,
            DefaultExtension = "csv",
            FileTypeChoices = [new FilePickerFileType("Fichier CSV") { Patterns = ["*.csv"] }],
        });
        return fichier?.TryGetLocalPath();
    }

    public async Task CopierAsync(string texte)
    {
        if (fenetre.Clipboard is { } pressePapiers)
        {
            await pressePapiers.SetTextAsync(texte);
        }
    }

    public Task<bool> OuvrirLienAsync(Uri lien) => fenetre.Launcher.LaunchUriAsync(lien);

    public void OuvrirDossier(string dossier)
    {
        using var explorateur = Process.Start(new ProcessStartInfo { FileName = dossier, UseShellExecute = true });
    }

    public void AfficherAssistantVinted(AssistantVintedViewModel assistant)
    {
        _assistant?.Close();
        _assistant = new AssistantVintedWindow { DataContext = assistant };
        _assistant.Closed += (expediteur, _) =>
        {
            if (ReferenceEquals(_assistant, expediteur))
            {
                _assistant = null;
            }
        };
        _assistant.Show(fenetre);
    }

    private AssistantVintedWindow? _assistant;
}
