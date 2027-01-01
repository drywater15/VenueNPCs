using System;
using System.IO;
using System.Security.Cryptography;

namespace VenueNpcs;

public static class Lock
{
    private const string KeyMark = "VKEY1:";
    public const int MinPassword = 8;

    public static (string Public, string Secret) New()
    {
        using var k = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return (Convert.ToBase64String(k.ExportSubjectPublicKeyInfo()),
            Convert.ToBase64String(k.ExportPkcs8PrivateKey()));
    }

    public static byte[] Sign(byte[] data, string secret)
    {
        using var k = ECDsa.Create();
        k.ImportPkcs8PrivateKey(Convert.FromBase64String(secret), out _);
        return k.SignData(data, HashAlgorithmName.SHA256);
    }

    public static bool Check(byte[] data, byte[] sign, string owner)
    {
        try
        {
            using var k = ECDsa.Create();
            k.ImportSubjectPublicKeyInfo(Convert.FromBase64String(owner), out _);
            return k.VerifyData(data, sign, HashAlgorithmName.SHA256);
        }
        catch (Exception e)when (e is CryptographicException or FormatException)
        {
            return false;
        }
    }

    public static string Code(string owner)
    {
        if (owner.Length == 0)
            return "none";
        var h = Convert.ToHexString(SHA256.HashData(Convert.FromBase64String(owner)));
        return $"{h[..4]}-{h[4..8]}-{h[8..12]}";
    }

    public static string Export(string owner, string secret, string password)
    {
        if (password.Length < MinPassword)
            throw new InvalidDataException($"Use a password of at least {MinPassword} characters.");
        using var k = ECDsa.Create();
        k.ImportPkcs8PrivateKey(Convert.FromBase64String(secret), out _);
        return KeyMark + owner + ":"
            + Convert.ToBase64String(
            k.ExportEncryptedPkcs8PrivateKey(
            password, new PbeParameters(PbeEncryptionAlgorithm.Aes256Cbc, HashAlgorithmName.SHA256, 600_000)));
    }

    public static (string Public, string Secret) Import(string text, string password)
    {
        var p = text.Trim().Split(':');
        if (!text.Trim().StartsWith(KeyMark, StringComparison.Ordinal) || p.Length != 3 || text.Length > 4000)
            throw new InvalidDataException("That is not an owner key.");
        using var k = ECDsa.Create();
        try
        {
            k.ImportEncryptedPkcs8PrivateKey(password, Convert.FromBase64String(p[2]), out _);
        }
        catch (CryptographicException)
        {
            throw new InvalidDataException("That password does not fit this key.");
        }

        var mine = Convert.ToBase64String(k.ExportSubjectPublicKeyInfo());
        if (mine != p[1])
            throw new InvalidDataException("That owner key is damaged.");
        return (mine, Convert.ToBase64String(k.ExportPkcs8PrivateKey()));
    }

    public static string? Refuse(Venue? old, Venue now)
    {
        if (old == null || old.Owner.Length == 0 || old.Owner == now.Owner)
            return null;
        return now.Owner.Length == 0
            ? $"This file is not signed, but \"{old.Title}\" is. It does not come from the owner's tablet, so it was not added." : $"This file comes from somebody else than the owner of \"{old.Title}\", so it was not added. If the venue really has a new owner, remove the old one under Your venues first.";
    }
}
