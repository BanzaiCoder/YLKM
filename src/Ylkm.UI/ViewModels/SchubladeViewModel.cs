using System.Collections.ObjectModel;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

/// <summary>Inhalt der gewählten Tresorschublade, im Ansichts- oder Bearbeitungsmodus.</summary>
public sealed partial class SchubladeViewModel : ObservableObject, IFeldsortierung
{
    private readonly TresorViewModel _tresor;
    private readonly HauptViewModel _haupt;
    private readonly Tresorschublade _schublade;
    private IDisposable? _meldungGeplant;

    public SchubladeViewModel(TresorViewModel tresor, HauptViewModel haupt, Tresorschublade schublade)
    {
        _tresor = tresor;
        _haupt = haupt;
        _schublade = schublade;
        Aktualisieren();
    }

    public Guid Id => _schublade.Id;
    public string Name => _schublade.Name;
    public string Angaben => F($"Zuletzt geändert am {_schublade.GeaendertAm.ToLocalTime():dd.MM.yyyy, HH:mm} Uhr")
        + (_tresor.VorlagennameZu(_schublade.VorlageId) is { } vorlage ? F($", Vorlage „{vorlage}“") : "");

    /// <summary>Name der Vorlage, aus der die Felder stammen, auch nach einem noch nicht gespeicherten Wechsel.</summary>
    public string? Vorlagenname => _tresor.VorlagennameZu(IstBearbeitung ? _vorlageEntwurf : _schublade.VorlageId);

    public string Vorlagenweg => _haupt.Vorlagenweg;

    /// <summary>Direkt übergeordnetes Verzeichnis für den Titel, sehr lange gekürzt. Leer auf der obersten Ebene.</summary>
    public string Verzeichnisname => _tresor.VerzeichnisnameZu(Id) is not { } name ? ""
        : name.Length <= 40 ? name : name[..39].TrimEnd() + "…";

    /// <summary>Zurück zum Inhalt des Verzeichnisses, in dem diese Tresorschublade liegt.</summary>
    public void VerzeichnisZeigen() => _tresor.VerzeichnisZeigen(Id);

    public string Titeltrenner => Verzeichnisname.Length > 0 ? Tresorsuche.Trenner : "";

    /// <summary>Wirkt sofort, auch ohne „Bearbeiten“.</summary>
    public bool IstFavorit
    {
        get => _schublade.IstFavorit;
        set { if (value != IstFavorit) _ = _tresor.FavoritSetzenAsync(Id, value); }
    }

    [RelayCommand]
    private Task FavoritUmschalten() => _tresor.FavoritSetzenAsync(Id, !IstFavorit);

    public bool HatVorlage => _schublade.VorlageId is not null;
    public ObservableCollection<FeldViewModel> Felder { get; } = [];
    public ObservableCollection<FeldEntwurf> Entwuerfe { get; } = [];
    public bool HatFelder => Felder.Count > 0;
    public string Notizen => _schublade.Notizen;
    public bool HatNotizen => Notizen.Length > 0;
    public bool IstLeer => !HatFelder && !HatNotizen;
    public int MaxLaenge => Tresorverwaltung.MaxNamenslaenge;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstAnsicht))]
    public partial bool IstBearbeitung { get; private set; }

    public bool IstAnsicht => !IstBearbeitung;

    [ObservableProperty]
    public partial string NameEntwurf { get; set; } = "";

    [ObservableProperty]
    public partial string NotizenEntwurf { get; set; } = "";

    /// <summary>Nach einem Vorlagenwechsel, der noch nicht gespeichert ist.</summary>
    [ObservableProperty]
    public partial string? Wechselhinweis { get; private set; }

    private Guid? _vorlageEntwurf;
    private IReadOnlyList<Notizherkunft> _herkunftEntwurf = [];

    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    /// <summary>Kurze Rückmeldung nach dem Kopieren.</summary>
    [ObservableProperty]
    public partial string? Meldung { get; private set; }

    public bool HatAenderungen => IstBearbeitung &&
        (NameEntwurf != _schublade.Name || NotizenEntwurf != _schublade.Notizen || _vorlageEntwurf != _schublade.VorlageId || Entwuerfe.Count != _schublade.Felder.Count
            || Entwuerfe.Zip(_schublade.Felder).Any(p => !p.First.Entspricht(p.Second)));

    /// <summary>Nach einer Änderung im Tresor.</summary>
    public void Aktualisieren()
    {
        Verdecken();
        Felder.Clear();
        foreach (var feld in _schublade.Felder) Felder.Add(new FeldViewModel(feld, this, _haupt));
        OnPropertyChanged(nameof(Name));
        OnPropertyChanged(nameof(Verzeichnisname));
        OnPropertyChanged(nameof(Titeltrenner));
        OnPropertyChanged(nameof(IstFavorit));
        OnPropertyChanged(nameof(HatVorlage));
        OnPropertyChanged(nameof(Angaben));
        OnPropertyChanged(nameof(IstLeer));
        OnPropertyChanged(nameof(HatFelder));
        OnPropertyChanged(nameof(Notizen));
        OnPropertyChanged(nameof(HatNotizen));
    }

    /// <summary>Vor der Sperre: hält alle Uhren an und lässt die Inhalte los.</summary>
    public void Freigeben()
    {
        BearbeitungBeenden();
        Verdecken();
        _meldungGeplant?.Dispose();
        _meldungGeplant = null;
        Meldung = null;
        Felder.Clear();
    }

    public void Verdecken()
    {
        foreach (var feld in Felder) feld.Verdecken();
    }

    public async Task KopierenAsync(Feld feld)
    {
        if (feld.Wert.Length == 0) return;
        bool geklappt = await _haupt.Kopieren.KopierenAsync(
            feld.Typ == Feldtyp.Kreditkartennummer ? Kartennummer.OhneAbstaende(feld.Wert) : feld.Wert, feld.Sensibel);
        Meldung = !geklappt ? T("Kopieren nicht möglich. Ein anderes Programm blockiert die Zwischenablage.")
            : feld.Sensibel ? F($"„{feld.Bezeichnung}“ kopiert. Wird in {_haupt.Kopieren.LoeschenNach.TotalSeconds:0} Sekunden gelöscht.")
            : F($"„{feld.Bezeichnung}“ kopiert.");
        _meldungGeplant?.Dispose();
        _meldungGeplant = DispatcherTimer.RunOnce(() => Meldung = null, _haupt.Zeiten.MeldungFuer);
    }

    [RelayCommand]
    private Task NotizenKopieren() => KopierenAsync(Feld.Neu(T("Notizen"), Feldtyp.TextMehrzeilig, Notizen));

    // ---- Bearbeiten ----

    [RelayCommand]
    private void Bearbeiten()
    {
        if (IstBearbeitung) return;
        Verdecken();
        Fehler = null;
        NameEntwurf = _schublade.Name;
        NotizenEntwurf = _schublade.Notizen;
        _vorlageEntwurf = _schublade.VorlageId;
        _herkunftEntwurf = _schublade.NotizHerkunft ?? [];
        Entwuerfe.Clear();
        foreach (var feld in _schublade.Felder) Entwuerfe.Add(new FeldEntwurf(feld, this));
        IstBearbeitung = true;
    }

    [RelayCommand]
    private void FeldHinzufuegen()
    {
        if (!IstBearbeitung) return;
        var neu = new FeldEntwurf(Feld.Neu("", Feldtyp.Text), this);
        Entwuerfe.Add(neu);
        FeldZeigen?.Invoke(neu);
    }

    public void FeldAblegen(VerschiebbaresFeld feld, int stelle) => VerschiebbaresFeld.Ablegen(Entwuerfe, feld, stelle);

    public void EntwurfVerschieben(FeldEntwurf entwurf, int richtung)
    {
        int von = Entwuerfe.IndexOf(entwurf), nach = von + richtung;
        if (von >= 0 && nach >= 0 && nach < Entwuerfe.Count) Entwuerfe.Move(von, nach);
        VerschiebbaresFeld.Hervorheben(Entwuerfe, entwurf, richtung);
    }

    [RelayCommand]
    private Task Speichern() => SpeichernAsync();

    /// <returns>false, wenn eine Angabe fehlt.</returns>
    public async Task<bool> SpeichernAsync()
    {
        if (!IstBearbeitung) return true;
        foreach (var entwurf in Entwuerfe) entwurf.WertVereinheitlichen();
        if (HatAenderungen)
        {
            if (string.IsNullOrWhiteSpace(NameEntwurf)) Fehler = T("Bitte einen Namen für die Tresorschublade eingeben.");
            else Fehler = _tresor.Namenshindernis(Id, _schublade.Name, NameEntwurf);
            if (Fehler is not null)
            {
                NameZeigen?.Invoke();
                return false;
            }
            if (!await BezeichnungenPruefenAsync() || !await DatumPruefenAsync()) return false;

            string name = NameEntwurf;
            var felder = Entwuerfe.Select(e => e.AlsFeld()).ToList();
            string notizen = NotizenEntwurf;
            var vorlage = _vorlageEntwurf;
            var herkunft = _herkunftEntwurf;
            var bekannt = _schublade.Felder.Select(f => f.Id).ToHashSet();
            var neue = felder.Where(f => f.VorlagenFeldId is null && !bekannt.Contains(f.Id)).ToList();
            BearbeitungBeenden();
            if (await _tresor.SchubladeAendernAsync(Id, name, felder, notizen, vorlage, herkunft, mitBackup: vorlage != _schublade.VorlageId))
                await _tresor.NeueFelderAnbietenAsync(Id, neue);
        }
        else BearbeitungBeenden();
        return true;
    }

    /// <summary>Bittet die Ansicht, zu diesem Feld zu blättern und die Bezeichnung zu fokussieren.</summary>
    public event Action<FeldEntwurf>? FeldZeigen;

    /// <summary>Bittet die Ansicht, den Inhalt dieses Feldes zu fokussieren.</summary>
    public event Action<FeldEntwurf>? InhaltZeigen;

    /// <summary>Bittet die Ansicht, den Namen der Tresorschublade zu fokussieren.</summary>
    public event Action? NameZeigen;

    /// <summary>Bittet, ein unklares Datum zu korrigieren. Speichern bleibt möglich.</summary>
    private async Task<bool> DatumPruefenAsync()
    {
        var unklar = Entwuerfe.Where(e => e.HatNeuesUnklaresDatum).ToList();
        if (unklar.Count == 0) return true;
        string text = (unklar.Count == 1
                ? F($"Das Datum im Feld „{unklar[0].Bezeichnung}“ ist nicht eindeutig oder ungültig. Bitte korrigiere es")
                : F($"In {unklar.Count} Feldern ist das Datum nicht eindeutig oder ungültig: {string.Join(", ", unklar.Select(e => $"„{e.Bezeichnung}“"))}. Bitte korrigiere es"))
            + T(", zum Beispiel 11.02.2026 oder 110226.");
        if (await _haupt.FragenAsync(new FrageDialog(T("Datum prüfen"), text, T("Trotzdem speichern"), T("Korrigieren")))) return IstBearbeitung;
        if (IstBearbeitung) InhaltZeigen?.Invoke(unklar[0]);
        return false;
    }

    /// <summary>
    /// Weist auf Felder ohne Bezeichnung hin. Ganz leere dürfen auf Wunsch entfallen,
    /// ausgefüllte nie, damit kein Inhalt verloren geht.
    /// </summary>
    /// <returns>true, wenn gespeichert werden kann.</returns>
    private async Task<bool> BezeichnungenPruefenAsync()
    {
        var beanstandet = Entwuerfe.Where(e => e.OhneBezeichnung).ToList();
        if (beanstandet.Count == 0) return true;

        foreach (var entwurf in beanstandet) entwurf.IstBeanstandet = true;
        Fehler = T("Bitte jedem Feld eine Bezeichnung geben.");

        int ausgefuellt = beanstandet.Count(e => !e.OhneInhalt);
        bool einzeln = beanstandet.Count == 1;
        string anfang = einzeln
            ? T("In dieser Tresorschublade gibt es ein Feld ohne Bezeichnung. Es ist rot umrandet.")
            : F($"In dieser Tresorschublade gibt es {beanstandet.Count} Felder ohne Bezeichnung. Sie sind rot umrandet.");
        var dialog = ausgefuellt == 0
            ? new FrageDialog(T("Leere Felder"), anfang + (einzeln
                    ? T(" Du kannst das Feld noch ausfüllen oder die Tresorschublade ohne das leere Feld speichern.")
                    : T(" Du kannst die Felder noch ausfüllen oder die Tresorschublade ohne die leeren Felder speichern.")),
                einzeln ? T("Ohne leeres Feld speichern") : T("Ohne leere Felder speichern"), einzeln ? T("Feld ausfüllen") : T("Felder ausfüllen"))
            : new FrageDialog(T("Bezeichnung fehlt"), anfang
                + (einzeln ? T(" Es enthält bereits einen Inhalt.") : ausgefuellt == 1 ? T(" Eines davon enthält bereits einen Inhalt.") : F($" {ausgefuellt} davon enthalten bereits Inhalte."))
                + T(" Damit nichts verloren geht, trage bitte eine Bezeichnung ein oder entferne das Feld."),
                T("Bezeichnung eintragen"), abbrechen: null);

        if (await _haupt.FragenAsync(dialog) && ausgefuellt == 0)
        {
            foreach (var entwurf in beanstandet) Entwuerfe.Remove(entwurf);
            Fehler = null;
            return IstBearbeitung;
        }
        if (IstBearbeitung) FeldZeigen?.Invoke(beanstandet[0]);
        return false;
    }

    [RelayCommand]
    private async Task Abbrechen()
    {
        if (HatAenderungen)
        {
            var dialog = new UngespeichertDialog(Name);
            await _haupt.ZeigenAsync(dialog);
            if (!IstBearbeitung) return; // inzwischen gesperrt
            if (dialog.Speichern)
            {
                await SpeichernAsync();
                return;
            }
            if (!dialog.Verwerfen) return;
        }
        BearbeitungBeenden();
    }

    /// <summary>Verlässt den Bearbeitungsmodus ohne zu speichern.</summary>
    public void BearbeitungBeenden()
    {
        IstBearbeitung = false;
        Fehler = null;
        foreach (var entwurf in Entwuerfe) entwurf.Bereinigen();
        Entwuerfe.Clear();
        NameEntwurf = "";
        NotizenEntwurf = "";
        Wechselhinweis = null;
        _vorlageEntwurf = null;
        _herkunftEntwurf = [];
    }

    [RelayCommand]
    private Task AlsVorlage() => _tresor.VorlageSpeichernAsync(Id);

    /// <summary>
    /// Geht in der Ansicht und mitten im Bearbeiten. Das Ergebnis steht erst im Bearbeitungsmodus
    /// und gilt nach dem Speichern, „Abbrechen“ macht es rückgängig.
    /// </summary>
    [RelayCommand]
    private async Task VorlageWechseln()
    {
        bool ausAnsicht = !IstBearbeitung;
        Bearbeiten();
        var vorlagen = _tresor.Vorlagen.Where(v => v.Id != _vorlageEntwurf).ToList();
        if (vorlagen.Count == 0)
        {
            if (ausAnsicht) BearbeitungBeenden();
            await _haupt.MeldenAsync(T("Keine andere Vorlage"), F($"Lege zuerst unter {_haupt.Vorlagenweg} eine weitere Vorlage an."));
            return;
        }

        var dialog = new VorlageWechselnDialog(vorlagen, [.. Entwuerfe.Select(e => e.AlsFeld())], NotizenEntwurf, _herkunftEntwurf);
        await _haupt.ZeigenAsync(dialog);
        if (!IstBearbeitung) return; // inzwischen gesperrt
        if (!dialog.Bestaetigt || dialog.Auswahl is not { } neu)
        {
            if (ausAnsicht) BearbeitungBeenden();
            return;
        }

        var ergebnis = Vorlagenwechsel.Ausfuehren(neu, dialog.Zuordnungen, NotizenEntwurf, _herkunftEntwurf);
        Entwuerfe.Clear();
        foreach (var feld in ergebnis.Felder) Entwuerfe.Add(new FeldEntwurf(feld, this));
        foreach (var entwurf in Entwuerfe) entwurf.WertVereinheitlichen();
        NotizenEntwurf = ergebnis.Notizen;
        _herkunftEntwurf = ergebnis.Herkunft;
        _vorlageEntwurf = neu.Id;
        Wechselhinweis = F($"Vorlage „{neu.Name}“ übernommen. Bitte prüfen und speichern, „Abbrechen“ stellt den alten Stand wieder her.");
    }

    [RelayCommand]
    private Task ZuordnungAufheben() => _tresor.ZuordnungAufhebenAsync(Id);

    public async Task ErzeugenAsync(FeldEntwurf entwurf)
    {
        var dialog = new GeneratorDialog(_haupt.Kopieren, fuerFeld: true, pin: entwurf.Typ.Typ == Feldtyp.Pin);
        await _haupt.ZeigenAsync(dialog);
        if (dialog.Ergebnis is { } passwort && IstBearbeitung) entwurf.Wert = passwort;
    }
}
