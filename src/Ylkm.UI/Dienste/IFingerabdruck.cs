using Ylkm.Core;

namespace Ylkm.UI.Dienste;

/// <summary>
/// Verwahrt den Schlüssel eines Tresors so, dass ihn das Gerät nur nach einem Fingerabdruck herausgibt.
/// Das Master-Passwort selbst wird nirgends abgelegt und gilt immer weiter.
/// </summary>
public interface IFingerabdruck
{
    /// <summary>Das Gerät hat einen sicheren Sensor, und mindestens ein Finger ist hinterlegt.</summary>
    bool Verfuegbar { get; }

    bool Eingerichtet(string ort);

    /// <summary>Lässt den Finger bestätigen und legt den Schlüssel verschlüsselt ab. Ersetzt einen früheren.</summary>
    /// <returns>false bei Abbruch.</returns>
    /// <exception cref="TresorException"/>
    Task<bool> EinrichtenAsync(string ort, byte[] schluessel);

    /// <returns>Der Schlüssel, der Aufrufer löscht ihn. null bei Abbruch.</returns>
    /// <exception cref="TresorException">Zum Beispiel, weil inzwischen andere Finger hinterlegt sind.</exception>
    Task<byte[]?> LesenAsync(string ort);

    void Entfernen(string ort);

    /// <summary>Schließt eine offene Abfrage, etwa bei einer Sperre.</summary>
    void Abbrechen();
}
