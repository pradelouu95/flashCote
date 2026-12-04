using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Catalogue;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Tests;

public class ProduitsScellesTests
{
    // Extraits réels des fichiers Cardmarket (Pokémon), réduits à quelques produits.
    private const string Produits = """
        {"version":1,"createdAt":"2026-11-27T02:00:00+0100","products":[
          {"idProduct":719691,"name":"151 Elite Trainer Box","idCategory":1,"categoryName":"Pokémon Elite Trainer Boxes","idExpansion":5402},
          {"idProduct":719693,"name":"151 Pokémon Center Elite Trainer Box","idCategory":1,"categoryName":"Pokémon Elite Trainer Boxes","idExpansion":5402},
          {"idProduct":719694,"name":"151 Booster","idCategory":2,"categoryName":"Pokémon Booster","idExpansion":5402},
          {"idProduct":718514,"name":"Pokémon Card 151 Booster Box","idCategory":3,"categoryName":"Pokémon Display","idExpansion":5401}]}
        """;

    private const string Cotes = """
        {"version":1,"createdAt":"2026-11-27T02:00:00+0100","priceGuides":[
          {"idProduct":719691,"avg":379.9,"low":320,"trend":370.34},
          {"idProduct":719693,"avg":1080,"low":950,"trend":1141.42},
          {"idProduct":719694,"avg":25.21,"low":17.88,"trend":23.98},
          {"idProduct":1,"avg":2,"low":1,"trend":2}]}
        """;

    private static Article Etb(int quantite = 1) => new()
    {
        Jeu = Jeu.Pokemon,
        Nature = NatureArticle.ProduitScelle,
        Nom = "151 Elite Trainer Box",
        Extension = "Elite Trainer Box",
        Langue = "Anglais",
        Quantite = quantite,
    };

    [Fact]
    public void Les_produits_et_leurs_cotes_sont_lus_sans_les_cartes()
    {
        var produits = AnalyseScelle.LireProduits(Produits);
        var (cotes, miseAJour) = AnalyseScelle.LireCotes(Cotes, produits.Select(p => p.Id).ToHashSet());

        Assert.Equal(4, produits.Count);
        Assert.Equal(3, cotes.Count);
        Assert.False(cotes.ContainsKey(1));
        Assert.Equal(370.34m, cotes[719691].Tendance);
        Assert.Equal(320m, cotes[719691].Bas);
        Assert.NotNull(miseAJour);
    }

    [Fact]
    public void La_recherche_veut_tous_les_mots_et_met_le_nom_le_plus_proche_d_abord()
    {
        var produits = AnalyseScelle.LireProduits(Produits);
        var (cotes, _) = AnalyseScelle.LireCotes(Cotes, produits.Select(p => p.Id).ToHashSet());

        var etb = AnalyseScelle.Rechercher(produits, cotes, "151 elite trainer box").Select(p => p.Id).ToList();

        Assert.Equal([719691, 719693], etb);

        // « Pokémon » ne désigne aucun produit en particulier : il ne compte pas.
        Assert.Equal(AnalyseScelle.Rechercher(produits, cotes, "151").Select(p => p.Id), AnalyseScelle.Rechercher(produits, cotes, "pokemon 151").Select(p => p.Id));
    }

    [Fact]
    public void La_recherche_comprend_les_abreviations_et_les_noms_ecrits_autrement()
    {
        var produits = AnalyseScelle.LireProduits(Produits);
        var (cotes, _) = AnalyseScelle.LireCotes(Cotes, produits.Select(p => p.Id).ToHashSet());

        Assert.Equal(719691, AnalyseScelle.Rechercher(produits, cotes, "151 ETB").First().Id);
        Assert.Equal(718514, AnalyseScelle.Rechercher(produits, cotes, "Display 151").First().Id);

        // Nom complet tel qu'une IA le lit sur la boîte : aucun produit ne porte tous ces mots, le plus proche vient d'abord.
        Assert.Equal(719691, AnalyseScelle.Rechercher(produits, cotes, "Pokémon Scarlet & Violet 151 Elite Trainer Box").First().Id);
        Assert.Empty(AnalyseScelle.Rechercher(produits, cotes, "Paldea Evolved Booster Bundle"));
    }

    [Theory]
    [InlineData("produit scellé", true)]
    [InlineData("carte", false)]
    [InlineData(null, null)]
    public void La_nature_lue_par_l_ia_est_reportee(string? nature, bool? scelle)
    {
        var valeur = nature is null ? "null" : $"\"{nature}\"";
        var sortie = $$$"""
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"jeu":"Pokémon","nature":{{{valeur}}},"nom":"151 Elite Trainer Box","nom_latin":null,"numero":null,
               "numerotation":null,"parallele":null,"extension":"151","langue":"Anglais",
               "gradation_societe":null,"gradation_note":null,"gradation_certificat":null,"confiance":0.9}}
            """;

        Assert.Equal(scelle, IdentificateurClaudeCode.LireReponse(sortie)!.ProduitScelle);
    }

    [Theory]
    [InlineData("Pokémon Elite Trainer Boxes", "Elite Trainer Box")]
    [InlineData("One Piece Booster Boxes", "Display")]
    [InlineData("Pokémon Display", "Display")]
    [InlineData("Pokémon Booster", "Booster")]
    [InlineData("Pokémon Tins", "Pokébox (tin)")]
    [InlineData("Pokémon Box Set", "Coffret")]
    [InlineData("One Piece Preconstructed Decks", "Deck")]
    public void La_categorie_cardmarket_donne_un_type_en_francais(string categorie, string type) =>
        Assert.Equal(type, AnalyseScelle.TypeProduit(categorie));

    [Fact]
    public void Un_produit_scelle_n_a_pas_de_coefficient_d_etat_quand_on_le_calcule_comme_neuf()
    {
        var cote = new Cote { Source = SourceCote.Cardmarket, PrixMarche = 370.34m, Retenue = true };

        Assert.Equal(370.34m, CalculateurPrix.Calculer([cote], EtatCarte.Neuf, new Reglages(), 0.9m).PrixConseille);
    }

    [Fact]
    public void L_annonce_dit_neuf_scelle_et_la_quantite()
    {
        var produit = Etb(quantite: 3);

        var titre = GenerateurAnnonce.Titre(produit);
        var description = GenerateurAnnonce.Description(produit);
        var vinted = GenerateurAnnonce.ChampsVinted(produit);

        Assert.Equal("Pokémon 151 Elite Trainer Box - Anglais - Neuf scellé", titre);
        Assert.Contains("Produit Pokémon neuf et scellé : 151 Elite Trainer Box", description);
        Assert.Contains("Type : Elite Trainer Box", description);
        Assert.Contains("Quantité disponible : 3", description);
        Assert.DoesNotContain("Numéro", description);
        Assert.Equal("Neuf avec étiquette", vinted.Etat);
    }

    [Fact]
    public void Le_jeu_n_est_pas_repete_quand_le_nom_le_contient()
    {
        var produit = Etb();
        produit.Nom = "Pokémon Card 151 Booster Box";

        Assert.StartsWith("Pokémon Card 151 Booster Box - ", GenerateurAnnonce.Titre(produit));
    }

    [Fact]
    public void Une_carte_en_plusieurs_exemplaires_le_dit_dans_sa_description()
    {
        var carte = new Article { Jeu = Jeu.Pokemon, Nom = "Pikachu", Numero = "025/165", Quantite = 4 };

        Assert.Contains("Quantité disponible : 4 exemplaires identiques", GenerateurAnnonce.Description(carte));
        Assert.DoesNotContain("Quantité", GenerateurAnnonce.Description(new Article { Jeu = Jeu.Pokemon, Nom = "Pikachu" }));
    }

    [Fact]
    public void L_export_ebay_porte_la_quantite_et_l_etat_neuf()
    {
        var produit = Etb(quantite: 3);
        produit.Id = 7;
        produit.Titre = "Pokémon 151 Elite Trainer Box - Anglais - Neuf scellé";
        produit.PrixRetenu = 360m;

        var ligne = ExportEbay.Generer([produit], "183454").Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries)[2];

        Assert.Contains(",360.00,3,,1000,", ligne);
    }

    [Fact]
    public void Le_releve_ebay_d_un_produit_scelle_veut_tout_le_nom_et_un_produit_intact()
    {
        var produit = Etb();
        var nonAnglais = new Article { Jeu = Jeu.OnePiece, Nature = NatureArticle.ProduitScelle, Nom = "Paramount War Booster Box (Non-English)" };

        Assert.Equal("Pokémon 151 Elite Trainer Box", AnalyseEbay.ConstruireRecherche(produit));
        Assert.Equal("One Piece Paramount War Booster Box", AnalyseEbay.ConstruireRecherche(nonAnglais));
        Assert.True(AnalyseEbay.EstPertinente("Pokemon 151 Elite Trainer Box ETB Scellé Neuf", produit));
        Assert.False(AnalyseEbay.EstPertinente("Pokemon 151 Elite Trainer Box vide", produit));
        Assert.False(AnalyseEbay.EstPertinente("Pokemon 151 Booster Box", produit));
        Assert.False(AnalyseEbay.EstPertinente("Lot 3 Pokemon 151 Elite Trainer Box", produit));
        Assert.True(AnalyseEbay.EstPertinente("One Piece OP02 Paramount War Booster Box Japanese", nonAnglais));
    }
}
