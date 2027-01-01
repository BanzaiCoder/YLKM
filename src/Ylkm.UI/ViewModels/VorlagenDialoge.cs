using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

/// <summary>Übersicht aller Vorlagen.</summary>
public sealed partial class VorlagenDialog : DialogViewModel, IFeldsortierung
{
    public override bool IstSeite => true;
    private readonly TresorViewModel _tresor;

    public VorlagenDialog(TresorViewModel tresor) : base(T("Vorlagen"))
    {
        _tresor = tresor;
        Aktualisieren();
    }

    public override double MaxBreite => 660;
    public override bool HatTitelleiste => true;
    public ObservableCollection<VorlagenZeile> Eintraege { get; } = [];

    /// <summary>Bittet die Ansicht, zu dieser Vorlage zu blättern.</summary>
    public event Action<VorlagenZeile>? ZeileZeigen;

    [ObservableProperty]
    public partial bool IstLeer { get; private set; }

    [RelayCommand]
    private async Task Neu()
    {
        await _tresor.VorlageBearbeitenAsync(null);
        Aktualisieren();
    }

    [RelayCommand]
    private async Task Bearbeiten(VorlagenZeile zeile)
    {
        await _tresor.VorlageBearbeitenAsync(zeile.Vorlage);
        Aktualisieren(zeile.Vorlage.Id);
    }

    [RelayCommand]
    private async Task Umbenennen(VorlagenZeile zeile)
    {
        await _tresor.VorlageUmbenennenAsync(zeile.Vorlage);
        Aktualisieren(zeile.Vorlage.Id);
    }

    [RelayCommand]
    private async Task Kopieren(VorlagenZeile zeile)
    {
        await _tresor.VorlageKopierenAsync(zeile.Vorlage.Id);
        Aktualisieren();
    }

    [RelayCommand]
    private async Task Loeschen(VorlagenZeile zeile)
    {
        await _tresor.VorlageLoeschenAsync(zeile);
        Aktualisieren(zeile.Vorlage.Id);
    }

    public async void FeldAblegen(VerschiebbaresFeld feld, int stelle)
    {
        if (feld is not VorlagenZeile zeile) return;
        await _tresor.VorlageVerschiebenAsync(zeile.Vorlage.Id, stelle);
        Aktualisieren(zeile.Vorlage.Id);
    }

    /// <param name="zuletzt">Bearbeitete Vorlage. Eine neu hinzugekommene geht vor.</param>
    private void Aktualisieren(Guid? zuletzt = null)
    {
        var bekannt = Eintraege.Select(z => z.Vorlage.Id).ToHashSet();
        Eintraege.Clear();
        foreach (var vorlage in _tresor.Vorlagen) Eintraege.Add(new VorlagenZeile(this, vorlage, _tresor.AnzahlSchubladen(vorlage.Id)));
        IstLeer = Eintraege.Count == 0;
        if ((Eintraege.FirstOrDefault(z => !bekannt.Contains(z.Vorlage.Id)) ?? Eintraege.FirstOrDefault(z => z.Vorlage.Id == zuletzt)) is { } zeile)
            ZeileZeigen?.Invoke(zeile);
    }
}

public sealed class VorlagenZeile(VorlagenDialog dialog, Vorlage vorlage, int schubladen) : VerschiebbaresFeld
{
    public VorlagenDialog Dialog => dialog;
    public Vorlage Vorlage => vorlage;
    public string Name => Vorlage.Name;

    public string Angaben =>
        schubladen == 0 ? T("Noch nicht verwendet") : F($"In {TresorViewModel.SchubladenText(schubladen)} verwendet");
}

/// <summary>Feld einer Vorlage in Bearbeitung.</summary>
public sealed partial class VorlagenFeldEntwurf(VorlagenFeld feld, VorlageBearbeitenDialog dialog) : VerschiebbaresFeld
{
    public IReadOnlyList<FeldtypWahl> Typen => FeldtypWahl.Alle;

    [ObservableProperty]
    public partial string Bezeichnung { get; set; } = feld.Bezeichnung;

    [ObservableProperty]
    public partial FeldtypWahl Typ { get; set; } = new(feld.Typ);

    [ObservableProperty]
    public partial bool Sensibel { get; set; } = feld.Sensibel;

    /// <summary>Beim Speichern ohne Bezeichnung angetroffen.</summary>
    [ObservableProperty]
    public partial bool IstBeanstandet { get; set; }

    public bool OhneBezeichnung => string.IsNullOrWhiteSpace(Bezeichnung);

    partial void OnBezeichnungChanged(string value)
    {
        if (!OhneBezeichnung) IstBeanstandet = false;
    }

    partial void OnTypChanged(FeldtypWahl value)
    {
        if (value.Typ.IstStandardmaessigSensibel()) Sensibel = true;
    }

    [RelayCommand]
    private void NachOben() => dialog.FeldVerschieben(this, -1);

    [RelayCommand]
    private void NachUnten() => dialog.FeldVerschieben(this, 1);

    [RelayCommand]
    private void Entfernen() => dialog.Felder.Remove(this);

    /// <summary>Behält die Kennung, damit die Felder in den Tresorschubladen wiedererkannt werden.</summary>
    public VorlagenFeld AlsFeld() => feld with { Bezeichnung = Bezeichnung.Trim(), Typ = Typ.Typ, Sensibel = Sensibel };
}

/// <summary>Vorlage anlegen oder ändern.</summary>
public sealed partial class VorlageBearbeitenDialog : DialogViewModel, IFeldsortierung
{
    public override bool IstSeite => true;
    private readonly TresorViewModel _tresor;
    private readonly Vorlage? _vorlage;

    /// <param name="vorlage">null für eine neue Vorlage.</param>
    public VorlageBearbeitenDialog(TresorViewModel tresor, Vorlage? vorlage) : base(vorlage is null ? T("Neue Vorlage") : T("Vorlage bearbeiten"))
    {
        _tresor = tresor;
        _vorlage = vorlage;
        Name = vorlage?.Name ?? "";
        foreach (var feld in vorlage?.Felder ?? []) Felder.Add(new VorlagenFeldEntwurf(feld, this));
        if (vorlage is null) FeldHinzufuegen();
    }

    public override double MaxBreite => 720;
    public override bool HatTitelleiste => true;
    public override IRelayCommand KreuzCommand => AbbrechenCommand;

    /// <summary>Bittet die Ansicht, zu diesem Feld zu blättern und die Bezeichnung zu fokussieren.</summary>
    public event Action<VorlagenFeldEntwurf>? FeldZeigen;
    public int MaxLaenge => Tresorverwaltung.MaxNamenslaenge;
    public ObservableCollection<VorlagenFeldEntwurf> Felder { get; } = [];

    public string Hinweis => _vorlage is null
        ? T("Die Vorlage steht danach beim Anlegen einer Tresorschublade zur Auswahl.")
        : _tresor.AnzahlSchubladen(_vorlage.Id) is var n && n == 0
            ? T("Zu dieser Vorlage gehört noch keine Tresorschublade.")
            : F($"Zu dieser Vorlage {(n == 1 ? T("gehört 1 Tresorschublade. Sie wird") : F($"gehören {n} Tresorschubladen. Sie werden"))} beim Speichern automatisch angepasst.");

    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    private bool HatAenderungen => _vorlage is null
        ? Name.Length > 0 || Felder.Any(f => !f.OhneBezeichnung)
        : Name != _vorlage.Name || !Felder.Select(f => f.AlsFeld()).SequenceEqual(_vorlage.Felder);

    [RelayCommand]
    private void FeldHinzufuegen()
    {
        var neu = new VorlagenFeldEntwurf(new VorlagenFeld("", Feldtyp.Text, false), this);
        Felder.Add(neu);
        FeldZeigen?.Invoke(neu);
    }

    public void FeldAblegen(VerschiebbaresFeld feld, int stelle) => VerschiebbaresFeld.Ablegen(Felder, feld, stelle);

    public void FeldVerschieben(VorlagenFeldEntwurf feld, int richtung)
    {
        int von = Felder.IndexOf(feld), nach = von + richtung;
        if (von >= 0 && nach >= 0 && nach < Felder.Count) Felder.Move(von, nach);
        VerschiebbaresFeld.Hervorheben(Felder, feld, richtung);
    }

    [RelayCommand]
    private async Task Speichern()
    {
        foreach (var feld in Felder) feld.IstBeanstandet = feld.OhneBezeichnung;
        Fehler = string.IsNullOrWhiteSpace(Name) ? T("Bitte einen Namen für die Vorlage eingeben.")
            : Felder.Any(f => f.IstBeanstandet) ? T("Bitte jedem Feld eine Bezeichnung geben oder es entfernen.")
            : Felder.Count == 0 ? T("Eine Vorlage braucht mindestens ein Feld.")
            : null;
        if (Fehler is not null)
        {
            if (Felder.FirstOrDefault(f => f.IstBeanstandet) is { } feld && !string.IsNullOrWhiteSpace(Name)) FeldZeigen?.Invoke(feld);
            return;
        }
        if (_vorlage is not null && !HatAenderungen || await _tresor.VorlageUebernehmenAsync(_vorlage, Name, [.. Felder.Select(f => f.AlsFeld())]))
            Schliessen();
    }

    [RelayCommand]
    private async Task Abbrechen()
    {
        if (!HatAenderungen || await _tresor.VerwerfenBestaetigenAsync(T("Die Änderungen an der Vorlage gehen verloren."))) Schliessen();
    }
}
