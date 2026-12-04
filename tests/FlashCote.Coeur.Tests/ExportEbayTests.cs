using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Tests;

/// <summary>
/// Caractéristiques et conditions de vente dans le fichier de brouillons eBay. Les noms de colonnes
/// et les valeurs sont ceux acceptés par l'import réel du 01/12/2026.
/// </summary>
public class ExportEbayTests
{
    private static Article Carte(Jeu jeu = Jeu.Pokemon) => new()
    {
        Id = 7,
        Jeu = jeu,
        Nom = "Dracaufeu",
        Numero = "006/165",
        Extension = "Écarlate et Violet 151",
        Langue = "Français",
        Etat = EtatCarte.QuasiNeuf,
        Titre = "Carte Dracaufeu 006/165",
        Description = "Carte à l'unité.",
        PrixRetenu = 12.5m,
    };

    private static string[] Lignes(Article article, ReglagesAnnonceEbay? vente = null) =>
        ExportEbay.Generer([article], "183454", "999", vente).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

    [Fact]
    public void Une_carte_de_jeu_porte_ses_caracteristiques_et_les_conditions_de_vente()
    {
        var carte = Carte();
        carte.Langue = "Italien";
        carte.Etat = EtatCarte.Excellent;
        carte.PremiereEdition = true;
        var vente = new ReglagesAnnonceEbay { Lieu = " Lyon, France ", RetoursAcceptes = false, DelaiExpeditionJours = 2 };

        var lignes = Lignes(carte, vente);

        Assert.EndsWith(
            ",C:Jeu,C:Nom de la carte,C:Numéro de carte,C:Set,C:Langue,C:État de la carte,C:Caractéristiques,Location,ReturnsAcceptedOption,DispatchTimeMax",
            lignes[1]);
        Assert.StartsWith("Draft,CARTE-7,183454,", lignes[2]);
        Assert.EndsWith(
            ",FixedPrice,Pokémon JCC,Dracaufeu,006/165,Écarlate et Violet 151,Italienne,Lightly Played/Excellent (légers défauts),Première édition,\"Lyon, France\",ReturnsNotAccepted,2",
            lignes[2]);
    }

    [Fact]
    public void Chaque_ligne_a_autant_de_colonnes_que_l_en_tete()
    {
        var lignes = Lignes(Carte());

        Assert.Equal(lignes[1].Count(c => c == ','), lignes[2].Count(c => c == ','));
    }

    [Theory]
    [InlineData(EtatCarte.Neuf, "Presque Neuf")]
    [InlineData(EtatCarte.QuasiNeuf, "Presque Neuf")]
    [InlineData(EtatCarte.Excellent, "Lightly Played/Excellent (légers défauts)")]
    [InlineData(EtatCarte.Bon, "Moderately Played/Very Good (état moyen)")]
    [InlineData(EtatCarte.Joue, "Heavily Played/Poor (très abîmée)")]
    [InlineData(EtatCarte.Abime, "Endommagé")]
    public void L_etat_suit_l_echelle_des_cartes_d_ebay(EtatCarte etat, string attendu) =>
        Assert.Equal(attendu, ExportEbay.EtatCarteEbay(etat));

    [Fact]
    public void Sans_reglage_le_lieu_reste_vide_et_les_retours_sont_refuses()
    {
        var lignes = Lignes(Carte(Jeu.OnePiece));

        Assert.EndsWith(",One Piece (JCC),Dracaufeu,006/165,Écarlate et Violet 151,Français,Presque Neuf,,,ReturnsNotAccepted,3", lignes[2]);
    }

    [Fact]
    public void Les_retours_acceptes_et_le_tirage_numerote_sont_transmis()
    {
        var carte = Carte();
        carte.Numerotation = "040/100";

        var lignes = Lignes(carte, new ReglagesAnnonceEbay { RetoursAcceptes = true, DelaiExpeditionJours = 1 });

        Assert.EndsWith(",Presque Neuf,Numéro de série,,ReturnsAccepted,1", lignes[2]);
    }

    [Fact]
    public void Une_carte_gradee_n_a_pas_d_etat_de_carte()
    {
        var carte = Carte();
        carte.SocieteGradation = "PSA";
        carte.NoteGradation = "10";

        var lignes = Lignes(carte);

        // L'état d'une carte gradée est sa note, portée par le titre et la description.
        Assert.EndsWith(",Pokémon JCC,Dracaufeu,006/165,Écarlate et Violet 151,Français,,,,ReturnsNotAccepted,3", lignes[2]);
    }

    [Fact]
    public void Un_produit_scelle_ne_garde_que_le_jeu_la_serie_et_la_langue()
    {
        var produit = Carte();
        produit.Nature = NatureArticle.ProduitScelle;

        var lignes = Lignes(produit);

        Assert.EndsWith(",Pokémon JCC,,,Écarlate et Violet 151,Français,,,,ReturnsNotAccepted,3", lignes[2]);
    }

    [Theory]
    [InlineData(Jeu.Topps)]
    [InlineData(Jeu.Numismatique)]
    public void Les_articles_d_une_autre_categorie_n_ont_pas_les_caracteristiques_des_jeux_de_cartes(Jeu jeu)
    {
        var lignes = Lignes(Carte(jeu));

        // Cartes de sport et pièces : leur catégorie eBay a d'autres caractéristiques, non éprouvées.
        Assert.EndsWith(",FixedPrice,,,,,,,,,ReturnsNotAccepted,3", lignes[2]);
    }
}
