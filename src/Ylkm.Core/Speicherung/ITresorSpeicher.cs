namespace Ylkm.Core.Speicherung;

/// <summary>
/// Ablageort der verschlüsselten Tresordatei. Windows nutzt <see cref="DateiSpeicher"/>,
/// Android bekommt in Etappe 6 eine Variante für die System-Dateiauswahl.
/// </summary>
public interface ITresorSpeicher
{
    bool Vorhanden { get; }
    byte[] Lesen();

    /// <summary>Ersetzt den Inhalt ganz oder gar nicht.</summary>
    /// <param name="mitBackup">Vorher den bisherigen Stand sichern.</param>
    void Schreiben(ReadOnlySpan<byte> inhalt, bool mitBackup);

    void BackupsLoeschen();
}
