namespace Ylkm.UI.Dienste;

public interface IDateiauswahl
{
    /// <returns>Pfad oder null bei Abbruch.</returns>
    Task<string?> OeffnenAsync();

    /// <returns>Pfad oder null bei Abbruch.</returns>
    Task<string?> NeuAsync(string vorschlag = "Mein Tresor");

    Task<string?> ImportAsync();

    /// <summary>Schlüsseldatei einer KeePass-Datei, beliebige Endung.</summary>
    Task<string?> SchluesseldateiAsync();

    /// <param name="endung">Ohne Punkt.</param>
    Task<string?> ExportAsync(string vorschlag, string endung);
}
