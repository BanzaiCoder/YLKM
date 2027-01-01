using System.Security.Cryptography;
using Ylkm.Core.Krypto;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using static Ylkm.Core.Sprache;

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
    /// <summary>Datenschlüssel, siehe <see cref="Tresorformat"/>.</summary>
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

    public Tresorverwaltung Verwaltung => _verwaltung ?? throw new TresorException(T("Der Tresor ist gesperrt."));

    /// <summary>Legt einen neuen Tresor an. Eine vorhandene Datei wird nie überschrieben.</summary>
    /// <param name="vorlagen">Grundausstattung an Vorlagen, sonst die mitgelieferten.</param>
    public static TresorSitzung Erstellen(ITresorSpeicher speicher, ReadOnlySpan<char> masterpasswort, KdfParameter? kdf = null,
        IReadOnlyList<Vorlage>? vorlagen = null)
    {
        kdf ??= KdfParameter.Standard;
        if (!kdf.IstStarkGenug) throw new TresorException(T("Die Einstellungen der Schlüsselableitung sind zu schwach."));
        return ErstellenOhneStaerkepruefung(speicher, masterpasswort, kdf, vorlagen: vorlagen);
    }

    /// <summary>Nur für Tests, damit sie nicht bei jedem Schritt 64 MB durchrechnen.</summary>
    internal static TresorSitzung ErstellenOhneStaerkepruefung(ITresorSpeicher speicher, ReadOnlySpan<char> masterpasswort, KdfParameter kdf, TimeProvider? zeit = null,
        IReadOnlyList<Vorlage>? vorlagen = null)
    {
        LaengePruefen(masterpasswort);
        if (speicher.Vorhanden) throw new TresorException(T("An diesem Ort gibt es bereits eine Datei."));

        var dokument = TresorDokument.Neu(vorlagen);
        var (kopf, schluessel) = NeuerSchluessel(masterpasswort, kdf);
        try
        {
            var sitzung = new TresorSitzung(speicher, schluessel, kopf, dokument, [], zeit);
            sitzung.Schreiben(schluessel, kopf, mitBackup: false);
            return sitzung;
        }
        catch
        {
            CryptographicOperations.ZeroMemory(schluessel);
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
        byte[] abgeleitet = Schluesselableitung.Ableiten(masterpasswort, kopf.Salt, kopf.Kdf);
        try
        {
            if (kopf.Huelle is not null)
            {
                byte[] schluessel = Tresorformat.Auspacken(kopf, abgeleitet);
                try { return Entsperren(speicher, datei, kopf, schluessel, schluessel); }
                catch (AuthenticationTagMismatchException)
                {
                    // Das Passwort stimmt, sonst hätte sich der Datenschlüssel nicht auspacken lassen
                    throw new TresorBeschaedigtException(T("Der Tresorinhalt wurde verändert. Bitte ein Backup verwenden."));
                }
            }

            // Version 1: ab dem nächsten Speichern mit eigenem Datenschlüssel
            var (neuerKopf, neuer) = Tresorformat.NeuerDatenschluessel(abgeleitet, kopf.Kdf, kopf.Salt);
            try { return Entsperren(speicher, datei, neuerKopf, abgeleitet, neuer); }
            catch (AuthenticationTagMismatchException) { throw new FalschesMasterpasswortException(); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(abgeleitet);
        }
    }

    /// <summary>Öffnet mit dem Schlüssel aus <see cref="SchluesselKopie"/>, etwa nach einem Fingerabdruck.</summary>
    /// <param name="datenschluessel">Wird kopiert, der Aufrufer löscht seinen selbst.</param>
    /// <exception cref="SchluesselVeraltetException"/>
    public static TresorSitzung Oeffnen(ITresorSpeicher speicher, byte[] datenschluessel)
    {
        byte[] datei = speicher.Lesen();
        var kopf = Tresorformat.KopfLesen(datei);
        if (kopf.Huelle is null || datenschluessel.Length != Schluesselableitung.SchluesselLaenge) throw new SchluesselVeraltetException();
        byte[] eigener = GeheimerPuffer.NeuesFeld(datenschluessel.Length);
        datenschluessel.CopyTo(eigener, 0);
        try { return Entsperren(speicher, datei, kopf, eigener, eigener); }
        catch (AuthenticationTagMismatchException) { throw new SchluesselVeraltetException(); }
    }

    /// <param name="lesen">Schlüssel, mit dem die Datei jetzt verschlüsselt ist.</param>
    /// <param name="kuenftig">Datenschlüssel ab dem nächsten Speichern. Wird bei einem Fehler gelöscht.</param>
    private static TresorSitzung Entsperren(ITresorSpeicher speicher, byte[] datei, Tresorformat.Kopf kopf, byte[] lesen, byte[] kuenftig)
    {
        byte[] klartext = [];
        try
        {
            klartext = Tresorformat.Entschluesseln(datei, lesen);
            return new TresorSitzung(speicher, kuenftig, kopf, DokumentSerialisierung.Lesen(klartext), SHA256.HashData(datei), null);
        }
        catch
        {
            CryptographicOperations.ZeroMemory(kuenftig);
            throw;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(klartext);
        }
    }

    /// <summary>
    /// Kopie des Datenschlüssels, um sie im gesicherten Speicher des Geräts zu verwahren. Der Aufrufer löscht sie sofort danach.
    /// Gilt bis zur nächsten Änderung des Master-Passworts, und nur für Dateien, die ab Version 1.5.2 gespeichert wurden.
    /// </summary>
    public byte[] SchluesselKopie()
    {
        _ = Verwaltung;
        byte[] kopie = GeheimerPuffer.NeuesFeld(_schluessel.Length);
        _schluessel.CopyTo(kopie, 0);
        return kopie;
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
        byte[] abgeleitet = Schluesselableitung.Ableiten(masterpasswort, _kopf.Salt, _kopf.Kdf);
        byte[] vergleich = [];
        try
        {
            vergleich = Tresorformat.Auspacken(_kopf, abgeleitet);
            return CryptographicOperations.FixedTimeEquals(vergleich, _schluessel);
        }
        catch (FalschesMasterpasswortException)
        {
            return false;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(vergleich);
            CryptographicOperations.ZeroMemory(abgeleitet);
        }
    }

    /// <summary>
    /// Speichert den Tresor mit neuem Passwort, neuem Salt und neuem Datenschlüssel: Wer das alte Passwort und ein altes Backup hat,
    /// kommt damit nicht an den neuen Stand. Schwächere Einstellungen der Schlüsselableitung werden dabei angehoben.
    /// </summary>
    /// <param name="alteBackupsLoeschen">
    /// Vorhandene Backups lassen sich weiterhin mit dem alten Passwort öffnen.
    /// Ist es bekannt geworden, sollten sie gelöscht werden.
    /// </param>
    public void MasterpasswortAendern(ReadOnlySpan<char> bisher, ReadOnlySpan<char> neu, bool alteBackupsLoeschen) =>
        MasterpasswortAendern(bisher, neu, alteBackupsLoeschen, kdfAnheben: true);

    /// <param name="kdfAnheben">false nur für Tests, damit sie schnell bleiben.</param>
    internal void MasterpasswortAendern(ReadOnlySpan<char> bisher, ReadOnlySpan<char> neu, bool alteBackupsLoeschen, bool kdfAnheben)
    {
        LaengePruefen(neu);
        if (!MasterpasswortStimmt(bisher)) throw new FalschesMasterpasswortException();
        KonfliktPruefen();

        var (neuerKopf, neuerSchluessel) = NeuerSchluessel(neu, _kopf.Kdf.IstStarkGenug || !kdfAnheben ? _kopf.Kdf : KdfParameter.Standard);
        try
        {
            Schreiben(neuerSchluessel, neuerKopf, mitBackup: true);
        }
        catch (Exception ursache)
        {
            CryptographicOperations.ZeroMemory(neuerSchluessel);
            // Vielleicht ist der neue Stand trotzdem ganz oder halb angekommen. Dann muss der alte wieder her, sonst gälte
            // unbemerkt schon das neue Passwort.
            try
            {
                Schreiben(_schluessel, _kopf, mitBackup: false);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new TresorException(T("Das Speichern ist mehrfach fehlgeschlagen. Beim nächsten Öffnen gilt möglicherweise schon das neue ")
                    + T("Master-Passwort. Bitte beide merken und den Speicherort prüfen. Der bisherige Stand liegt bei den Backups."), ursache);
            }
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
            throw new TresorException(T("Das Master-Passwort wurde geändert, aber nicht alle alten Backups konnten gelöscht werden."), e);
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
        _speicher.Schreiben(datei, mitBackup);
        if (mitBackup) _letztesBackup = _zeit.GetUtcNow();
        _letzterStand = SHA256.HashData(datei);
    }

    private void KonfliktPruefen()
    {
        if (_speicher.Vorhanden && !SHA256.HashData(_speicher.Lesen()).AsSpan().SequenceEqual(_letzterStand))
            throw new TresorKonfliktException();
    }

    private static (Tresorformat.Kopf Kopf, byte[] Datenschluessel) NeuerSchluessel(ReadOnlySpan<char> masterpasswort, KdfParameter kdf)
    {
        byte[] salt = RandomNumberGenerator.GetBytes(Schluesselableitung.SaltLaenge);
        byte[] abgeleitet = Schluesselableitung.Ableiten(masterpasswort, salt, kdf);
        try { return Tresorformat.NeuerDatenschluessel(abgeleitet, kdf, salt); }
        finally { CryptographicOperations.ZeroMemory(abgeleitet); }
    }

    private static void LaengePruefen(ReadOnlySpan<char> masterpasswort)
    {
        if (Passwortbewertung.SichtbareZeichen(masterpasswort) < MindestlaengeMasterpasswort)
            throw new TresorException(F($"Das Master-Passwort muss mindestens {MindestlaengeMasterpasswort} Zeichen lang sein."));
    }
}
