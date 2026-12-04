using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Tests;

public class PremiereEditionTests
{
    // Réponse réelle de TCGdex pour Typhlosion 18/111 (Neo Genesis), réduite à l'essentiel.
    private const string Typhlosion = """
        {"id":"neo1-18","localId":"18","name":"Typhlosion","image":"https://assets.tcgdex.net/fr/neo/neo1/18",
         "set":{"id":"neo1","name":"Neo Genesis","cardCount":{"official":111,"total":111}},
         "pricing":{
           "cardmarket":{"updated":"2026-11-26T00:00:00.000Z","unit":"EUR","trend":65.89,"low":16,"trend-holo":31.23},
           "tcgplayer":{"unit":"USD","updated":"2026-11-26T22:24:06.046Z",
             "1st-edition-holofoil":{"productId":90099,"lowPrice":350,"marketPrice":599.99},
             "unlimited-holofoil":{"productId":90099,"lowPrice":117.88,"marketPrice":191.14}}}}
        """;

    [Fact]
    public void La_premiere_edition_n_est_jamais_cochee_par_defaut()
    {
        var fiche = AnalyseTcgdex.LireFiche(Typhlosion)!;

        var tcgplayer = fiche.Cotes.Where(c => c.Source == SourceCote.Tcgplayer).ToList();
        Assert.Equal(2, tcgplayer.Count);
        Assert.Equal(Editions.IllimiteeHolo, Assert.Single(tcgplayer, c => c.Retenue).Libelle);
    }

    [Theory]
    [InlineData(Editions.PremiereHolo, false, Editions.IllimiteeHolo)]
    [InlineData(Editions.IllimiteeHolo, true, Editions.PremiereHolo)]
    [InlineData(Editions.Illimitee, true, Editions.Premiere)]
    [InlineData("Version holo", true, null)]
    public void Chaque_variante_a_son_equivalent_dans_l_autre_edition(string libelle, bool premiere, string? attendu) =>
        Assert.Equal(attendu, Editions.Equivalent(libelle, premiere));

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Le_tampon_lu_par_l_ia_est_reporte(bool lu, bool attendu)
    {
        var sortie = $$$"""
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"jeu":"Pokémon","nature":"carte","nom":"Typhlosion","nom_latin":null,"numero":"18/111",
               "numerotation":null,"parallele":null,"premiere_edition":{{{(lu ? "true" : "false")}}},"extension":"Neo Genesis","langue":"Français",
               "gradation_societe":null,"gradation_note":null,"gradation_certificat":null,"confiance":0.95}}
            """;

        Assert.Equal(attendu, IdentificateurClaudeCode.LireReponse(sortie)!.PremiereEdition);
    }

    [Fact]
    public void L_annonce_cite_la_premiere_edition()
    {
        var carte = new Article { Jeu = Jeu.Pokemon, Nom = "Typhlosion", Numero = "18/111", Extension = "Neo Genesis", Langue = "Français", PremiereEdition = true };

        // L'état tombe en premier quand la place manque : l'édition reste.
        Assert.Equal("Carte Pokémon Typhlosion - 18/111 - 1ère édition - Neo Genesis - Français", GenerateurAnnonce.Titre(carte));
        Assert.Contains("Édition : première édition (tampon « Édition 1 »)", GenerateurAnnonce.Description(carte));

        carte.PremiereEdition = false;
        Assert.DoesNotContain("édition", GenerateurAnnonce.Titre(carte));
    }

    [Theory]
    [InlineData("Typhlosion 18/111 Neo Genesis 1st Edition Holo", true)]
    [InlineData("Carte Pokémon Typhlosion 18/111 Edition 1 Neo Genesis", true)]
    [InlineData("Typhlosion 18/111 1ère édition", true)]
    [InlineData("Typhlosion 18/111 Neo Genesis Holo Unlimited", false)]
    public void Le_releve_ebay_separe_les_deux_editions(string titre, bool premiereEdition)
    {
        var premiere = new Article { Jeu = Jeu.Pokemon, Nom = "Typhlosion", Numero = "18/111", PremiereEdition = true };
        var illimitee = new Article { Jeu = Jeu.Pokemon, Nom = "Typhlosion", Numero = "18/111" };

        Assert.Equal(premiereEdition, AnalyseEbay.EstPertinente(titre, premiere));
        Assert.Equal(!premiereEdition, AnalyseEbay.EstPertinente(titre, illimitee));
    }
}
