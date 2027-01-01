using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;

namespace Ylkm.UI.Dienste;

public interface IZwischenablage
{
    /// <summary>Legt Text ab, möglichst ohne Verlauf und Cloud-Abgleich.</summary>
    /// <param name="loeschenNach">Danach wird <see cref="LeerenAsync"/> aufgerufen, null bei nicht sensiblem Text.</param>
    Task SetzenAsync(string text, TimeSpan? loeschenNach);

    /// <summary>true, wenn noch der zuletzt mit <see cref="SetzenAsync"/> abgelegte Text darin liegt.</summary>
    Task<bool> IstUnveraendertAsync();

    Task LeerenAsync();
}

public interface IWebadressen
{
    /// <summary>Im Browser oder Mailprogramm.</summary>
    Task OeffnenAsync(Uri adresse);

    /// <summary>Im Explorer.</summary>
    Task OrdnerOeffnenAsync(string pfad);
}

/// <summary>Was sich je Betriebssystem unterscheidet. Das Windows-Programm und Android liefern eigene Varianten.</summary>
public class Plattform
{
    public virtual IZwischenablage Zwischenablage(TopLevel fenster) => new EinfacheZwischenablage(fenster);

    public virtual Dateizugriff Dateien { get; } = new();

    /// <summary>Meldet, wenn das Betriebssystem gesperrt oder in den Energiesparmodus versetzt wird. Aus beliebigem Thread.</summary>
    public virtual void BeiSperreRufen(Action sperren) { }

    /// <summary>Nimmt ein Fenster von Bildschirmfotos und -aufnahmen aus oder lässt sie wieder zu.</summary>
    public virtual void AufnahmenVerhindern(TopLevel fenster, bool verhindern) { }

    /// <summary>Wird gerufen, wenn das Betriebssystem den Schutz vor Aufnahmen ablehnt.</summary>
    public Action? AufnahmeschutzFehlt { get; set; }

    /// <summary>Verschlüsselt für das angemeldete Benutzerkonto. null, wenn das hier nicht geht: Dann wird nichts abgelegt.</summary>
    public virtual byte[]? Schuetzen(byte[] daten) => null;

    /// <returns>null, wenn die Daten nicht von diesem Benutzerkonto stammen.</returns>
    public virtual byte[]? Entschuetzen(byte[] daten) => null;
}

/// <summary>Ohne Besonderheiten eines Betriebssystems.</summary>
internal sealed class EinfacheZwischenablage(TopLevel fenster) : IZwischenablage
{
    private string? _zuletzt;

    public async Task SetzenAsync(string text, TimeSpan? loeschenNach)
    {
        if (fenster.Clipboard is not { } ablage) return;
        await ablage.SetTextAsync(text);
        _zuletzt = text;
    }

    public async Task<bool> IstUnveraendertAsync() =>
        _zuletzt is not null && fenster.Clipboard is { } ablage && await ablage.TryGetTextAsync() == _zuletzt;

    public async Task LeerenAsync()
    {
        _zuletzt = null;
        if (fenster.Clipboard is { } ablage) await ablage.ClearAsync();
    }
}

internal sealed class Webadressen(TopLevel fenster) : IWebadressen
{
    public Task OeffnenAsync(Uri adresse) => fenster.Launcher.LaunchUriAsync(adresse);
    public Task OrdnerOeffnenAsync(string pfad) => fenster.Launcher.LaunchDirectoryInfoAsync(new DirectoryInfo(pfad));
}
