using FlashCote.Coeur.Annonces;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Tests;

/// <summary>Modèle HTML de la description des annonces eBay.</summary>
public class ModeleDescriptionTests
{
    private static Article Carte()
    {
        var carte = new Article
        {
            Id = 7,
            Jeu = Jeu.Pokemon,
            Nom = "Dracaufeu",
            Numero = "006/165",
            Extension = "Écarlate et Violet 151",
            Langue = "Français",
            Etat = EtatCarte.Excellent,
            Quantite = 2,
            PrixRetenu = 12.5m,
        };
        carte.Titre = GenerateurAnnonce.Titre(carte);
        carte.Description = GenerateurAnnonce.Description(carte);
        return carte;
    }

    [Fact]
    public void Les_champs_du_modele_sont_remplaces_par_les_valeurs_de_la_carte()
    {
        const string modele = "<h1>{titre}</h1><p>{jeu} | {nom} | {numero} | {extension} | {langue} | {etat} | {quantite} | {prix} | [{version}]</p>";

        var html = ModeleDescription.Appliquer(modele, Carte());

        Assert.StartsWith("<h1>Carte Pokémon Dracaufeu - 006/165 - ", html);
        Assert.Contains("<p>Pokémon | Dracaufeu | 006/165 | Écarlate et Violet 151 | Français | Excellent | 2 | 12,50 € | []</p>", html);
    }

    [Fact]
    public void La_zone_de_description_met_en_tableau_les_lignes_libelle_valeur()
    {
        var html = ModeleDescription.Appliquer("<div>{description}</div>", Carte());

        // Première phrase en paragraphe, champs en tableau, phrases de fin en paragraphe.
        Assert.StartsWith("<div><p style=\"margin:0 0 12px 0\">Carte Pokémon à l&#39;unité : Dracaufeu</p><table", html);
        Assert.Contains(">Extension</td><td style=\"padding:4px 0\">Écarlate et Violet 151</td></tr>", html);
        Assert.Contains(">Numéro</td><td style=\"padding:4px 0\">006/165</td></tr>", html);
        Assert.Contains(">État</td><td style=\"padding:4px 0\">Excellent</td></tr></table><p", html);
        Assert.Contains("consulter pour juger de son état.<br>Envoi soigné sous pochette et protection rigide.</p></div>", html);
    }

    [Fact]
    public void Les_valeurs_sont_protegees_et_un_champ_inconnu_reste_visible()
    {
        var carte = Carte();
        carte.Titre = "Carte <rare> & \"signée\"";
        carte.Description = "Texte <b>libre</b> de l'utilisateur";

        var html = ModeleDescription.Appliquer("<h1>{titre}</h1>{description}{inconnu}{TITRE}<style>p{margin:0}</style>", carte);

        Assert.Contains("<h1>Carte &lt;rare&gt; &amp; &quot;signée&quot;</h1>", html);
        Assert.Contains("Texte &lt;b&gt;libre&lt;/b&gt; de l&#39;utilisateur", html);
        Assert.Contains("{inconnu}", html);

        // Les champs se lisent sans tenir compte de la casse ; une règle CSS n'est pas prise pour un champ.
        Assert.Contains("{inconnu}Carte &lt;rare&gt;", html);
        Assert.EndsWith("<style>p{margin:0}</style>", html);
    }

    [Fact]
    public void L_etat_suit_la_nature_de_l_article()
    {
        var gradee = Carte();
        gradee.SocieteGradation = "PSA";
        gradee.NoteGradation = "10";
        var scelle = Carte();
        scelle.Nature = NatureArticle.ProduitScelle;
        var piece = Carte();
        piece.Jeu = Jeu.Numismatique;

        Assert.Equal("PSA 10", ModeleDescription.Appliquer("{etat}", gradee));
        Assert.Equal("Neuf, scellé", ModeleDescription.Appliquer("{etat}", scelle));
        Assert.Equal("SUP (superbe)|", ModeleDescription.Appliquer("{etat}|{langue}", piece));
    }

    [Fact]
    public void L_export_ebay_envoie_le_modele_rempli_sur_une_seule_ligne()
    {
        var vente = new ReglagesAnnonceEbay();
        Assert.Equal(ModeleDescription.ParDefaut, vente.ModeleDescription);

        var lignes = ExportEbay.Generer([Carte()], "183454", "", vente).Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        // En-tête d'information, en-tête de colonnes, une ligne pour la carte : le HTML ne coupe pas la ligne.
        Assert.Equal(3, lignes.Length);
        Assert.Contains("<h2 style=\"\"font-size:22px;", lignes[2]);
        Assert.Contains(">Carte Pokémon Dracaufeu - 006/165 - ", lignes[2]);
        Assert.Contains("<table style=", lignes[2]);
        Assert.DoesNotContain("{description}", lignes[2]);
        Assert.EndsWith(",FixedPrice,Pokémon JCC,Dracaufeu,006/165,Écarlate et Violet 151,Français,Lightly Played/Excellent (légers défauts),,,ReturnsNotAccepted,3", lignes[2]);
    }

    [Fact]
    public void Un_modele_vide_laisse_la_description_en_texte_simple()
    {
        var carte = Carte();
        carte.Description = "Ligne 1" + Environment.NewLine + "Ligne 2";

        Assert.Equal("Ligne 1<br>Ligne 2", ExportEbay.DescriptionEbay(carte, "  "));
    }
}
