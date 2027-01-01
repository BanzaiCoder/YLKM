using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

/// <summary>Ein Feld in der Ansicht. Sensible Werte sind verdeckt, bis sie angeklickt werden.</summary>
public sealed partial class FeldViewModel(Feld feld, SchubladeViewModel schublade, HauptViewModel haupt) : ObservableObject
{
    /// <summary>Immer gleich lang, damit die Länge des Wertes nicht erkennbar ist.</summary>
    public const string Verdeckt = "********";

    private IDisposable? _verdeckenGeplant;

    public string Bezeichnung => feld.Bezeichnung;
    public bool Sensibel => feld.Sensibel;
    public bool HatWert => feld.Wert.Length > 0;
    public bool KannAufdecken => Sensibel && HatWert;
    public bool KannOeffnen => feld.Typ == Feldtyp.Webadresse && !Sensibel && Feldpruefung.IstWebadresse(Adresse);
    private string Adresse => Feldpruefung.WebadresseErgaenzen(feld.Wert);
    public string Anzeige => !HatWert ? "–" : Sensibel && !IstAufgedeckt ? Verdeckt : feld.Wert;
    public string Tipp => IstAufgedeckt ? T("Klicken zum Verdecken") : T("Klicken zum Anzeigen");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Anzeige), nameof(Tipp))]
    public partial bool IstAufgedeckt { get; private set; }

    [RelayCommand]
    private void Umschalten()
    {
        if (IstAufgedeckt)
        {
            Verdecken();
            return;
        }
        IstAufgedeckt = true;
        _verdeckenGeplant = DispatcherTimer.RunOnce(Verdecken, haupt.Zeiten.AufgedecktFuer);
    }

    public void Verdecken()
    {
        _verdeckenGeplant?.Dispose();
        _verdeckenGeplant = null;
        IstAufgedeckt = false;
    }

    [RelayCommand]
    private Task Kopieren() => schublade.KopierenAsync(feld);

    [RelayCommand]
    private Task Oeffnen() => KannOeffnen ? haupt.Webadressen.OeffnenAsync(new Uri(Adresse)) : Task.CompletedTask;
}
