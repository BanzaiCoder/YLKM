using System.Globalization;
using System.Security.Cryptography;
using Ylkm.Core.Krypto;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;

namespace Ylkm.Core;

/// <summary>
/// Ein geöffneter Tresor. <see cref="Dispose"/> sperrt ihn: Der Schlüssel wird überschrieben.
/// Nicht für gleichzeitige Zugriffe aus mehreren Threads gedacht.
/// </summary>
public sealed class TresorSitzung : IDisposable
{
    public const int MindestlaengeMasterpasswort = 12;

    /// <summary>
    /// Die Oberfläche speichert nach jeder Änderung. Würde jedes Mal gesichert, deckten
    /// die 10 Backups nur die letzten Minuten ab.
    /// </summary>
    public static readonly TimeSpan BackupAbstand = TimeSpan.FromMinutes(10);

    private readonly ITresorSpeicher _speicher;
    private readonly TimeProvider _zeit;
    private DateTimeOffset? _letztesBackup;
    private byte[] _schluessel;
    private Tresorformat.Kopf _kopf;
    private byte[] _letzterStand;
    private Tresorverwaltung? _verwaltung;

    private TresorSitzung(ITresorSpeicher speicher, byte[] schluessel, Tresorformat.Kopf kopf,
        TresorDokument dokument, byte[] letzterStand, TimeProvider? zeit)
    {
        _zeit = zeit ?? TimeProvider.System;
        _speicher = speicher;
        _schluessel = schluessel;
        _kopf = kopf;
        _letzterStand = letzterStand;
        _verwaltung = new Tresorverwaltung(dokument);
    }

    public bool IstGesperrt => _verwaltung is null;

    public Tresorverwaltung Verwaltung => _verwaltung ?? throw new TresorException("Der Tresor ist gesperrt.");

    /// <summary>Legt einen neuen Tresor an. Eine vorhandene Datei wird nie überschrieben.</summary>
    /// <param name="vorlagen">Grundausstattung an Vorlagen, sonst die mitgelieferten.</param>
    public static TresorSitzung Erstellen(ITresorSpeicher speicher, ReadOnlySpan<char> masterpasswort, KdfParameter? kdf = null,
        IReadOnlyList<Vorlage>? vorlagen = null)
    {
        kdf ??= KdfParameter.Standard;
        if (!kdf.IstStarkGenug) throw new TresorException("Die Einstellungen der Schlüsselableitung sind zu schwach.");
        return ErstellenOhneStaerkepruefung(speicher, masterpasswort, kdf, vorlagen: vorlagen);
    }

    /// <summary>Nur für Tests, damit sie nicht bei jedem Schritt 64 MB durchrechnen.</summary>
    internal static TresorSitzung ErstellenOhneStaerkepruefung(ITresorSpeicher speicher, ReadOnlySpan<char> masterpasswort, KdfParameter kdf, TimeProvider? zeit = null,
        IReadOnlyList<Vorlage>? vorlagen = null)
    {
        LaengePruefen(masterpasswort);
        if (speicher.Vorhanden) throw new TresorException("An diesem Ort gibt es bereits eine Datei.");

        var kopf = NeuerKopf(kdf);
        byte[] schluessel = Schluesselableitung.Ableiten(masterpasswort, kopf.Salt, kdf);
        var sitzung = new TresorSitzung(speicher, schluessel, kopf, TresorDokument.Neu(vorlagen), [], zeit);
        try
        {
            sitzung.Schreiben(schluessel, kopf, mitBackup: false);
            return sitzung;
        }
        catch
        {
            sitzung.Dispose();
            throw;
        }
    }

    /// <exception cref="FalschesMasterpasswortException"/>
    /// <exception cref="TresorBeschaedigtException"/>
    /// <exception cref="TresorVersionException"/>
    public static TresorSitzung Oeffnen(ITresorSpeicher speicher, ReadOnlySpan<char> masterpasswort)
    {
        byte[] datei = speicher.Lesen();
        var kopf = Tresorformat.KopfLesen(datei);
        byte[] schluessel = Schluesselableitung.Ableiten(masterpasswort, kopf.Salt, kopf.Kdf);
        try
        {
            byte[] klartext = Tresorformat.Entschluesseln(datei, schluessel);
            try
            {
                return new TresorSitzung(speicher, schluessel, kopf,
                    DokumentSerialisierung.Lesen(klartext), SHA256.HashData(datei), null);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(klartext);
            }
        }
        catch
        {
            CryptographicOperations.ZeroMemory(schluessel);
            throw;
        }
    }

    /// <summary>
    /// Speichert und sichert vorher den bisherigen Stand: beim ersten Mal nach dem Öffnen,
    /// danach höchstens alle <see cref="BackupAbstand"/>.
    /// </summary>
    /// <param name="fremdeAenderungUeberschreiben">
    /// Erst nach Rückfrage auf true setzen. Der fremde Stand bleibt als Backup erhalten.
    /// </param>
    /// <param name="mitBackup">Den bisherigen Stand auf jeden Fall sichern, etwa vor umfangreichen Änderungen.</param>
    /// <exception cref="TresorKonfliktException"/>
    public void Speichern(bool fremdeAenderungUeberschreiben = false, bool mitBackup = false)
    {
        _ = Verwaltung; // wirft, wenn gesperrt
        if (!fremdeAenderungUeberschreiben) KonfliktPruefen();
        bool backupFaellig = _letztesBackup is not { } zuletzt || _zeit.GetUtcNow() - zuletzt >= BackupAbstand;
        Schreiben(_schluessel, _kopf, mitBackup: mitBackup || backupFaellig || fremdeAenderungUeberschreiben);
    }

    /// <summary>Für Rückfragen vor heiklen Aktionen wie dem Export.</summary>
    public bool MasterpasswortStimmt(ReadOnlySpan<char> masterpasswort)
    {
        _ = Verwaltung;
        byte[] vergleich = Schluesselableitung.Ableiten(masterpasswort, _kopf.Salt, _kopf.Kdf);
        try { return CryptographicOperations.FixedTimeEquals(vergleich, _schluessel); }
        finally { CryptographicOperations.ZeroMemory(vergleich); }
    }

    /// <summary>
    /// Speichert den Tresor mit neuem Passwort und neuem Salt. Schlägt das fehl, gilt weiter das alte.
    /// </summary>
    /// <param name="alteBackupsLoeschen">
    /// Vorhandene Backups lassen sich weiterhin mit dem alten Passwort öffnen.
    /// Ist es bekannt geworden, sollten sie gelöscht werden.
    /// </param>
    public void MasterpasswortAendern(ReadOnlySpan<char> bisher, ReadOnlySpan<char> neu, bool alteBackupsLoeschen)
    {
        LaengePruefen(neu);
        if (!MasterpasswortStimmt(bisher)) throw new FalschesMasterpasswortException();
        KonfliktPruefen();

        var neuerKopf = NeuerKopf(_kopf.Kdf);
        byte[] neuerSchluessel = Schluesselableitung.Ableiten(neu, neuerKopf.Salt, neuerKopf.Kdf);
        try
        {
            Schreiben(neuerSchluessel, neuerKopf, mitBackup: true);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(neuerSchluessel);
            throw;
        }
        CryptographicOperations.ZeroMemory(_schluessel);
        _schluessel = neuerSchluessel;
        _kopf = neuerKopf;

        if (!alteBackupsLoeschen) return;
        try
        {
            _speicher.BackupsLoeschen();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new TresorException("Das Master-Passwort wurde geändert, aber nicht alle alten Backups konnten gelöscht werden.", e);
        }
    }

    /// <summary>Sperrt den Tresor. Nicht gespeicherte Änderungen gehen verloren.</summary>
    public void Dispose()
    {
        CryptographicOperations.ZeroMemory(_schluessel);
        _verwaltung = null;
    }

    private void Schreiben(byte[] schluessel, Tresorformat.Kopf kopf, bool mitBackup)
    {
        using var klartext = DokumentSerialisierung.Schreiben(Verwaltung.Dokument);
        byte[] datei = Tresorformat.Verschluesseln(klartext.Inhalt, schluessel, kopf);
        if (datei.Length > Tresorformat.MaxDateigroesse) throw new TresorException("Der Tresor ist zu groß.");
        _speicher.Schreiben(datei, mitBackup);
        if (mitBackup) _letztesBackup = _zeit.GetUtcNow();
        _letzterStand = SHA256.HashData(datei);
    }

    private void KonfliktPruefen()
    {
        if (_speicher.Vorhanden && !SHA256.HashData(_speicher.Lesen()).AsSpan().SequenceEqual(_letzterStand))
            throw new TresorKonfliktException();
    }

    private static Tresorformat.Kopf NeuerKopf(KdfParameter kdf) =>
        new(kdf, RandomNumberGenerator.GetBytes(Schluesselableitung.SaltLaenge));

    private static void LaengePruefen(ReadOnlySpan<char> masterpasswort)
    {
        // Sichtbare Zeichen zählen: Ein Emoji ist ein Zeichen, auch wenn es technisch mehrere belegt.
        int zeichen = 0;
        for (var rest = masterpasswort; rest.Length > 0; zeichen++)
            rest = rest[StringInfo.GetNextTextElementLength(rest)..];
        if (zeichen < MindestlaengeMasterpasswort)
            throw new TresorException($"Das Master-Passwort muss mindestens {MindestlaengeMasterpasswort} Zeichen lang sein.");
    }
}
