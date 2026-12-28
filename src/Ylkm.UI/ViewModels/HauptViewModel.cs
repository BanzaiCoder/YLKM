using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Austausch;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;

namespace Ylkm.UI.ViewModels;

/// <summary>Rahmen der Anwendung: Menü, Dialoge, Sperre und Wechsel zwischen Startansicht und Tresor.</summary>
public sealed partial class HauptViewModel : ObservableObject
{
    private readonly Stack<DialogViewModel> _dialoge = new();
    private long _letzteEingabe;
    private bool _sperreAusstehend;

    public HauptViewModel(IDateiauswahl dateiauswahl, IZwischenablage zwischenablage, IWebadressen webadressen,
        Einstellungen einstellungen, string? startdatei = null, Zeiten? zeiten = null)
    {
        Zeiten = zeiten ?? new Zeiten();
        Dateiauswahl = dateiauswahl;
        Webadressen = webadressen;
        Kopieren = new Kopierdienst(zwischenablage, Zeiten.ZwischenablageFuer);
        Einstellungen = einstellungen;
        Inhalt = new StartViewModel(this, startdatei ?? einstellungen.LetzterTresor);
        EingabeMelden();
    }

    public IDateiauswahl Dateiauswahl { get; }
    public IWebadressen Webadressen { get; }
    public Kopierdienst Kopieren { get; }
    public Einstellungen Einstellungen { get; }
    public Zeiten Zeiten { get; }
    public Vorlagensammlung Vorlagensammlung { get; init; } = new();

    /// <summary><see cref="StartViewModel"/> oder <see cref="TresorViewModel"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatTresor))]
    [NotifyCanExecuteChangedFor(nameof(SperrenCommand), nameof(MasterpasswortAendernCommand), nameof(VorlagenCommand),
        nameof(ExportierenCommand))]
    public partial ObservableObject Inhalt { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatDialog), nameof(IstMenueAktiv))]
    public partial DialogViewModel? Dialog { get; private set; }

    /// <summary>Eine Schlüsselableitung läuft im Hintergrund.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstMenueAktiv))]
    public partial bool Arbeitet { get; private set; }

    public bool HatDialog => Dialog is not null;
    public bool IstMenueAktiv => !HatDialog && !Arbeitet;
    public bool HatTresor => Inhalt is TresorViewModel;
    private TresorViewModel? Tresor => Inhalt as TresorViewModel;

    // ---- Menü "Datei" ----

    [RelayCommand]
    private async Task TresorOeffnen()
    {
        if (!IstMenueAktiv || await Dateiauswahl.OeffnenAsync() is not { } pfad) return;
        if (await TresorVerlassenAsync()) Inhalt = new StartViewModel(this, pfad);
    }

    [RelayCommand]
    private Task NeuerTresor() => NeuerTresorAnlegenAsync();

    /// <returns>true, wenn jetzt nach dem Master-Passwort gefragt wird.</returns>
    private async Task<bool> NeuerTresorAnlegenAsync()
    {
        if (!IstMenueAktiv || await Dateiauswahl.NeuAsync() is not { } pfad) return false;
        if (pfad.EndsWith(DateiSpeicher.FruehereEndung, StringComparison.OrdinalIgnoreCase)) pfad = pfad[..^DateiSpeicher.FruehereEndung.Length];
        if (!pfad.EndsWith(DateiSpeicher.Dateiendung, StringComparison.OrdinalIgnoreCase)) pfad += DateiSpeicher.Dateiendung;
        if (File.Exists(pfad))
        {
            await MeldenAsync("Name bereits vergeben", "An diesem Ort gibt es bereits eine Datei mit diesem Namen. Bitte einen anderen Namen wählen.");
            return false;
        }
        if (!await TresorVerlassenAsync()) return false;
        Inhalt = new StartViewModel(this, pfad, neu: true);
        return true;
    }

    [RelayCommand(CanExecute = nameof(HatTresor))]
    private async Task Sperren()
    {
        if (!IstMenueAktiv || Tresor is not { } tresor) return;
        if (await TresorVerlassenAsync()) Inhalt = new StartViewModel(this, tresor.Pfad);
    }

    [RelayCommand(CanExecute = nameof(HatTresor))]
    private async Task MasterpasswortAendern()
    {
        if (IstMenueAktiv && Tresor is { } tresor) await tresor.MasterpasswortAendernAsync();
    }

    [RelayCommand(CanExecute = nameof(HatTresor))]
    private async Task Exportieren(Austauschformat format)
    {
        if (IstMenueAktiv && Tresor is { } tresor) await tresor.ExportierenAsync(format);
    }

    /// <summary>Für einen neuen Tresor bestimmt, der gerade erst angelegt wird.</summary>
    private Austauschdaten? _ausstehenderImport;

    [RelayCommand]
    private async Task Importieren()
    {
        if (!IstMenueAktiv || await Dateiauswahl.ImportAsync() is not { } pfad) return;
        if (Tresor is { } offen && !await offen.BearbeitungAbschliessenAsync()) return;
        Importdatei datei;
        try
        {
            datei = await ImHintergrundAsync(() => Importdatei.Lesen(pfad));
        }
        catch (Exception e) when (Fehlertext(e) is not null)
        {
            await MeldenAsync("Import nicht möglich", e is FileNotFoundException ? "Die Datei wurde nicht gefunden." : Fehlertext(e)!);
            return;
        }

        var ziel = Tresor;
        var dialog = new ImportDialog(datei, Path.GetFileName(pfad), ziel?.Tresorname, ziel?.Vorlagen ?? Vorlagensammlung.FuerNeuenTresor);
        await ZeigenAsync(dialog);
        if (dialog.Ergebnis is not { } daten || Tresor != ziel) return;
        if (!dialog.InNeuen) await ziel!.ImportierenAsync(daten, dialog.Zielverzeichnis);
        else if (await NeuerTresorAnlegenAsync()) _ausstehenderImport = daten;
    }

    // ---- Menü "Tools" ----

    [RelayCommand]
    private async Task Generator()
    {
        if (IstMenueAktiv) await ZeigenAsync(new GeneratorDialog(Kopieren));
    }

    // ---- Menü "Einstellungen" ----

    /// <summary>Schützt oder öffnet alle Fenster. Vom Rahmen der Anwendung gesetzt.</summary>
    public Action<bool>? BildschirmschutzSetzen { get; init; }

    /// <summary>Wird absichtlich nicht gemerkt: Nach jedem Start ist der Schutz wieder aktiv.</summary>
    [ObservableProperty]
    public partial bool AufnahmenErlaubt { get; private set; }

    [RelayCommand]
    private void AufnahmenUmschalten()
    {
        AufnahmenErlaubt = !AufnahmenErlaubt;
        BildschirmschutzSetzen?.Invoke(!AufnahmenErlaubt);
    }

    [ObservableProperty]
    public partial Erscheinung Erscheinung { get; private set; }

    public int SperreNachMinuten => Einstellungen.SperreNachMinuten;

    [RelayCommand]
    private void ErscheinungWaehlen(Erscheinung wahl)
    {
        Einstellungen.Erscheinung = wahl;
        Einstellungen.Speichern();
        ErscheinungAnwenden();
    }

    public void ErscheinungAnwenden()
    {
        Erscheinung = Einstellungen.Erscheinung;
        if (Avalonia.Application.Current is { } app)
            app.RequestedThemeVariant = Erscheinung switch
            {
                Erscheinung.Hell => Avalonia.Styling.ThemeVariant.Light,
                Erscheinung.Dunkel => Avalonia.Styling.ThemeVariant.Dark,
                _ => Avalonia.Styling.ThemeVariant.Default,
            };
    }

    [RelayCommand]
    private void SperrzeitWaehlen(int minuten)
    {
        Einstellungen.SperreNachMinuten = minuten;
        Einstellungen.Speichern();
        OnPropertyChanged(nameof(SperreNachMinuten));
    }

    [RelayCommand(CanExecute = nameof(HatTresor))]
    private async Task Vorlagen()
    {
        if (IstMenueAktiv && Tresor is { } tresor && await tresor.BearbeitungAbschliessenAsync()) await ZeigenAsync(new VorlagenDialog(tresor));
    }

    // ---- Menü "Hilfe" ----

    /// <summary>Auflösung und Skalierung der Bildschirme. Vom Rahmen der Anwendung gesetzt.</summary>
    public Func<string>? Bildschirme { get; init; }

    [RelayCommand]
    private async Task Hilfe(Hilfethema thema)
    {
        if (!IstMenueAktiv) return;
        string? ordner = Tresor is { } tresor ? new DateiSpeicher(tresor.Pfad).BackupOrdner : null;
        await ZeigenAsync(new HilfeDialog(thema, Directory.Exists(ordner) ? () => Webadressen.OrdnerOeffnenAsync(ordner) : null));
    }

    [RelayCommand]
    private async Task Info()
    {
        if (IstMenueAktiv) await ZeigenAsync(new InfoDialog(this));
    }

    // ---- Dialoge ----

    /// <summary>Zeigt den Dialog über dem bisherigen Inhalt, auch über einem anderen Dialog.</summary>
    public async Task ZeigenAsync(DialogViewModel dialog)
    {
        _dialoge.Push(dialog);
        Dialog = dialog;
        await dialog.Geschlossen;
        _dialoge.Pop();
        Dialog = _dialoge.TryPeek(out var darunter) ? darunter : null;
    }

    public async Task<bool> FragenAsync(FrageDialog frage)
    {
        await ZeigenAsync(frage);
        return frage.Ergebnis;
    }

    public Task MeldenAsync(string titel, string text) => ZeigenAsync(new FrageDialog(titel, text, "OK", abbrechen: null));

    // ---- Tresor ----

    public void TresorAnzeigen(TresorSitzung sitzung, string pfad)
    {
        Einstellungen.LetzterTresor = pfad;
        Einstellungen.Speichern();
        EingabeMelden();
        var tresor = new TresorViewModel(this, sitzung, pfad);
        var import = _ausstehenderImport;
        Inhalt = tresor;
        _ = NachDemOeffnenAsync(tresor, import);
    }

    private static async Task NachDemOeffnenAsync(TresorViewModel tresor, Austauschdaten? import)
    {
        await tresor.AbgleichSpeichernAsync();
        if (import is not null) await tresor.ImportierenAsync(import, null);
    }

    // Wird der neue Tresor doch nicht angelegt, soll der Klartext nicht im Speicher bleiben
    partial void OnInhaltChanged(ObservableObject value) => _ausstehenderImport = null;

    public void StartAnzeigen() => Inhalt = new StartViewModel(this, Einstellungen.LetzterTresor);

    /// <summary>Führt rechenintensive Arbeit im Hintergrund aus. Eine Sperre wartet so lange.</summary>
    public async Task<T> ImHintergrundAsync<T>(Func<T> arbeit)
    {
        Arbeitet = true;
        try
        {
            return await Task.Run(arbeit);
        }
        finally
        {
            Arbeitet = false;
            if (_sperreAusstehend) Avalonia.Threading.Dispatcher.UIThread.Post(SofortSperren);
        }
    }

    /// <returns>false, wenn der Benutzer beim Tresor bleiben möchte.</returns>
    private async Task<bool> TresorVerlassenAsync()
    {
        if (Tresor is not { } tresor) return true;
        if (!await tresor.DarfGeschlossenWerdenAsync()) return false;
        tresor.SitzungBeenden();
        await Kopieren.EigenesLoeschenAsync();
        return true;
    }

    // ---- Automatische Sperre ----

    public void EingabeMelden() => _letzteEingabe = Zeiten.Uhr.GetTimestamp();

    public void UntaetigkeitPruefen()
    {
        if (HatTresor && Zeiten.Uhr.GetElapsedTime(_letzteEingabe) >= TimeSpan.FromMinutes(SperreNachMinuten)) SofortSperren();
    }

    /// <summary>
    /// Sperrt ohne Rückfrage, etwa weil niemand mehr am Gerät ist. Eine angefangene Bearbeitung
    /// überschreibt dabei nichts, sondern wird als eigene Tresorschublade gesichert.
    /// </summary>
    public void SofortSperren()
    {
        if (Tresor is not { } tresor)
        {
            _sperreAusstehend = false;
            return;
        }
        _sperreAusstehend = Arbeitet;
        if (Arbeitet) return;

        foreach (var dialog in _dialoge.ToArray()) dialog.Schliessen();
        string? hinweis = tresor.OhneRueckfrageSichern();
        tresor.SitzungBeenden();
        _ = Kopieren.EigenesLoeschenAsync();
        Inhalt = new StartViewModel(this, tresor.Pfad) { Hinweis = hinweis ?? "Der Tresor wurde automatisch gesperrt." };
    }

    // ---- Beenden ----

    /// <returns>false, wenn die Anwendung offen bleiben soll.</returns>
    public async Task<bool> DarfBeendetWerdenAsync() => Tresor is not { } tresor || await tresor.DarfGeschlossenWerdenAsync();

    /// <summary>Sperrt den Tresor und leert die Zwischenablage vollständig.</summary>
    public Task BeendenAsync()
    {
        Tresor?.SitzungBeenden();
        return Kopieren.AllesLoeschenAsync();
    }

    /// <summary>Verständliche Meldung für erwartete Fehler, sonst null.</summary>
    public static string? Fehlertext(Exception fehler) => fehler switch
    {
        TresorException => fehler.Message,
        FileNotFoundException or DirectoryNotFoundException => "Die Tresordatei wurde nicht gefunden.",
        UnauthorizedAccessException => "Kein Zugriff auf die Datei oder den Ordner.",
        IOException => "Auf die Datei konnte nicht zugegriffen werden: " + fehler.Message,
        _ => null,
    };
}
