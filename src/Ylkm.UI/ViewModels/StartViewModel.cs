using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;

namespace Ylkm.UI.ViewModels;

/// <summary>Tresor öffnen oder neu anlegen.</summary>
public sealed partial class StartViewModel : ObservableObject
{
    private readonly HauptViewModel _haupt;

    /// <param name="neu">true: neuen Tresor an diesem Ort anlegen, false: vorhandenen öffnen.</param>
    public StartViewModel(HauptViewModel haupt, string? pfad, bool neu = false)
    {
        _haupt = haupt;
        IstNeu = neu;
        if (neu || File.Exists(pfad)) Pfad = pfad;
    }

    public IAsyncRelayCommand NeuerTresorCommand => _haupt.NeuerTresorCommand;
    public IAsyncRelayCommand AndererTresorCommand => _haupt.TresorOeffnenCommand;

    /// <summary>Warum diese Ansicht erscheint, etwa nach der automatischen Sperre.</summary>
    public string? Hinweis { get; init; }

    public bool IstNeu { get; }
    public string? Pfad { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Stufe), nameof(Staerketext))]
    [NotifyCanExecuteChangedFor(nameof(OeffnenCommand), nameof(AnlegenCommand))]
    public partial string Passwort { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WiederholungWeichtAb))]
    [NotifyCanExecuteChangedFor(nameof(AnlegenCommand))]
    public partial string Wiederholung { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AnlegenCommand))]
    public partial bool HinweisVerstanden { get; set; }

    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstBereit))]
    [NotifyCanExecuteChangedFor(nameof(OeffnenCommand), nameof(AnlegenCommand))]
    public partial bool Arbeitet { get; private set; }

    public bool IstBereit => !Arbeitet;
    public bool HatPfad => Pfad is not null;
    public bool KannOeffnen => HatPfad && !IstNeu;
    public string? Dateiname => Path.GetFileNameWithoutExtension(Pfad);
    public string Titel => IstNeu ? "Neuen Tresor anlegen" : HatPfad ? "Tresor öffnen" : "Willkommen";

    public int Stufe => (int)Passwortbewertung.Bewerten(Passwort);

    public string Staerketext => TextZurStaerke(Passwort);

    public static string TextZurStaerke(string passwort) => passwort.Length == 0 ? "" : Passwortbewertung.Bewerten(passwort) switch
    {
        Staerke.ZuKurz => $"Noch zu kurz: {passwort.Length} von mindestens {TresorSitzung.MindestlaengeMasterpasswort} Zeichen",
        Staerke.Schwach => "Schwach: leicht zu erraten",
        Staerke.Mittel => "Mittel: besser länger wählen",
        Staerke.Gut => "Gut",
        _ => "Sehr gut",
    };

    public bool WiederholungWeichtAb => Wiederholung.Length > 0 && Wiederholung != Passwort;

    partial void OnPasswortChanged(string value)
    {
        OnPropertyChanged(nameof(WiederholungWeichtAb));
        if (value.Length > 0) Fehler = null;
    }

    [RelayCommand]
    private void Abbrechen() => _haupt.StartAnzeigen();

    private bool OeffnenMoeglich => KannOeffnen && IstBereit && Passwort.Length > 0;

    [RelayCommand(CanExecute = nameof(OeffnenMoeglich))]
    private Task Oeffnen() => AusfuehrenAsync(TresorSitzung.Oeffnen);

    private bool AnlegenMoeglich => IstNeu && HatPfad && IstBereit && HinweisVerstanden && Wiederholung == Passwort
        && Passwortbewertung.Bewerten(Passwort) != Staerke.ZuKurz;

    [RelayCommand(CanExecute = nameof(AnlegenMoeglich))]
    private Task Anlegen()
    {
        var vorlagen = _haupt.Vorlagensammlung.FuerNeuenTresor;
        return AusfuehrenAsync((speicher, passwort) => TresorSitzung.Erstellen(speicher, passwort, vorlagen: vorlagen));
    }

    private delegate TresorSitzung Aktion(ITresorSpeicher speicher, ReadOnlySpan<char> passwort);

    private async Task AusfuehrenAsync(Aktion aktion)
    {
        string pfad = Pfad!, passwort = Passwort;
        Fehler = null;
        Arbeitet = true;
        try
        {
            // Die Schlüsselableitung dauert absichtlich spürbar und würde sonst das Fenster blockieren.
            var sitzung = await _haupt.ImHintergrundAsync(() => aktion(new DateiSpeicher(pfad), passwort));
            _haupt.TresorAnzeigen(sitzung, pfad);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            Fehler = HauptViewModel.Fehlertext(e);
        }
        finally
        {
            Arbeitet = false;
            Passwort = "";
            Wiederholung = "";
        }
    }
}
