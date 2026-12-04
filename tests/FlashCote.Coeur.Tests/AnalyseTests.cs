using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Tests;

/// <summary>Lecture des réponses des sources, sur des extraits de réponses réelles relevés le 27/11/2026.</summary>
public class AnalyseTests
{
    private const string FichePikachu = """
        {"category":"Pokémon","id":"sv03.5-025","image":"https://assets.tcgdex.net/fr/sv/sv03.5/025","localId":"025","name":"Pikachu",
         "set":{"cardCount":{"official":165,"total":207},"id":"sv03.5","name":"151"},
         "pricing":{"cardmarket":{"updated":"2026-11-27T05:47:42.932Z","unit":"EUR","idProduct":733620,"avg":0.17,"low":0.02,"trend":0.25,"avg-holo":0.6,"low-holo":0.04,"trend-holo":0.59},
                    "tcgplayer":{"unit":"USD","updated":"2026-11-27T05:47:43.687Z",
                      "reverse-holofoil":{"productId":517033,"lowPrice":0.14,"midPrice":0.78,"marketPrice":0.69},
                      "normal":{"productId":517033,"lowPrice":0.05,"midPrice":0.3,"marketPrice":0.27}}}}
        """;

    private const string FicheDracaufeu = """
        {"id":"sv03.5-006","localId":"006","name":"Dracaufeu-ex","set":{"cardCount":{"official":165},"name":"151"},
         "pricing":{"cardmarket":{"updated":"2026-11-26T22:24:05.991Z","unit":"EUR","avg":8.13,"low":3.5,"trend":7.92,"avg-holo":null,"low-holo":null,"trend-holo":0},
                    "tcgplayer":{"unit":"USD","updated":"2026-11-26T22:24:06.778Z","holofoil":{"productId":502558,"lowPrice":5.97,"marketPrice":7.76}}}}
        """;

    [Theory]
    [InlineData("Pikachu 025", "Pikachu", "25")]
    [InlineData("Pikachu 025/165", "Pikachu", "25")]
    [InlineData("Dracaufeu ex", "Dracaufeu ex", null)]
    [InlineData("TG12", null, "TG12")]
    [InlineData("   ", null, null)]
    public void La_recherche_pokemon_separe_nom_et_numero(string saisie, string? nom, string? numero)
    {
        Assert.Equal((nom, numero), AnalyseTcgdex.DecouperRecherche(saisie));
    }

    [Fact]
    public void La_recherche_pokemon_retient_la_taille_de_l_extension_et_tolere_les_graphies()
    {
        Assert.Equal(("Feunard d'Alola GX", "225", "214"), AnalyseTcgdex.AnalyserRecherche("Feunard d'Alola GX 225/214"));
        Assert.Equal(("Pikachu", "25", "165"), AnalyseTcgdex.AnalyserRecherche("Pikachu 025/165"));
        Assert.Equal(("Pikachu", "25", null), AnalyseTcgdex.AnalyserRecherche("Pikachu 025"));

        // Cas réel : le catalogue écrit « d’Alola » avec une apostrophe typographique.
        Assert.Equal(["Feunard d'Alola GX", "Feunard d’Alola GX", "Feunard"], AnalyseTcgdex.VariantesDuNom("Feunard d'Alola GX"));
        Assert.Equal(["Feunard d’Alola", "Feunard d'Alola", "Feunard"], AnalyseTcgdex.VariantesDuNom("Feunard d’Alola"));
        Assert.Equal(["Pikachu"], AnalyseTcgdex.VariantesDuNom("Pikachu"));
        Assert.Equal([null], AnalyseTcgdex.VariantesDuNom(null));

        Assert.True(AnalyseTcgdex.PartagentUnMot("Feunard d’Alola GX", "FEUNARD d'Alola-GX"));
        Assert.True(AnalyseTcgdex.PartagentUnMot("Évoli", "evoli V"));
        Assert.False(AnalyseTcgdex.PartagentUnMot("Gardevoir et Nymphali GX", "Feunard d'Alola GX"));
    }

    [Fact]
    public void Le_japonais_est_reconnu_et_la_fiche_japonaise_porte_son_prefixe_et_son_code_de_serie()
    {
        Assert.True(AnalyseTcgdex.EstEnJaponais("ピカチュウ 025/165"));
        Assert.True(AnalyseTcgdex.EstEnJaponais("リザードンex"));
        Assert.True(AnalyseTcgdex.EstEnJaponais("博士の研究"));
        Assert.False(AnalyseTcgdex.EstEnJaponais("Feunard d’Alola GX 225/214"));

        const string fiche = """
            {"id":"SV2a-025","localId":"025","name":"ピカチュウ","dexId":[25],"image":"https://assets.tcgdex.net/ja/SV/SV2a/025",
             "set":{"id":"SV2a","name":"ポケモンカード151","cardCount":{"official":165}},
             "pricing":{"cardmarket":{"updated":"2026-11-27T05:47:42.932Z","unit":"EUR","trend":0.02,"low":0.02,"trend-holo":0},"tcgplayer":null}}
            """;

        var lue = AnalyseTcgdex.LireFiche(fiche, "ja:", avecCodeDeSerie: true)!;

        Assert.Equal(("ja:SV2a-025", "ピカチュウ", "025/165", "SV2a ポケモンカード151"), (lue.Identifiant, lue.Nom, lue.Numero, lue.Extension));
        Assert.Equal(SourceCote.Cardmarket, Assert.Single(lue.Cotes).Source);
        Assert.Equal(25, AnalyseTcgdex.LireNumeroPokedex(fiche));
        Assert.Null(AnalyseTcgdex.LireNumeroPokedex("""{"id":"SV2a-170","name":"博士の研究"}"""));

        Assert.Equal("Pikachu", AnalyseTcgdex.NomLePlusCourt("""[{"name":"Pikachu-ex"},{"name":"Pikachu"},{"name":"Pikachu de Surfeur"}]"""));
        Assert.Null(AnalyseTcgdex.NomLePlusCourt("[]"));

        var resultats = AnalyseTcgdex.LireResultats("""[{"id":"SV2a-025","localId":"025","name":"ピカチュウ"}]""", "25", "ja:");
        Assert.Equal("ja:SV2a-025", Assert.Single(resultats).Identifiant);
    }

    [Fact]
    public void Les_resultats_pokemon_gardent_le_numero_exact()
    {
        const string json = """
            [{"id":"sv03.5-025","localId":"025","name":"Pikachu","image":"https://assets.tcgdex.net/fr/sv/sv03.5/025"},
             {"id":"A2a-025","localId":"025","name":"Pikachu","image":"https://assets.tcgdex.net/fr/tcgp/A2a/025"},
             {"id":"svp-225","localId":"225","name":"Pikachu"},{"id":"basep-25","localId":"25","name":"Pikachu volant"}]
            """;

        var resultats = AnalyseTcgdex.LireResultats(json, "25");

        Assert.Equal(["sv03.5-025", "basep-25"], resultats.Select(r => r.Identifiant));
        Assert.Equal("https://assets.tcgdex.net/fr/sv/sv03.5/025/low.webp", resultats[0].UrlImage);
        Assert.Null(resultats[1].UrlImage);
    }

    [Fact]
    public void La_fiche_pokemon_donne_numero_extension_et_cotes()
    {
        var fiche = AnalyseTcgdex.LireFiche(FichePikachu)!;

        Assert.Equal("Pikachu", fiche.Nom);
        Assert.Equal("025/165", fiche.Numero);
        Assert.Equal("151", fiche.Extension);
        Assert.Equal(4, fiche.Cotes.Count);

        var standard = fiche.Cotes.Single(c => c.Source == SourceCote.Cardmarket && c.Retenue);
        Assert.Equal(0.25m, standard.PrixMarche);
        Assert.Equal(0.02m, standard.PrixBas);
        Assert.Equal("EUR", standard.Devise);
        Assert.Equal(new DateTime(2026, 11, 27, 5, 47, 42, 932, DateTimeKind.Utc), standard.MiseAJourUtc);

        var normale = fiche.Cotes.Single(c => c.Source == SourceCote.Tcgplayer && c.Retenue);
        Assert.Equal("Version normale", normale.Libelle);
        Assert.Equal(0.27m, normale.PrixMarche);
        Assert.Equal("USD", normale.Devise);
    }

    [Fact]
    public void Une_cote_holo_nulle_ou_a_zero_n_est_pas_proposee()
    {
        var fiche = AnalyseTcgdex.LireFiche(FicheDracaufeu)!;

        Assert.Equal(2, fiche.Cotes.Count);
        Assert.All(fiche.Cotes, c => Assert.True(c.Retenue));
        Assert.Equal("Version holo", fiche.Cotes.Single(c => c.Source == SourceCote.Tcgplayer).Libelle);
    }

    [Fact]
    public void Le_catalogue_cardmarket_one_piece_extrait_le_numero_du_nom()
    {
        const string produits = """
            {"version":1,"products":[
              {"idProduct":690368,"name":"Roronoa Zoro (OP01-001)","idExpansion":5229},
              {"idProduct":690369,"name":"Roronoa Zoro (OP01-001)","idExpansion":5229},
              {"idProduct":690370,"name":"Usopp (OP01-004)","idExpansion":5229},
              {"idProduct":1,"name":"Produit sans numéro"}]}
            """;
        const string cotes = """
            {"version":1,"createdAt":"2026-11-26T09:09:02+0100","priceGuides":[
              {"idProduct":690369,"avg":544.99,"low":540,"trend":572.9},
              {"idProduct":690368,"avg":2.12,"low":0.8,"trend":2.25},
              {"idProduct":690370,"avg":0.13,"low":null,"trend":0.11}]}
            """;

        var catalogue = AnalyseOnePiece.LireCardmarket(produits, cotes);
        var zoro = AnalyseOnePiece.CotesCardmarket(catalogue.Produits.Where(p => p.Numero == "OP01-001"), catalogue);

        Assert.Equal(3, catalogue.Produits.Count);
        Assert.Equal("Roronoa Zoro", catalogue.Produits[0].Nom);
        Assert.Equal(new DateTime(2026, 11, 26, 8, 9, 2, DateTimeKind.Utc), catalogue.CotesMisesAJourUtc);
        Assert.Equal([572.9m, 2.25m], zoro.Select(c => c.PrixMarche!.Value));
        Assert.Equal([true, false], zoro.Select(c => c.Retenue));
        Assert.Null(catalogue.Cotes[690370].Bas);
    }

    [Fact]
    public void Une_carte_promo_est_retrouvee_dans_un_groupe_sans_rapport_avec_son_numero()
    {
        // Cas réel : P-105 n'est dans aucun groupe « P », mais dans « One Piece Promotion Cards »,
        // sous quatre tirages différents.
        const string groupes = """
            {"results":[{"groupId":3188,"name":"One Piece Promotion Cards","abbreviation":"OP-PR"},
                        {"groupId":24833,"name":"The Dominance of God","abbreviation":"OP18"}]}
            """;
        const string produits = """
            {"results":[
              {"productId":668179,"name":"Sabo (Store Tournament 2025 Vol. 4)","imageUrl":"https://cdn.exemple.test/668179_200w.jpg","extendedData":[{"name":"Number","value":"P-105"}]},
              {"productId":684306,"name":"Sabo (Winner Pack 2026 Vol. 2)","imageUrl":"https://cdn.exemple.test/684306_200w.jpg","extendedData":[{"name":"Number","value":"p-105"}]},
              {"productId":700000,"name":"Autre carte promo","extendedData":[{"name":"Number","value":"P-001"}]},
              {"productId":700001,"name":"Boîte scellée","extendedData":[{"name":"Rarity","value":"None"}]}]}
            """;
        const string prix = """
            {"results":[
              {"productId":684306,"lowPrice":30.0,"marketPrice":42.0,"subTypeName":"Foil"},
              {"productId":668179,"lowPrice":4.0,"marketPrice":5.5,"subTypeName":"Normal"},
              {"productId":700001,"lowPrice":90.0,"marketPrice":99.0,"subTypeName":"Normal"}]}
            """;

        Assert.Equal([new GroupeTcgplayer(3188, "One Piece Promotion Cards"), new GroupeTcgplayer(24833, "The Dominance of God")], AnalyseOnePiece.LireGroupes(groupes));

        var index = AnalyseOnePiece.IndexerGroupe(produits, prix, "One Piece Promotion Cards");
        Assert.Equal(["P-105", "P-105", "P-001"], index.Select(p => p.Numero));

        var complement = AnalyseOnePiece.CotesTcgplayer(index.Where(p => p.Numero == "P-105").ToList())!;
        Assert.Equal("One Piece Promotion Cards", complement.Extension);
        Assert.Equal("https://cdn.exemple.test/684306_400w.jpg", complement.UrlImage);
        Assert.Equal(["Winner Pack 2026 Vol. 2", "Store Tournament 2025 Vol. 4"], complement.Cotes.Select(c => c.LibelleVersion));
        Assert.All(complement.Cotes, c => Assert.Equal("One Piece Promotion Cards", c.ExtensionVersion));
        Assert.Equal([true, false], complement.Cotes.Select(c => c.Retenue));

        // Carte connue du catalogue mais sans prix : elle garde son image.
        var sansPrix = AnalyseOnePiece.CotesTcgplayer(index.Where(p => p.Numero == "P-001").ToList())!;
        Assert.Empty(sansPrix.Cotes);
        Assert.Null(AnalyseOnePiece.CotesTcgplayer([]));
    }

    [Fact]
    public void Les_cotes_tcgplayer_one_piece_ne_gardent_que_le_numero_demande()
    {
        const string produits = """
            {"results":[
              {"productId":712888,"name":"Franky","imageUrl":"https://exemple.test/712888.jpg","extendedData":[{"name":"Rarity","value":"L"},{"name":"Number","value":"OP18-021"}]},
              {"productId":712900,"name":"Franky (Alternate Art)","extendedData":[{"name":"Number","value":"OP18-021"}]},
              {"productId":712889,"name":"Loki (Alternate Art) (Gold)","extendedData":[{"name":"Number","value":"OP17-119"}]}]}
            """;
        const string prix = """
            {"results":[
              {"productId":712900,"lowPrice":30.0,"marketPrice":33.62,"subTypeName":"Foil"},
              {"productId":712888,"lowPrice":0.04,"marketPrice":0.11,"subTypeName":"Normal"},
              {"productId":712889,"lowPrice":370.0,"marketPrice":306.53,"subTypeName":"Foil"}]}
            """;

        var complement = AnalyseOnePiece.LireTcgplayer(produits, prix, "OP18-021", "The Dominance of God");

        Assert.Equal("The Dominance of God", complement.Extension);
        Assert.Null(complement.UrlImage);
        Assert.Equal(["Franky (Alternate Art) (Foil)", "Franky (Normal)"], complement.Cotes.Select(c => c.Libelle));
        Assert.Equal([true, false], complement.Cotes.Select(c => c.Retenue));
        Assert.All(complement.Cotes, c => Assert.Equal("USD", c.Devise));
    }

    [Theory]
    [InlineData("Nico Robin", "Normale")]
    [InlineData("Nico Robin (Manga)", "Manga")]
    [InlineData("Roronoa Zoro (001) (Parallel)", "Parallel")]
    [InlineData("Loki (Alternate Art) (Gold)", "Alternate Art · Gold")]
    [InlineData("Sabo (P-105)", "Normale")] // le numéro entre parenthèses n'est pas une version
    [InlineData("Sabo (P-105) (SP)", "SP")]
    public void Le_nom_de_version_vient_des_parentheses_du_produit(string nomProduit, string version)
    {
        Assert.Equal(version, AnalyseOnePiece.LibelleVersion(nomProduit));
    }

    [Fact]
    public void Les_versions_tcgplayer_portent_leur_nom_et_leur_image_agrandie()
    {
        // Carte réelle OP18-031 : trois illustrations pour un même numéro.
        const string produits = """
            {"results":[
              {"productId":712892,"name":"Nico Robin","imageUrl":"https://cdn.exemple.test/712892_200w.jpg","extendedData":[{"name":"Number","value":"OP18-031"}]},
              {"productId":712893,"name":"Nico Robin (Manga)","imageUrl":"https://cdn.exemple.test/712893_200w.jpg","extendedData":[{"name":"Number","value":"OP18-031"}]},
              {"productId":735273,"name":"Nico Robin (Alternate Art)","imageUrl":"https://cdn.exemple.test/735273_200w.jpg","extendedData":[{"name":"Number","value":"OP18-031"}]}]}
            """;
        const string prix = """
            {"results":[
              {"productId":712892,"lowPrice":2.02,"marketPrice":3.89,"subTypeName":"Foil"},
              {"productId":712893,"lowPrice":980.5,"marketPrice":1195.04,"subTypeName":"Foil"},
              {"productId":735273,"lowPrice":36.0,"marketPrice":39.02,"subTypeName":"Foil"}]}
            """;

        var tcgplayer = AnalyseOnePiece.LireTcgplayer(produits, prix, "OP18-031", "The Dominance of God");

        Assert.Equal(["Manga", "Alternate Art", "Normale"], tcgplayer.Cotes.Select(c => c.LibelleVersion));
        Assert.Equal(["712893", "735273", "712892"], tcgplayer.Cotes.Select(c => c.CleVersion));
        Assert.Equal("https://cdn.exemple.test/712893_400w.jpg", tcgplayer.Cotes[0].UrlImageVersion);
        // L'image de la fiche est celle de la version retenue par défaut, pas celle d'une autre.
        Assert.Equal("https://cdn.exemple.test/712893_400w.jpg", tcgplayer.UrlImage);

        Cote Cardmarket(decimal tendance) => new() { Source = SourceCote.Cardmarket, PrixMarche = tendance, Libelle = "Version" };
        List<Cote> cardmarket = [Cardmarket(950.7m), Cardmarket(1.55m), Cardmarket(14.78m)];
        AnalyseOnePiece.ApparierCardmarket(cardmarket, tcgplayer.Cotes);

        Assert.Equal(["Manga", "Normale", "Alternate Art"], cardmarket.Select(c => c.LibelleVersion));
        Assert.Equal("712893", cardmarket[0].CleVersion);
        Assert.Contains("Manga", cardmarket[0].Libelle);

        // Nombre de versions différent : aucun appariement, plutôt qu'un appariement faux.
        List<Cote> incomplet = [Cardmarket(1.55m), Cardmarket(950.7m)];
        AnalyseOnePiece.ApparierCardmarket(incomplet, tcgplayer.Cotes);
        Assert.All(incomplet, c => Assert.Null(c.CleVersion));
    }

    [Fact]
    public void Le_taux_de_change_est_lu_dans_la_reponse()
    {
        Assert.Equal(0.91116m, ServiceTauxChange.LireTaux("""{"amount":1.0,"base":"USD","date":"2026-11-26","rates":{"EUR":0.91116}}"""));
        Assert.Null(ServiceTauxChange.LireTaux("""{"message":"not found"}"""));
    }
}
