using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Ylkm.Core.Krypto;

/// <summary>
/// Dateiformat Version 1. Zahlen sind Little Endian.
/// <code>
///  0   8  Kennung "PWTRESOR"
///  8   2  Formatversion (1)
/// 10   1  Schlüsselableitung (1 = Argon2id, Version 0x13)
/// 11   1  Verschlüsselung (1 = AES-256-GCM)
/// 12   4  Argon2: Speicher in KiB
/// 16   4  Argon2: Iterationen
/// 20   4  Argon2: Parallelität
/// 24  32  Salt
/// 56  12  Nonce (bei jedem Speichern neu)
/// 68   n  verschlüsselter Inhalt (JSON, UTF-8, auf 4096 Byte aufgefüllt)
///  …  16  GCM-Prüfwert
///  …  32  SHA-256 über alles davor
/// </code>
/// Die ersten 68 Byte gehen als Zusatzdaten in den GCM-Prüfwert ein und sind damit vor
/// unbemerkter Änderung geschützt. Die SHA-256-Prüfsumme dient nicht der Sicherheit: Sie
/// unterscheidet eine beschädigte Datei von einem falschen Passwort.
/// </summary>
internal static class Tresorformat
{
    public const ushort Version = 1;
    public const int KopfLaenge = 68;
    public const int NonceLaenge = 12;
    public const int TagLaenge = 16;
    public const int PruefsummenLaenge = 32;
    public const int MaxDateigroesse = 256 * 1024 * 1024;

    private const byte KdfArgon2id = 1;
    private const byte VerfahrenAes256Gcm = 1;
    private const int SaltPosition = 24;
    private const int NoncePosition = 56;
    private static ReadOnlySpan<byte> Kennung => "PWTRESOR"u8;

    public sealed record Kopf(KdfParameter Kdf, byte[] Salt);

    public static byte[] Verschluesseln(ReadOnlySpan<byte> klartext, byte[] schluessel, Kopf kopf)
    {
        byte[] datei = new byte[checked(KopfLaenge + klartext.Length + TagLaenge + PruefsummenLaenge)];
        Span<byte> d = datei;

        Kennung.CopyTo(d);
        BinaryPrimitives.WriteUInt16LittleEndian(d[8..], Version);
        d[10] = KdfArgon2id;
        d[11] = VerfahrenAes256Gcm;
        BinaryPrimitives.WriteInt32LittleEndian(d[12..], kopf.Kdf.SpeicherKiB);
        BinaryPrimitives.WriteInt32LittleEndian(d[16..], kopf.Kdf.Iterationen);
        BinaryPrimitives.WriteInt32LittleEndian(d[20..], kopf.Kdf.Parallelitaet);
        kopf.Salt.CopyTo(d[SaltPosition..]);
        RandomNumberGenerator.Fill(d.Slice(NoncePosition, NonceLaenge));

        int tagPosition = KopfLaenge + klartext.Length;
        using (var aes = new AesGcm(schluessel, TagLaenge))
        {
            aes.Encrypt(d.Slice(NoncePosition, NonceLaenge), klartext,
                d.Slice(KopfLaenge, klartext.Length), d.Slice(tagPosition, TagLaenge), d[..KopfLaenge]);
        }

        SHA256.HashData(d[..(tagPosition + TagLaenge)], d[(tagPosition + TagLaenge)..]);
        return datei;
    }

    /// <summary>Prüft Aufbau und Prüfsumme und liest die Angaben für die Schlüsselableitung.</summary>
    public static Kopf KopfLesen(ReadOnlySpan<byte> datei)
    {
        if (datei.Length < Kennung.Length || !datei.StartsWith(Kennung))
            throw new TresorBeschaedigtException("Die Datei ist keine Tresordatei.");
        if (datei.Length < KopfLaenge + TagLaenge + PruefsummenLaenge)
            throw new TresorBeschaedigtException("Die Tresordatei ist unvollständig.");

        // Version vor der Prüfsumme, da neuere Formate anders aufgebaut sein können
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(datei[8..]);
        if (version > Version) throw new TresorVersionException();

        Span<byte> summe = stackalloc byte[PruefsummenLaenge];
        SHA256.HashData(datei[..^PruefsummenLaenge], summe);
        if (!summe.SequenceEqual(datei[^PruefsummenLaenge..]))
            throw new TresorBeschaedigtException("Die Tresordatei ist beschädigt. Bitte ein Backup verwenden.");

        var kdf = new KdfParameter(
            BinaryPrimitives.ReadInt32LittleEndian(datei[12..]),
            BinaryPrimitives.ReadInt32LittleEndian(datei[16..]),
            BinaryPrimitives.ReadInt32LittleEndian(datei[20..]));
        if (version != Version || datei[10] != KdfArgon2id || datei[11] != VerfahrenAes256Gcm || !kdf.IstZulaessig)
            throw new TresorBeschaedigtException("Die Tresordatei enthält ungültige Angaben.");

        return new Kopf(kdf, datei.Slice(SaltPosition, Schluesselableitung.SaltLaenge).ToArray());
    }

    /// <summary>Setzt eine Datei voraus, die <see cref="KopfLesen"/> bestanden hat. Der Aufrufer löscht das Ergebnis.</summary>
    public static byte[] Entschluesseln(ReadOnlySpan<byte> datei, byte[] schluessel)
    {
        int laenge = datei.Length - KopfLaenge - TagLaenge - PruefsummenLaenge;
        byte[] klartext = GeheimerPuffer.NeuesFeld(laenge);
        try
        {
            using var aes = new AesGcm(schluessel, TagLaenge);
            aes.Decrypt(datei.Slice(NoncePosition, NonceLaenge), datei.Slice(KopfLaenge, laenge),
                datei.Slice(KopfLaenge + laenge, TagLaenge), klartext, datei[..KopfLaenge]);
            return klartext;
        }
        catch (AuthenticationTagMismatchException)
        {
            CryptographicOperations.ZeroMemory(klartext);
            throw new FalschesMasterpasswortException();
        }
    }
}
