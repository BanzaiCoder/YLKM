using System.Buffers.Binary;
using System.Security.Cryptography;
using static Ylkm.Core.Sprache;

namespace Ylkm.Core.Krypto;

/// <summary>
/// Dateiformat Version 2 (ab Programmversion 1.5.2). Zahlen sind Little Endian.
/// <code>
///   0   8  Kennung "PWTRESOR"
///   8   2  Formatversion (2)
///  10   1  Schlüsselableitung (1 = Argon2id, Version 0x13)
///  11   1  Verschlüsselung (1 = AES-256-GCM)
///  12   4  Argon2: Speicher in KiB
///  16   4  Argon2: Iterationen
///  20   4  Argon2: Parallelität
///  24  32  Salt für Argon2
///  56  12  Nonce des verpackten Datenschlüssels
///  68  32  verpackter Datenschlüssel
/// 100  16  GCM-Prüfwert dazu
/// 116  32  Salt für den Schlüssel dieses Speichervorgangs (bei jedem Speichern neu)
/// 148  12  Nonce (bei jedem Speichern neu)
/// 160   n  verschlüsselter Inhalt (JSON, UTF-8, auf 4096 Byte aufgefüllt)
///   …  16  GCM-Prüfwert
///   …  32  SHA-256 über alles davor
/// </code>
/// Der Inhalt ist mit einem zufälligen Datenschlüssel verschlüsselt, nicht mit dem Master-Passwort selbst. Der Datenschlüssel
/// liegt in der Datei, verpackt mit einem Schlüssel aus dem Master-Passwort. Für jeden Speichervorgang wird per HKDF ein eigener
/// Schlüssel abgeleitet: Selbst eine doppelte Nonce träfe nie zweimal denselben.
///
/// Die Byte 0 bis 55 gehen als Zusatzdaten in den Prüfwert des Datenschlüssels ein, der ganze Kopf in den des Inhalts. Beides ist
/// damit vor unbemerkter Änderung geschützt. Die SHA-256-Prüfsumme dient nicht der Sicherheit: Sie unterscheidet eine
/// beschädigte Datei von einem falschen Passwort.
///
/// Version 1 (bis 1.5.1) hatte keinen Datenschlüssel: Nach dem Salt folgten gleich Nonce (56) und Inhalt (68), verschlüsselt mit dem
/// aus dem Master-Passwort abgeleiteten Schlüssel. Sie wird gelesen, aber nicht mehr geschrieben.
/// </summary>
internal static class Tresorformat
{
    public const ushort Version = 2;
    public const int KopfLaenge = 160;
    public const int KopfLaengeV1 = 68;
    public const int NonceLaenge = 12;
    public const int TagLaenge = 16;
    public const int PruefsummenLaenge = 32;
    public const int MaxDateigroesse = 256 * 1024 * 1024;

    private const byte KdfArgon2id = 1;
    private const byte VerfahrenAes256Gcm = 1;
    private const int SaltPosition = 24;
    private const int HuellenPosition = 56;
    private const int HuellenLaenge = NonceLaenge + Schluesselableitung.SchluesselLaenge + TagLaenge;
    private const int SpeichersaltPosition = HuellenPosition + HuellenLaenge;
    private const int NoncePosition = SpeichersaltPosition + Schluesselableitung.SaltLaenge;
    private static ReadOnlySpan<byte> Kennung => "PWTRESOR"u8;

    /// <param name="Huelle">Nonce, verpackter Datenschlüssel und Prüfwert. null bei Version 1.</param>
    public sealed record Kopf(KdfParameter Kdf, byte[] Salt, byte[]? Huelle);

    // ---- Datenschlüssel ----

    /// <summary>Erzeugt einen neuen Datenschlüssel und verpackt ihn. Der Aufrufer löscht beide Schlüssel.</summary>
    /// <param name="abgeleitet">Ergebnis von <see cref="Schluesselableitung.Ableiten"/>.</param>
    public static (Kopf Kopf, byte[] Datenschluessel) NeuerDatenschluessel(byte[] abgeleitet, KdfParameter kdf, byte[] salt)
    {
        byte[] daten = GeheimerPuffer.NeuesFeld(Schluesselableitung.SchluesselLaenge);
        byte[] huelle = new byte[HuellenLaenge];
        Span<byte> verpackung = stackalloc byte[Schluesselableitung.SchluesselLaenge];
        Span<byte> zusatz = stackalloc byte[HuellenPosition];
        try
        {
            RandomNumberGenerator.Fill(daten);
            RandomNumberGenerator.Fill(huelle.AsSpan(0, NonceLaenge));
            KopfanfangSchreiben(zusatz, kdf, salt);
            HKDF.DeriveKey(HashAlgorithmName.SHA256, abgeleitet, verpackung, [], "YLKM v2 Datenschluessel"u8);
            using var aes = new AesGcm(verpackung, TagLaenge);
            aes.Encrypt(huelle.AsSpan(0, NonceLaenge), daten, huelle.AsSpan(NonceLaenge, daten.Length), huelle.AsSpan(NonceLaenge + daten.Length), zusatz);
            return (new Kopf(kdf, salt, huelle), daten);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(daten);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(verpackung);
        }
    }

    /// <summary>Der Aufrufer löscht das Ergebnis.</summary>
    /// <exception cref="FalschesMasterpasswortException"/>
    public static byte[] Auspacken(Kopf kopf, byte[] abgeleitet)
    {
        byte[] huelle = kopf.Huelle ?? throw new ArgumentException("Version 1 hat keinen Datenschlüssel.", nameof(kopf));
        byte[] daten = GeheimerPuffer.NeuesFeld(Schluesselableitung.SchluesselLaenge);
        Span<byte> verpackung = stackalloc byte[Schluesselableitung.SchluesselLaenge];
        Span<byte> zusatz = stackalloc byte[HuellenPosition];
        try
        {
            KopfanfangSchreiben(zusatz, kopf.Kdf, kopf.Salt);
            HKDF.DeriveKey(HashAlgorithmName.SHA256, abgeleitet, verpackung, [], "YLKM v2 Datenschluessel"u8);
            using var aes = new AesGcm(verpackung, TagLaenge);
            aes.Decrypt(huelle.AsSpan(0, NonceLaenge), huelle.AsSpan(NonceLaenge, daten.Length), huelle.AsSpan(NonceLaenge + daten.Length), daten, zusatz);
            return daten;
        }
        catch (AuthenticationTagMismatchException)
        {
            CryptographicOperations.ZeroMemory(daten);
            throw new FalschesMasterpasswortException();
        }
        catch
        {
            CryptographicOperations.ZeroMemory(daten);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(verpackung);
        }
    }

    private static void KopfanfangSchreiben(Span<byte> d, KdfParameter kdf, byte[] salt)
    {
        Kennung.CopyTo(d);
        BinaryPrimitives.WriteUInt16LittleEndian(d[8..], Version);
        d[10] = KdfArgon2id;
        d[11] = VerfahrenAes256Gcm;
        BinaryPrimitives.WriteInt32LittleEndian(d[12..], kdf.SpeicherKiB);
        BinaryPrimitives.WriteInt32LittleEndian(d[16..], kdf.Iterationen);
        BinaryPrimitives.WriteInt32LittleEndian(d[20..], kdf.Parallelitaet);
        salt.CopyTo(d[SaltPosition..]);
    }

    // ---- Datei ----

    /// <exception cref="TresorException">Der Inhalt ist zu groß.</exception>
    public static byte[] Verschluesseln(ReadOnlySpan<byte> klartext, byte[] datenschluessel, Kopf kopf)
    {
        long groesse = (long)KopfLaenge + klartext.Length + TagLaenge + PruefsummenLaenge;
        if (groesse > MaxDateigroesse) throw new TresorException(T("Der Tresor ist zu groß."));
        byte[] datei = new byte[groesse];
        Span<byte> d = datei;

        KopfanfangSchreiben(d, kopf.Kdf, kopf.Salt);
        kopf.Huelle!.CopyTo(d[HuellenPosition..]);
        RandomNumberGenerator.Fill(d[SpeichersaltPosition..KopfLaenge]); // Salt und Nonce dieses Speichervorgangs

        int tagPosition = KopfLaenge + klartext.Length;
        Span<byte> schluessel = stackalloc byte[Schluesselableitung.SchluesselLaenge];
        try
        {
            Speicherschluessel(d, datenschluessel, schluessel);
            using var aes = new AesGcm(schluessel, TagLaenge);
            aes.Encrypt(d.Slice(NoncePosition, NonceLaenge), klartext,
                d.Slice(KopfLaenge, klartext.Length), d.Slice(tagPosition, TagLaenge), d[..KopfLaenge]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(schluessel);
        }

        SHA256.HashData(d[..(tagPosition + TagLaenge)], d[(tagPosition + TagLaenge)..]);
        return datei;
    }

    private static void Speicherschluessel(ReadOnlySpan<byte> datei, byte[] datenschluessel, Span<byte> ziel) =>
        HKDF.DeriveKey(HashAlgorithmName.SHA256, datenschluessel, ziel, datei.Slice(SpeichersaltPosition, Schluesselableitung.SaltLaenge), "YLKM v2 Inhalt"u8);

    /// <summary>Prüft Aufbau und Prüfsumme und liest die Angaben für die Schlüsselableitung.</summary>
    public static Kopf KopfLesen(ReadOnlySpan<byte> datei)
    {
        if (datei.Length < Kennung.Length || !datei.StartsWith(Kennung))
            throw new TresorBeschaedigtException(T("Die Datei ist keine Tresordatei."));
        if (datei.Length < KopfLaengeV1 + TagLaenge + PruefsummenLaenge)
            throw new TresorBeschaedigtException(T("Die Tresordatei ist unvollständig."));

        // Version vor der Prüfsumme, da neuere Formate anders aufgebaut sein können
        ushort version = BinaryPrimitives.ReadUInt16LittleEndian(datei[8..]);
        if (version > Version) throw new TresorVersionException();

        Span<byte> summe = stackalloc byte[PruefsummenLaenge];
        SHA256.HashData(datei[..^PruefsummenLaenge], summe);
        if (!CryptographicOperations.FixedTimeEquals(summe, datei[^PruefsummenLaenge..]))
            throw new TresorBeschaedigtException(T("Die Tresordatei ist beschädigt. Bitte ein Backup verwenden."));

        var kdf = new KdfParameter(
            BinaryPrimitives.ReadInt32LittleEndian(datei[12..]),
            BinaryPrimitives.ReadInt32LittleEndian(datei[16..]),
            BinaryPrimitives.ReadInt32LittleEndian(datei[20..]));
        if (version is not (1 or Version) || datei[10] != KdfArgon2id || datei[11] != VerfahrenAes256Gcm || !kdf.IstZulaessig
            || (version == Version && datei.Length < KopfLaenge + TagLaenge + PruefsummenLaenge))
            throw new TresorBeschaedigtException(T("Die Tresordatei enthält ungültige Angaben."));

        return new Kopf(kdf, datei.Slice(SaltPosition, Schluesselableitung.SaltLaenge).ToArray(),
            version == 1 ? null : datei.Slice(HuellenPosition, HuellenLaenge).ToArray());
    }

    /// <summary>Setzt eine Datei voraus, die <see cref="KopfLesen"/> bestanden hat. Der Aufrufer löscht das Ergebnis.</summary>
    /// <param name="schluessel">Datenschlüssel, bei Version 1 der abgeleitete Schlüssel.</param>
    /// <exception cref="AuthenticationTagMismatchException">Der Schlüssel passt nicht oder der Inhalt wurde manipuliert.</exception>
    public static byte[] Entschluesseln(ReadOnlySpan<byte> datei, byte[] schluessel)
    {
        bool v1 = BinaryPrimitives.ReadUInt16LittleEndian(datei[8..]) == 1;
        int kopf = v1 ? KopfLaengeV1 : KopfLaenge;
        int laenge = datei.Length - kopf - TagLaenge - PruefsummenLaenge;
        byte[] klartext = GeheimerPuffer.NeuesFeld(laenge);
        Span<byte> inhaltsschluessel = stackalloc byte[Schluesselableitung.SchluesselLaenge];
        try
        {
            if (v1) schluessel.CopyTo(inhaltsschluessel);
            else Speicherschluessel(datei, schluessel, inhaltsschluessel);
            using var aes = new AesGcm(inhaltsschluessel, TagLaenge);
            aes.Decrypt(datei.Slice(kopf - NonceLaenge, NonceLaenge), datei.Slice(kopf, laenge),
                datei.Slice(kopf + laenge, TagLaenge), klartext, datei[..kopf]);
            return klartext;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(klartext);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(inhaltsschluessel);
        }
    }
}
