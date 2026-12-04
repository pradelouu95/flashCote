using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Tests;

public class NumismatiqueTests
{
    private static Article Bastille(string qualite = "", EtatCarte etat = EtatCarte.Excellent) => new()
    {
        Jeu = Jeu.Numismatique,
        Nom = "10 francs Génie de la Bastille",
        Numero = "1988",
        Extension = "France",
        Version = qualite,
        Etat = etat,
    };

    [Theory]
    [InlineData(EtatCarte.Neuf, "FDC (fleur de coin)")]
    [InlineData(EtatCarte.QuasiNeuf, "SPL (splendide)")]
    [InlineData(EtatCarte.Excellent, "SUP (superbe)")]
    [InlineData(EtatCarte.Bon, "TTB (très très beau)")]
    [InlineData(EtatCarte.Joue, "TB (très beau)")]
    [InlineData(EtatCarte.Abime, "B (beau)")]
    public void L_etat_d_une_piece_suit_l_echelle_francaise(EtatCarte etat, string attendu) =>
        Assert.Equal(attendu, etat.NomPiece());

    [Fact]
    public void L_annonce_d_une_piece_dit_l_annee_le_pays_la_qualite_et_l_etat()
    {
        var piece = Bastille("BE");

        Assert.Equal("Pièce 10 francs Génie de la Bastille - 1988 - BE - France - SUP", GenerateurAnnonce.Titre(piece));
        var description = GenerateurAnnonce.Description(piece);
        Assert.StartsWith("Pièce de monnaie : 10 francs Génie de la Bastille", description);
        Assert.Contains("Pays : France", description);
        Assert.Contains("Année : 1988", description);
        Assert.Contains("Qualité de frappe : BE (belle épreuve)", description);
        Assert.Contains("État : SUP (superbe)", description);
        Assert.DoesNotContain("Langue", description);
        Assert.DoesNotContain("carte", description, StringComparison.OrdinalIgnoreCase);

        Assert.Equal("Pièces de monnaie", GenerateurAnnonce.ChampsVinted(piece).Categorie);
    }

    [Fact]
    public void Un_titre_trop_long_perd_le_pays_puis_l_etat_jamais_l_annee_ni_la_note()
    {
        var piece = new Article
        {
            Jeu = Jeu.Numismatique,
            Nom = "2 euros commémorative Jeux olympiques de Paris Hercule",
            Numero = "2024",
            Extension = "France",
            Version = "BU",
            Etat = EtatCarte.QuasiNeuf,
        };
        Assert.Equal("Pièce 2 euros commémorative Jeux olympiques de Paris Hercule - 2024 - BU - SPL", GenerateurAnnonce.Titre(piece));

        piece.SocieteGradation = "PCGS";
        piece.NoteGradation = "MS 69";
        var titre = GenerateurAnnonce.Titre(piece);
        Assert.True(titre.Length <= GenerateurAnnonce.LongueurMaxTitre, titre);
        Assert.EndsWith(" - 2024 - PCGS MS 69", titre);
        Assert.Contains("Pièce gradée : PCGS MS 69", GenerateurAnnonce.Description(piece));
    }

    [Theory]
    [InlineData("pièce de monnaie", Jeu.Numismatique)]
    [InlineData("Pièce", Jeu.Numismatique)]
    [InlineData("One Piece", Jeu.OnePiece)]
    [InlineData("Topps", Jeu.Topps)]
    public void L_ia_reconnait_une_piece_sans_la_confondre_avec_one_piece(string lu, Jeu attendu) =>
        Assert.Equal(attendu, IdentificateurClaudeCode.LireJeu(lu));

    [Fact]
    public void La_lecture_d_une_piece_gradee_est_reportee()
    {
        const string sortie = """
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"jeu":"pièce de monnaie","nature":null,"nom":"1 dollar Morgan argent","nom_latin":null,"numero":"1921 D",
               "numerotation":null,"parallele":null,"premiere_edition":false,"extension":"États-Unis","langue":null,
               "gradation_societe":"PCGS","gradation_note":"MS 64","gradation_certificat":"12345678","confiance":0.9}}
            """;

        var lue = IdentificateurClaudeCode.LireReponse(sortie)!;
        Assert.Equal(Jeu.Numismatique, lue.JeuLu);
        Assert.Equal("1921 D", lue.Numero);
        Assert.Equal("États-Unis", lue.Extension);
        Assert.Equal(new GradationLue("PCGS", "MS 64", "12345678"), lue.Gradation);
        Assert.Equal("NGC", Gradation.NormaliserSociete("NGC"));
    }

    [Fact]
    public void Une_piece_vue_avec_la_consigne_des_cartes_garde_son_genre()
    {
        const string sortie = """
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"jeu":"pièce de monnaie","nature":null,"nom":null,"nom_latin":null,"numero":null,
               "numerotation":null,"parallele":null,"premiere_edition":false,"extension":null,"langue":null,
               "gradation_societe":null,"gradation_note":null,"gradation_certificat":null,"confiance":0}}
            """;

        var lue = IdentificateurClaudeCode.LireReponse(sortie)!;
        Assert.Equal(Jeu.Numismatique, lue.JeuLu);
        Assert.Equal("", lue.Nom);

        // Une carte illisible, elle, ne donne rien.
        Assert.Null(IdentificateurClaudeCode.LireReponse(sortie.Replace("pièce de monnaie", "autre")));
    }

    [Theory]
    [InlineData("10 Francs Génie de la Bastille 1988 France SUP", "", true)]
    [InlineData("Pièce 10 francs génie bastille 1988 TTB", "", true)]
    [InlineData("10 Francs Génie de la Bastille 1989", "", false)]
    [InlineData("1 Franc Génie de la Bastille 1988", "", false)]
    [InlineData("10 Francs Génie de la Bastille 1988 BE", "", false)]
    [InlineData("10 Francs Génie de la Bastille 1988 BE belle épreuve", "BE", true)]
    [InlineData("10 Francs Génie de la Bastille 1988 SUP", "BE", false)]
    [InlineData("Lot 10 Francs Génie de la Bastille 1988", "", false)]
    [InlineData("10 Francs Génie de la Bastille 1988 PCGS MS65", "", false)]
    public void Le_releve_ebay_d_une_piece_veut_la_meme_valeur_la_meme_annee_et_la_meme_qualite(string titre, string qualite, bool pertinente) =>
        Assert.Equal(pertinente, AnalyseEbay.EstPertinente(titre, Bastille(qualite)));

    [Fact]
    public void Le_releve_ebay_d_une_piece_gradee_lit_la_note_sous_toutes_ses_formes()
    {
        var piece = Bastille();
        piece.SocieteGradation = "PCGS";
        piece.NoteGradation = "MS 65";

        Assert.Equal("10 francs Génie de la Bastille 1988 PCGS MS 65", AnalyseEbay.ConstruireRecherche(piece));
        Assert.True(AnalyseEbay.EstPertinente("10 Francs Génie de la Bastille 1988 PCGS MS65", piece));
        Assert.True(AnalyseEbay.EstPertinente("10 Francs Génie de la Bastille 1988 PCGS MS-65", piece));
        Assert.False(AnalyseEbay.EstPertinente("10 Francs Génie de la Bastille 1988 PCGS MS64", piece));
        Assert.False(AnalyseEbay.EstPertinente("10 Francs Génie de la Bastille 1988 NGC MS65", piece));
    }

    [Fact]
    public void Les_pieces_ne_s_exportent_qu_avec_leur_categorie()
    {
        var piece = Bastille();
        piece.Id = 4;
        piece.Titre = GenerateurAnnonce.Titre(piece);
        piece.PrixRetenu = 12m;
        var carte = new Article { Id = 5, Jeu = Jeu.Topps, Nom = "Mbappé", Titre = "Carte Topps Mbappé", PrixRetenu = 3m };

        var sansCategorie = ExportEbay.Generer([piece, carte], "183454").Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(3, sansCategorie.Length);
        Assert.StartsWith("Draft,CARTE-5,183454,", sansCategorie[2]);

        var lignes = ExportEbay.Generer([piece, carte], "183454", "999").Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lignes.Length);
        Assert.StartsWith("Draft,PIECE-4,999,", lignes[2]);
        Assert.Contains(",12.00,1,,,", lignes[2]);
    }
}
