using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Austausch;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.UI.Dienste;

namespace Ylkm.UI.ViewModels;

/// <summary>Geöffneter Tresor. Jede Änderung wird sofort gespeichert.</summary>
public sealed partial class TresorViewModel : ObservableObject
{
    private readonly HauptViewModel _haupt;
    private readonly TresorSitzung _sitzung;
    private readonly Dictionary<Guid, KnotenViewModel> _bekannt = [];
    private readonly KnotenViewModel _favoriten = KnotenViewModel.NeueFavoritenliste();
    private IReadOnlyList<Vorlage> _vorlagenstand;
    private bool _abgleichSpeichern;

    public TresorViewModel(HauptViewModel haupt, TresorSitzung sitzung, string pfad)
    {
        _haupt = haupt;
        _sitzung = sitzung;
        Pfad = pfad;
        var abgleich = haupt.Vorlagensammlung.Abgleichen(sitzung.Verwaltung);
        _vorlagenstand = [.. Vorlagen];
        _abgleichSpeichern = abgleich.Geaendert;
        if (abgleich.Uebernommen.Count > 0)
            Uebernahmetext = $"Aus anderen Tresoren übernommene Vorlagen: {string.Join(", ", abgleich.Uebernommen)}";
        BaumAktualisieren();
    }

    public string Pfad { get; }

    /// <summary>Einmalig nach dem Öffnen, wenn Vorlagen aus anderen Tresoren hinzukamen.</summary>
    public string? Uebernahmetext { get; }

    /// <summary>Nach dem Anzeigen aufrufen: speichert, was der Abgleich der Vorlagen geändert hat.</summary>
    public Task AbgleichSpeichernAsync()
    {
        if (!_abgleichSpeichern) return Task.CompletedTask;
        _abgleichSpeichern = false;
        return SpeichernAsync(mitBackup: true);
    }

    public string Tresorname => Path.GetFileNameWithoutExtension(Pfad);
    public IAsyncRelayCommand SperrenCommand => _haupt.SperrenCommand;
    public ObservableCollection<KnotenViewModel> Baum { get; } = [];
    public IReadOnlyList<PapierkorbEintrag> Papierkorb => _sitzung.Verwaltung.Dokument.Papierkorb;
    public IReadOnlyList<Vorlage> Vorlagen => IstGesperrt ? [] : _sitzung.Verwaltung.Dokument.Vorlagen;
    public bool IstGesperrt => _sitzung.IstGesperrt;
    public TimeSpan UmbenennenNach => _haupt.Zeiten.UmbenennenNach;
    public Einstellungen Einstellungen => _haupt.Einstellungen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatAuswahl), nameof(HatGewaehlte), nameof(ZeigtPlatzhalter), nameof(HatVerzeichnis), nameof(IstSchubladeGewaehlt), nameof(AuswahlAngaben), nameof(IstVirtuellGewaehlt), nameof(FavoritText))]
    [NotifyCanExecuteChangedFor(nameof(UmbenennenCommand), nameof(VerschiebenNachCommand), nameof(LoeschenCommand), nameof(KopierenCommand),
        nameof(KopierenNachCommand), nameof(BearbeitenCommand), nameof(FavoritUmschaltenCommand))]
    public partial KnotenViewModel? Auswahl { get; set; }

    [ObservableProperty]
    public partial bool IstLeer { get; private set; }

    [ObservableProperty]
    public partial string PapierkorbText { get; private set; } = "";

    /// <summary>Gesetzt, solange die letzte Änderung nicht gespeichert werden konnte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatSpeicherfehler))]
    public partial string? Speicherfehler { get; private set; }

    public bool HatSpeicherfehler => Speicherfehler is not null;
    /// <summary>Etwas, das sich umbenennen, verschieben oder löschen lässt, also nichts aus den Favoriten.</summary>
    public bool HatAuswahl => Auswahl is { IstVirtuell: false };
    public bool IstVirtuellGewaehlt => Auswahl is { IstVirtuell: true };
    public bool IstSchubladeGewaehlt => Auswahl is { IstVerzeichnis: false };
    public bool HatVerzeichnis => Auswahl is { IstVerzeichnis: true };

    /// <summary>Inhalt der gewählten Tresorschublade oder null.</summary>
    [ObservableProperty]
    public partial SchubladeViewModel? Schublade { get; private set; }

    partial void OnAuswahlChanged(KnotenViewModel? value)
    {
        if (value is not null)
        {
            MarkierungAufheben();
            _anker = value.IstVirtuell ? null : value;
        }
        if (value is { IstVerzeichnis: false } && Schublade?.Id == value.Id) return;
        Schublade?.Verdecken();
        Schublade = value is { IstVerzeichnis: false } && _sitzung.Verwaltung.SchubladeSuchen(value.Id) is { } schublade
            ? new SchubladeViewModel(this, _haupt, schublade) : null;
        OnPropertyChanged(nameof(FavoritText));
    }

    public string AuswahlAngaben => Auswahl switch
    {
        { IstFavoritenliste: true } f => $"{SchubladenText(f.Kinder.Count)} als Favorit markiert. Sie liegen weiterhin in ihrem eigenen Verzeichnis.",
        { IstVerzeichnis: true } v when _sitzung.Verwaltung.VerzeichnisSuchen(v.Id) is { } verzeichnis =>
            $"Verzeichnis mit {Inhaltstext(verzeichnis)}",
        _ => "",
    };

    // ---- Anlegen, umbenennen, verschieben, löschen ----

    [RelayCommand]
    private Task NeuesVerzeichnis() =>
        AnlegenAsync("Neues Verzeichnis", null, (v, ort, dialog) => v.VerzeichnisAnlegen(ort, dialog.Ergebnis!).Id);

    [RelayCommand]
    private async Task NeueSchublade()
    {
        var vorlagen = _sitzung.Verwaltung.AlleVorlagen.ToList();
        if (await AnlegenAsync("Neue Tresorschublade", vorlagen,
                (v, ort, dialog) => v.SchubladeAnlegen(ort, dialog.Ergebnis!, dialog.Vorlage).Id))
            Schublade?.BearbeitenCommand.Execute(null); // gleich ausfüllen
    }

    private async Task<bool> AnlegenAsync(string titel, IReadOnlyList<Vorlage>? vorlagen, Func<Tresorverwaltung, Guid, NameDialog, Guid> anlegen)
    {
        if (!await BearbeitungAbschliessenAsync()) return false;
        // In das gewählte Verzeichnis, sonst neben die gewählte Tresorschublade
        var gewaehlt = Echt(Auswahl);
        var ort = gewaehlt is { IstVerzeichnis: true } ? gewaehlt : gewaehlt?.Eltern;
        var dialog = new NameDialog(ort is null ? titel : $"{titel} in „{ort.Name}“", "Anlegen", vorlagen: vorlagen);
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is null) return false;

        Guid neu = Guid.Empty;
        await AendernAsync(v => neu = anlegen(v, ort?.Id ?? v.Dokument.Wurzel.Id, dialog));
        if (!_bekannt.TryGetValue(neu, out var knoten)) return false;
        Zeigen(knoten);
        return true;
    }

    [RelayCommand(CanExecute = nameof(HatAuswahl))]
    private async Task Umbenennen()
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        if (Auswahl is not { IstVirtuell: false } knoten) return;
        var dialog = new NameDialog($"{knoten.Art} umbenennen", "Umbenennen", knoten.Name);
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is { } name && name != knoten.Name) await AendernAsync(v => v.Umbenennen(knoten.Id, name));
    }

    /// <summary>Wie der Knopf „Bearbeiten“ in der Tresorschublade.</summary>
    [RelayCommand(CanExecute = nameof(IstSchubladeGewaehlt))]
    private void Bearbeiten()
    {
        if (Schublade is { IstBearbeitung: false } schublade) schublade.BearbeitenCommand.Execute(null);
    }

    /// <summary>Markiertes oder das eine Gewählte, in der Reihenfolge des Baums.</summary>
    private IReadOnlyList<KnotenViewModel> Gewaehlte => HatMarkierung ? Markiert : Auswahl is { IstVirtuell: false } knoten ? [knoten] : [];

    /// <summary>Kopie mit allen Inhalten, jeweils direkt hinter dem Original.</summary>
    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task Kopieren()
    {
        if (await BearbeitungAbschliessenAsync() && HatGewaehlte) await KopierenAsync(Gewaehlte, null);
    }

    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task VerschiebenNach()
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        var knoten = Gewaehlte;
        if (await ZielWaehlenAsync(knoten, "verschieben nach", "Verschieben") is { } ziel) await VerschiebenAsync(knoten, ziel);
    }

    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task KopierenNach()
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        var knoten = Gewaehlte;
        if (await ZielWaehlenAsync(knoten, "kopieren nach", "Kopieren") is { } ziel) await KopierenAsync(knoten, ziel);
    }

    private async Task<Guid?> ZielWaehlenAsync(IReadOnlyList<KnotenViewModel> knoten, string frage, string ok)
    {
        if (knoten.Count == 0) return null;
        var ziele = new List<Zielverzeichnis> { new(_sitzung.Verwaltung.Dokument.Wurzel.Id, "Oberste Ebene", 0) };
        Sammeln(Baum, 1);
        var dialog = new ZielDialog($"{Benennung(knoten)} {frage}", ok, ziele);
        await _haupt.ZeigenAsync(dialog);
        return dialog.Ergebnis?.Id;

        void Sammeln(IEnumerable<KnotenViewModel> liste, int tiefe)
        {
            foreach (var k in liste.Where(k => k is { IstVerzeichnis: true, IstVirtuell: false } && !knoten.Contains(k)))
            {
                ziele.Add(new Zielverzeichnis(k.Id, k.Name, tiefe));
                Sammeln(k.Kinder, tiefe + 1);
            }
        }
    }

    private async Task VerschiebenAsync(IReadOnlyList<KnotenViewModel> knoten, Guid ziel, Guid? nachbar = null, bool danach = false)
    {
        if (await AendernAsync(v => v.Verschieben([.. knoten.Select(k => k.Id)], ziel, nachbar, danach), mitBackup: knoten.Count > 1))
            Zeigen(knoten);
    }

    private async Task KopierenAsync(IReadOnlyList<KnotenViewModel> knoten, Guid? ziel, Guid? nachbar = null, bool danach = false)
    {
        IReadOnlyList<Guid> neu = [];
        if (await AendernAsync(v => neu = v.Kopieren([.. knoten.Select(k => k.Id)], ziel, nachbar, danach), mitBackup: knoten.Count > 1))
            Zeigen([.. neu.Where(_bekannt.ContainsKey).Select(id => _bekannt[id])]);
    }

    /// <summary>„Name“ oder zum Beispiel „1 Verzeichnis und 2 Tresorschubladen“.</summary>
    public static string Benennung(IReadOnlyList<KnotenViewModel> knoten)
    {
        if (knoten.Count == 1) return $"„{knoten[0].Name}“";
        int verzeichnisse = knoten.Count(k => k.IstVerzeichnis), schubladen = knoten.Count - verzeichnisse;
        return string.Join(" und ", new[]
        {
            verzeichnisse switch { 0 => "", 1 => "1 Verzeichnis", _ => $"{verzeichnisse} Verzeichnisse" },
            schubladen == 0 ? "" : SchubladenText(schubladen),
        }.Where(x => x != ""));
    }

    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task Loeschen()
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        if (HatMarkierung)
        {
            if (KannMarkierteLoeschen) await MarkierteLoeschenAsync();
            else await _haupt.MeldenAsync("Verzeichnisse einzeln löschen",
                "Zur Sicherheit lassen sich mehrere Einträge nur gemeinsam löschen, wenn kein Verzeichnis markiert ist.");
            return;
        }
        if (Auswahl is not { IstVirtuell: false } knoten) return;
        string text = knoten.IstVerzeichnis
            ? $"„{knoten.Name}“ mit {Inhaltstext(_sitzung.Verwaltung.VerzeichnisSuchen(knoten.Id)!)} in den Papierkorb verschieben?"
            : $"„{knoten.Name}“ in den Papierkorb verschieben?";
        if (await _haupt.FragenAsync(new FrageDialog($"{knoten.Art} löschen", text, "In den Papierkorb")))
            await AendernAsync(v => v.Loeschen(knoten.Id));
    }

    // ---- Favoriten ----

    public string FavoritText => Auswahl is { IstVerweis: true } || Schublade is { IstFavorit: true } ? "Aus Favoriten entfernen" : "Als Favorit markieren";

    [RelayCommand(CanExecute = nameof(IstSchubladeGewaehlt))]
    private async Task FavoritUmschalten()
    {
        if (await BearbeitungAbschliessenAsync() && Schublade is { } schublade) await FavoritSetzenAsync(schublade.Id, !schublade.IstFavorit);
    }

    public Task FavoritSetzenAsync(Guid schubladenId, bool favorit) => AendernAsync(v => v.FavoritSetzen(schubladenId, favorit));

    /// <summary>Zu einem Verweis die Tresorschublade an ihrem eigentlichen Ort, null für die Favoritenliste selbst.</summary>
    private KnotenViewModel? Echt(KnotenViewModel? knoten) =>
        knoten is not { IstVirtuell: true } ? knoten : knoten.IstVerweis ? _bekannt.GetValueOrDefault(knoten.Id) : null;

    // ---- Alles auf- und zuklappen ----

    [RelayCommand]
    private void AllesAufklappen() => AlleSetzen(true);

    [RelayCommand]
    private void AllesZuklappen()
    {
        MarkierungAufheben(); // sonst bliebe Unsichtbares markiert
        AlleSetzen(false);
    }

    private void AlleSetzen(bool aufgeklappt)
    {
        foreach (var k in Zeilen(Baum, nurSichtbare: false).Where(k => k.IstVerzeichnis)) k.IstAufgeklappt = aufgeklappt;
    }

    // ---- Mehrere Einträge markieren ----

    private KnotenViewModel? _anker;

    /// <summary>Leer oder mindestens zwei Einträge, in der Reihenfolge des Baums. <see cref="Auswahl"/> ist dann null.</summary>
    public IReadOnlyList<KnotenViewModel> Markiert { get; private set; } = [];

    public bool HatMarkierung => Markiert.Count > 0;
    public bool HatGewaehlte => HatAuswahl || HatMarkierung;
    public bool ZeigtPlatzhalter => Auswahl is null && !HatMarkierung;

    /// <summary>Verzeichnisse absichtlich nicht: Ein Versehen würde sonst zu viel auf einmal treffen.</summary>
    public bool KannMarkierteLoeschen => HatMarkierung && Markiert.All(k => !k.IstVerzeichnis);

    public string Markierungstext => $"{Benennung(Markiert)} markiert";
    public string Markierungshinweis => "Strg+Klick nimmt einen Eintrag dazu oder heraus, Umschalt+Klick markiert bis dorthin. Markiertes lässt sich mit der Maus verschieben, "
        + "mit gedrückter Strg-Taste kopieren." + (HatMarkierung && !KannMarkierteLoeschen ? " Verzeichnisse lassen sich nur einzeln löschen." : "");
    public string LoeschenText => $"{Markiert.Count} Tresorschubladen löschen …";

    /// <summary>Strg+Klick.</summary>
    public void MarkierungUmschalten(KnotenViewModel knoten)
    {
        if (knoten.IstVirtuell) return;
        var neu = Gewaehlte.ToHashSet();
        if (!neu.Remove(knoten)) neu.Add(knoten);
        MarkierungSetzen(neu);
        if (HatMarkierung) _anker = knoten;
    }

    /// <summary>
    /// Umschalt+Klick: alles Sichtbare vom zuletzt angeklickten Eintrag bis hierher. Von Tresorschublade
    /// zu Tresorschublade ohne die Verzeichnisse dazwischen, sie brächten ihren ganzen Inhalt mit.
    /// </summary>
    public void MarkierenBis(KnotenViewModel knoten)
    {
        if (knoten.IstVirtuell) return;
        var zeilen = Zeilen(Baum, nurSichtbare: true).Where(k => !k.IstVirtuell).ToList();
        var anker = _anker is not null && zeilen.Contains(_anker) ? _anker : knoten;
        int von = zeilen.IndexOf(anker), bis = zeilen.IndexOf(knoten);
        if (bis < 0) return;
        bool auchVerzeichnisse = anker.IstVerzeichnis || knoten.IstVerzeichnis;
        MarkierungSetzen([.. zeilen.Skip(Math.Min(von, bis)).Take(Math.Abs(bis - von) + 1).Where(k => auchVerzeichnisse || !k.IstVerzeichnis)]);
        _anker = anker;
    }

    [RelayCommand]
    public void MarkierungAufheben()
    {
        if (HatMarkierung) MarkierungMelden([]);
    }

    private void MarkierungSetzen(HashSet<KnotenViewModel> knoten)
    {
        if (knoten.Count < 2)
        {
            MarkierungAufheben();
            Auswahl = knoten.FirstOrDefault();
            return;
        }
        Auswahl = null;
        MarkierungMelden([.. Zeilen(Baum, nurSichtbare: false).Where(knoten.Contains)]);
    }

    private void MarkierungMelden(IReadOnlyList<KnotenViewModel> neu)
    {
        foreach (var k in Markiert) k.IstMarkiert = false;
        Markiert = neu;
        foreach (var k in neu) k.IstMarkiert = true;
        OnPropertyChanged(nameof(HatMarkierung));
        OnPropertyChanged(nameof(ZeigtPlatzhalter));
        OnPropertyChanged(nameof(Markierungstext));
        OnPropertyChanged(nameof(Markierungshinweis));
        OnPropertyChanged(nameof(LoeschenText));
        OnPropertyChanged(nameof(HatGewaehlte));
        OnPropertyChanged(nameof(KannMarkierteLoeschen));
        LoeschenCommand.NotifyCanExecuteChanged();
        KopierenCommand.NotifyCanExecuteChanged();
        KopierenNachCommand.NotifyCanExecuteChanged();
        VerschiebenNachCommand.NotifyCanExecuteChanged();
    }

    private static IEnumerable<KnotenViewModel> Zeilen(IEnumerable<KnotenViewModel> liste, bool nurSichtbare)
    {
        foreach (var k in liste)
        {
            yield return k;
            if (nurSichtbare && !k.IstAufgeklappt) continue;
            foreach (var kind in Zeilen(k.Kinder, nurSichtbare)) yield return kind;
        }
    }

    private async Task MarkierteLoeschenAsync()
    {
        var knoten = Markiert;
        var dialog = new MehrereLoeschenDialog([.. knoten.Select(k => new Loeschzeile(k.Name, Ort(k)))]);
        await _haupt.ZeigenAsync(dialog);
        if (!dialog.Bestaetigt) return;
        MarkierungAufheben();
        await AendernAsync(v =>
        {
            foreach (var k in knoten) v.Loeschen(k.Id);
        }, mitBackup: true);

        static string Ort(KnotenViewModel k)
        {
            var namen = new List<string>();
            for (var e = k.Eltern; e is not null; e = e.Eltern) namen.Insert(0, e.Name);
            return string.Join(Tresorsuche.Trenner, namen);
        }
    }

    // ---- Ziehen mit der Maus ----

    /// <param name="ziel">null für die freie Fläche unter dem Baum (oberste Ebene).</param>
    public bool KannAblegen(IReadOnlyList<KnotenViewModel> quellen, KnotenViewModel? ziel, Ablage ablage)
    {
        if (ziel is null) return true;
        if (ziel.IstVirtuell || quellen.Any(q => ziel == q || ziel.LiegtIn(q))) return false;
        return ablage == Ablage.Hinein ? ziel.IstVerzeichnis : quellen.Any(q => q.IstVerzeichnis == ziel.IstVerzeichnis);
    }

    public async Task AblegenAsync(IReadOnlyList<KnotenViewModel> quellen, KnotenViewModel? ziel, Ablage ablage, bool kopieren = false)
    {
        if (IstGesperrt || !KannAblegen(quellen, ziel, ablage)) return;
        var ort = (ablage == Ablage.Hinein ? ziel : ziel?.Eltern)?.Id ?? _sitzung.Verwaltung.Dokument.Wurzel.Id;
        var nachbar = ablage == Ablage.Hinein ? null : ziel?.Id;
        if (kopieren) await KopierenAsync(quellen, ort, nachbar, ablage == Ablage.Danach);
        else await VerschiebenAsync(quellen, ort, nachbar, ablage == Ablage.Danach);
    }

    // ---- Tresorschublade bearbeiten ----

    public bool HatUngespeicherteBearbeitung => Schublade is { HatAenderungen: true };

    /// <summary>Fragt bei ungespeicherten Änderungen nach und verlässt den Bearbeitungsmodus.</summary>
    /// <returns>false, wenn weiter bearbeitet werden soll.</returns>
    public async Task<bool> BearbeitungAbschliessenAsync()
    {
        if (Schublade is not { IstBearbeitung: true } schublade) return !IstGesperrt;
        if (schublade.HatAenderungen)
        {
            var dialog = new UngespeichertDialog(schublade.Name);
            await _haupt.ZeigenAsync(dialog);
            if (IstGesperrt) return false;
            if (dialog.Speichern) return await schublade.SpeichernAsync();
            if (!dialog.Verwerfen) return false;
        }
        schublade.BearbeitungBeenden();
        return true;
    }

    public async Task AuswaehlenAsync(KnotenViewModel? knoten)
    {
        if (knoten != Auswahl && await BearbeitungAbschliessenAsync()) Auswahl = knoten;
    }

    public Task<bool> SchubladeAendernAsync(Guid id, string name, IReadOnlyList<Feld> felder, string notizen, Guid? vorlageId,
        IReadOnlyList<Notizherkunft> herkunft, bool mitBackup) =>
        AendernAsync(v => v.SchubladeAendern(id, name, felder, notizen, vorlageId, herkunft), mitBackup);

    /// <summary>Fragt nach dem Speichern, ob neu angelegte Felder auch in die Vorlage sollen.</summary>
    public async Task NeueFelderAnbietenAsync(Guid schubladenId, IReadOnlyList<Feld> neue)
    {
        if (IstGesperrt || neue.Count == 0 || _sitzung.Verwaltung.SchubladeSuchen(schubladenId) is not { } schublade
            || _sitzung.Verwaltung.VorlageSuchen(schublade.VorlageId) is not { } vorlage) return;

        string namen = string.Join(", ", neue.Select(f => $"„{f.Bezeichnung}“"));
        int andere = AnzahlSchubladen(vorlage.Id) - 1;
        string text = (neue.Count == 1 ? $"Das neue Feld {namen} gehört" : $"Die neuen Felder {namen} gehören")
            + $" bisher nur zu dieser Tresorschublade. Auch in die Vorlage „{vorlage.Name}“ übernehmen?"
            + (andere <= 0 ? "" : $" {(neue.Count == 1 ? "Es erscheint" : "Sie erscheinen")} dann leer auch in {(andere == 1 ? "1 weiteren Tresorschublade" : $"{andere} weiteren Tresorschubladen")}.");
        if (await _haupt.FragenAsync(new FrageDialog("Vorlage erweitern?", text, "In Vorlage übernehmen", "Nur in dieser Schublade")))
            await AendernAsync(v => v.FelderInVorlageUebernehmen(schubladenId, [.. neue.Select(f => f.Id)]), mitBackup: andere > 0);
    }

    /// <summary>Vor einer Sperre ohne Rückfrage. Eine angefangene Bearbeitung wird als Kopie gesichert.</summary>
    /// <returns>Hinweis für die Startansicht oder null.</returns>
    public string? OhneRueckfrageSichern()
    {
        string? hinweis = null;
        bool offen = HatSpeicherfehler;
        if (Schublade is { HatAenderungen: true } schublade && Echt(Auswahl) is { } knoten)
        {
            string name = string.IsNullOrWhiteSpace(schublade.NameEntwurf) ? schublade.Name : schublade.NameEntwurf.Trim();
            var felder = schublade.Entwuerfe.Select(e => new Feld
            {
                Bezeichnung = string.IsNullOrWhiteSpace(e.Bezeichnung) ? "Ohne Bezeichnung" : e.Bezeichnung,
                Typ = e.Typ.Typ, Sensibel = e.Sensibel, Wert = e.Wert,
            }).ToList();
            const string zusatz = " (nicht gespeicherter Entwurf)";
            name = name[..Math.Min(name.Length, Tresorverwaltung.MaxNamenslaenge - zusatz.Length)] + zusatz;
            var verwaltung = _sitzung.Verwaltung;
            var kopie = verwaltung.SchubladeAnlegen(knoten.Eltern?.Id ?? verwaltung.Dokument.Wurzel.Id, name);
            verwaltung.SchubladeAendern(kopie.Id, name, felder, schublade.NotizenEntwurf, null);
            // Ohne Namen: Die Startansicht darf nichts aus dem Tresor verraten.
            hinweis = "Der Tresor wurde automatisch gesperrt. Deine angefangene Bearbeitung liegt dort in einer eigenen Tresorschublade mit dem Zusatz „nicht gespeicherter Entwurf“.";
            offen = true;
        }
        if (!offen) return null;
        try
        {
            // Hat ein anderes Gerät die Datei geändert, bleibt dessen Stand als Backup erhalten.
            _sitzung.Speichern(fremdeAenderungUeberschreiben: true);
            return hinweis;
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            return "Der Tresor wurde automatisch gesperrt. Die letzten Änderungen konnten nicht gespeichert werden.";
        }
    }

    // ---- Vorlagen und Master-Passwort ----

    public async Task VorlageSpeichernAsync(Guid schubladenId)
    {
        var dialog = new NameDialog("Als Vorlage speichern", "Speichern");
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is { } name) await AendernAsync(v => v.VorlageSpeichern(name, schubladenId));
    }

    public int AnzahlSchubladen(Guid vorlageId) => _sitzung.Verwaltung.AuswirkungPruefen(vorlageId, []).Schubladen;

    public static string SchubladenText(int anzahl) => anzahl == 1 ? "1 Tresorschublade" : $"{anzahl} Tresorschubladen";

    public string? VorlagennameZu(Tresorschublade schublade) => _sitzung.Verwaltung.VorlageSuchen(schublade.VorlageId)?.Name;

    public string? VerzeichnisnameZu(Guid schubladenId) => _bekannt.GetValueOrDefault(schubladenId)?.Eltern?.Name;

    public Task VorlageBearbeitenAsync(Vorlage? vorlage) => _haupt.ZeigenAsync(new VorlageBearbeitenDialog(this, vorlage));

    public Task<bool> VerwerfenBestaetigenAsync(string text) =>
        _haupt.FragenAsync(new FrageDialog("Änderungen verwerfen?", text, "Verwerfen", "Weiter bearbeiten", gefaehrlich: true));

    /// <summary>Speichert eine neue oder geänderte Vorlage. Sind Tresorschubladen betroffen, vorher mit Rückfrage und Backup.</summary>
    /// <returns>false, wenn der Dialog offen bleiben soll.</returns>
    public async Task<bool> VorlageUebernehmenAsync(Vorlage? vorlage, string name, IReadOnlyList<VorlagenFeld> felder)
    {
        if (vorlage is null) return await AendernAsync(v => v.VorlageAnlegen(name, felder));

        var auswirkung = _sitzung.Verwaltung.AuswirkungPruefen(vorlage.Id, felder);
        bool betroffen = auswirkung.Schubladen > 0 && !vorlage.Felder.SequenceEqual(felder);
        if (betroffen)
        {
            string text = $"{SchubladenText(auswirkung.Schubladen)} {(auswirkung.Schubladen == 1 ? "wird" : "werden")} an die geänderte Vorlage angepasst. "
                + "Eingetragene Inhalte bleiben erhalten, vorher wird ein Backup angelegt."
                + auswirkung.AusgefuellteBehalten switch
                {
                    0 => "",
                    1 => " Ein aus der Vorlage entferntes Feld ist bereits ausgefüllt und bleibt deshalb stehen.",
                    var n => $" {n} aus der Vorlage entfernte Felder sind bereits ausgefüllt und bleiben deshalb stehen.",
                };
            if (!await _haupt.FragenAsync(new FrageDialog("Tresorschubladen anpassen?", text, "Anpassen"))) return false;
        }
        return await AendernAsync(v => v.VorlageAendern(vorlage.Id, name, felder), mitBackup: betroffen);
    }

    public async Task VorlageUmbenennenAsync(Vorlage vorlage)
    {
        // Ist der Name schon vergeben, bleibt die Eingabe für einen zweiten Versuch stehen
        for (string eingabe = vorlage.Name; !IstGesperrt;)
        {
            var dialog = new NameDialog("Vorlage umbenennen", "Umbenennen", eingabe);
            await _haupt.ZeigenAsync(dialog);
            if (dialog.Ergebnis is not { } name || name == vorlage.Name
                || await AendernAsync(v => v.VorlageAendern(vorlage.Id, name, vorlage.Felder))) return;
            eingabe = name;
        }
    }

    public Task VorlageKopierenAsync(Guid vorlageId) => AendernAsync(v => v.VorlageKopieren(vorlageId));

    public Task ZuordnungAufhebenAsync(Guid schubladenId) => AendernAsync(v => v.ZuordnungAufheben(schubladenId));

    public async Task VorlageLoeschenAsync(VorlagenZeile vorlage)
    {
        if (await _haupt.FragenAsync(new FrageDialog("Vorlage löschen",
                $"Die Vorlage „{vorlage.Name}“ löschen? Vorhandene Tresorschubladen bleiben unverändert, werden aber nicht mehr automatisch angepasst.", "Löschen", gefaehrlich: true)))
            await AendernAsync(v => v.VorlageLoeschen(vorlage.Vorlage.Id));
    }

    // ---- Export und Import ----

    /// <summary>Warnung, Master-Passwort, Speicherort: erst danach entsteht die unverschlüsselte Datei.</summary>
    public async Task ExportierenAsync(Austauschformat format)
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        if (!await _haupt.FragenAsync(new FrageDialog("Tresordaten exportieren",
                "Achtung! Die Tresordaten werden in eine unverschlüsselte Datei kopiert. Dabei werden sensible Feldeinträge wie Passwörter, PINs und andere Daten "
                + "ungeschützt sichtbar und anfällig für unbefugten Zugriff. Möchten Sie dennoch den Export der Tresordaten fortsetzen?", "Ja", "Nein", gefaehrlich: true)))
            return;
        var frage = new BestaetigungDialog("Export bestätigen", "Bitte zur Sicherheit das Master-Passwort dieses Tresors eingeben.",
            passwort => _haupt.ImHintergrundAsync(() => !_sitzung.IstGesperrt && _sitzung.MasterpasswortStimmt(passwort)));
        await _haupt.ZeigenAsync(frage);
        if (!frage.Bestaetigt || IstGesperrt) return;

        string endung = format.ToString().ToLowerInvariant();
        if (await _haupt.Dateiauswahl.ExportAsync($"{Tresorname} Export", endung) is not { } pfad || IstGesperrt) return;
        string programm = $"{Programminfo.Kuerzel} {Programminfo.VolleVersion}";
        try
        {
            // Direkt ans Ziel, ohne Zwischendatei: Klartext soll nirgendwo sonst landen
            await using var datei = new FileStream(pfad, FileMode.Create, FileAccess.Write, FileShare.None);
            var daten = Austauschdaten.Aus(_sitzung.Verwaltung.Dokument);
            if (format == Austauschformat.Csv) CsvAustausch.Schreiben(datei, daten);
            else if (format == Austauschformat.Xml) XmlAustausch.Schreiben(datei, daten, programm);
            else HtmlAustausch.Schreiben(datei, daten, Tresorname, programm);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            await _haupt.MeldenAsync("Export nicht möglich", HauptViewModel.Fehlertext(e)!);
            return;
        }
        await _haupt.MeldenAsync("Export abgeschlossen", $"{SchubladenText(Austauschdaten.Aus(_sitzung.Verwaltung.Dokument).AnzahlSchubladen)} exportiert nach „{Path.GetFileName(pfad)}“. "
            + "Der Papierkorb ist nicht enthalten. Lösche die Datei, sobald du sie nicht mehr brauchst: Sie enthält alle Passwörter im Klartext."
            + (format == Austauschformat.Csv ? " CSV speichert keine Feldtypen und Vorlagen. Für eine vollständige Übertragung eignet sich XML." : ""));
    }

    /// <param name="inVerzeichnis">Name eines neuen Verzeichnisses, null für die oberste Ebene.</param>
    public async Task ImportierenAsync(Austauschdaten daten, string? inVerzeichnis)
    {
        if (!await AendernAsync(v => v.Importieren(daten.Wurzel, daten.Vorlagen, inVerzeichnis), mitBackup: true) || HatSpeicherfehler) return;
        await _haupt.MeldenAsync("Import abgeschlossen", $"{SchubladenText(daten.AnzahlSchubladen)} importiert"
            + (inVerzeichnis is null ? "." : $" in das Verzeichnis „{inVerzeichnis}“.")
            + " Lösche die Importdatei, wenn du sie nicht mehr brauchst: Sie enthält Passwörter im Klartext.");
    }

    public async Task MasterpasswortAendernAsync()
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        var dialog = new PasswortDialog(async (bisher, neu, backupsLoeschen) =>
        {
            try
            {
                return await _haupt.ImHintergrundAsync<string?>(() =>
                {
                    _sitzung.MasterpasswortAendern(bisher, neu, backupsLoeschen);
                    return null;
                });
            }
            catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
            {
                return e is FalschesMasterpasswortException ? "Das bisherige Master-Passwort ist falsch." : HauptViewModel.Fehlertext(e);
            }
        });
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Geaendert && !IstGesperrt)
            await _haupt.MeldenAsync("Master-Passwort geändert", "Ab jetzt gilt das neue Master-Passwort.");
    }

    // ---- Suche ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatSuche))]
    public partial string Suchtext { get; set; } = "";

    [ObservableProperty]
    public partial Suchtreffer? GewaehlterTreffer { get; set; }

    [ObservableProperty]
    public partial string Suchergebnis { get; private set; } = "";

    public ObservableCollection<Suchtreffer> Treffer { get; } = [];
    public bool HatSuche => !string.IsNullOrWhiteSpace(Suchtext);

    [RelayCommand]
    private void SucheLeeren() => Suchtext = "";

    partial void OnSuchtextChanged(string value)
    {
        MarkierungAufheben(); // die Trefferliste verdeckt den Baum
        SucheAktualisieren();
    }

    partial void OnGewaehlterTrefferChanged(Suchtreffer? value)
    {
        if (value is not null) _ = TrefferZeigenAsync(value);
    }

    private async Task TrefferZeigenAsync(Suchtreffer treffer)
    {
        if (!_bekannt.TryGetValue(treffer.Id, out var knoten)) return;
        await AuswaehlenAsync(knoten);
        if (Auswahl == knoten) knoten.ElternAufklappen();
        else GewaehlterTreffer = null; // weiter bearbeiten wurde gewählt
    }

    private void SucheAktualisieren()
    {
        var gewaehlt = GewaehlterTreffer?.Id;
        Treffer.Clear();
        if (HatSuche && !IstGesperrt)
            foreach (var t in Tresorsuche.Suchen(_sitzung.Verwaltung.Dokument, Suchtext)) Treffer.Add(t);
        Suchergebnis = Treffer.Count switch { 0 => "Nichts gefunden", 1 => "1 Treffer", var n => $"{n} Treffer" };
        GewaehlterTreffer = Treffer.FirstOrDefault(t => t.Id == gewaehlt);
    }

    // ---- Papierkorb ----

    [RelayCommand]
    private async Task PapierkorbOeffnen()
    {
        if (await BearbeitungAbschliessenAsync()) await _haupt.ZeigenAsync(new PapierkorbDialog(this));
    }

    public Task WiederherstellenAsync(Guid eintragId) => AendernAsync(v => v.Wiederherstellen(eintragId));

    public async Task EndgueltigLoeschenAsync(PapierkorbZeile zeile)
    {
        if (await _haupt.FragenAsync(new FrageDialog("Endgültig löschen",
                $"„{zeile.Name}“ wird endgültig aus dem Tresor gelöscht. In vorhandenen Backups bleibt der Inhalt erhalten.",
                "Endgültig löschen", gefaehrlich: true)))
            await AendernAsync(v => v.EndgueltigLoeschen(zeile.Id));
    }

    public async Task PapierkorbLeerenAsync(int anzahl)
    {
        if (await _haupt.FragenAsync(new FrageDialog("Papierkorb leeren",
                $"{(anzahl == 1 ? "1 Eintrag wird" : $"{anzahl} Einträge werden")} endgültig aus dem Tresor gelöscht. In vorhandenen Backups bleiben die Inhalte erhalten.",
                "Papierkorb leeren", gefaehrlich: true)))
            await AendernAsync(v => v.PapierkorbLeeren());
    }

    // ---- Speichern und sperren ----

    [RelayCommand]
    private Task ErneutSpeichern() => SpeichernAsync();

    public async Task<bool> DarfGeschlossenWerdenAsync()
    {
        if (!await BearbeitungAbschliessenAsync()) return false;
        if (!HatSpeicherfehler) return true;
        await SpeichernAsync();
        return IstGesperrt || !HatSpeicherfehler || await _haupt.FragenAsync(new FrageDialog("Nicht gespeicherte Änderungen",
            "Die letzten Änderungen konnten nicht gespeichert werden und gehen verloren.",
            "Ohne Speichern schließen", gefaehrlich: true));
    }

    public void SitzungBeenden()
    {
        Schublade?.BearbeitungBeenden();
        Suchtext = "";
        MarkierungAufheben();
        _anker = null;
        Auswahl = null;
        _sitzung.Dispose();
        Baum.Clear();
        _bekannt.Clear();
    }

    /// <returns>false, wenn die Änderung nicht zulässig war.</returns>
    private async Task<bool> AendernAsync(Action<Tresorverwaltung> aenderung, bool mitBackup = false)
    {
        if (IstGesperrt) return false;
        try
        {
            aenderung(_sitzung.Verwaltung);
        }
        catch (TresorException e)
        {
            await _haupt.MeldenAsync("Das geht nicht", e.Message);
            return false;
        }
        BaumAktualisieren();
        await SpeichernAsync(mitBackup: mitBackup);
        return true;
    }

    private async Task SpeichernAsync(bool ueberschreiben = false, bool mitBackup = false)
    {
        if (IstGesperrt) return;
        try
        {
            _sitzung.Speichern(ueberschreiben, mitBackup);
            _haupt.Vorlagensammlung.Uebertragen(_vorlagenstand, Vorlagen);
            _vorlagenstand = [.. Vorlagen];
            Speicherfehler = null;
        }
        catch (TresorKonfliktException e)
        {
            Speicherfehler = "Nicht gespeichert. " + e.Message;
            if (await _haupt.FragenAsync(new FrageDialog("Tresor wurde woanders geändert",
                    "Die Tresordatei wurde seit dem Öffnen von einem anderen Gerät oder Programm geändert. " +
                    "Beim Überschreiben gilt dein Stand, der andere bleibt als Backup erhalten. " +
                    "Um den anderen Stand zu übernehmen, brich ab und sperre den Tresor ohne Speichern.",
                    "Überschreiben", gefaehrlich: true)))
                await SpeichernAsync(ueberschreiben: true);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            Speicherfehler = "Nicht gespeichert. " + HauptViewModel.Fehlertext(e);
        }
    }

    private void BaumAktualisieren()
    {
        var auswahl = Auswahl;
        _favoriten.FavoritenAbgleichen(_sitzung.Verwaltung.Favoriten);
        KnotenViewModel.Abgleichen(Baum, _sitzung.Verwaltung.Dokument.Wurzel, null, _bekannt, _favoriten.Kinder.Count > 0 ? _favoriten : null);
        IstLeer = Baum.Count == 0;
        PapierkorbText = Papierkorb.Count == 0 ? "Papierkorb" : $"Papierkorb ({Papierkorb.Count})";

        // Gelöschtes nicht weiter anzeigen; Verschobenes bleibt gewählt.
        if (auswahl is { IstVirtuell: true } && !(auswahl.IstVerweis ? _favoriten.Kinder : Baum).Contains(auswahl))
        {
            // Nicht mehr in den Favoriten: an ihrem eigentlichen Ort weiter anzeigen
            auswahl = Echt(auswahl);
            if (auswahl is not null && GibtEs(auswahl.Id)) auswahl.ElternAufklappen();
        }
        Auswahl = auswahl is not null && (auswahl.IstVirtuell || GibtEs(auswahl.Id)) ? auswahl : null;
        if (HatMarkierung && !Markiert.All(k => GibtEs(k.Id))) MarkierungSetzen([.. Markiert.Where(k => GibtEs(k.Id))]);
        Schublade?.Aktualisieren();
        if (HatSuche) SucheAktualisieren();
        OnPropertyChanged(nameof(AuswahlAngaben));
        OnPropertyChanged(nameof(FavoritText));

        bool GibtEs(Guid id) => _sitzung.Verwaltung.VerzeichnisSuchen(id) is not null || _sitzung.Verwaltung.SchubladeSuchen(id) is not null;
    }

    private void Zeigen(IReadOnlyList<KnotenViewModel> knoten)
    {
        if (knoten.Count == 0) return;
        if (knoten.Count == 1)
        {
            Zeigen(knoten[0]);
            return;
        }
        Suchtext = "";
        foreach (var k in knoten) k.ElternAufklappen();
        MarkierungSetzen([.. knoten]);
    }

    private void Zeigen(KnotenViewModel knoten)
    {
        Suchtext = ""; // sonst verdeckt die Trefferliste den Baum
        knoten.ElternAufklappen();
        Auswahl = knoten;
    }

    private static string Inhaltstext(Verzeichnis v)
    {
        int verzeichnisse = 0, schubladen = 0;
        Zaehlen(v);
        return (verzeichnisse == 1 ? "1 Unterverzeichnis" : $"{verzeichnisse} Unterverzeichnissen")
            + " und " + (schubladen == 1 ? "1 Tresorschublade" : $"{schubladen} Tresorschubladen");

        void Zaehlen(Verzeichnis x)
        {
            schubladen += x.Schubladen.Count;
            foreach (var u in x.Unterverzeichnisse)
            {
                verzeichnisse++;
                Zaehlen(u);
            }
        }
    }
}
