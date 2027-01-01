using Avalonia.Controls;

namespace Ylkm.UI.Dienste;

/// <summary>Betriebssystem ohne Fenster, also Android.</summary>
public abstract class Mobilgeraet : Plattform
{
    public abstract IDateiauswahl Dateiauswahl { get; }
    public abstract IWebadressen Webadressen { get; }
    public virtual IFingerabdruck? Fingerabdruck => null;

    /// <summary>Steht während des Ruhezustands nicht still. Die übliche Uhr täte das unter Android.</summary>
    public abstract TimeProvider Uhr { get; }

    public abstract string Bildschirm { get; }

    /// <summary>Schließt die Anwendung ganz.</summary>
    public abstract void Beenden();

    /// <summary>Status- und Navigationsleiste.</summary>
    /// <param name="dunkel">Heller Text auf dunklem Grund.</param>
    public abstract void LeistenAnpassen(bool dunkel);

    /// <summary>Für Dienste, die den Zustand brauchen, etwa um im Hintergrund zu sperren.</summary>
    public virtual void Starten(ViewModels.HauptViewModel haupt) { }

    public abstract IZwischenablage Zwischenablage();
    public abstract void AufnahmenVerhindern(bool verhindern);

    public sealed override IZwischenablage Zwischenablage(TopLevel fenster) => Zwischenablage();
    public sealed override void AufnahmenVerhindern(TopLevel fenster, bool verhindern) => AufnahmenVerhindern(verhindern);
}
