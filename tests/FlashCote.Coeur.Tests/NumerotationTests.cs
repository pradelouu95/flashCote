using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Tests;

public class NumerotationTests
{
    private static Article Thanos() => new()
    {
        Jeu = Jeu.Topps,
        Nom = "Thanos",
        Numero = "158",
        Extension = "Topps Chrome Marvel 2025",
        Version = "Red Refractor (motif Iron Man)",
        Numerotation = "040/100",
        Langue = "Anglais",
    };

    [Theory]
    [InlineData("040/100", "040/100")]
    [InlineData("#12/25", "12/25")]
    [InlineData("12 of 25", "12/25")]
    [InlineData(" 1 / 1 ", "1/1")]
    [InlineData("158", "")]
    [InlineData(null, "")]
    public void La_numerotation_lue_est_normalisee(string? lue, string attendue) =>
        Assert.Equal(attendue, Tirage.Normaliser(lue));

    [Theory]
    [InlineData("040/100", "100")]
    [InlineData("1/1", "1")]
    [InlineData("12/025", "25")]
    [InlineData("", "")]
    [InlineData("A/B", "")]
    public void La_taille_du_tirage_est_tiree_de_la_numerotation(string numerotation, string taille) =>
        Assert.Equal(taille, Tirage.TailleTirage(numerotation));

    [Fact]
    public void La_reponse_de_l_ia_donne_numerotation_et_parallele()
    {
        const string sortie = """
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"jeu":"Topps","nom":"Thanos","nom_latin":null,"numero":"158","numerotation":"#040/100",
               "parallele":"Red Refractor","extension":"Topps Chrome Marvel 2025","langue":"Anglais",
               "gradation_societe":null,"gradation_note":null,"gradation_certificat":null,"confiance":0.95}}
            """;

        var proposition = IdentificateurClaudeCode.LireReponse(sortie)!;

        Assert.Equal("040/100", proposition.Numerotation);
        Assert.Equal("Red Refractor", proposition.Parallele);
    }

    [Fact]
    public void Le_titre_garde_la_collection_et_la_description_tout_le_detail()
    {
        var carte = Thanos();

        var titre = GenerateurAnnonce.Titre(carte);
        var description = GenerateurAnnonce.Description(carte);

        Assert.Equal("Carte Topps Thanos - 158 - Red Refractor - 040/100 - Topps Chrome Marvel 2025", titre);

        // Parallèle plus long, comme l'a proposé la vraie IA : la collection reste.
        carte.Version = "Red Iron Man Refractor";
        Assert.EndsWith("040/100 - Topps Chrome Marvel 2025", GenerateurAnnonce.Titre(carte));
        Assert.Contains("Version : Red Refractor (motif Iron Man)", description);
        Assert.Contains("Numérotation : 040/100 (tirage limité à 100 exemplaires)", description);
    }

    [Fact]
    public void Le_releve_ebay_cherche_et_exige_la_taille_du_tirage()
    {
        var carte = Thanos();

        Assert.Equal("Thanos 158 Red Refractor Topps Chrome Marvel 2025 /100", AnalyseEbay.ConstruireRecherche(carte));
        Assert.True(AnalyseEbay.EstPertinente("2025 Topps Chrome Marvel Thanos #158 Red Refractor 040/100", carte));
        Assert.True(AnalyseEbay.EstPertinente("Topps Chrome Marvel Thanos 158 /100", carte));
        Assert.True(AnalyseEbay.EstPertinente("Topps Chrome Marvel Thanos 158 #/ 100 SSP", carte));
        Assert.False(AnalyseEbay.EstPertinente("Topps Chrome Marvel Thanos 158 Gold /50", carte));
        Assert.False(AnalyseEbay.EstPertinente("Topps Chrome Marvel Thanos 158 Refractor", carte));
        Assert.False(AnalyseEbay.EstPertinente("Topps Chrome Marvel Thanos 158 /1000", carte));
    }
}
