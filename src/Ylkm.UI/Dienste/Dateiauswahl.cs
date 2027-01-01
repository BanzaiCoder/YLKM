using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Ylkm.Core.Speicherung;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.Dienste;

/// <summary>Datei-Dialoge des Betriebssystems.</summary>
public sealed class Dateiauswahl(TopLevel fenster) : IDateiauswahl
{
    private static FilePickerFileType Tresordatei => new("YLKM-Tresor") { Patterns = ["*" + DateiSpeicher.Dateiendung] };

    private static FilePickerFileType AlleTresore => new("YLKM-Tresor")
    {
        Patterns = ["*" + DateiSpeicher.Dateiendung, "*" + DateiSpeicher.FruehereEndung],
    };

    public async Task<string?> OeffnenAsync()
    {
        var dateien = await fenster.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Tresor öffnen"),
            FileTypeFilter = [AlleTresore],
        });
        return dateien.Count > 0 ? dateien[0].TryGetLocalPath() : null;
    }

    public async Task<string?> ImportAsync()
    {
        var dateien = await fenster.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = T("Tresordaten importieren"),
            FileTypeFilter = [new FilePickerFileType(T("CSV, TXT, XML, HTML und KDBX")) { Patterns = ["*.csv", "*.txt", "*.xml", "*.html", "*.htm", "*.kdbx"] }],
        });
        return dateien.Count > 0 ? dateien[0].TryGetLocalPath() : null;
    }

    public async Task<string?> SchluesseldateiAsync()
    {
        var dateien = await fenster.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = T("Schlüsseldatei wählen") });
        return dateien.Count > 0 ? dateien[0].TryGetLocalPath() : null;
    }

    public async Task<string?> ExportAsync(string vorschlag, string endung)
    {
        var datei = await fenster.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = T("Tresordaten unverschlüsselt exportieren"),
            SuggestedFileName = vorschlag,
            DefaultExtension = endung,
            FileTypeChoices = [new FilePickerFileType(endung.ToUpperInvariant()) { Patterns = ["*." + endung] }],
            ShowOverwritePrompt = true,
        });
        return datei?.TryGetLocalPath();
    }

    public async Task<string?> NeuAsync(string vorschlag = "Mein Tresor")
    {
        var datei = await fenster.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = T("Speicherort für den neuen Tresor"),
            SuggestedFileName = vorschlag,
            DefaultExtension = DateiSpeicher.Dateiendung[1..],
            FileTypeChoices = [Tresordatei],
            ShowOverwritePrompt = false, // vorhandene Dateien werden ohnehin abgelehnt
        });
        return datei?.TryGetLocalPath();
    }
}
