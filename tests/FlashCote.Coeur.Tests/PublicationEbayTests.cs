using System.Net;
using System.Text;
using System.Text.Json;
using FlashCote.Coeur.Ebay;
using FlashCote.Coeur.Modele;
using FlashCote.Coeur.Prix;
using Microsoft.Extensions.Logging.Abstractions;

namespace FlashCote.Coeur.Tests;

/// <summary>Mise en vente directe sur eBay : annonce au format Trading, photos par l'API Media, règles de vente du compte.</summary>
public sealed class PublicationEbayTests : IDisposable
{
    private readonly string _dossier = Path.Combine(Path.GetTempPath(), $"annonces-publication-{Guid.NewGuid():N}");
    private readonly string _photo;

    public PublicationEbayTests()
    {
        Directory.CreateDirectory(_dossier);
        _photo = Path.Combine(_dossier, "recto.jpg");
        File.WriteAllBytes(_photo, [0xFF, 0xD8, 0xFF, 0xD9]);
    }

    public void Dispose() => Directory.Delete(_dossier, recursive: true);

    private Article Pikachu() => new()
    {
        Id = 42,
        Jeu = Jeu.Pokemon,
        Nom = "Pikachu",
        Numero = "025/165",
        Extension = "151",
        Langue = "Français",
        Etat = EtatCarte.Excellent,
        Titre = "Carte Pokémon Pikachu 025/165 151 & co",
        Description = "Carte en bon état.",
        PrixRetenu = 4.5m,
        Quantite = 2,
        Photos = [_photo],
    };

    private static Reglages ReglagesPrets()
    {
        var reglages = new Reglages();
        reglages.AnnonceEbay.Lieu = "Lyon, France";
        reglages.AnnonceEbay.ModeleDescription = "<p>{description}</p>";
        reglages.AnnonceEbay.RegleLivraison = new RegleVenteEbay("L1", "Lettre suivie");
        reglages.AnnonceEbay.RegleRetours = new RegleVenteEbay("R1", "Retours 30 jours");
        reglages.AnnonceEbay.ReglePaiement = new RegleVenteEbay("P1", "Paiement eBay");
        return reglages;
    }

    private static (ServicePublicationEbay Service, ServeurFactice Serveur) Creer(Reglages reglages)
    {
        var serveur = new ServeurFactice();
        var http = new HttpClient(serveur);
        var coffre = new CoffreMemoire();
        reglages.Ebay.ClesBacASable.IdentifiantApplication = "MonAppli-SBX-123";
        reglages.Ebay.ClesBacASable.NomRedirection = "Moi-MonAppli-SBX-abcd";
        var compte = new ServiceCompteEbay(http, reglages, coffre, NullLogger<ServiceCompteEbay>.Instance);
        compte.EnregistrerSecret("secret-de-test");
        coffre.Ecrire("ebay.bac-a-sable.jetons", JsonSerializer.Serialize(
            new JetonsEbay("acces-vendeur", DateTime.UtcNow.AddHours(1), "durable-1", DateTime.UtcNow.AddMonths(12), "vendeur_test")));
        return (new ServicePublicationEbay(http, reglages, compte, NullLogger<ServicePublicationEbay>.Instance), serveur);
    }

    [Fact]
    public void Ce_qui_manque_pour_mettre_en_vente_est_dit_avant_tout_envoi()
    {
        var reglages = ReglagesPrets();
        Assert.Null(AnnonceTrading.Controler(Pikachu(), reglages));

        var sansPhoto = Pikachu();
        sansPhoto.Photos = [Path.Combine(_dossier, "absente.jpg")];
        Assert.Contains("au moins une photo", AnnonceTrading.Controler(sansPhoto, reglages));

        var sansPrix = Pikachu();
        sansPrix.PrixRetenu = null;
        Assert.Contains("un titre et un prix", AnnonceTrading.Controler(sansPrix, reglages));

        var titreLong = Pikachu();
        titreLong.Titre = new string('a', 81);
        Assert.Contains("80 caractères", AnnonceTrading.Controler(titreLong, reglages));

        var noteInconnue = Pikachu();
        noteInconnue.SocieteGradation = "PSA";
        noteInconnue.NoteGradation = "Gem";
        Assert.Contains("note de gradation", AnnonceTrading.Controler(noteInconnue, reglages));

        reglages.AnnonceEbay.Lieu = "";
        Assert.Contains("lieu de l'objet", AnnonceTrading.Controler(Pikachu(), reglages));

        reglages.AnnonceEbay.RegleLivraison = null;
        Assert.Contains("règles de livraison", AnnonceTrading.Controler(Pikachu(), reglages));
    }

    [Fact]
    public void L_annonce_d_une_carte_non_gradee_porte_etat_caracteristiques_photos_et_regles_de_vente()
    {
        var xml = AnnonceTrading.Construire("AddFixedPriceItem", Pikachu(), ReglagesPrets(), ["https://i.ebayimg.com/a.jpg", "https://i.ebayimg.com/b.jpg"]);

        Assert.StartsWith("<?xml version=\"1.0\" encoding=\"utf-8\"?><AddFixedPriceItemRequest xmlns=\"urn:ebay:apis:eBLBaseComponents\">", xml);
        Assert.Contains("<Title>Carte Pokémon Pikachu 025/165 151 &amp; co</Title>", xml);
        Assert.Contains("<Description>&lt;p&gt;", xml);
        Assert.Contains("<PrimaryCategory><CategoryID>183454</CategoryID></PrimaryCategory>", xml);
        Assert.Contains("<StartPrice>4.50</StartPrice><Quantity>2</Quantity><Country>FR</Country><Currency>EUR</Currency><Location>Lyon, France</Location>", xml);
        Assert.Contains("<ListingDuration>GTC</ListingDuration><ListingType>FixedPriceItem</ListingType><SKU>CARTE-42</SKU>", xml);
        Assert.Contains("<ConditionID>4000</ConditionID><ConditionDescriptors><ConditionDescriptor><Name>40001</Name><Value>400015</Value></ConditionDescriptor></ConditionDescriptors>", xml);
        Assert.Contains("<NameValueList><Name>Jeu</Name><Value>Pokémon JCC</Value></NameValueList>", xml);
        Assert.Contains("<NameValueList><Name>Numéro de carte</Name><Value>025/165</Value></NameValueList>", xml);
        Assert.DoesNotContain("<Name>Caractéristiques</Name>", xml);
        Assert.Contains("<PictureDetails><PictureURL>https://i.ebayimg.com/a.jpg</PictureURL><PictureURL>https://i.ebayimg.com/b.jpg</PictureURL></PictureDetails>", xml);
        Assert.Contains("<SellerShippingProfile><ShippingProfileID>L1</ShippingProfileID></SellerShippingProfile>", xml);
        Assert.Contains("<SellerReturnProfile><ReturnProfileID>R1</ReturnProfileID></SellerReturnProfile>", xml);
        Assert.Contains("<SellerPaymentProfile><PaymentProfileID>P1</PaymentProfileID></SellerPaymentProfile>", xml);
    }

    [Fact]
    public void Une_carte_gradee_un_produit_scelle_et_une_piece_ont_chacun_leur_etat()
    {
        var reglages = ReglagesPrets();

        var gradee = Pikachu();
        gradee.SocieteGradation = "PSA";
        gradee.NoteGradation = "9,5";
        gradee.NumeroCertification = "12345678";
        var xml = AnnonceTrading.Construire("AddFixedPriceItem", gradee, reglages, []);
        Assert.Contains("<ConditionID>2750</ConditionID>", xml);
        Assert.Contains("<Name>27501</Name><Value>275010</Value>", xml);
        Assert.Contains("<Name>27502</Name><Value>275021</Value>", xml);
        Assert.Contains("<Name>27503</Name><AdditionalInfo>12345678</AdditionalInfo>", xml);
        Assert.DoesNotContain("40001", xml);

        gradee.SocieteGradation = "Collect Aura";
        Assert.Contains("<Name>27501</Name><Value>2750123</Value>", AnnonceTrading.Construire("AddFixedPriceItem", gradee, reglages, []));

        var scelle = Pikachu();
        scelle.Nature = NatureArticle.ProduitScelle;
        scelle.CategorieEbay = "183456";
        xml = AnnonceTrading.Construire("AddFixedPriceItem", scelle, reglages, []);
        Assert.Contains("<ConditionID>1000</ConditionID>", xml);
        Assert.Contains("<CategoryID>183456</CategoryID>", xml);
        Assert.DoesNotContain("ConditionDescriptors", xml);

        var piece = Pikachu();
        piece.Jeu = Jeu.Numismatique;
        piece.CategorieEbay = "45148";
        xml = AnnonceTrading.Construire("AddFixedPriceItem", piece, reglages, []);
        Assert.Contains("<CategoryID>45148</CategoryID>", xml);
        Assert.Contains("<SKU>PIECE-42</SKU>", xml);
        Assert.DoesNotContain("ConditionID", xml);
        Assert.DoesNotContain("ItemSpecifics", xml);

        // Une pièce sans catégorie dans sa fiche ne part pas : la catégorie par défaut est celle des cartes.
        piece.CategorieEbay = "";
        Assert.Contains("catégorie eBay de cette pièce, dans sa fiche", AnnonceTrading.Controler(piece, reglages));
    }

    [Fact]
    public void La_reponse_d_ebay_donne_le_numero_et_les_frais_ou_les_erreurs()
    {
        var acceptee = AnnonceTrading.LireReponse("""
            <?xml version="1.0" encoding="UTF-8"?>
            <AddFixedPriceItemResponse xmlns="urn:ebay:apis:eBLBaseComponents">
              <Ack>Warning</Ack>
              <Errors><ShortMessage>Court</ShortMessage><LongMessage>Pensez à la TVA.</LongMessage><ErrorCode>21917</ErrorCode><SeverityCode>Warning</SeverityCode></Errors>
              <ItemID>110123456789</ItemID>
              <Fees><Fee><Name>InsertionFee</Name><Fee currencyID="EUR">0.35</Fee></Fee><Fee><Name>ListingFee</Name><Fee currencyID="EUR">0.35</Fee></Fee></Fees>
            </AddFixedPriceItemResponse>
            """.Trim());
        Assert.Empty(acceptee.Erreurs);
        Assert.Equal("110123456789", acceptee.Resultat.NumeroAnnonce);
        Assert.Equal(0.35m, acceptee.Resultat.Frais);
        Assert.Equal(["Pensez à la TVA."], acceptee.Resultat.Avertissements);

        var refusee = AnnonceTrading.LireReponse("""
            <AddFixedPriceItemResponse xmlns="urn:ebay:apis:eBLBaseComponents">
              <Ack>Failure</Ack>
              <Errors><ShortMessage>Court</ShortMessage><LongMessage>La caractéristique Jeu est manquante.</LongMessage><ErrorCode>21919303</ErrorCode><SeverityCode>Error</SeverityCode></Errors>
            </AddFixedPriceItemResponse>
            """);
        Assert.Equal(["La caractéristique Jeu est manquante. (code 21919303)"], refusee.Erreurs);
        Assert.Equal(["21919303"], refusee.Codes);

        // Une simple vérification renvoie « 0 » comme numéro d'annonce.
        var verifiee = AnnonceTrading.LireReponse("""<VerifyAddFixedPriceItemResponse xmlns="urn:ebay:apis:eBLBaseComponents"><Ack>Success</Ack><ItemID>0</ItemID></VerifyAddFixedPriceItemResponse>""");
        Assert.Equal("", verifiee.Resultat.NumeroAnnonce);
        Assert.Equal(0m, verifiee.Resultat.Frais);

        Assert.Throws<EbayException>(() => AnnonceTrading.LireReponse("pas du xml"));
    }

    [Fact]
    public async Task La_mise_en_vente_envoie_les_photos_puis_l_annonce_au_nom_du_vendeur()
    {
        var (service, serveur) = Creer(ReglagesPrets());
        serveur.Reponses.Enqueue((HttpStatusCode.Created, """{"imageUrl":"https://i.ebayimg.com/images/g/abc/s-l1600.jpg","expirationDate":"2027-01-03T00:00:00Z"}"""));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """<AddFixedPriceItemResponse xmlns="urn:ebay:apis:eBLBaseComponents"><Ack>Success</Ack><ItemID>110123456789</ItemID></AddFixedPriceItemResponse>"""));

        var resultat = await service.PublierAsync(Pikachu(), CancellationToken.None);

        Assert.Equal("110123456789", resultat.NumeroAnnonce);
        Assert.Equal(2, serveur.Demandes.Count);
        var photo = serveur.Demandes[0];
        Assert.Equal("https://apim.sandbox.ebay.com/commerce/media/v1_beta/image/create_image_from_file", photo.Adresse);
        Assert.Equal("Bearer acces-vendeur", photo.EnTetes["Authorization"]);
        Assert.Contains("name=image", photo.Corps);
        Assert.Contains("filename=recto.jpg", photo.Corps);

        var annonce = serveur.Demandes[1];
        Assert.Equal("https://api.sandbox.ebay.com/ws/api.dll", annonce.Adresse);
        Assert.Equal("AddFixedPriceItem", annonce.EnTetes["X-EBAY-API-CALL-NAME"]);
        Assert.Equal("71", annonce.EnTetes["X-EBAY-API-SITEID"]);
        Assert.Equal("acces-vendeur", annonce.EnTetes["X-EBAY-API-IAF-TOKEN"]);
        Assert.True(annonce.EnTetes.ContainsKey("X-EBAY-API-COMPATIBILITY-LEVEL"));
        Assert.Contains("<PictureURL>https://i.ebayimg.com/images/g/abc/s-l1600.jpg</PictureURL>", annonce.Corps);
        Assert.DoesNotContain("acces-vendeur", annonce.Corps);
    }

    [Fact]
    public async Task La_verification_n_appelle_que_le_controle_et_un_refus_est_rapporte_dans_la_langue_d_ebay()
    {
        var (service, serveur) = Creer(ReglagesPrets());
        serveur.Reponses.Enqueue((HttpStatusCode.Created, """{"imageUrl":"https://i.ebayimg.com/a.jpg"}"""));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """<VerifyAddFixedPriceItemResponse xmlns="urn:ebay:apis:eBLBaseComponents"><Ack>Failure</Ack><Errors><LongMessage>Le lieu est invalide.</LongMessage><ErrorCode>12</ErrorCode><SeverityCode>Error</SeverityCode></Errors></VerifyAddFixedPriceItemResponse>"""));

        var erreur = await Assert.ThrowsAsync<EbayException>(() => service.VerifierAsync(Pikachu(), CancellationToken.None));

        Assert.Equal("eBay refuse cette annonce : Le lieu est invalide. (code 12)", erreur.Message);
        Assert.Equal("VerifyAddFixedPriceItem", serveur.Demandes[1].EnTetes["X-EBAY-API-CALL-NAME"]);
        Assert.Contains("<VerifyAddFixedPriceItemRequest", serveur.Demandes[1].Corps);
    }

    [Fact]
    public async Task Une_photo_refusee_ou_une_annonce_incomplete_arrete_tout_avant_la_mise_en_vente()
    {
        var (service, serveur) = Creer(ReglagesPrets());
        serveur.Reponses.Enqueue((HttpStatusCode.BadRequest, """{"errors":[{"errorId":190201,"message":"File too large"}]}"""));

        var erreur = await Assert.ThrowsAsync<EbayException>(() => service.PublierAsync(Pikachu(), CancellationToken.None));
        Assert.Contains("« recto.jpg » : le fichier est trop lourd", erreur.Message);
        Assert.Single(serveur.Demandes);

        var incomplete = Pikachu();
        incomplete.Photos = [];
        await Assert.ThrowsAsync<EbayException>(() => service.PublierAsync(incomplete, CancellationToken.None));
        Assert.Single(serveur.Demandes);
    }

    [Fact]
    public async Task Les_regles_de_vente_du_compte_sont_lues_pour_ebay_france()
    {
        var (service, serveur) = Creer(ReglagesPrets());
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"total":2,"fulfillmentPolicies":[{"name":"Lettre suivie","fulfillmentPolicyId":"111"},{"name":"Colissimo","fulfillmentPolicyId":"112"}]}"""));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"total":1,"returnPolicies":[{"name":"Retours 30 jours","returnPolicyId":"211"}]}"""));
        serveur.Reponses.Enqueue((HttpStatusCode.OK, """{"total":0}"""));

        var regles = await service.ListerReglesAsync(CancellationToken.None);

        Assert.Equal([new RegleVenteEbay("111", "Lettre suivie"), new RegleVenteEbay("112", "Colissimo")], regles.Livraison);
        Assert.Equal([new RegleVenteEbay("211", "Retours 30 jours")], regles.Retours);
        Assert.Empty(regles.Paiement);
        Assert.Equal("https://api.sandbox.ebay.com/sell/account/v1/fulfillment_policy?marketplace_id=EBAY_FR", serveur.Demandes[0].Adresse);
        Assert.Equal("Bearer acces-vendeur", serveur.Demandes[0].EnTetes["Authorization"]);
        Assert.EndsWith("/payment_policy?marketplace_id=EBAY_FR", serveur.Demandes[2].Adresse);

        // Compte sans règles de vente : eBay refuse, et le message dit quoi faire.
        serveur.Reponses.Enqueue((HttpStatusCode.BadRequest, """{"errors":[{"errorId":20403,"message":"Invalid ."}]}"""));
        var erreur = await Assert.ThrowsAsync<EbayException>(() => service.ListerReglesAsync(CancellationToken.None));
        Assert.Contains("erreur 20403", erreur.Message);
        Assert.Contains("activez-les d'abord", erreur.Message);
    }

    [Fact]
    public void Les_regles_choisies_survivent_a_l_enregistrement_des_reglages()
    {
        var chemin = Path.Combine(_dossier, "reglages.json");
        MagasinReglages.Enregistrer(chemin, ReglagesPrets());

        var relus = MagasinReglages.Charger(chemin).AnnonceEbay;

        Assert.Equal(new RegleVenteEbay("L1", "Lettre suivie"), relus.RegleLivraison);
        Assert.Equal(new RegleVenteEbay("P1", "Paiement eBay"), relus.ReglePaiement);
        Assert.Null(new Reglages().AnnonceEbay.RegleRetours);
    }

    private sealed class CoffreMemoire : ICoffreSecrets
    {
        private readonly Dictionary<string, string> _secrets = [];

        public string? Lire(string cle) => _secrets.GetValueOrDefault(cle);

        public void Ecrire(string cle, string valeur) => _secrets[cle] = valeur;

        public void Supprimer(string cle) => _secrets.Remove(cle);
    }

    /// <summary>Répond dans l'ordre aux demandes et les mémorise, en-têtes compris.</summary>
    private sealed class ServeurFactice : HttpMessageHandler
    {
        public Queue<(HttpStatusCode Statut, string Corps)> Reponses { get; } = new();
        public List<(string Adresse, Dictionary<string, string> EnTetes, string Corps)> Demandes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage requete, CancellationToken annulation)
        {
            var corps = requete.Content is null ? "" : await requete.Content.ReadAsStringAsync(annulation);
            Demandes.Add((requete.RequestUri!.AbsoluteUri, requete.Headers.ToDictionary(e => e.Key, e => string.Join(",", e.Value)), corps));
            var (statut, contenu) = Reponses.Dequeue();
            return new HttpResponseMessage(statut) { Content = new StringContent(contenu, Encoding.UTF8) };
        }
    }
}
