using FlashCote.Coeur.Identification;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlashCote.Coeur.Tests;

public class IdentificationTests
{
    [Fact]
    public void La_reponse_structuree_de_claude_code_est_lue()
    {
        const string sortie = """
            {"type":"result","subtype":"success","is_error":false,"duration_ms":8123,"result":"",
             "structured_output":{"nom":" Pikachu ","numero":"025/165","extension":null,"langue":"Français","confiance":0.97}}
            """;

        var proposition = IdentificateurClaudeCode.LireReponse(sortie);

        Assert.Equal(new PropositionIdentification("Pikachu", "025/165", null, "Français", 0.97), proposition);
    }

    [Fact]
    public void Une_reponse_en_texte_entoure_de_phrases_est_lue_quand_meme()
    {
        const string sortie = """
            {"type":"result","is_error":false,"result":"Voici la carte :\n{\"nom\":\"Roronoa Zoro\",\"numero\":\"OP01-001\",\"extension\":\"Romance Dawn\",\"langue\":\"Anglais\",\"confiance\":1.4}\nBonne vente."}
            """;

        var proposition = IdentificateurClaudeCode.LireReponse(sortie);

        Assert.Equal(new PropositionIdentification("Roronoa Zoro", "OP01-001", "Romance Dawn", "Anglais", 1.0), proposition);
    }

    [Fact]
    public void Une_carte_illisible_ne_donne_aucune_proposition()
    {
        const string sortie = """{"is_error":false,"structured_output":{"nom":null,"numero":null,"extension":null,"langue":null,"confiance":0}}""";

        Assert.Null(IdentificateurClaudeCode.LireReponse(sortie));
    }

    [Theory]
    [InlineData("""{"is_error":true,"result":"Invalid API key · Please run /login"}""", "claude auth login")]
    [InlineData("""{"is_error":true,"result":"Usage limit reached"}""", "quota")]
    [InlineData("""{"is_error":false,"result":"Je ne peux pas lire ce fichier."}""", "exploitable")]
    [InlineData("ceci n'est pas du JSON", "illisible")]
    public void Une_erreur_de_claude_code_donne_un_message_comprehensible(string sortie, string attendu)
    {
        var erreur = Assert.Throws<IdentificationException>(() => IdentificateurClaudeCode.LireReponse(sortie));

        Assert.Contains(attendu, erreur.Message);
    }

    [Fact]
    public void Le_choix_de_version_renvoie_la_cle_de_la_version_designee()
    {
        List<ImageVersion> candidates = [new("712892", "Normale", "a.jpg"), new("735273", "Alternate Art", "b.jpg"), new("712893", "Manga", "c.jpg")];

        var choix = IdentificateurClaudeCode.LireChoixVersion("""{"is_error":false,"structured_output":{"version":3,"confiance":0.95}}""", candidates);
        var aucune = IdentificateurClaudeCode.LireChoixVersion("""{"is_error":false,"structured_output":{"version":null,"confiance":0.2}}""", candidates);
        var horsListe = IdentificateurClaudeCode.LireChoixVersion("""{"is_error":false,"structured_output":{"version":7,"confiance":0.9}}""", candidates);

        Assert.Equal(new ChoixVersion("712893", 0.95), choix);
        Assert.Null(aucune);
        Assert.Null(horsListe);
    }

    /// <summary>
    /// Appel réel : l'IA doit retrouver la version « Manga » de la carte OP18-031 parmi ses trois
    /// illustrations. Par défaut la « photo » est l'image de catalogue ; pour essayer une vraie
    /// photo, donner son chemin dans la variable <c>ANNONCES_PHOTO_MANGA</c>.
    /// </summary>
    [Fact]
    [Trait("Categorie", "IA")]
    public async Task Claude_code_retrouve_la_version_manga_parmi_trois_illustrations()
    {
        var dossier = Path.Combine(Path.GetTempPath(), $"annonces-versions-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path.Combine(dossier, "references"));
        try
        {
            using var http = new HttpClient();
            async Task<string> Telecharger(string produit, string chemin)
            {
                await File.WriteAllBytesAsync(chemin, await http.GetByteArrayAsync($"https://tcgplayer-cdn.tcgplayer.com/product/{produit}_in_1000x1000.jpg"));
                return chemin;
            }

            List<ImageVersion> candidates =
            [
                new("712892", "Normale", await Telecharger("712892", Path.Combine(dossier, "references", "712892.jpg"))),
                new("735273", "Alternate Art", await Telecharger("735273", Path.Combine(dossier, "references", "735273.jpg"))),
                new("712893", "Manga", await Telecharger("712893", Path.Combine(dossier, "references", "712893.jpg"))),
            ];
            var photo = Environment.GetEnvironmentVariable("ANNONCES_PHOTO_MANGA") is { Length: > 0 } reelle && File.Exists(reelle)
                ? reelle
                : await Telecharger("712893", Path.Combine(dossier, "photo.jpg"));

            var identificateur = new IdentificateurClaudeCode(new Reglages(), NullLogger<IdentificateurClaudeCode>.Instance);
            var choix = await identificateur.ChoisirVersionAsync([photo], candidates, CancellationToken.None);

            Assert.NotNull(choix);
            Assert.Equal("712893", choix.Cle);
        }
        finally
        {
            Directory.Delete(dossier, recursive: true);
        }
    }

    [Fact]
    public void La_consommation_rapportee_par_claude_code_est_lue()
    {
        // Forme relevée sur un appel réel du 27/11/2026 (valeurs d'une identification avec Sonnet).
        const string sortie = """
            {"type":"result","is_error":false,"num_turns":3,"total_cost_usd":0.0266585,
             "usage":{"input_tokens":4,"cache_creation_input_tokens":3200,"cache_read_input_tokens":6267,"output_tokens":370},
             "structured_output":{"nom":"Sabo","numero":"P-105","extension":null,"langue":"Japonais","confiance":0.9}}
            """;

        var consommation = IdentificateurClaudeCode.LireConsommation(sortie)!;

        Assert.Equal(new ConsommationIa(4, 9467, 370, 3, 0.0266585m), consommation);
        Assert.Equal(9841, consommation.JetonsTotal);
        Assert.Null(IdentificateurClaudeCode.LireConsommation("""{"is_error":false,"result":"sans consommation"}"""));
        Assert.Null(IdentificateurClaudeCode.LireConsommation("pas du JSON"));
    }

    [Fact]
    public void L_etat_du_compte_claude_code_est_lu()
    {
        var connecte = ServiceCompteClaudeCode.LireEtat("""{"loggedIn":true,"authMethod":"claude.ai","email":"moi@exemple.test","subscriptionType":"max"}""");
        var deconnecte = ServiceCompteClaudeCode.LireEtat("""{"loggedIn":false,"authMethod":"none"}""");
        var illisible = ServiceCompteClaudeCode.LireEtat("erreur inattendue");

        Assert.Equal(new EtatCompteClaude(true, true, "moi@exemple.test", "max"), connecte);
        Assert.Equal("Connecté : moi@exemple.test (abonnement max)", connecte.Affichage);
        Assert.Equal(new EtatCompteClaude(true, false, null, null), deconnecte);
        Assert.Equal("Aucun compte connecté.", deconnecte.Affichage);
        Assert.False(illisible.Connecte);
        Assert.Equal("Claude Code est introuvable sur ce poste.", new EtatCompteClaude(false, false, null, null).Affichage);
    }

    [Fact]
    public void Les_reglages_enregistres_sont_relus_a_l_identique()
    {
        var chemin = Path.Combine(Path.GetTempPath(), $"annonces-reglages-{Guid.NewGuid():N}", "reglages.json");
        try
        {
            var reglages = MagasinReglages.Charger(chemin);
            Assert.Equal("sonnet", reglages.Ia.Modele);

            reglages.Ia.Modele = "opus";
            reglages.Ia.DossierConnexion = @"C:\exemple\claude";
            reglages.PoidsSources[SourceCote.Tcgplayer] = 0.1m;
            reglages.CoefficientsEtat[EtatCarte.Joue] = 0.45m;
            MagasinReglages.Enregistrer(chemin, reglages);

            var relus = MagasinReglages.Charger(chemin);
            Assert.Equal("opus", relus.Ia.Modele);
            Assert.Equal(@"C:\exemple\claude", relus.Ia.DossierConnexion);
            Assert.Equal(0.1m, relus.PoidsSources[SourceCote.Tcgplayer]);
            Assert.Equal(0.45m, relus.CoefficientsEtat[EtatCarte.Joue]);
            Assert.Equal(0.7m, relus.PoidsSources[SourceCote.Cardmarket]);
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(chemin)!, recursive: true);
        }
    }

    [Fact]
    public async Task Sans_photo_existante_l_identification_est_refusee_sans_appeler_l_ia()
    {
        var identificateur = new IdentificateurClaudeCode(new Reglages(), NullLogger<IdentificateurClaudeCode>.Instance);

        var erreur = await Assert.ThrowsAsync<IdentificationException>(
            () => identificateur.IdentifierAsync(Jeu.Pokemon, ["Z:\\inexistant.jpg"], CancellationToken.None));

        Assert.Contains("photo", erreur.Message);
    }

    /// <summary>
    /// Appel réel à Claude Code : consomme l'abonnement connecté sur le poste, donc hors des tests
    /// courants. À lancer exprès : <c>dotnet test --filter "Categorie=IA"</c>.
    /// L'image vient du catalogue : c'est un scan net, plus facile qu'une photo au téléphone.
    /// </summary>
    [Theory]
    [Trait("Categorie", "IA")]
    [InlineData(Jeu.Pokemon, "https://assets.tcgdex.net/fr/sv/sv03.5/025/high.png", "Pikachu", "025/165")]
    public async Task Claude_code_lit_le_nom_et_le_numero_d_une_carte_connue(Jeu jeu, string urlImage, string nom, string numero)
    {
        var dossier = Path.Combine(Path.GetTempPath(), $"annonces-ia-{Guid.NewGuid():N}");
        Directory.CreateDirectory(dossier);
        try
        {
            var photo = Path.Combine(dossier, "carte.png");
            using (var http = new HttpClient())
            {
                await File.WriteAllBytesAsync(photo, await http.GetByteArrayAsync(urlImage));
            }

            var identificateur = new IdentificateurClaudeCode(new Reglages(), NullLogger<IdentificateurClaudeCode>.Instance);
            var proposition = await identificateur.IdentifierAsync(jeu, [photo], CancellationToken.None);

            Assert.NotNull(proposition);
            Assert.Equal(nom, proposition.Nom);
            Assert.Equal(numero, proposition.Numero);
            Assert.Equal("Français", proposition.Langue);
            Assert.InRange(proposition.Confiance, 0.8, 1.0);
        }
        finally
        {
            Directory.Delete(dossier, recursive: true);
        }
    }
}
