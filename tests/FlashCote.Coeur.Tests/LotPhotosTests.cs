using FlashCote.Coeur.Identification;

namespace FlashCote.Coeur.Tests;

public class LotPhotosTests : IDisposable
{
    private readonly string _dossier = Path.Combine(Path.GetTempPath(), $"annonces-lot-{Guid.NewGuid():N}");

    public LotPhotosTests() => Directory.CreateDirectory(_dossier);

    public void Dispose() => Directory.Delete(_dossier, recursive: true);

    [Fact]
    public void Les_photos_sont_listees_dans_l_ordre_des_numeros_sans_les_autres_fichiers()
    {
        foreach (var nom in new[] { "IMG_10.jpg", "IMG_2.JPG", "IMG_1.png", "notes.txt", "IMG_3.webp" })
        {
            File.WriteAllText(Path.Combine(_dossier, nom), "");
        }

        // Les photos déjà traitées, dans leur sous-dossier, ne sont pas reprises.
        Directory.CreateDirectory(Path.Combine(_dossier, LotPhotos.DossierTraitees));
        File.WriteAllText(Path.Combine(_dossier, LotPhotos.DossierTraitees, "IMG_0.jpg"), "");

        var photos = LotPhotos.Lister(_dossier).Select(Path.GetFileName);

        Assert.Equal(["IMG_1.png", "IMG_2.JPG", "IMG_3.webp", "IMG_10.jpg"], photos);
    }

    [Fact]
    public void Les_photos_sont_groupees_par_carte()
    {
        string[] photos = ["a", "b", "c", "d"];

        Assert.Equal(4, LotPhotos.Grouper(photos, 1).Count);
        var paires = LotPhotos.Grouper(photos, 2);
        Assert.Equal(2, paires.Count);
        Assert.Equal(["c", "d"], paires[1]);
    }

    [Fact]
    public void Une_photo_rangee_n_ecrase_jamais_une_photo_deja_traitee()
    {
        var photo = Path.Combine(_dossier, "carte.jpg");
        File.WriteAllText(photo, "première");
        var premiere = LotPhotos.Ranger(photo);
        File.WriteAllText(photo, "seconde");
        var seconde = LotPhotos.Ranger(photo);

        Assert.False(File.Exists(photo));
        Assert.Equal(Path.Combine(_dossier, LotPhotos.DossierTraitees, "carte.jpg"), premiere);
        Assert.Equal(Path.Combine(_dossier, LotPhotos.DossierTraitees, "carte (2).jpg"), seconde);
        Assert.Equal("première", File.ReadAllText(premiere));
        Assert.Equal("seconde", File.ReadAllText(seconde));
    }
}
