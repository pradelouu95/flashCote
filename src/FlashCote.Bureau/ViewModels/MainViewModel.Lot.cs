using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;

namespace FlashCote.Bureau.ViewModels;

/// <summary>
/// Traitement par lot : les photos déposées dans un dossier deviennent des cartes complètes
/// (lecture par l'IA, catalogue, version, prix, annonce) sans intervention. Rien n'est demandé en
/// cours de route ; tout doute est écrit dans la remarque de la carte, à relire ensuite.
/// </summary>
public partial class MainViewModel
{
    private CancellationTokenSource? _arretLot;

    /// <summary>Vrai : une carte par paire de photos, recto puis verso. Faux : une carte par photo.</summary>
    [ObservableProperty]
    public partial bool RectoVerso { get; set; }

    [ObservableProperty]
    public partial bool LotEnCours { get; set; }

    partial void OnRectoVersoChanged(bool value)
    {
        var photosParCarte = value ? 2 : 1;
        if (_reglages.Lot.PhotosParCarte != photosParCarte)
        {
            _reglages.Lot.PhotosParCarte = photosParCarte;
            MagasinReglages.Enregistrer(_dossiers.Reglages, _reglages);
        }
    }

    /// <summary>Arrête le lot en cours ; la carte en cours de lecture n'est pas créée et ses photos restent en place.</summary>
    [RelayCommand]
    private void ArreterLot() => _arretLot?.Cancel();

    /// <summary>L'utilisateur a relu la carte : la remarque du traitement par lot est retirée.</summary>
    [RelayCommand]
    private void MarquerVerifiee()
    {
        if (Selection is { } article)
        {
            article.Remarque = "";
        }
    }

    [RelayCommand]
    private Task TraiterDossierAsync() => ExecuterAsync("Traitement d'un dossier de photos", async annulation =>
    {
        if (Interactions is null)
        {
            return;
        }

        var dossier = await Interactions.ChoisirDossierAsync(_reglages.Lot.DernierDossier);
        if (dossier is null)
        {
            return;
        }

        var photosParCarte = RectoVerso ? 2 : 1;
        var photos = LotPhotos.Lister(dossier);
        if (photos.Count == 0)
        {
            Message = "Aucune photo (JPG, PNG ou WebP) directement dans ce dossier.";
            return;
        }

        // Un nombre impair en recto-verso décalerait toutes les paires suivantes : mieux vaut ne rien créer.
        if (photos.Count % photosParCarte != 0)
        {
            Message = $"Ce dossier contient {photos.Count} photos : en recto-verso il en faut un nombre pair. Retirez ou ajoutez une photo, ou décochez « 2 photos par carte ».";
            return;
        }

        if (_reglages.Lot.DernierDossier != dossier)
        {
            _reglages.Lot.DernierDossier = dossier;
            MagasinReglages.Enregistrer(_dossiers.Reglages, _reglages);
        }

        // La section et le dossier affichés au lancement valent pour tout le lot, même si l'on navigue pendant.
        var jeu = JeuCourant;
        var rangement = DossierCourant is { Type: TypeDossier.Reel } courant ? courant.Id : null;
        var groupes = LotPhotos.Grouper(photos, photosParCarte);
        var creees = 0;
        var aVerifier = 0;
        string? interruption = null;

        using var arret = CancellationTokenSource.CreateLinkedTokenSource(annulation);
        _arretLot = arret;
        LotEnCours = true;
        try
        {
            foreach (var groupe in groupes)
            {
                Message = $"Carte {creees + 1} sur {groupes.Count} : lecture de la photo par l'IA…";
                var carte = Creer(new Article { Jeu = jeu, DossierId = rangement });
                var copies = new List<string>();
                try
                {
                    using var delai = CancellationTokenSource.CreateLinkedTokenSource(arret.Token);
                    delai.CancelAfter(DelaiOperation);
                    foreach (var origine in groupe)
                    {
                        var copie = Path.Combine(_dossiers.Photos, Guid.NewGuid().ToString("N") + Path.GetExtension(origine));
                        copies.Add(copie);
                        File.Copy(origine, copie);
                        carte.Photos.Add(copie);
                    }

                    carte.Remarque = await LireEtCompleterAsync(carte, delai.Token);
                }
                catch (Exception erreur) when (erreur is IdentificationException or HttpRequestException or OperationCanceledException or JsonException or IOException or UnauthorizedAccessException)
                {
                    // Panne de l'IA, du réseau ou du disque : la suite échouerait de la même façon, en
                    // consommant l'abonnement pour rien. La carte en cours n'est pas créée.
                    foreach (var copie in copies)
                    {
                        File.Delete(copie);
                    }

                    interruption = arret.IsCancellationRequested
                        ? "arrêté à votre demande"
                        : erreur switch
                        {
                            IdentificationException => erreur.Message,
                            IOException or UnauthorizedAccessException => "une photo n'a pas pu être lue",
                            _ => "l'IA ou le catalogue ne répond pas",
                        };
                    _journal.LogWarning(erreur, "Traitement par lot interrompu à la carte {Rang} sur {Total}", creees + 1, groupes.Count);
                    break;
                }

                // Dans l'ordre des fichiers, en tête de liste.
                _toutes.Insert(creees, carte);
                await EnregistrerAsync(carte, annulation);
                creees++;
                if (carte.EstASurveiller)
                {
                    aVerifier++;
                }

                MettreAJourCompteurs();
                FiltrerCartes();

                try
                {
                    foreach (var origine in groupe)
                    {
                        LotPhotos.Ranger(origine);
                    }
                }
                catch (Exception erreur) when (erreur is IOException or UnauthorizedAccessException)
                {
                    interruption = $"« {Path.GetFileName(groupe[0])} » n'a pas pu être rangée dans « {LotPhotos.DossierTraitees} » : déplacez-la à la main, sinon elle serait traitée une seconde fois";
                    _journal.LogWarning(erreur, "Photo traitée impossible à ranger");
                    break;
                }
            }
        }
        finally
        {
            LotEnCours = false;
            _arretLot = null;
        }

        _journal.LogInformation(
            "Traitement par lot {Jeu} : {Creees} carte(s) créée(s) sur {Total}, {AVerifier} à vérifier, interrompu : {Interrompu}",
            jeu, creees, groupes.Count, aVerifier, interruption is not null);
        var bilan = creees == 0
            ? (jeu.EstPiece() ? "aucune pièce créée" : "aucune carte créée")
            : $"{creees} {(jeu.EstPiece() ? "pièce(s) créée(s)" : "carte(s) créée(s)")} sur {groupes.Count} dans {jeu.Nom()}, dont {aVerifier} à vérifier";
        Message = interruption is null
            ? $"Dossier traité : {bilan}. Les photos sont rangées dans le sous-dossier « {LotPhotos.DossierTraitees} »."
            : $"Traitement interrompu ({interruption}) : {bilan}. Les photos non traitées sont restées dans le dossier : relancez pour reprendre.";
    }, Timeout.InfiniteTimeSpan);

    /// <summary>Produit scellé lu par l'IA dans un lot : fiche du catalogue des produits, ou lecture brute à relire.</summary>
    private async Task<string> CompleterProduitAsync(ArticleViewModel produit, PropositionIdentification proposition, List<string> remarques, CancellationToken annulation)
    {
        if (ChangerDeJeuSiBesoin(produit, proposition.JeuLu))
        {
            remarques.Add($"Produit {produit.Jeu.Nom()} déposé avec les articles d'un autre jeu : il a été rangé dans la section {produit.Jeu.Nom()}, sans dossier.");
        }

        if (proposition.Langue is { } langue && Langues.Contains(langue))
        {
            produit.Langue = langue;
        }

        if (proposition.Confiance < _reglages.Ia.ConfianceMinimale)
        {
            remarques.Add($"L'IA hésitait en lisant le produit (confiance {proposition.Confiance:P0}) : vérifiez-le.");
        }

        var trouves = CatalogueScelle.Couvre(produit.Jeu) ? await _scelles.RechercherAsync(produit.Jeu, proposition.Nom, annulation) : [];
        var fiche = trouves.Count == 0 ? null : await _scelles.ObtenirFicheAsync(produit.Jeu, trouves[0].Identifiant, annulation);
        if (fiche is null)
        {
            produit.Nom = proposition.Nom;
            produit.Extension = proposition.Extension ?? "";
            remarques.Add(CatalogueScelle.Couvre(produit.Jeu)
                ? "Produit lu par l'IA mais introuvable dans le catalogue : corrigez son nom et relancez la recherche, ou saisissez le prix."
                : "Produit lu par l'IA, sans catalogue pour ce jeu : relisez la fiche et saisissez le prix.");
            return string.Join(" ", remarques);
        }

        produit.AppliquerFiche(fiche);
        // Plusieurs résultats mais le premier porte exactement le nom lu : rien à signaler.
        if (trouves.Count > 1 && !string.Equals(trouves[0].Nom, proposition.Nom.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            remarques.Add($"{trouves.Count} produits du catalogue correspondaient à la lecture (« {proposition.Nom} ») : le premier a été pris, vérifiez-le, ainsi que sa langue.");
        }

        if (produit.PrixConseille is null)
        {
            remarques.Add("Cardmarket ne donne pas de prix pour ce produit : saisissez-le.");
        }

        return string.Join(" ", remarques);
    }

    /// <summary>
    /// Fait lire la carte par l'IA, puis la complète seule : catalogue, version, cotes, prix, annonce.
    /// Renvoie ce qui reste à contrôler par l'utilisateur ; vide s'il n'y a aucun doute.
    /// </summary>
    private async Task<string> LireEtCompleterAsync(ArticleViewModel carte, CancellationToken annulation)
    {
        var proposition = await IdentifierAsync(carte, annulation);
        if (proposition is null)
        {
            return carte.EstPiece
                ? "L'IA n'a pas reconnu de pièce sur la photo : renseignez-la à la main."
                : "L'IA n'a pas reconnu de carte sur la photo : identifiez-la à la main.";
        }

        var remarques = new List<string>();
        var seuil = _reglages.Ia.ConfianceMinimale;
        if (proposition.ProduitScelle == true)
        {
            carte.EstScelle = true;
            return await CompleterProduitAsync(carte, proposition, remarques, annulation);
        }

        if (ChangerDeJeuSiBesoin(carte, proposition.JeuLu))
        {
            remarques.Add(carte.EstPiece
                ? "Pièce de monnaie déposée avec des cartes : elle a été rangée dans la section Numismatique, sans dossier."
                : $"Carte {carte.Jeu.Nom()} déposée avec les cartes d'un autre jeu : elle a été rangée dans la section {carte.Jeu.Nom()}, sans dossier.");
        }
        if (proposition.Langue is { } langue && Langues.Contains(langue))
        {
            carte.Langue = langue;
        }

        carte.AppliquerGradation(proposition.Gradation);
        if (proposition.PremiereEdition is { } premiereEdition)
        {
            carte.PremiereEdition = premiereEdition;
        }
        if (carte.AppliquerTirage(proposition.Numerotation, proposition.Parallele, _sources[carte.Jeu].AvecCatalogue) is { } parallele)
        {
            remarques.Add(carte.EstPiece
                ? $"Qualité de frappe « {parallele} » lue par l'IA : vérifiez-la, le prix en dépend."
                : $"Parallèle « {parallele} » proposé par l'IA d'après les couleurs de la carte : vérifiez-le, le prix en dépend.");
        }
        if (proposition.Gradation is { Note: null })
        {
            remarques.Add($"Carte gradée {carte.SocieteGradation} : l'IA n'a pas pu lire la note, saisissez-la.");
        }

        if (proposition.Confiance < seuil)
        {
            remarques.Add($"L'IA hésitait en lisant la carte (confiance {proposition.Confiance:P0}) : vérifiez le nom et le numéro.");
        }

        var source = _sources[carte.Jeu];
        var trouves = source.AvecCatalogue
            ? (await ChercherLectureAsync(carte.Jeu, proposition, carte.Langue, annulation)).Trouves
            : [];
        var fiche = trouves.Count == 0 ? null : await source.ObtenirFicheAsync(trouves[0].Identifiant, annulation);
        if (fiche is null)
        {
            // Sans fiche de catalogue, la lecture de l'IA remplit la carte : l'utilisateur voit ce qui a été lu.
            carte.Nom = proposition.NomLatin ?? proposition.Nom;
            carte.Numero = proposition.Numero ?? "";
            carte.Extension = proposition.Extension ?? "";
            remarques.Add(source.AvecCatalogue
                ? "Carte lue par l'IA mais introuvable dans le catalogue : corrigez le nom ou le numéro et relancez la recherche, ou saisissez le prix."
                : carte.EstPiece
                ? "Fiche remplie par l'IA : relisez-la, choisissez l'état de la pièce, puis relevez les prix eBay ou saisissez le prix."
                : "Fiche remplie par l'IA, sans catalogue pour la confirmer : relisez-la et saisissez le prix.");
            if (carte.EstGradee)
            {
                remarques.Add($"Carte gradée {carte.LibelleGradation} : relevez les prix eBay pour cette note.");
            }

            return string.Join(" ", remarques);
        }

        if (trouves.Count > 1)
        {
            remarques.Add($"{trouves.Count} cartes du catalogue correspondaient à la lecture : la première a été prise, comparez avec votre photo.");
        }

        AppliquerFicheLue(carte, fiche, proposition.NomLatin);
        if (carte.APlusieursVersions)
        {
            try
            {
                var confiance = await ComparerVersionsAsync(carte, annulation);
                if (confiance is null)
                {
                    remarques.Add($"Cette carte existe en {carte.Versions.Count} versions et l'IA n'a pas reconnu la vôtre : la plus chère est sélectionnée, vérifiez.");
                }
                else if (confiance < seuil)
                {
                    remarques.Add($"Version « {carte.Version} » choisie par l'IA avec hésitation (confiance {confiance:P0}) : vérifiez, le prix en dépend.");
                }
            }
            catch (Exception erreur) when (erreur is IdentificationException or HttpRequestException && !annulation.IsCancellationRequested)
            {
                // La carte est identifiée : un échec sur la seule comparaison des versions n'arrête pas le lot.
                _journal.LogWarning(erreur, "Comparaison des versions impossible pendant un traitement par lot");
                remarques.Add($"Cette carte existe en {carte.Versions.Count} versions et la comparaison par l'IA a échoué : la plus chère est sélectionnée, vérifiez.");
            }
        }

        if (carte.PrixConseille is null)
        {
            remarques.Add(carte.EstGradee
                ? $"Carte gradée {carte.LibelleGradation} : les cotes du catalogue sont celles de la carte non gradée. Relevez les prix eBay pour cette note, ou saisissez le prix."
                : "Aucune cote relevée : saisissez le prix.");
        }

        return string.Join(" ", remarques);
    }
}
