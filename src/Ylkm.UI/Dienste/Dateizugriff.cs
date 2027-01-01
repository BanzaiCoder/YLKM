using Ylkm.Core.Speicherung;

namespace Ylkm.UI.Dienste;

/// <param name="Tresorname">Ohne Endung.</param>
public sealed record Backupstand(string Tresorname, DateTimeOffset Zeitpunkt, string Pfad);

/// <summary>
/// Zugriff auf ausgewählte Dateien. Ein Ort ist unter Windows ein Dateipfad, unter Android eine Adresse,
/// für die der Benutzer in der Dateiauswahl den Zugriff erteilt hat.
/// </summary>
public class Dateizugriff
{
    public virtual ITresorSpeicher Speicher(string ort) => new DateiSpeicher(ort);

    /// <summary>Auch eine leere Datei zählt, außer sie wurde gerade erst für einen neuen Tresor angelegt.</summary>
    public virtual bool Vorhanden(string? ort) => File.Exists(ort);

    /// <summary>Mit Endung.</summary>
    public virtual string Dateiname(string ort) => Path.GetFileName(ort);

    public string Tresorname(string ort) => Path.GetFileNameWithoutExtension(Dateiname(ort));

    /// <summary>Für den Benutzer lesbar.</summary>
    public virtual string Anzeigeort(string ort) => ort;

    /// <summary>Ergänzt bei einem neuen Tresor die Dateiendung.</summary>
    public virtual string OrtFuerNeuen(string ort)
    {
        if (ort.EndsWith(DateiSpeicher.FruehereEndung, StringComparison.OrdinalIgnoreCase)) ort = ort[..^DateiSpeicher.FruehereEndung.Length];
        return ort.EndsWith(DateiSpeicher.Dateiendung, StringComparison.OrdinalIgnoreCase) ? ort : ort + DateiSpeicher.Dateiendung;
    }

    /// <summary>Räumt auf, wenn ein neuer Tresor doch nicht angelegt wurde.</summary>
    public virtual void NeuenVerwerfen(string ort) { }

    public virtual Stream Lesen(string ort) => File.OpenRead(ort);

    /// <summary>Ersetzt eine vorhandene Datei. Direkt ans Ziel, ohne Zwischendatei.</summary>
    public virtual Stream Schreiben(string ort) => new FileStream(ort, FileMode.Create, FileAccess.Write, FileShare.None);

    /// <summary>Entfernt eine nur halb geschriebene Datei, etwa nach einem abgebrochenen Export im Klartext.</summary>
    public virtual void Verwerfen(string ort) => Dateihilfe.VersuchenZuLoeschen(ort);

    /// <summary>Ordner mit den Backups, null, wenn es keinen gibt oder der Benutzer dort nicht hinkommt.</summary>
    public virtual string? BackupOrdner(string ort) => new DateiSpeicher(ort).BackupOrdner is var ordner && Directory.Exists(ordner) ? ordner : null;

    /// <summary>Backups, die nur die Anwendung selbst erreicht, neuestes zuerst. null, wenn sie als Dateien im <see cref="BackupOrdner"/> liegen.</summary>
    public virtual IReadOnlyList<Backupstand>? InterneBackups() => null;
}
