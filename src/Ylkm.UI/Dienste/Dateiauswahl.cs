using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Ylkm.Core.Speicherung;

namespace Ylkm.UI.Dienste;

/// <summary>Datei-Dialoge des Betriebssystems.</summary>
public sealed class Dateiauswahl(TopLevel fenster) : IDateiauswahl
{
    private static readonly FilePickerFileType Tresordatei = new("YLKM-Tresor") { Patterns = ["*" + DateiSpeicher.Dateiendung] };

    private static readonly FilePickerFileType AlleTresore = new("YLKM-Tresor")
    {
        Patterns = ["*" + DateiSpeicher.Dateiendung, "*" + DateiSpeicher.FruehereEndung],
    };

    public async Task<string?> OeffnenAsync()
    {
        var dateien = await fenster.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Tresor öffnen",
            FileTypeFilter = [AlleTresore],
        });
        return dateien.Count > 0 ? dateien[0].TryGetLocalPath() : null;
    }

    public async Task<string?> ImportAsync()
    {
        var dateien = await fenster.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Tresordaten importieren",
            FileTypeFilter = [new FilePickerFileType("CSV, XML und HTML") { Patterns = ["*.csv", "*.xml", "*.html", "*.htm"] }],
        });
        return dateien.Count > 0 ? dateien[0].TryGetLocalPath() : null;
    }

    public async Task<string?> ExportAsync(string vorschlag, string endung)
    {
        var datei = await fenster.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Tresordaten unverschlüsselt exportieren",
            SuggestedFileName = vorschlag,
            DefaultExtension = endung,
            FileTypeChoices = [new FilePickerFileType(endung.ToUpperInvariant() + "-Datei") { Patterns = ["*." + endung] }],
            ShowOverwritePrompt = true,
        });
        return datei?.TryGetLocalPath();
    }

    public async Task<string?> NeuAsync()
    {
        var datei = await fenster.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Speicherort für den neuen Tresor",
            SuggestedFileName = "Mein Tresor",
            DefaultExtension = DateiSpeicher.Dateiendung[1..],
            FileTypeChoices = [Tresordatei],
            ShowOverwritePrompt = false, // vorhandene Dateien werden ohnehin abgelehnt
        });
        return datei?.TryGetLocalPath();
    }
}
