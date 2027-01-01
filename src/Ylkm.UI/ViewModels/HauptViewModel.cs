using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Austausch;
using Ylkm.Core;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Dienste;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

/// <summary>Rahmen der Anwendung: Menü, Dialoge, Sperre und Wechsel zwischen Startansicht und Tresor.</summary>
public sealed partial class HauptViewModel : ObservableObject
{
    private readonly Stack<DialogViewModel> _dialoge = new();

    /// <summary>Wo die Vorlagen in der jeweiligen Oberfläche zu finden sind.</summary>
    public string Vorlagenweg => IstMobil ? T("Mehr > Vorlagen") : T("Einstellungen > Vorlagen");
    private long _letzteEingabe;

    public HauptViewModel(IDateiauswahl dateiauswahl, IZwischenablage zwischenablage, IWebadressen webadressen,
        Einstellungen einstellungen, string? startdatei = null, Zeiten? zeiten = null, Dateizugriff? dateien = null)
    {
        Zeiten = zeiten ?? new Zeiten();
        Dateien = dateien ?? new Dateizugriff();
        Dateiauswahl = dateiauswahl;
        Webadressen = webadressen;
        Kopieren = new Kopierdienst(zwischenablage, Zeiten.ZwischenablageFuer);
        Einstellungen = einstellungen;
        Inhalt = new StartViewModel(this, startdatei ?? einstellungen.LetzterTresor);
        EingabeMelden();
    }

    public IDateiauswahl Dateiauswahl { get; }
    public Dateizugriff Dateien { get; }

    /// <summary>Android: Bedienung mit dem Finger, kein Fenster.</summary>
    public bool IstMobil { get; init; }
    public string SystemErscheinung => IstMobil ? T("Wie das System") : T("Wie Windows");

    /// <summary>Android: true für helle Symbole auf dunklem Grund.</summary>
    public Action<bool>? LeistenAnpassen { get; init; }

    /// <summary>Nur auf Mobilgeräten gesetzt, sonst schließt das Fenster.</summary>
    public Action? AnwendungBeenden { get; init; }
    public IWebadressen Webadressen { get; }
    public Kopierdienst Kopieren { get; }
    public Einstellungen Einstellungen { get; }
    public Zeiten Zeiten { get; }
    /// <summary>Android, falls das Gerät ihn anbietet.</summary>
    public IFingerabdruck? Fingerabdruck { get; init; }

    public Vorlagensammlung Vorlagensammlung { get; init; } = new();

    /// <summary><see cref="StartViewModel"/> oder <see cref="TresorViewModel"/>.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatTresor))]
    [NotifyCanExecuteChangedFor(nameof(SperrenCommand), nameof(MasterpasswortAendernCommand), nameof(VorlagenCommand),
        nameof(ExportierenCommand))]
    public partial ObservableObject Inhalt { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatDialog), nameof(IstMenueAktiv), nameof(Seite), nameof(HatSeite), nameof(Kleindialog), nameof(HatKleindialog))]
    public partial DialogViewModel? Dialog { get; private set; }

    /// <summary>Eine Schlüsselableitung läuft im Hintergrund.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstMenueAktiv))]
    public partial bool Arbeitet { get; private set; }

    /// <summary>Mobil: Umfangreiche Dialoge füllen den Bildschirm. Der oberste davon, auch wenn gerade eine Rückfrage darüber steht.</summary>
    public DialogViewModel? Seite => _dialoge.FirstOrDefault(d => d.IstSeite);
    public bool HatSeite => Seite is not null;

    /// <summary>Mobil: kurze Rückfrage über der Seite.</summary>
    public DialogViewModel? Kleindialog => Dialog is { IstSeite: false } klein ? klein : null;
    public bool HatKleindialog => Kleindialog is not null;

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
        if (!IstMenueAktiv || await Dateiauswahl.NeuAsync(T("Mein Tresor")) is not { } pfad) return false;
        pfad = Dateien.OrtFuerNeuen(pfad);
        if (Dateien.Speicher(pfad).Vorhanden)
        {
            await MeldenAsync(T("Name bereits vergeben"), T("An diesem Ort gibt es bereits eine Datei mit diesem Namen. Bitte einen anderen Namen wählen."));
            return false;
        }
        if (!await TresorVerlassenAsync())
        {
            Dateien.NeuenVerwerfen(pfad);
            return false;
        }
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
        var vorher = Inhalt;
        try
        {
            datei = await ImHintergrundAsync(() =>
            {
                using var quelle = Dateien.Lesen(pfad);
                return Importdatei.Lesen(quelle, Dateien.Dateiname(pfad));
            }, mitSchluessel: false);
        }
        catch (Exception e) when (Fehlertext(e) is not null)
        {
            await MeldenAsync(T("Import nicht möglich"), e is FileNotFoundException ? T("Die Datei wurde nicht gefunden.") : Fehlertext(e)!);
            return;
        }

        if (datei.Kdbx is { } verschluesselt)
        {
            Austauschdaten? gelesen = null;
            var frage = new KdbxDialog(Dateien.Dateiname(pfad), SchluesseldateiWaehlenAsync, async (passwort, schluesseldatei) =>
            {
                try
                {
                    gelesen = await ImHintergrundAsync(() => KdbxImport.Lesen(verschluesselt, passwort, schluesseldatei), mitSchluessel: false);
                    return null;
                }
                catch (Core.TresorException e) { return e.Message; }
            });
            await ZeigenAsync(frage);
            frage.Bereinigen();
            if (!frage.Bestaetigt || gelesen is null) return;
            datei = new Importdatei(gelesen, null);
        }

        if (Inhalt != vorher) return; // inzwischen gesperrt
        var ziel = Tresor;
        var dialog = new ImportDialog(datei, Dateien.Dateiname(pfad), ziel?.Tresorname, ziel?.Vorlagen ?? Vorlagensammlung.FuerNeuenTresor);
        await ZeigenAsync(dialog);
        if (dialog.Ergebnis is not { } daten || Tresor != ziel) return;
        if (!dialog.InNeuen) await ziel!.ImportierenAsync(daten, dialog.Zielverzeichnis);
        else if (await NeuerTresorAnlegenAsync()) _ausstehenderImport = daten;
    }

    private async Task<(string Name, byte[] Inhalt)?> SchluesseldateiWaehlenAsync()
    {
        if (await Dateiauswahl.SchluesseldateiAsync() is not { } pfad) return null;
        return await ImHintergrundAsync(() =>
        {
            using var quelle = Dateien.Lesen(pfad);
            return (Dateien.Dateiname(pfad), Core.Speicherung.Dateihilfe.BegrenztLesen(quelle, Importdatei.MaxGroesse) ?? throw new Core.TresorException(T("Die Datei ist zu groß für einen Import.")));
        }, mitSchluessel: false);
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

    /// <summary>Windows hat den Schutz abgelehnt, etwa auf manchen virtuellen Rechnern.</summary>
    [ObservableProperty]
    public partial bool AufnahmeschutzFehlt { get; set; }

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

    /// <summary>„system“, „de“ oder „en“.</summary>
    public string Sprachwahl => Einstellungen.Sprache ?? "system";

    /// <summary>Die Ansichten müssen sich neu aufbauen.</summary>
    public event Action? SpracheGewechselt;

    [RelayCommand]
    private void SpracheWaehlen(string wahl)
    {
        Einstellungen.Sprache = wahl is Core.Sprache.Deutsch or Core.Sprache.Englisch ? wahl : null;
        Einstellungen.Speichern();
        Setzen(Einstellungen.Sprache);
        Tresor?.SpracheAnwenden();
        // Erst nach dem Schließen des Menüs, zu dem der Befehl gehört
        Avalonia.Threading.Dispatcher.UIThread.Post(() => SpracheGewechselt?.Invoke());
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
        string? ordner = Tresor is { } tresor ? Dateien.BackupOrdner(tresor.Pfad) : null;
        Func<Task>? oeffnen = Dateien.InterneBackups() is not null ? BackupsZeigenAsync
            : ordner is not null ? () => Webadressen.OrdnerOeffnenAsync(ordner) : null;
        await ZeigenAsync(new HilfeDialog(thema, oeffnen, IstMobil));
    }

    /// <summary>Android: Backups liegen im geschützten Bereich der Anwendung und müssen dort erst herausgeholt werden.</summary>
    [RelayCommand]
    private Task Backups() => IstMenueAktiv ? BackupsZeigenAsync() : Task.CompletedTask;

    private async Task BackupsZeigenAsync()
    {
        var dialog = new BackupsDialog(Dateien.InterneBackups() ?? []);
        await ZeigenAsync(dialog);
        if (dialog.Auswahl is not { Stand: var stand } || !dialog.Bestaetigt) return;
        if (await Dateiauswahl.NeuAsync(F($"{stand.Tresorname} wiederhergestellt")) is not { } ort) return;
        try
        {
            if (Dateien.Speicher(ort).Vorhanden) throw new TresorException(T("An diesem Ort gibt es bereits eine Datei mit Inhalt. Bitte einen anderen Namen wählen."));
            byte[] inhalt = await File.ReadAllBytesAsync(stand.Pfad);
            await using (var ziel = Dateien.Schreiben(ort)) await ziel.WriteAsync(inhalt);
        }
        catch (Exception e) when (Fehlertext(e) is not null)
        {
            await MeldenAsync(T("Wiederherstellen nicht möglich"), Fehlertext(e)!);
            return;
        }
        await MeldenAsync(T("Backup gespeichert"), F($"Der Stand liegt jetzt als „{Dateien.Dateiname(ort)}“ bereit. Über {(IstMobil ? T("Mehr > Anderen Tresor öffnen") : T("Datei > Tresor öffnen"))} auswählen, es gilt das damalige Master-Passwort."));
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
        if (SperreAusstehend)
        {
            // Während des Öffnens wurde gesperrt, etwa weil der Bildschirm ausging
            sitzung.Dispose();
            SperreAusstehend = false;
            return;
        }
        Einstellungen.LetzterTresor = pfad;
        Einstellungen.Speichern();
        EingabeMelden();
        var tresor = new TresorViewModel(this, sitzung, pfad);
        var import = _ausstehenderImport;
        Inhalt = tresor;
        _ = NachDemOeffnenAsync(tresor, import);
    }

    private async Task NachDemOeffnenAsync(TresorViewModel tresor, Austauschdaten? import)
    {
        await tresor.AbgleichSpeichernAsync();
        if (import is not null) await tresor.ImportierenAsync(import, null);
        await FingerabdruckAnbietenAsync(tresor);
    }

    /// <summary>Einmal je Tresor, nach dem ersten Öffnen mit dem Master-Passwort.</summary>
    private async Task FingerabdruckAnbietenAsync(TresorViewModel tresor)
    {
        if (Fingerabdruck is not { Verfuegbar: true } finger || tresor.IstGesperrt || tresor.HatSpeicherfehler || finger.Eingerichtet(tresor.Pfad)) return;
        string kennung = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(tresor.Pfad)));
        if (!Einstellungen.FingerabdruckGefragt.Add(kennung)) return;
        Einstellungen.Speichern();
        if (await FragenAsync(new FrageDialog(T("Mit Fingerabdruck anmelden"),
                T("Möchten Sie sich zukünftig schneller per Fingerabdruck anmelden? Das Master-Passwort gilt weiterhin und wird nicht gespeichert. Unter „Mehr“ lässt sich das jederzeit ändern."),
                T("Ja"), T("Nein danke"))))
            await tresor.FingerabdruckSetzenAsync(true);
    }

    // Wird der neue Tresor doch nicht angelegt, soll der Klartext nicht im Speicher bleiben
    partial void OnInhaltChanged(ObservableObject value) => _ausstehenderImport = null;

    public void StartAnzeigen() => Inhalt = new StartViewModel(this, Einstellungen.LetzterTresor);

    private int _laeuft, _laeuftMitSchluessel;

    /// <summary>Führt rechenintensive Arbeit im Hintergrund aus.</summary>
    /// <param name="mitSchluessel">Die Arbeit braucht den Schlüssel des Tresors, eine Sperre muss so lange warten.</param>
    public async Task<T> ImHintergrundAsync<T>(Func<T> arbeit, bool mitSchluessel = true)
    {
        _laeuft++;
        if (mitSchluessel) _laeuftMitSchluessel++;
        Arbeitet = true;
        try
        {
            return await Task.Run(arbeit);
        }
        finally
        {
            if (mitSchluessel) _laeuftMitSchluessel--;
            Arbeitet = --_laeuft > 0;
            if (SperreAusstehend) Avalonia.Threading.Dispatcher.UIThread.Post(SofortSperren);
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

    /// <summary>Die Sperre ist verlangt, muss aber noch auf den Hintergrund warten. Der Inhalt ist so lange abgedeckt.</summary>
    [ObservableProperty]
    public partial bool SperreAusstehend { get; private set; }

    /// <summary>Auch ohne Tresor kann gerade ein Import offen sein, dessen Klartext nicht liegen bleiben soll.</summary>
    private bool HatImport => _ausstehenderImport is not null || _dialoge.Any(d => d is ImportDialog or KdbxDialog);

    public void EingabeMelden() => _letzteEingabe = Zeiten.Uhr.GetTimestamp();

    public TimeSpan BisZurSperre => TimeSpan.FromMinutes(SperreNachMinuten) - Zeiten.Uhr.GetElapsedTime(_letzteEingabe) is var rest && rest > TimeSpan.Zero ? rest : TimeSpan.Zero;

    public void UntaetigkeitPruefen()
    {
        if ((HatTresor || HatImport) && Zeiten.Uhr.GetElapsedTime(_letzteEingabe) >= TimeSpan.FromMinutes(SperreNachMinuten)) SofortSperren();
    }

    /// <summary>
    /// Sperrt ohne Rückfrage, etwa weil niemand mehr am Gerät ist. Eine angefangene Bearbeitung
    /// überschreibt dabei nichts, sondern wird als eigene Tresorschublade gesichert.
    /// </summary>
    public void SofortSperren()
    {
        Fingerabdruck?.Abbrechen();
        SperreAusstehend = _laeuftMitSchluessel > 0;
        if (Tresor is not { } tresor)
        {
            foreach (var dialog in _dialoge.Where(d => d is ImportDialog or KdbxDialog or GeneratorDialog).ToArray())
            {
                dialog.Bereinigen();
                dialog.Schliessen();
            }
            // Ohne den Import soll auch kein leerer Tresor entstehen
            if (Inhalt is StartViewModel start && !SperreAusstehend) start.BeiSperre(_ausstehenderImport is not null);
            return;
        }
        if (SperreAusstehend)
        {
            // Der Hintergrund braucht den Schlüssel noch kurz. Zu sehen ist ab sofort nichts mehr.
            _ = Kopieren.EigenesLoeschenAsync();
            return;
        }

        foreach (var dialog in _dialoge.ToArray())
        {
            dialog.Bereinigen();
            dialog.Schliessen();
        }
        string? hinweis = tresor.OhneRueckfrageSichern();
        tresor.SitzungBeenden();
        _ = Kopieren.EigenesLoeschenAsync();
        Inhalt = new StartViewModel(this, tresor.Pfad) { Hinweis = hinweis ?? T("Der Tresor wurde automatisch gesperrt.") };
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
        FileNotFoundException or DirectoryNotFoundException => T("Die Tresordatei wurde nicht gefunden."),
        UnauthorizedAccessException => T("Kein Zugriff auf die Datei oder den Ordner."),
        IOException => T("Auf die Datei konnte nicht zugegriffen werden: ") + fehler.Message,
        _ => null,
    };
}
