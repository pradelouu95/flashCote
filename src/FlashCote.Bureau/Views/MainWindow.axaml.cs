using System.Collections.Generic;
using System.Linq;
using FlashCote.Bureau.ViewModels;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace FlashCote.Bureau.Views;

/// <summary>
/// Fenêtre principale. Le code ci-dessous ne fait que le glisser-déposer des cartes vers les
/// dossiers, propre à l'interface ; le rangement lui-même est fait par la vue-modèle.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Format interne à l'application : les articles glissés, sans passer par le presse-papiers du système.</summary>
    public static readonly DataFormat<ArticleViewModel[]> FormatArticles = DataFormat.CreateInProcessFormat<ArticleViewModel[]>("annonces-cartes-articles");

    /// <summary>Distance à parcourir avant qu'un clic devienne un glisser, pour ne pas gêner la sélection.</summary>
    private const double SeuilGlisser = 6;

    private PointerPressedEventArgs? _appui;
    private ArticleViewModel? _articleAppuye;
    private ListBoxItem? _dossierSurvole;

    public MainWindow()
    {
        InitializeComponent();

        // Les lignes gèrent elles-mêmes le clic (sélection) : on écoute aussi les événements déjà traités.
        ListeCartes.AddHandler(PointerPressedEvent, SurAppui, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        ListeCartes.AddHandler(PointerMovedEvent, SurDeplacement, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);
        ListeCartes.AddHandler(PointerReleasedEvent, (_, _) => Oublier(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, handledEventsToo: true);

        DragDrop.AddDragOverHandler(ListeDossiers, SurSurvolDossier);
        DragDrop.AddDragLeaveHandler(ListeDossiers, (_, _) => MarquerCible(null));
        DragDrop.AddDropHandler(ListeDossiers, SurDepotDossier);
    }

    private MainViewModel? VueModele => DataContext as MainViewModel;

    private void SurAppui(object? expediteur, PointerPressedEventArgs e)
    {
        // Pas de glisser depuis un bouton de la ligne (✕) ni avec un autre bouton que le gauche.
        var source = e.Source as Visual;
        if (!e.GetCurrentPoint(ListeCartes).Properties.IsLeftButtonPressed || source?.FindAncestorOfType<Button>(includeSelf: true) is not null)
        {
            Oublier();
            return;
        }

        _appui = e;
        _articleAppuye = (source?.FindAncestorOfType<ListBoxItem>(includeSelf: true))?.DataContext as ArticleViewModel;
    }

    private async void SurDeplacement(object? expediteur, PointerEventArgs e)
    {
        if (_appui is not { } appui || _articleAppuye is not { } article)
        {
            return;
        }

        var ecart = e.GetPosition(ListeCartes) - appui.GetPosition(ListeCartes);
        if (System.Math.Abs(ecart.X) < SeuilGlisser && System.Math.Abs(ecart.Y) < SeuilGlisser)
        {
            return;
        }

        Oublier();
        var donnees = new DataTransfer();
        donnees.Add(DataTransferItem.Create(FormatArticles, ArticlesGlisses(article)));
        await DragDrop.DoDragDropAsync(appui, donnees, DragDropEffects.Move);
        MarquerCible(null);
    }

    /// <summary>L'article glissé, ou toute la sélection s'il en fait partie.</summary>
    private ArticleViewModel[] ArticlesGlisses(ArticleViewModel article)
    {
        var selection = ListeCartes.SelectedItems?.OfType<ArticleViewModel>().ToArray() ?? [];
        return selection.Length > 1 && selection.Contains(article) ? selection : [article];
    }

    private void SurSurvolDossier(object? expediteur, DragEventArgs e)
    {
        var cible = DossierSous(e);
        var valable = cible?.DataContext is DossierViewModel { Type: not TypeDossier.Toutes } && e.DataTransfer.Contains(FormatArticles);
        e.DragEffects = valable ? DragDropEffects.Move : DragDropEffects.None;
        MarquerCible(valable ? cible : null);
    }

    private void SurDepotDossier(object? expediteur, DragEventArgs e)
    {
        var cible = DossierSous(e);
        MarquerCible(null);
        if (VueModele is { } vueModele
            && cible?.DataContext is DossierViewModel dossier
            && e.DataTransfer.TryGetValue(FormatArticles) is { Length: > 0 } articles)
        {
            vueModele.DeplacerVersDossier(articles, dossier);
            e.DragEffects = DragDropEffects.Move;
        }
    }

    /// <summary>Ligne de dossier sous le pointeur.</summary>
    private ListBoxItem? DossierSous(DragEventArgs e) =>
        ListeDossiers.InputHitTest(e.GetPosition(ListeDossiers)) is Visual sous
            ? sous.FindAncestorOfType<ListBoxItem>(includeSelf: true)
            : null;

    private void MarquerCible(ListBoxItem? cible)
    {
        if (ReferenceEquals(cible, _dossierSurvole))
        {
            return;
        }

        _dossierSurvole?.Classes.Remove("cible");
        _dossierSurvole = cible;
        _dossierSurvole?.Classes.Add("cible");
    }

    private void Oublier()
    {
        _appui = null;
        _articleAppuye = null;
    }
}
