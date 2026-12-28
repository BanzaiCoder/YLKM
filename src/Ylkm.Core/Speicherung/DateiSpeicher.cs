using System.Globalization;
using Ylkm.Core.Krypto;

namespace Ylkm.Core.Speicherung;

public sealed class DateiSpeicher : ITresorSpeicher
{
    public const string Dateiendung = ".ylkm";

    /// <summary>Bis Version 1.1. Solche Tresore lassen sich weiter nutzen, der Aufbau ist derselbe.</summary>
    public const string FruehereEndung = ".tresor";

    public const int MaxBackups = 10;
    private const string Zeitformat = "yyyyMMdd-HHmmss-fff";

    private readonly TimeProvider _zeit;

    public DateiSpeicher(string pfad, TimeProvider? zeit = null)
    {
        Pfad = Path.GetFullPath(pfad);
        BackupOrdner = Path.Combine(Path.GetDirectoryName(Pfad)!, Path.GetFileNameWithoutExtension(Pfad) + "-Backups");
        _zeit = zeit ?? TimeProvider.System;
    }

    public string Pfad { get; }
    public string BackupOrdner { get; }
    public bool Vorhanden => File.Exists(Pfad);

    public byte[] Lesen()
    {
        if (new FileInfo(Pfad).Length > Tresorformat.MaxDateigroesse)
            throw new TresorBeschaedigtException("Die Datei ist zu groß für eine Tresordatei.");
        return File.ReadAllBytes(Pfad);
    }

    public void Schreiben(ReadOnlySpan<byte> inhalt, bool mitBackup)
    {
        // Im selben Ordner, damit das Ersetzen ein einziger Schritt des Dateisystems ist.
        // Der Inhalt ist bereits verschlüsselt.
        string temporaer = $"{Pfad}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var datei = new FileStream(temporaer, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                datei.Write(inhalt);
                datei.Flush(flushToDisk: true);
            }
            if (mitBackup && Vorhanden) BackupAnlegen();
            File.Move(temporaer, Pfad, overwrite: true);
        }
        finally
        {
            File.Delete(temporaer); // ohne Wirkung, wenn das Verschieben geklappt hat
        }
        AlteBackupsEntfernen();
    }

    /// <summary>Neuestes zuerst.</summary>
    public IReadOnlyList<string> Backups()
    {
        if (!Directory.Exists(BackupOrdner)) return [];
        string praefix = Path.GetFileNameWithoutExtension(Pfad) + "_";
        return [.. Directory.EnumerateFiles(BackupOrdner)
            .Where(p => IstEigeneEndung(Path.GetExtension(p)) && IstBackup(Path.GetFileNameWithoutExtension(p), praefix))
            .OrderByDescending(Path.GetFileNameWithoutExtension, StringComparer.Ordinal)];
    }

    // Wurde die Datei von .tresor in .ylkm umbenannt, gehören die älteren Backups weiter dazu.
    // Liegen beide nebeneinander, sind es zwei verschiedene Tresore.
    private bool IstEigeneEndung(string endung) =>
        endung.Equals(Path.GetExtension(Pfad), StringComparison.OrdinalIgnoreCase)
        || (endung.Equals(FruehereEndung, StringComparison.OrdinalIgnoreCase) && !File.Exists(Path.ChangeExtension(Pfad, FruehereEndung)));

    public void BackupsLoeschen()
    {
        foreach (string backup in Backups()) File.Delete(backup);
    }

    // Nur eigene Dateien anfassen, falls im Ordner noch etwas anderes liegt
    private static bool IstBackup(string name, string praefix) =>
        name.StartsWith(praefix, StringComparison.Ordinal)
        && DateTime.TryParseExact(name[praefix.Length..], Zeitformat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    private void BackupAnlegen()
    {
        Directory.CreateDirectory(BackupOrdner);
        string name = Path.GetFileNameWithoutExtension(Pfad);
        var zeitpunkt = _zeit.GetUtcNow();
        string ziel;
        do
        {
            ziel = Path.Combine(BackupOrdner, $"{name}_{zeitpunkt.ToString(Zeitformat, CultureInfo.InvariantCulture)}{Path.GetExtension(Pfad)}");
            zeitpunkt = zeitpunkt.AddMilliseconds(1);
        } while (File.Exists(ziel) || File.Exists(Path.ChangeExtension(ziel, FruehereEndung)));
        File.Copy(Pfad, ziel);
    }

    private void AlteBackupsEntfernen()
    {
        foreach (string alt in Backups().Skip(MaxBackups))
        {
            // Der Tresor ist zu diesem Zeitpunkt gespeichert. Ein gesperrtes altes Backup
            // darf das nicht als Fehler erscheinen lassen; es wird beim nächsten Mal entfernt.
            try { File.Delete(alt); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
