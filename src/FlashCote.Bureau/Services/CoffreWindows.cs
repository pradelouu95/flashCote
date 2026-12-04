using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using FlashCote.Coeur.Ebay;

namespace FlashCote.Bureau.Services;

/// <summary>
/// Coffre de secrets chiffré par Windows (DPAPI) pour le compte utilisateur courant : le fichier est
/// illisible depuis une autre session Windows ou un autre poste.
/// </summary>
[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public sealed class CoffreWindows(string chemin) : ICoffreSecrets
{
    private readonly object _verrou = new();

    public string? Lire(string cle)
    {
        lock (_verrou)
        {
            return Charger().GetValueOrDefault(cle);
        }
    }

    public void Ecrire(string cle, string valeur)
    {
        lock (_verrou)
        {
            var secrets = Charger();
            secrets[cle] = valeur;
            Enregistrer(secrets);
        }
    }

    public void Supprimer(string cle)
    {
        lock (_verrou)
        {
            var secrets = Charger();
            if (secrets.Remove(cle))
            {
                Enregistrer(secrets);
            }
        }
    }

    private Dictionary<string, string> Charger()
    {
        if (!File.Exists(chemin))
        {
            return [];
        }

        try
        {
            var clair = ProtectedData.Unprotect(File.ReadAllBytes(chemin), null, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<Dictionary<string, string>>(clair) ?? [];
        }
        catch (Exception erreur) when (erreur is CryptographicException or JsonException)
        {
            // Fichier d'une autre session Windows ou abîmé : les secrets sont à ressaisir.
            return [];
        }
    }

    private void Enregistrer(Dictionary<string, string> secrets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        var chiffre = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(secrets), null, DataProtectionScope.CurrentUser);
        File.WriteAllBytes(chemin, chiffre);
    }
}
