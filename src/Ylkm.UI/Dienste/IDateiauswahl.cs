namespace Ylkm.UI.Dienste;

public interface IDateiauswahl
{
    /// <returns>Pfad oder null bei Abbruch.</returns>
    Task<string?> OeffnenAsync();

    /// <returns>Pfad oder null bei Abbruch.</returns>
    Task<string?> NeuAsync();

    Task<string?> ImportAsync();

    /// <param name="endung">Ohne Punkt.</param>
    Task<string?> ExportAsync(string vorschlag, string endung);
}
