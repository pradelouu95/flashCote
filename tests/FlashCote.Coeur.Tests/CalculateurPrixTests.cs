using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;

namespace FlashCote.Coeur.Tests;

public class CalculateurPrixTests
{
    private static Cote Cote(SourceCote source, decimal prix, string devise = "EUR", bool retenue = true) =>
        new() { Source = source, PrixMarche = prix, Devise = devise, Retenue = retenue };

    [Fact]
    public void Moyenne_ponderee_convertit_les_dollars_en_euros()
    {
        // Cardmarket 10 € (poids 0,7) ; TCGplayer 12 $ à 0,90 = 10,80 € (poids 0,3).
        var resultat = CalculateurPrix.Calculer(
            [Cote(SourceCote.Cardmarket, 10m), Cote(SourceCote.Tcgplayer, 12m, "USD")],
            EtatCarte.QuasiNeuf, new Reglages(), tauxUsdEur: 0.90m);

        Assert.Equal(10.24m, resultat.PrixConseille);
        Assert.False(resultat.AVerifier);
        Assert.Equal(2, resultat.ParSource.Count);
    }

    [Fact]
    public void Les_cotes_non_retenues_sont_ignorees()
    {
        var resultat = CalculateurPrix.Calculer(
            [Cote(SourceCote.Cardmarket, 10m), Cote(SourceCote.Cardmarket, 500m, retenue: false)],
            EtatCarte.QuasiNeuf, new Reglages(), 0.90m);

        Assert.Equal(10m, resultat.PrixConseille);
    }

    [Fact]
    public void L_etat_reduit_le_prix()
    {
        var resultat = CalculateurPrix.Calculer([Cote(SourceCote.Cardmarket, 20m)], EtatCarte.Joue, new Reglages(), 0.90m);

        Assert.Equal(10m, resultat.PrixConseille);
    }

    [Fact]
    public void Le_prix_ne_descend_pas_sous_le_minimum()
    {
        var resultat = CalculateurPrix.Calculer([Cote(SourceCote.Cardmarket, 0.17m)], EtatCarte.QuasiNeuf, new Reglages(), 0.90m);

        Assert.Equal(1.00m, resultat.PrixConseille);
    }

    [Fact]
    public void Un_ecart_important_entre_sources_est_signale()
    {
        var resultat = CalculateurPrix.Calculer(
            [Cote(SourceCote.Cardmarket, 2m), Cote(SourceCote.Tcgplayer, 300m, "USD")],
            EtatCarte.QuasiNeuf, new Reglages(), 0.90m);

        Assert.True(resultat.AVerifier);
        Assert.Contains("Écart", resultat.Explication);
    }

    [Fact]
    public void Sans_cote_retenue_aucun_prix_n_est_propose()
    {
        var resultat = CalculateurPrix.Calculer(
            [Cote(SourceCote.Cardmarket, 10m, retenue: false)], EtatCarte.QuasiNeuf, new Reglages(), 0.90m);

        Assert.Null(resultat.PrixConseille);
        Assert.True(resultat.AVerifier);
    }

    [Fact]
    public void Une_carte_sans_aucune_cote_n_est_pas_signalee_a_verifier()
    {
        var resultat = CalculateurPrix.Calculer([], EtatCarte.QuasiNeuf, new Reglages(), 0.90m);

        Assert.Null(resultat.PrixConseille);
        Assert.False(resultat.AVerifier);
        Assert.Contains("saisissez le prix", resultat.Explication);
    }

    [Fact]
    public void Une_source_de_poids_nul_seule_presente_donne_quand_meme_un_prix()
    {
        var reglages = new Reglages { PoidsSources = new() { [SourceCote.Cardmarket] = 1m, [SourceCote.Tcgplayer] = 0m } };

        var resultat = CalculateurPrix.Calculer([Cote(SourceCote.Tcgplayer, 10m, "USD")], EtatCarte.QuasiNeuf, reglages, 0.90m);

        Assert.Equal(9m, resultat.PrixConseille);
    }
}
