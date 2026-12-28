namespace Ylkm.UI.ViewModels;

/// <summary>Fristen der Anwendung, für Tests verkürzbar.</summary>
public sealed record Zeiten
{
    public TimeSpan AufgedecktFuer { get; init; } = TimeSpan.FromSeconds(20);
    public TimeSpan ZwischenablageFuer { get; init; } = TimeSpan.FromSeconds(30);
    public TimeSpan MeldungFuer { get; init; } = TimeSpan.FromSeconds(4);
    public TimeSpan Sperrpruefung { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// So lange nach dem Klick auf den Namen einer bereits gewählten Zeile. Bei Verzeichnissen das Doppelte,
    /// weil ein Doppelklick sie auf- und zuklappt. Bei Tresorschubladen wirkt ein Doppelklick sofort.
    /// </summary>
    public TimeSpan UmbenennenNach { get; init; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Zeitquelle für die Untätigkeit. Unabhängig von der Uhrzeit und damit nicht durch Verstellen aushebelbar.</summary>
    public TimeProvider Uhr { get; init; } = TimeProvider.System;
}
