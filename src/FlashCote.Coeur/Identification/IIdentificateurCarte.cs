using FlashCote.Coeur.Modele;

namespace FlashCote.Coeur.Identification;

/// <summary>Ce qu'un modèle de vision a lu sur les photos d'une carte.</summary>
/// <param name="Nom">Nom tel qu'il est imprimé, donc en japonais sur une carte japonaise.</param>
/// <param name="Confiance">Entre 0 et 1 ; en dessous du seuil retenu, la carte est à vérifier.</param>
/// <param name="NomLatin">Nom usuel en alphabet latin quand le nom imprimé ne l'est pas ; null sinon.</param>
/// <param name="Gradation">Étiquette lue quand la carte est dans un boîtier de gradation ; null sinon.</param>
/// <param name="JeuLu">Jeu reconnu par l'IA, qui peut différer de la section où la carte a été créée ; null si inconnu.</param>
/// <param name="Numerotation">Numérotation d'un tirage limité (« 040/100 ») ; null si la carte n'en porte pas.</param>
/// <param name="Parallele">Parallèle proposé par l'IA (« Gold Refractor ») ; une supposition, à faire vérifier.</param>
/// <param name="PremiereEdition">Vrai si la carte porte le tampon « Édition 1 » / « 1st Edition » ; null si l'IA ne l'a pas dit.</param>
/// <param name="ProduitScelle">Vrai si la photo montre un produit scellé (booster, display, ETB…), faux pour une carte ; null si l'IA ne l'a pas dit.</param>
public sealed record PropositionIdentification(
    string Nom, string? Numero, string? Extension, string? Langue, double Confiance, string? NomLatin = null,
    GradationLue? Gradation = null, Jeu? JeuLu = null, string? Numerotation = null, string? Parallele = null,
    bool? ProduitScelle = null, bool? PremiereEdition = null);

/// <summary>Ce que l'IA a lu sur l'étiquette d'un boîtier de gradation.</summary>
/// <param name="Societe">Nom usuel de la société (« PSA », « BGS »…).</param>
/// <param name="Note">Note telle qu'imprimée (« 10 », « 9.5 ») ; null si illisible.</param>
public sealed record GradationLue(string Societe, string? Note, string? Certificat);

/// <summary>
/// Point d'extension pour la reconnaissance des cartes sur photo. Aucune implémentation n'est
/// fournie : le modèle sera choisi après comparaison sur des photos réelles (voir decisions.md).
/// Chaque modèle candidat implémente cette interface pour être comparé aux autres à entrées égales.
/// </summary>
public interface IIdentificateurCarte
{
    /// <summary>Nom du fournisseur et du modèle, pour les comparaisons et les logs.</summary>
    string Nom { get; }

    Task<PropositionIdentification?> IdentifierAsync(Jeu jeu, IReadOnlyList<string> cheminsPhotos, CancellationToken annulation);

    /// <summary>
    /// Compare les photos de la carte aux images de référence de ses versions et désigne celle qui
    /// correspond ; null si aucune ne correspond.
    /// </summary>
    Task<ChoixVersion?> ChoisirVersionAsync(IReadOnlyList<string> cheminsPhotos, IReadOnlyList<ImageVersion> versions, CancellationToken annulation);
}

/// <summary>Image de référence d'une version, déjà téléchargée sur le disque.</summary>
public sealed record ImageVersion(string Cle, string Libelle, string CheminImage);

public sealed record ChoixVersion(string Cle, double Confiance);

/// <summary>Ce qu'un appel à l'IA a consommé, tel que le fournisseur le rapporte.</summary>
/// <param name="JetonsEntree">Jetons envoyés au modèle et facturés au tarif plein.</param>
/// <param name="JetonsCache">Jetons d'entrée servis ou écrits en cache (consigne et outils répétés d'un tour à l'autre).</param>
/// <param name="JetonsSortie">Jetons produits par le modèle.</param>
/// <param name="Tours">Allers-retours avec le modèle : lecture des images, puis réponse.</param>
/// <param name="CoutEstimeUsd">Équivalent au tarif de l'API ; avec un abonnement, rien n'est facturé à l'acte.</param>
public sealed record ConsommationIa(long JetonsEntree, long JetonsCache, long JetonsSortie, int Tours, decimal? CoutEstimeUsd)
{
    public long JetonsTotal => JetonsEntree + JetonsCache + JetonsSortie;
}
