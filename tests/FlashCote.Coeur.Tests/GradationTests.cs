using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Tests;

public class GradationTests
{
    private static Article Dracaufeu(string societe = "PSA", string note = "10", string certificat = "") => new()
    {
        Jeu = Jeu.Pokemon,
        Nom = "Dracaufeu ex",
        Numero = "199/165",
        Extension = "Écarlate et Violet 151",
        Langue = "Français",
        SocieteGradation = societe,
        NoteGradation = note,
        NumeroCertification = certificat,
    };

    [Fact]
    public void L_etiquette_lue_par_l_ia_est_reportee_et_la_societe_normalisee()
    {
        const string sortie = """
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"nom":"Dracaufeu ex","nom_latin":null,"numero":"199/165","extension":null,"langue":"Français",
               "gradation_societe":"Beckett","gradation_note":"9,5","gradation_certificat":"0012345678","confiance":0.9}}
            """;

        var proposition = IdentificateurClaudeCode.LireReponse(sortie)!;

        Assert.Equal(new GradationLue("BGS", "9.5", "0012345678"), proposition.Gradation);
    }

    [Fact]
    public void Une_carte_nue_n_a_pas_de_gradation()
    {
        const string sortie = """
            {"type":"result","is_error":false,"result":"",
             "structured_output":{"nom":"Pikachu","nom_latin":null,"numero":"025/165","extension":null,"langue":"Français",
               "gradation_societe":null,"gradation_note":null,"gradation_certificat":null,"confiance":0.97}}
            """;

        Assert.Null(IdentificateurClaudeCode.LireReponse(sortie)!.Gradation);
    }

    [Theory]
    [InlineData("One Piece", Jeu.OnePiece)]
    [InlineData("Pokémon", Jeu.Pokemon)]
    [InlineData("pokemon", Jeu.Pokemon)]
    [InlineData("Topps", Jeu.Topps)]
    [InlineData("autre", null)]
    [InlineData(null, null)]
    public void Le_jeu_reconnu_par_l_ia_est_lu(string? lu, Jeu? attendu) =>
        Assert.Equal(attendu, IdentificateurClaudeCode.LireJeu(lu));

    [Fact]
    public void La_recherche_ebay_remplace_le_point_du_nom_officiel()
    {
        var carte = new Article { Jeu = Jeu.OnePiece, Nom = "Edward.Newgate", Numero = "OP02-001", SocieteGradation = "Collect Aura", NoteGradation = "9.5" };

        Assert.Equal("Edward Newgate OP02-001 Collect Aura 9.5", AnalyseEbay.ConstruireRecherche(carte));
        Assert.True(AnalyseEbay.EstPertinente("Edward Newgate OP02-001 Parallel Collect Aura 9.5 Mint+", carte));
    }

    [Theory]
    [InlineData("PSA/DNA", "PSA")]
    [InlineData("Beckett Grading Services", "BGS")]
    [InlineData("cgc", "CGC")]
    [InlineData("Collect Aura", "Collect Aura")]
    [InlineData("AOG", "AOG")]
    [InlineData(" ", "")]
    public void Les_noms_de_societe_sont_ramenes_au_nom_usuel(string lue, string attendue) =>
        Assert.Equal(attendue, Gradation.NormaliserSociete(lue));

    [Fact]
    public void Le_prix_d_une_carte_gradee_ignore_le_catalogue_et_l_etat()
    {
        var reglages = new Reglages();
        var catalogue = new Cote { Source = SourceCote.Cardmarket, PrixMarche = 100m, Retenue = true };
        var ebay = new Cote { Source = SourceCote.Ebay, PrixMarche = 400m, Retenue = true };

        // Sans relevé eBay : pas de prix, et l'explication dit pourquoi.
        var sansEbay = CalculateurPrix.Calculer([catalogue], EtatCarte.Joue, reglages, 0.9m, "PSA 10");
        Assert.Null(sansEbay.PrixConseille);
        Assert.False(sansEbay.AVerifier);
        Assert.Contains("PSA 10", sansEbay.Explication);
        Assert.Contains("eBay", sansEbay.Explication);

        // Avec relevé : le prix eBay seul, sans le coefficient de l'état « Joué ».
        var avecEbay = CalculateurPrix.Calculer([catalogue, ebay], EtatCarte.Joue, reglages, 0.9m, "PSA 10");
        Assert.Equal(400m, avecEbay.PrixConseille);
        Assert.Contains("même note", avecEbay.Explication);

        // La même carte non gradée garde le calcul habituel.
        var brute = CalculateurPrix.Calculer([catalogue], EtatCarte.Joue, reglages, 0.9m);
        Assert.Equal(100m * reglages.CoefficientsEtat[EtatCarte.Joue], brute.PrixConseille);
    }

    [Fact]
    public void La_recherche_ebay_cible_la_societe_et_la_note()
    {
        Assert.Equal("Dracaufeu ex 199/165 PSA 10", AnalyseEbay.ConstruireRecherche(Dracaufeu()));
        Assert.Equal("Dracaufeu ex 199/165", AnalyseEbay.ConstruireRecherche(Dracaufeu(societe: "")));
    }

    [Theory]
    [InlineData("Dracaufeu ex 199/165 PSA 10 Gem Mint 151", true)]
    [InlineData("Carte Pokémon Dracaufeu ex 199/165 PSA10", true)]
    [InlineData("Dracaufeu ex 199/165 PSA 9 Mint", false)]
    [InlineData("Dracaufeu ex 199/165 BGS 10 Pristine", false)]
    [InlineData("Dracaufeu ex 199/165 Near Mint", false)]
    [InlineData("Lot Dracaufeu ex 199/165 PSA 10", false)]
    public void Seules_les_annonces_de_meme_societe_et_meme_note_comptent(string titre, bool retenue) =>
        Assert.Equal(retenue, AnalyseEbay.EstPertinente(titre, Dracaufeu()));

    [Theory]
    [InlineData("Dracaufeu ex 199/165 BGS 9.5 Gem Mint", true)]
    [InlineData("Dracaufeu ex 199/165 Beckett 9,5", true)]
    [InlineData("Dracaufeu ex 199/165 BGS 9", false)]
    public void Une_note_decimale_se_reconnait_avec_point_ou_virgule(string titre, bool retenue) =>
        Assert.Equal(retenue, AnalyseEbay.EstPertinente(titre, Dracaufeu("BGS", "9.5")));

    [Fact]
    public void Une_carte_non_gradee_ecarte_toujours_les_annonces_gradees()
    {
        var brute = Dracaufeu(societe: "");

        Assert.False(AnalyseEbay.EstPertinente("Dracaufeu ex 199/165 PSA 10", brute));
        Assert.True(AnalyseEbay.EstPertinente("Dracaufeu ex 199/165 Near Mint", brute));
    }

    [Fact]
    public void L_annonce_cite_la_note_et_le_certificat_a_la_place_de_l_etat()
    {
        var carte = Dracaufeu(certificat: "87654321");

        var titre = GenerateurAnnonce.Titre(carte);
        var description = GenerateurAnnonce.Description(carte);

        Assert.StartsWith("Carte Pokémon Dracaufeu ex - 199/165 - PSA 10", titre);
        Assert.DoesNotContain("Near Mint", titre);
        Assert.Contains("Carte gradée : PSA 10", description);
        Assert.Contains("Numéro de certificat : 87654321", description);
        Assert.DoesNotContain("État :", description);
    }

    [Fact]
    public void Un_titre_trop_long_garde_toujours_la_note()
    {
        var carte = Dracaufeu();
        carte.Nom = "Dracaufeu ex Illustration spéciale rare dorée holographique";
        carte.Extension = "Écarlate et Violet Évolutions Prismatiques";

        var titre = GenerateurAnnonce.Titre(carte);

        Assert.True(titre.Length <= GenerateurAnnonce.LongueurMaxTitre, titre);
        Assert.Contains("PSA 10", titre);
    }

    [Fact]
    public void L_export_ebay_utilise_la_condition_gradee()
    {
        var gradee = Dracaufeu();
        gradee.Id = 1;
        gradee.Titre = "Dracaufeu PSA 10";
        gradee.PrixRetenu = 400m;
        var brute = Dracaufeu(societe: "");
        brute.Id = 2;
        brute.Titre = "Dracaufeu";
        brute.PrixRetenu = 40m;

        var lignes = ExportEbay.Generer([gradee, brute], "183454").Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        Assert.Contains(",2750,", lignes[2]);
        Assert.Contains(",4000,", lignes[3]);
    }
}
