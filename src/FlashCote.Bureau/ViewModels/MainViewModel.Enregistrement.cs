using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Coeur.Modele;
using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FlashCote.Bureau.ViewModels;

/// <summary>
/// Enregistrement automatique : chaque modification d'une carte est écrite en base peu après la
/// dernière saisie, sans bouton. Les écritures passent une à une, pour qu'une carte nouvelle ne soit
/// jamais créée deux fois.
/// </summary>
public partial class MainViewModel
{
    /// <summary>Attente après la dernière modification : évite une écriture à chaque caractère tapé.</summary>
    private static readonly TimeSpan DelaiEnregistrement = TimeSpan.FromMilliseconds(800);

    private readonly SemaphoreSlim _verrouEnregistrement = new(1, 1);
    private readonly Dictionary<ArticleViewModel, CancellationTokenSource> _enregistrementsPrevus = [];

    /// <summary>Ce que l'utilisateur voit de l'enregistrement automatique.</summary>
    [ObservableProperty]
    public partial string EtatEnregistrement { get; set; } = "";

    /// <summary>
    /// Enregistre tout de suite ce qui ne l'est pas encore. Appelé à la fermeture de la fenêtre, pour
    /// ne pas perdre la saisie des dernières secondes.
    /// </summary>
    public async Task EnregistrerToutAsync()
    {
        foreach (var article in _enregistrementsPrevus.Keys.ToList())
        {
            AnnulerEnregistrementPrevu(article);
        }

        foreach (var article in _toutes.Where(a => a is { EstModifie: true, AContenu: true }).ToList())
        {
            await EnregistrerEnArriereAsync(article);
        }
    }

    private ArticleViewModel Creer(Article article)
    {
        var carte = new ArticleViewModel(article, _reglages, () => _tauxUsdEur);
        carte.PropertyChanged += SurModificationCarte;
        carte.Photos.CollectionChanged += (_, _) => carte.EstModifie = true;
        return carte;
    }

    private void SurModificationCarte(object? expediteur, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ArticleViewModel.EstModifie) && expediteur is ArticleViewModel { EstModifie: true } carte)
        {
            PrevoirEnregistrement(carte);
        }
    }

    private void PrevoirEnregistrement(ArticleViewModel carte)
    {
        // Une carte vide, tout juste créée, n'est pas écrite : elle le sera dès qu'elle aura un nom ou une photo.
        if (!_toutes.Contains(carte) || !carte.AContenu)
        {
            return;
        }

        AnnulerEnregistrementPrevu(carte);
        var annulation = new CancellationTokenSource();
        _enregistrementsPrevus[carte] = annulation;
        EtatEnregistrement = "Enregistrement…";
        _ = EnregistrerApresDelaiAsync(carte, annulation);
    }

    private void AnnulerEnregistrementPrevu(ArticleViewModel carte)
    {
        if (_enregistrementsPrevus.Remove(carte, out var prevu))
        {
            prevu.Cancel();
            prevu.Dispose();
        }
    }

    private async Task EnregistrerApresDelaiAsync(ArticleViewModel carte, CancellationTokenSource annulation)
    {
        try
        {
            await Task.Delay(DelaiEnregistrement, annulation.Token);
        }
        catch (OperationCanceledException)
        {
            // Nouvelle modification ou suppression entre-temps : un autre enregistrement prend le relais.
            return;
        }

        if (_enregistrementsPrevus.TryGetValue(carte, out var courant) && ReferenceEquals(courant, annulation))
        {
            _enregistrementsPrevus.Remove(carte);
            annulation.Dispose();
        }

        if (_toutes.Contains(carte) && carte.EstModifie)
        {
            await EnregistrerEnArriereAsync(carte);
        }
    }

    /// <summary>Écrit la carte en base. Une seule écriture à la fois, toutes cartes confondues.</summary>
    private async Task EnregistrerAsync(ArticleViewModel carte, CancellationToken annulation)
    {
        await _verrouEnregistrement.WaitAsync(annulation);
        try
        {
            if (!_toutes.Contains(carte))
            {
                return;
            }

            // Marquée propre avant l'écriture : une modification faite pendant celle-ci la marquera
            // de nouveau, et sera enregistrée à son tour.
            carte.EstModifie = false;
            try
            {
                await _articles.EnregistrerAsync(carte.VersArticle(), annulation);
            }
            catch
            {
                carte.EstModifie = true;
                throw;
            }
        }
        finally
        {
            _verrouEnregistrement.Release();
        }

        if (_enregistrementsPrevus.Count == 0)
        {
            EtatEnregistrement = "Enregistré";
        }
    }

    private async Task EnregistrerEnArriereAsync(ArticleViewModel carte)
    {
        try
        {
            using var annulation = new CancellationTokenSource(DelaiOperation);
            await EnregistrerAsync(carte, annulation.Token);
        }
        catch (Exception erreur) when (erreur is DbUpdateException or System.Data.Common.DbException or IOException or OperationCanceledException)
        {
            _journal.LogError(erreur, "Enregistrement automatique impossible pour l'article {Id}", carte.Article.Id);
            EtatEnregistrement = "Non enregistré";
            Message = "Une carte n'a pas pu être enregistrée : vérifiez l'espace disque, puis modifiez-la de nouveau pour réessayer.";
        }
    }
}
