using System.Globalization;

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
        using var datei = new FileStream(Pfad, FileMode.Open, FileAccess.Read, FileShare.Read);
        return Dateihilfe.TresorLesen(datei);
    }

    public void Schreiben(ReadOnlySpan<byte> inhalt, bool mitBackup)
    {
        if (mitBackup && Vorhanden) BackupAnlegen();
        Dateihilfe.SicherSchreiben(Pfad, inhalt); // ist bereits verschlüsselt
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

    /// <summary>Zerlegt den Dateinamen eines Backups, null bei anderen Dateien.</summary>
    public static (string Name, DateTimeOffset Zeitpunkt)? BackupZerlegen(string pfad)
    {
        string name = Path.GetFileNameWithoutExtension(pfad);
        int strich = name.LastIndexOf('_');
        return strich > 0 && DateTimeOffset.TryParseExact(name[(strich + 1)..], Zeitformat, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var zeitpunkt)
            ? (name[..strich], zeitpunkt) : null;
    }

    public void BackupsLoeschen()
    {
        foreach (string backup in Backups()) File.Delete(backup);
    }

    // Nur eigene Dateien anfassen, falls im Ordner noch etwas anderes liegt
    private static bool IstBackup(string name, string praefix) =>
        name.StartsWith(praefix, StringComparison.Ordinal)
        && DateTime.TryParseExact(name[praefix.Length..], Zeitformat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    /// <summary>Sichert den jetzigen Stand, ohne die Datei zu ändern.</summary>
    internal void AlsBackupAblegen()
    {
        BackupAnlegen();
        AlteBackupsEntfernen();
    }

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
        Dateihilfe.SicherSchreiben(ziel, Lesen(), ersetzen: false);
    }

    private void AlteBackupsEntfernen()
    {
        foreach (string alt in Backups().Skip(MaxBackups))
        {
            // Der Tresor ist zu diesem Zeitpunkt gespeichert. Ein gesperrtes altes Backup
            // darf das nicht als Fehler erscheinen lassen; es wird beim nächsten Mal entfernt.
            Dateihilfe.VersuchenZuLoeschen(alt);
        }
    }
}
