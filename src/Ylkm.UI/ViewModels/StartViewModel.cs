using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using static Ylkm.Core.Sprache;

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
        if (neu || haupt.Dateien.Vorhanden(pfad)) Pfad = pfad;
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
    public string? Dateiname => Pfad is null ? null : _haupt.Dateien.Tresorname(Pfad);
    public string? Anzeigeort => Pfad is null ? null : _haupt.Dateien.Anzeigeort(Pfad);
    public string Titel => IstNeu ? T("Neuen Tresor anlegen") : HatPfad ? T("Tresor öffnen") : T("Willkommen");

    public int Stufe => (int)Passwortbewertung.Bewerten(Passwort);

    public string Staerketext => TextZurStaerke(Passwort);

    public static string TextZurStaerke(string passwort) => passwort.Length == 0 ? "" : Passwortbewertung.Bewerten(passwort) switch
    {
        Staerke.ZuKurz => F($"Noch zu kurz: {passwort.Length} von mindestens {TresorSitzung.MindestlaengeMasterpasswort} Zeichen"),
        Staerke.Schwach => T("Schwach: leicht zu erraten"),
        Staerke.Mittel => T("Mittel: besser länger wählen"),
        Staerke.Gut => T("Gut"),
        _ => T("Sehr gut"),
    };

    public bool WiederholungWeichtAb => Wiederholung.Length > 0 && Wiederholung != Passwort;

    partial void OnPasswortChanged(string value)
    {
        OnPropertyChanged(nameof(WiederholungWeichtAb));
        if (value.Length > 0) Fehler = null;
    }

    [RelayCommand]
    private void Abbrechen()
    {
        if (IstNeu && Pfad is not null) _haupt.Dateien.NeuenVerwerfen(Pfad);
        _haupt.StartAnzeigen();
    }

    /// <summary>Halb eingetippte Passwörter bleiben nicht stehen.</summary>
    public void BeiSperre(bool verwerfen)
    {
        Passwort = Wiederholung = "";
        if (verwerfen) Abbrechen();
    }

    private bool OeffnenMoeglich => KannOeffnen && IstBereit && Passwort.Length > 0;

    [RelayCommand(CanExecute = nameof(OeffnenMoeglich))]
    private Task Oeffnen() => AusfuehrenAsync(TresorSitzung.Oeffnen);

    /// <summary>Nur wenn für diesen Tresor eingeschaltet, sonst bleibt die Ansicht wie sie ist.</summary>
    public bool ZeigtFingerabdruck => KannOeffnen && _haupt.Fingerabdruck is { Verfuegbar: true } finger && finger.Eingerichtet(Pfad!);

    [RelayCommand]
    private async Task Fingerabdruck()
    {
        if (!ZeigtFingerabdruck || !IstBereit) return;
        Fehler = null;
        byte[]? schluessel = null;
        try
        {
            schluessel = await _haupt.Fingerabdruck!.LesenAsync(Pfad!);
            if (schluessel is null || _haupt.Inhalt != this) return;
            Arbeitet = true;
            var sitzung = await _haupt.ImHintergrundAsync(() => TresorSitzung.Oeffnen(_haupt.Dateien.Speicher(Pfad!), schluessel));
            _haupt.TresorAnzeigen(sitzung, Pfad!);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            if (e is SchluesselVeraltetException) _haupt.Fingerabdruck!.Entfernen(Pfad!);
            Fehler = HauptViewModel.Fehlertext(e);
        }
        finally
        {
            if (schluessel is not null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(schluessel);
            Arbeitet = false;
            Passwort = "";
            OnPropertyChanged(nameof(ZeigtFingerabdruck));
        }
    }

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
            var sitzung = await _haupt.ImHintergrundAsync(() => aktion(_haupt.Dateien.Speicher(pfad), passwort));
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
