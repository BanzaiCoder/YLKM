using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Austausch;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.UI.Dienste;
using static Ylkm.Core.Sprache;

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
            Uebernahmetext = F($"Aus anderen Tresoren übernommene Vorlagen: {string.Join(", ", abgleich.Uebernommen)}");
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

    public string Tresorname => _haupt.Dateien.Tresorname(Pfad);
    public IAsyncRelayCommand SperrenCommand => _haupt.SperrenCommand;
    public ObservableCollection<KnotenViewModel> Baum { get; } = [];
    public IReadOnlyList<PapierkorbEintrag> Papierkorb => _sitzung.Verwaltung.Dokument.Papierkorb;
    public IReadOnlyList<Vorlage> Vorlagen => IstGesperrt ? [] : _sitzung.Verwaltung.Dokument.Vorlagen;
    public bool IstGesperrt => _sitzung.IstGesperrt;
    public bool IstMobil => _haupt.IstMobil;
    public string Suchhinweis => IstMobil ? T("Suchen") : T("Suchen (Strg+F)");
    public TimeSpan UmbenennenNach => _haupt.Zeiten.UmbenennenNach;
    public Einstellungen Einstellungen => _haupt.Einstellungen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ZeigtPlatzhalter), nameof(HatVerzeichnis), nameof(AuswahlAngaben), nameof(Verzeichnispfad), nameof(IstVerzeichnisLeer))]
    public partial KnotenViewModel? Auswahl { get; set; }

    /// <summary>
    /// Eintrag rechts im Verzeichnisinhalt, für den gerade das Menü offen ist oder ein Tastenkürzel gilt. Das angezeigte
    /// Verzeichnis bleibt dabei <see cref="Auswahl"/>.
    /// </summary>
    [ObservableProperty]
    public partial KnotenViewModel? Menueziel { get; set; }

    partial void OnMenuezielChanged(KnotenViewModel? value) => FunktionenMelden();

    /// <summary>Worauf Menü und Tastenkürzel wirken.</summary>
    private KnotenViewModel? Gemeint => Menueziel ?? Auswahl;

    private void FunktionenMelden()
    {
        OnPropertyChanged(nameof(HatAuswahl));
        OnPropertyChanged(nameof(HatGewaehlte));
        OnPropertyChanged(nameof(IstSchubladeGewaehlt));
        OnPropertyChanged(nameof(IstVirtuellGewaehlt));
        OnPropertyChanged(nameof(KannUmbenennen));
        OnPropertyChanged(nameof(KannKopieren));
        OnPropertyChanged(nameof(FavoritText));
        OnPropertyChanged(nameof(KannAuswahlBeginnen));
        UmbenennenCommand.NotifyCanExecuteChanged();
        VerschiebenNachCommand.NotifyCanExecuteChanged();
        LoeschenCommand.NotifyCanExecuteChanged();
        KopierenCommand.NotifyCanExecuteChanged();
        KopierenNachCommand.NotifyCanExecuteChanged();
        BearbeitenCommand.NotifyCanExecuteChanged();
        FavoritUmschaltenCommand.NotifyCanExecuteChanged();
    }

    [ObservableProperty]
    public partial bool IstLeer { get; private set; }

    [ObservableProperty]
    public partial string PapierkorbText { get; private set; } = "";

    /// <summary>Gesetzt, solange die letzte Änderung nicht gespeichert werden konnte.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatSpeicherfehler))]
    public partial string? Speicherfehler { get; private set; }

    public bool HatSpeicherfehler => Speicherfehler is not null;
    /// <summary>Etwas, das sich verschieben oder löschen lässt, also nichts aus den Favoriten.</summary>
    public bool HatAuswahl => Gemeint is { IstVirtuell: false };
    public bool IstVirtuellGewaehlt => Gemeint is { IstVirtuell: true };
    public bool IstSchubladeGewaehlt => Gemeint is { IstVerzeichnis: false };

    /// <summary>Auch ein Verweis in den Favoriten. Umbenannt wird dann die Tresorschublade selbst.</summary>
    public bool KannUmbenennen => Gemeint is { IstFavoritenliste: false };
    public bool KannKopieren => KannUmbenennen || HatMarkierung;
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
        Menueziel = null;
        FunktionenMelden();
        if (value is { IstVerzeichnis: false } && Schublade?.Id == value.Id) return;
        Schublade?.Verdecken();
        Schublade = value is { IstVerzeichnis: false } && _sitzung.Verwaltung.SchubladeSuchen(value.Id) is { } schublade
            ? new SchubladeViewModel(this, _haupt, schublade) : null;
        FunktionenMelden();
    }

    /// <summary>Die Zeile am eigentlichen Ort, nie der Verweis in den Favoriten.</summary>
    public KnotenViewModel? KnotenZu(Guid id) => _bekannt.GetValueOrDefault(id);

    public bool GibtEs(Guid id) => !IstGesperrt && (_sitzung.Verwaltung.VerzeichnisSuchen(id) is not null || _sitzung.Verwaltung.SchubladeSuchen(id) is not null);

    /// <summary>Zählt jede übernommene Änderung.</summary>
    public int Aenderungen { get; private set; }

    public string AuswahlAngaben => Auswahl switch
    {
        { IstFavoritenliste: true } f => F($"{SchubladenText(f.Kinder.Count)} als Favorit markiert. Sie liegen weiterhin in ihrem eigenen Verzeichnis."),
        { IstVerzeichnis: true } v when _sitzung.Verwaltung.VerzeichnisSuchen(v.Id) is { } verzeichnis =>
            F($"Verzeichnis mit {(verzeichnis.Unterverzeichnisse.Any(u => u.Unterverzeichnisse.Count + u.Schubladen.Count > 0) ? T("insgesamt ") : "")}{Inhaltstext(verzeichnis)}"),
        _ => "",
    };

    /// <summary>Vom obersten bis zum gewählten Verzeichnis, für den Kopf rechts.</summary>
    public IReadOnlyList<Pfadteil> Verzeichnispfad
    {
        get
        {
            var teile = new List<Pfadteil>();
            for (var k = Auswahl is { IstVerzeichnis: true } v ? v : null; k is not null; k = k.Eltern) teile.Insert(0, new Pfadteil(k, teile.Count == 0));
            return teile;
        }
    }

    public bool IstVerzeichnisLeer => Auswahl is { IstVerzeichnis: true, Kinder.Count: 0 };

    /// <summary>Doppelklick rechts: Verzeichnis oder Tresorschublade zeigen. Der Baum links geht mit.</summary>
    [RelayCommand]
    public void Oeffnen(KnotenViewModel? knoten)
    {
        if (knoten is null || IstGesperrt) return;
        knoten.ElternAufklappen();
        Auswahl = knoten;
    }

    public void VerzeichnisZeigen(Guid schubladenId)
    {
        if (KnotenZu(schubladenId)?.Eltern is { } verzeichnis) Oeffnen(verzeichnis);
    }

    // ---- Anlegen, umbenennen, verschieben, löschen ----

    [RelayCommand]
    private Task NeuesVerzeichnis() =>
        AnlegenAsync(T("Neues Verzeichnis"), true, null, (v, ort, dialog) => v.VerzeichnisAnlegen(ort, dialog.Ergebnis!).Id);

    [RelayCommand]
    private async Task NeueSchublade()
    {
        var vorlagen = _sitzung.Verwaltung.AlleVorlagen.ToList();
        if (await AnlegenAsync(T("Neue Tresorschublade"), false, vorlagen,
                (v, ort, dialog) => v.SchubladeAnlegen(ort, dialog.Ergebnis!, dialog.Vorlage).Id))
            Schublade?.BearbeitenCommand.Execute(null); // gleich ausfüllen
    }

    private async Task<bool> AnlegenAsync(string titel, bool verzeichnis, IReadOnlyList<Vorlage>? vorlagen, Func<Tresorverwaltung, Guid, NameDialog, Guid> anlegen)
    {
        var rechts = Menueziel;
        if (!await BearbeitungAbschliessenAsync()) return false;
        // In das gewählte Verzeichnis, sonst neben die gewählte Tresorschublade
        var gewaehlt = Echt(rechts ?? Auswahl);
        var ort = gewaehlt is { IstVerzeichnis: true } ? gewaehlt : gewaehlt?.Eltern;
        var dialog = new NameDialog(ort is null ? titel : F($"{titel} in „{ort.Name}“"), T("Anlegen"), vorlagen: vorlagen,
            pruefen: name => IstGesperrt ? null : _sitzung.Verwaltung.Namenshindernis(ort?.Id ?? _sitzung.Verwaltung.Dokument.Wurzel.Id, verzeichnis, name));
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is null) return false;

        Guid neu = Guid.Empty;
        await AendernAsync(v => neu = anlegen(v, ort?.Id ?? v.Dokument.Wurzel.Id, dialog));
        if (!_bekannt.TryGetValue(neu, out var knoten)) return false;
        if (rechts is null || !verzeichnis) Zeigen(knoten);
        return true;
    }

    [RelayCommand(CanExecute = nameof(KannUmbenennen))]
    private async Task Umbenennen()
    {
        var gemeint = Gemeint;
        if (!await BearbeitungAbschliessenAsync() || gemeint is not { IstFavoritenliste: false } knoten || !GibtEs(knoten.Id)) return;
        var dialog = new NameDialog(F($"{knoten.Art} umbenennen"), T("Umbenennen"), knoten.Name,
            pruefen: name => IstGesperrt ? null : Namenshindernis(knoten.Id, knoten.Name, name),
            hinweis: knoten.IstVerweis ? F($"Die Tresorschublade wird auch {Ortsangabe(knoten.Id)} umbenannt.") : null);
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is { } name && name != knoten.Name) await AendernAsync(v => v.Umbenennen(knoten.Id, name));
    }

    /// <summary>Warum der Eintrag nicht so heißen kann, oder null. Den bisherigen Namen darf er immer behalten.</summary>
    public string? Namenshindernis(Guid id, string bisher, string name) => name.Trim() == bisher ? null
        : _sitzung.Verwaltung.Namenshindernis(_sitzung.Verwaltung.OrtVon(id), _sitzung.Verwaltung.VerzeichnisSuchen(id) is not null, name, ausser: id);

    /// <summary>Wie der Knopf „Bearbeiten“ in der Tresorschublade.</summary>
    [RelayCommand(CanExecute = nameof(IstSchubladeGewaehlt))]
    private async Task Bearbeiten()
    {
        if (Menueziel is { IstVerzeichnis: false } rechts)
        {
            if (!await BearbeitungAbschliessenAsync()) return;
            Oeffnen(rechts);
        }
        if (Schublade is { IstBearbeitung: false } schublade) schublade.BearbeitenCommand.Execute(null);
    }

    /// <summary>Markiertes oder das eine Gewählte, in der Reihenfolge des Baums.</summary>
    private IReadOnlyList<KnotenViewModel> Gewaehlte => Menueziel is { IstVirtuell: false } rechts ? [rechts]
        : HatMarkierung ? Markiert : Auswahl is { IstVirtuell: false } knoten ? [knoten] : [];

    /// <summary>„im Verzeichnis „Bank““ oder „auf der obersten Ebene“, für Hinweise.</summary>
    private string Ortsangabe(Guid schubladenId) =>
        VerzeichnisnameZu(schubladenId) is { } ort ? F($"im Verzeichnis „{ort}“") : T("auf der obersten Ebene");

    /// <summary>Kopie mit allen Inhalten, jeweils direkt hinter dem Original.</summary>
    [RelayCommand(CanExecute = nameof(KannKopieren))]
    private async Task Kopieren()
    {
        var (knoten, verweis, rechts) = (Gewaehlte, Gemeint is { IstVerweis: true } v ? v : null, Menueziel is not null);
        if (!await BearbeitungAbschliessenAsync()) return;
        if (verweis is not null) await FavoritKopierenAsync(verweis);
        else if (knoten.Count > 0) await KopierenAsync(knoten, null, zeigen: !rechts);
    }

    /// <summary>Kopiert eine Tresorschublade aus den Favoriten heraus. Die Kopie steht danach an beiden Stellen.</summary>
    /// <param name="nachbar">Favorit, neben dem die Kopie stehen soll, sonst hinter dem Original.</param>
    private async Task FavoritKopierenAsync(KnotenViewModel verweis, Guid? nachbar = null, bool danach = false)
    {
        if (!GibtEs(verweis.Id)) return;
        string name = _sitzung.Verwaltung.NaechsterKopiername(verweis.Id);
        if (!await _haupt.FragenAsync(new FrageDialog(T("Kopie erstellen"),
                F($"Die Kopie „{name}“ wird in den Favoriten und zusätzlich {Ortsangabe(verweis.Id)} angelegt."), T("Kopie erstellen")))) return;
        Guid neu = Guid.Empty;
        if (!await AendernAsync(v =>
            {
                neu = v.FavoritKopieren(verweis.Id).Id;
                if (nachbar is { } n) v.FavoritVerschieben(neu, n, danach);
            })) return;
        if (_favoriten.Kinder.FirstOrDefault(k => k.Id == neu) is { } kopie) Auswahl = kopie;
    }

    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task VerschiebenNach()
    {
        var (knoten, rechts) = (Gewaehlte, Menueziel is not null);
        if (!await BearbeitungAbschliessenAsync()) return;
        if (await ZielWaehlenAsync(knoten, T("verschieben nach"), T("Verschieben")) is { } ziel) await VerschiebenAsync(knoten, ziel, zeigen: !rechts);
    }

    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task KopierenNach()
    {
        var (knoten, rechts) = (Gewaehlte, Menueziel is not null);
        if (!await BearbeitungAbschliessenAsync()) return;
        if (await ZielWaehlenAsync(knoten, T("kopieren nach"), T("Kopieren")) is { } ziel) await KopierenAsync(knoten, ziel, zeigen: !rechts);
    }

    private async Task<Guid?> ZielWaehlenAsync(IReadOnlyList<KnotenViewModel> knoten, string frage, string ok)
    {
        if (knoten.Count == 0) return null;
        var ziele = new List<Zielverzeichnis> { new(_sitzung.Verwaltung.Dokument.Wurzel.Id, T("Oberste Ebene"), 0) };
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

    private async Task VerschiebenAsync(IReadOnlyList<KnotenViewModel> knoten, Guid ziel, Guid? nachbar = null, bool danach = false, bool zeigen = true)
    {
        if (await AendernAsync(v => v.Verschieben([.. knoten.Select(k => k.Id)], ziel, nachbar, danach), mitBackup: knoten.Count > 1) && zeigen)
            Zeigen(knoten);
    }

    private async Task KopierenAsync(IReadOnlyList<KnotenViewModel> knoten, Guid? ziel, Guid? nachbar = null, bool danach = false, bool zeigen = true)
    {
        IReadOnlyList<Guid> neu = [];
        if (await AendernAsync(v => neu = v.Kopieren([.. knoten.Select(k => k.Id)], ziel, nachbar, danach), mitBackup: knoten.Count > 1) && zeigen)
            Zeigen([.. neu.Where(_bekannt.ContainsKey).Select(id => _bekannt[id])]);
    }

    /// <summary>„Name“ oder zum Beispiel „1 Verzeichnis und 2 Tresorschubladen“.</summary>
    public static string Benennung(IReadOnlyList<KnotenViewModel> knoten)
    {
        if (knoten.Count == 1) return $"„{knoten[0].Name}“";
        int verzeichnisse = knoten.Count(k => k.IstVerzeichnis), schubladen = knoten.Count - verzeichnisse;
        return string.Join(T(" und "), new[]
        {
            verzeichnisse switch { 0 => "", 1 => T("1 Verzeichnis"), _ => F($"{verzeichnisse} Verzeichnisse") },
            schubladen == 0 ? "" : SchubladenText(schubladen),
        }.Where(x => x != ""));
    }

    [RelayCommand(CanExecute = nameof(HatGewaehlte))]
    private async Task Loeschen()
    {
        var rechts = Menueziel;
        if (!await BearbeitungAbschliessenAsync()) return;
        if (HatMarkierung)
        {
            if (KannMarkierteLoeschen) await MarkierteLoeschenAsync();
            else await _haupt.MeldenAsync(T("Verzeichnisse einzeln löschen"),
                T("Zur Sicherheit lassen sich mehrere Einträge nur gemeinsam löschen, wenn kein Verzeichnis markiert ist."));
            return;
        }
        if ((rechts ?? Auswahl) is not { IstVirtuell: false } knoten || !GibtEs(knoten.Id)) return;
        string text = knoten.IstVerzeichnis
            ? F($"„{knoten.Name}“ mit {Inhaltstext(_sitzung.Verwaltung.VerzeichnisSuchen(knoten.Id)!)} in den Papierkorb verschieben?")
            : F($"„{knoten.Name}“ in den Papierkorb verschieben?");
        if (await _haupt.FragenAsync(new FrageDialog(F($"{knoten.Art} löschen"), text, T("In den Papierkorb"))))
            await AendernAsync(v => v.Loeschen(knoten.Id));
    }

    // ---- Favoriten ----

    public string FavoritText => Gemeint is { IstVerweis: true } || (Gemeint is { IstVerzeichnis: false } g && !IstGesperrt && _sitzung.Verwaltung.SchubladeSuchen(g.Id) is { IstFavorit: true }) ? T("Aus Favoriten entfernen") : T("Als Favorit markieren");

    [RelayCommand(CanExecute = nameof(IstSchubladeGewaehlt))]
    private async Task FavoritUmschalten()
    {
        var gemeint = Gemeint;
        if (await BearbeitungAbschliessenAsync() && gemeint is { IstVerzeichnis: false } && _sitzung.Verwaltung.SchubladeSuchen(gemeint.Id) is { } schublade)
            await FavoritSetzenAsync(schublade.Id, !schublade.IstFavorit);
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

    public string Auswahltext => F($"{Markiert.Count} ausgewählt");
    public string Markierungstext => F($"{Benennung(Markiert)} markiert");
    public string Markierungshinweis => IstMobil ? T("Weitere Einträge antippen, um sie dazu- oder herauszunehmen.") + (HatMarkierung && !KannMarkierteLoeschen ? T(" Verzeichnisse lassen sich nur einzeln löschen.") : "") : T("Strg+Klick nimmt einen Eintrag dazu oder heraus, Umschalt+Klick markiert bis dorthin. Markiertes lässt sich mit der Maus verschieben, ")
        + T("mit gedrückter Strg-Taste kopieren.") + (HatMarkierung && !KannMarkierteLoeschen ? T(" Verzeichnisse lassen sich nur einzeln löschen.") : "");
    public string LoeschenText => F($"{Markiert.Count} Tresorschubladen löschen …");

    /// <summary>Android: Danach nimmt jedes Antippen einen Eintrag dazu oder heraus.</summary>
    public bool IstAuswahlmodus { get; private set; }

    public bool KannAuswahlBeginnen => IstMobil && HatAuswahl;

    [RelayCommand]
    private void AuswahlBeginnen()
    {
        if (Auswahl is not { IstVirtuell: false } knoten) return;
        IstAuswahlmodus = true;
        MarkierungSetzen([knoten]);
    }

    /// <summary>Strg+Klick, im Auswahlmodus Antippen.</summary>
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
        IstAuswahlmodus = false;
        if (HatMarkierung) MarkierungMelden([]);
    }

    private void MarkierungSetzen(HashSet<KnotenViewModel> knoten)
    {
        if (knoten.Count < (IstAuswahlmodus ? 1 : 2))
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
        OnPropertyChanged(nameof(Markiert));
        OnPropertyChanged(nameof(HatMarkierung));
        OnPropertyChanged(nameof(ZeigtPlatzhalter));
        OnPropertyChanged(nameof(Markierungstext));
        OnPropertyChanged(nameof(Auswahltext));
        OnPropertyChanged(nameof(Markierungshinweis));
        OnPropertyChanged(nameof(LoeschenText));
        OnPropertyChanged(nameof(HatGewaehlte));
        OnPropertyChanged(nameof(KannMarkierteLoeschen));
        FunktionenMelden();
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

    private readonly List<KnotenViewModel> _ausgewichen = [];

    /// <summary>Lässt die beiden Nachbarn der Einfügestelle auseinanderrücken, null stellt alles zurück.</summary>
    /// <param name="zeilen">So wie sie untereinander stehen, zugeklappte nicht.</param>
    public void PlatzMachen(IReadOnlyList<KnotenViewModel>? zeilen = null, KnotenViewModel? ziel = null, Ablage ablage = Ablage.Hinein)
    {
        KnotenViewModel? oben = null, unten = null;
        if (zeilen is not null && ziel is not null && ablage != Ablage.Hinein && zeilen.ToList().IndexOf(ziel) is var i and >= 0)
        {
            int darunter = i;
            if (ablage == Ablage.Danach)
                for (darunter++; darunter < zeilen.Count && zeilen[darunter].LiegtIn(ziel);) darunter++; // hinter seinen Inhalt
            oben = darunter > 0 ? zeilen[darunter - 1] : null;
            unten = darunter < zeilen.Count ? zeilen[darunter] : null;
        }
        foreach (var k in _ausgewichen.Where(k => k != oben && k != unten)) k.Ausweichen = 0;
        _ausgewichen.Clear();
        if (oben is not null) oben.Ausweichen = -1;
        if (unten is not null) unten.Ausweichen = 1;
        _ausgewichen.AddRange(new[] { oben, unten }.OfType<KnotenViewModel>());
    }

    /// <summary>Sichtbare Zeilen des Baums von oben nach unten.</summary>
    public IReadOnlyList<KnotenViewModel> SichtbareZeilen => [.. Zeilen(Baum, nurSichtbare: true)];

    /// <param name="ziel">null für die freie Fläche unter dem Baum (oberste Ebene).</param>
    public bool KannAblegen(IReadOnlyList<KnotenViewModel> quellen, KnotenViewModel? ziel, Ablage ablage)
    {
        if (quellen.Any(q => q.IstVerweis)) // Favoriten nur untereinander umordnen
            return quellen.Count == 1 && ziel is { IstVerweis: true } && ziel != quellen[0] && ablage != Ablage.Hinein;
        if (ziel is null) return true;
        if (ziel.IstVirtuell || quellen.Any(q => ziel == q || ziel.LiegtIn(q))) return false;
        return ablage == Ablage.Hinein ? ziel.IstVerzeichnis : quellen.Any(q => q.IstVerzeichnis == ziel.IstVerzeichnis);
    }

    public async Task AblegenAsync(IReadOnlyList<KnotenViewModel> quellen, KnotenViewModel? ziel, Ablage ablage, bool kopieren = false, bool zeigen = true)
    {
        if (IstGesperrt || !KannAblegen(quellen, ziel, ablage)) return;
        if (quellen is [{ IstVerweis: true } verweis])
        {
            if (kopieren) await FavoritKopierenAsync(verweis, ziel!.Id, ablage == Ablage.Danach);
            else await AendernAsync(v => v.FavoritVerschieben(verweis.Id, ziel!.Id, ablage == Ablage.Danach));
            return;
        }
        var ort = (ablage == Ablage.Hinein ? ziel : ziel?.Eltern)?.Id ?? _sitzung.Verwaltung.Dokument.Wurzel.Id;
        var nachbar = ablage == Ablage.Hinein ? null : ziel?.Id;
        if (kopieren) await KopierenAsync(quellen, ort, nachbar, ablage == Ablage.Danach, zeigen);
        else await VerschiebenAsync(quellen, ort, nachbar, ablage == Ablage.Danach, zeigen);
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
        string text = (neue.Count == 1 ? F($"Das neue Feld {namen} gehört") : F($"Die neuen Felder {namen} gehören"))
            + F($" bisher nur zu dieser Tresorschublade. Auch in die Vorlage „{vorlage.Name}“ übernehmen?")
            + (andere <= 0 ? "" : F($" {(neue.Count == 1 ? T("Es erscheint") : T("Sie erscheinen"))} dann leer auch in {(andere == 1 ? T("1 weiteren Tresorschublade") : F($"{andere} weiteren Tresorschubladen"))}."));
        if (await _haupt.FragenAsync(new FrageDialog(T("Vorlage erweitern?"), text, T("In Vorlage übernehmen"), T("Nur in dieser Schublade"))))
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
                Bezeichnung = string.IsNullOrWhiteSpace(e.Bezeichnung) ? T("Ohne Bezeichnung") : e.Bezeichnung,
                Typ = e.Typ.Typ, Sensibel = e.Sensibel, Wert = e.Wert,
            }).ToList();
            const string zusatz = " (nicht gespeicherter Entwurf)";
            name = name[..Math.Min(name.Length, Tresorverwaltung.MaxNamenslaenge - zusatz.Length)] + zusatz;
            var verwaltung = _sitzung.Verwaltung;
            var ort = knoten.Eltern?.Id ?? verwaltung.Dokument.Wurzel.Id;
            name = verwaltung.UnvergebenerName(ort, istVerzeichnis: false, name);
            var kopie = verwaltung.SchubladeAnlegen(ort, name);
            verwaltung.SchubladeAendern(kopie.Id, name, felder, schublade.NotizenEntwurf, null);
            // Ohne Namen: Die Startansicht darf nichts aus dem Tresor verraten.
            hinweis = T("Der Tresor wurde automatisch gesperrt. Deine angefangene Bearbeitung liegt dort in einer eigenen Tresorschublade mit dem Zusatz „nicht gespeicherter Entwurf“.");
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
            return T("Der Tresor wurde automatisch gesperrt. Die letzten Änderungen konnten nicht gespeichert werden.");
        }
    }

    // ---- Vorlagen und Master-Passwort ----

    public async Task VorlageSpeichernAsync(Guid schubladenId)
    {
        var dialog = new NameDialog(T("Als Vorlage speichern"), T("Speichern"));
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is { } name) await AendernAsync(v => v.VorlageSpeichern(name, schubladenId));
    }

    public int AnzahlSchubladen(Guid vorlageId) => _sitzung.Verwaltung.AuswirkungPruefen(vorlageId, []).Schubladen;

    public static string SchubladenText(int anzahl) => anzahl == 1 ? T("1 Tresorschublade") : F($"{anzahl} Tresorschubladen");

    public string? VorlagennameZu(Guid? vorlageId) => IstGesperrt ? null : _sitzung.Verwaltung.VorlageSuchen(vorlageId)?.Name;

    public string? VerzeichnisnameZu(Guid schubladenId) => _bekannt.GetValueOrDefault(schubladenId)?.Eltern?.Name;

    public Task VorlageBearbeitenAsync(Vorlage? vorlage) => _haupt.ZeigenAsync(new VorlageBearbeitenDialog(this, vorlage));

    public Task<bool> VerwerfenBestaetigenAsync(string text) =>
        _haupt.FragenAsync(new FrageDialog(T("Änderungen verwerfen?"), text, T("Verwerfen"), T("Weiter bearbeiten"), gefaehrlich: true));

    /// <summary>Speichert eine neue oder geänderte Vorlage. Sind Tresorschubladen betroffen, vorher mit Rückfrage und Backup.</summary>
    /// <returns>false, wenn der Dialog offen bleiben soll.</returns>
    public async Task<bool> VorlageUebernehmenAsync(Vorlage? vorlage, string name, IReadOnlyList<VorlagenFeld> felder)
    {
        if (vorlage is null) return await AendernAsync(v => v.VorlageAnlegen(name, felder));

        var auswirkung = _sitzung.Verwaltung.AuswirkungPruefen(vorlage.Id, felder);
        bool betroffen = auswirkung.Schubladen > 0 && !vorlage.Felder.SequenceEqual(felder);
        if (betroffen)
        {
            string text = F($"{SchubladenText(auswirkung.Schubladen)} {(auswirkung.Schubladen == 1 ? "wird" : "werden")} an die geänderte Vorlage angepasst. ")
                + T("Eingetragene Inhalte bleiben erhalten, vorher wird ein Backup angelegt.")
                + (felder.Any(f => !f.Sensibel && vorlage.Felder.Any(a => a.Id == f.Id && a.Sensibel)) ? T(" Bereits ausgefüllte sensible Felder bleiben zur Sicherheit verdeckt.") : "")
                + auswirkung.AusgefuellteBehalten switch
                {
                    0 => "",
                    1 => T(" Ein aus der Vorlage entferntes Feld ist bereits ausgefüllt und bleibt deshalb stehen."),
                    var n => F($" {n} aus der Vorlage entfernte Felder sind bereits ausgefüllt und bleiben deshalb stehen."),
                };
            if (!await _haupt.FragenAsync(new FrageDialog(T("Tresorschubladen anpassen?"), text, T("Anpassen")))) return false;
        }
        return await AendernAsync(v => v.VorlageAendern(vorlage.Id, name, felder), mitBackup: betroffen);
    }

    public async Task VorlageUmbenennenAsync(Vorlage vorlage)
    {
        // Ist der Name schon vergeben, bleibt die Eingabe für einen zweiten Versuch stehen
        for (string eingabe = vorlage.Name; !IstGesperrt;)
        {
            var dialog = new NameDialog(T("Vorlage umbenennen"), T("Umbenennen"), eingabe);
            await _haupt.ZeigenAsync(dialog);
            if (dialog.Ergebnis is not { } name || name == vorlage.Name
                || await AendernAsync(v => v.VorlageAendern(vorlage.Id, name, vorlage.Felder))) return;
            eingabe = name;
        }
    }

    public Task VorlageVerschiebenAsync(Guid vorlageId, int stelle) => AendernAsync(v => v.VorlageVerschieben(vorlageId, stelle));

    public Task VorlageKopierenAsync(Guid vorlageId) => AendernAsync(v => v.VorlageKopieren(vorlageId));

    public Task ZuordnungAufhebenAsync(Guid schubladenId) => AendernAsync(v => v.ZuordnungAufheben(schubladenId));

    public async Task VorlageLoeschenAsync(VorlagenZeile vorlage)
    {
        if (await _haupt.FragenAsync(new FrageDialog(T("Vorlage löschen"),
                F($"Die Vorlage „{vorlage.Name}“ löschen? Vorhandene Tresorschubladen bleiben unverändert, werden aber nicht mehr automatisch angepasst."), T("Löschen"), gefaehrlich: true)))
            await AendernAsync(v => v.VorlageLoeschen(vorlage.Vorlage.Id));
    }

    // ---- Export und Import ----

    /// <summary>Warnung, Master-Passwort, Speicherort: erst danach entsteht die unverschlüsselte Datei.</summary>
    public async Task ExportierenAsync(Austauschformat format)
    {
        if (!await BearbeitungAbschliessenAsync()) return;
        if (!await _haupt.FragenAsync(new FrageDialog(T("Tresordaten exportieren"),
                T("Achtung! Die Tresordaten werden in eine unverschlüsselte Datei kopiert. Dabei werden sensible Feldeinträge wie Passwörter, PINs und andere Daten ")
                + T("ungeschützt sichtbar und anfällig für unbefugten Zugriff. Möchten Sie dennoch den Export der Tresordaten fortsetzen?"), T("Ja"), T("Nein"), gefaehrlich: true)))
            return;
        var frage = new BestaetigungDialog(T("Export bestätigen"), T("Bitte zur Sicherheit das Master-Passwort dieses Tresors eingeben."),
            passwort => _haupt.ImHintergrundAsync(() => !_sitzung.IstGesperrt && _sitzung.MasterpasswortStimmt(passwort)));
        await _haupt.ZeigenAsync(frage);
        if (!frage.Bestaetigt || IstGesperrt) return;

        string endung = format.ToString().ToLowerInvariant();
        if (await _haupt.Dateiauswahl.ExportAsync(F($"{Tresorname} Export"), endung) is not { } pfad || IstGesperrt) return;
        string programm = $"{Programminfo.Kuerzel} {Programminfo.VolleVersion}";
        try
        {
            // Direkt ans Ziel, ohne Zwischendatei: Klartext soll nirgendwo sonst landen
            await using var datei = _haupt.Dateien.Schreiben(pfad);
            var daten = Austauschdaten.Aus(_sitzung.Verwaltung.Dokument);
            if (format == Austauschformat.Csv) CsvAustausch.Schreiben(datei, daten);
            else if (format == Austauschformat.Xml) XmlAustausch.Schreiben(datei, daten, programm);
            else HtmlAustausch.Schreiben(datei, daten, Tresorname, programm);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            _haupt.Dateien.Verwerfen(pfad); // kein halber Klartext
            await _haupt.MeldenAsync(T("Export nicht möglich"), HauptViewModel.Fehlertext(e)!);
            return;
        }
        await _haupt.MeldenAsync(T("Export abgeschlossen"), F($"{SchubladenText(Austauschdaten.Aus(_sitzung.Verwaltung.Dokument).AnzahlSchubladen)} exportiert nach „{_haupt.Dateien.Dateiname(pfad)}“. ")
            + T("Der Papierkorb ist nicht enthalten. Lösche die Datei, sobald du sie nicht mehr brauchst: Sie enthält alle Passwörter im Klartext.")
            + (format == Austauschformat.Csv ? T(" CSV speichert keine Feldtypen und Vorlagen. Für eine vollständige Übertragung eignet sich XML.") : ""));
    }

    /// <param name="inVerzeichnis">Name eines neuen Verzeichnisses, null für die oberste Ebene.</param>
    public async Task ImportierenAsync(Austauschdaten daten, string? inVerzeichnis)
    {
        if (!await AendernAsync(v => v.Importieren(daten.Wurzel, daten.Vorlagen, inVerzeichnis), mitBackup: true) || HatSpeicherfehler) return;
        await _haupt.MeldenAsync(T("Import abgeschlossen"), F($"{SchubladenText(daten.AnzahlSchubladen)} importiert")
            + (inVerzeichnis is null ? "." : F($" in das Verzeichnis „{inVerzeichnis}“."))
            + T(" Lösche die Importdatei, wenn du sie nicht mehr brauchst: Sie enthält Passwörter im Klartext."));
    }

    /// <summary>Was schon als fertiger Text vorliegt. Alles Übrige liest die neu aufgebaute Ansicht ohnehin noch einmal.</summary>
    public void SpracheAnwenden()
    {
        if (IstGesperrt) return;
        _favoriten.NameAnwenden();
        BaumAktualisieren();
        OnPropertyChanged("");
    }

    // ---- Fingerabdruck ----

    public bool HatFingerabdruck => _haupt.Fingerabdruck is { } finger && finger.Eingerichtet(Pfad);

    /// <summary>Einschalten lässt den Finger einmal bestätigen, ausschalten löscht den hinterlegten Schlüssel.</summary>
    public async Task FingerabdruckSetzenAsync(bool ein)
    {
        if (_haupt.Fingerabdruck is not { } finger || IstGesperrt) return;
        try
        {
            if (!ein) finger.Entfernen(Pfad);
            else
            {
                await SpeichernAsync(); // die Datei muss zum Schlüssel passen, ältere Tresore haben noch keinen
                if (IstGesperrt || HatSpeicherfehler) return;
                byte[] schluessel = _sitzung.SchluesselKopie();
                try { await finger.EinrichtenAsync(Pfad, schluessel); }
                finally { System.Security.Cryptography.CryptographicOperations.ZeroMemory(schluessel); }
            }
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            await _haupt.MeldenAsync(T("Fingerabdruck"), HauptViewModel.Fehlertext(e)!);
        }
        OnPropertyChanged(nameof(HatFingerabdruck));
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
                return e is FalschesMasterpasswortException ? T("Das bisherige Master-Passwort ist falsch.") : HauptViewModel.Fehlertext(e);
            }
        });
        await _haupt.ZeigenAsync(dialog);
        if (!dialog.Geaendert || IstGesperrt) return;
        bool finger = HatFingerabdruck;
        await _haupt.MeldenAsync(T("Master-Passwort geändert"), T("Ab jetzt gilt das neue Master-Passwort.")
            + (finger ? T(" Für die Anmeldung per Fingerabdruck bitte gleich noch einmal den Finger auflegen.") : ""));
        if (finger) await FingerabdruckSetzenAsync(true); // der hinterlegte Schlüssel gilt nicht mehr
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
        Suchergebnis = Treffer.Count switch { 0 => T("Nichts gefunden"), 1 => T("1 Treffer"), var n => F($"{n} Treffer") };
        GewaehlterTreffer = Treffer.FirstOrDefault(t => t.Id == gewaehlt);
    }

    // ---- Papierkorb ----

    [RelayCommand]
    private async Task PapierkorbOeffnen()
    {
        if (await BearbeitungAbschliessenAsync()) await _haupt.ZeigenAsync(new PapierkorbDialog(this));
    }

    public async Task WiederherstellenAsync(Guid eintragId)
    {
        string? neuerName = null;
        if (await AendernAsync(v => neuerName = v.Wiederherstellen(eintragId)) && neuerName is not null)
            await _haupt.MeldenAsync(T("Unter neuem Namen wiederhergestellt"), F($"Den bisherigen Namen gibt es am alten Ort inzwischen noch einmal. Der wiederhergestellte Eintrag heißt jetzt „{neuerName}“."));
    }

    public async Task EndgueltigLoeschenAsync(PapierkorbZeile zeile)
    {
        if (await _haupt.FragenAsync(new FrageDialog(T("Endgültig löschen"),
                F($"„{zeile.Name}“ wird endgültig aus dem Tresor gelöscht. In vorhandenen Backups bleibt der Inhalt erhalten."),
                T("Endgültig löschen"), gefaehrlich: true)))
            await AendernAsync(v => v.EndgueltigLoeschen(zeile.Id));
    }

    public async Task PapierkorbLeerenAsync(int anzahl)
    {
        if (await _haupt.FragenAsync(new FrageDialog(T("Papierkorb leeren"),
                F($"{(anzahl == 1 ? T("1 Eintrag wird") : F($"{anzahl} Einträge werden"))} endgültig aus dem Tresor gelöscht. In vorhandenen Backups bleiben die Inhalte erhalten."),
                T("Papierkorb leeren"), gefaehrlich: true)))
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
        return IstGesperrt || !HatSpeicherfehler || await _haupt.FragenAsync(new FrageDialog(T("Nicht gespeicherte Änderungen"),
            T("Die letzten Änderungen konnten nicht gespeichert werden und gehen verloren."),
            T("Ohne Speichern schließen"), gefaehrlich: true));
    }

    public void SitzungBeenden()
    {
        Schublade?.Freigeben();
        Suchtext = "";
        MarkierungAufheben();
        _anker = null;
        Auswahl = null;
        Schublade = null;
        _favoriten.Kinder.Clear();
        _sitzung.Dispose();
        _vorlagenstand = [];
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
            await _haupt.MeldenAsync(T("Das geht nicht"), e.Message);
            return false;
        }
        Aenderungen++;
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
            Speicherfehler = T("Nicht gespeichert. ") + e.Message;
            if (await _haupt.FragenAsync(new FrageDialog(T("Tresor wurde woanders geändert"),
                    T("Die Tresordatei wurde seit dem Öffnen von einem anderen Gerät oder Programm geändert. ") +
                    T("Beim Überschreiben gilt dein Stand, der andere bleibt als Backup erhalten. ") +
                    T("Um den anderen Stand zu übernehmen, brich ab und sperre den Tresor ohne Speichern."),
                    T("Überschreiben"), gefaehrlich: true)))
                await SpeichernAsync(ueberschreiben: true);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null)
        {
            Speicherfehler = T("Nicht gespeichert. ") + HauptViewModel.Fehlertext(e);
        }
    }

    private void BaumAktualisieren()
    {
        var auswahl = Auswahl;
        _favoriten.FavoritenAbgleichen(_sitzung.Verwaltung.Favoriten);
        KnotenViewModel.Abgleichen(Baum, _sitzung.Verwaltung.Dokument.Wurzel, null, _bekannt, _favoriten.Kinder.Count > 0 ? _favoriten : null);
        IstLeer = Baum.Count == 0;
        PapierkorbText = Papierkorb.Count == 0 ? T("Papierkorb") : F($"Papierkorb ({Papierkorb.Count})");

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
        OnPropertyChanged(nameof(Verzeichnispfad));
        OnPropertyChanged(nameof(IstVerzeichnisLeer));
        FunktionenMelden();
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
        return (verzeichnisse == 1 ? T("1 Unterverzeichnis") : F($"{verzeichnisse} Unterverzeichnissen"))
            + T(" und ") + (schubladen == 1 ? T("1 Tresorschublade") : F($"{schubladen} Tresorschubladen"));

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

/// <summary>Ein Verzeichnis im Kopf des rechten Bereichs.</summary>
public sealed record Pfadteil(KnotenViewModel Knoten, bool IstLetzter)
{
    public bool HatNachfolger => !IstLetzter;
}
