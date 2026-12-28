using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Austausch;
using Ylkm.Core.Modell;

namespace Ylkm.UI.ViewModels;

public enum Austauschformat { Csv, Xml, Html }

/// <summary>Fragt vor einer heiklen Aktion erneut nach dem Master-Passwort.</summary>
public sealed partial class BestaetigungDialog(string titel, string text, Func<string, Task<bool>> pruefen) : DialogViewModel(titel)
{
    public string Text => text;
    public bool Bestaetigt { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BestaetigenCommand))]
    public partial string Passwort { get; set; } = "";

    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstBereit))]
    public partial bool Arbeitet { get; private set; }

    public bool IstBereit => !Arbeitet;
    private bool KannBestaetigen => Passwort.Length > 0;

    partial void OnPasswortChanged(string value)
    {
        if (value.Length > 0) Fehler = null;
    }

    [RelayCommand(CanExecute = nameof(KannBestaetigen))]
    private async Task Bestaetigen()
    {
        Arbeitet = true;
        bool stimmt = await pruefen(Passwort);
        Arbeitet = false;
        Passwort = "";
        if (stimmt)
        {
            Bestaetigt = true;
            Schliessen();
        }
        else Fehler = "Das Master-Passwort ist falsch.";
    }
}

public sealed record SpaltenartWahl(Spaltenart Art, string Name)
{
    public static IReadOnlyList<SpaltenartWahl> Alle { get; } =
    [
        new(Spaltenart.Feld, "Feld"), new(Spaltenart.Name, "Name"), new(Spaltenart.Verzeichnis, "Verzeichnis"),
        new(Spaltenart.Vorlage, "Vorlage"), new(Spaltenart.Notizen, "Notizen"), new(Spaltenart.Weglassen, "Weglassen"),
    ];
}

/// <summary>Spalte einer CSV-Datei mit änderbarer Zuordnung.</summary>
public sealed partial class Spaltenzeile(string kopf, string beispiel, Spalte vorschlag, ImportDialog dialog) : ObservableObject
{
    public string Kopf => kopf;
    public IReadOnlyList<SpaltenartWahl> Arten => SpaltenartWahl.Alle;
    public IReadOnlyList<FeldtypWahl> Typen => FeldtypWahl.Alle;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstFeld), nameof(Beispiel))]
    public partial SpaltenartWahl Art { get; set; } = SpaltenartWahl.Alle.Single(a => a.Art == vorschlag.Art);

    [ObservableProperty]
    public partial string Bezeichnung { get; set; } = vorschlag.Bezeichnung.Length > 0 ? vorschlag.Bezeichnung : kopf;

    [ObservableProperty]
    public partial FeldtypWahl Typ { get; set; } = new(vorschlag.Typ);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Beispiel))]
    public partial bool Sensibel { get; set; } = vorschlag.Sensibel;

    public bool IstFeld => Art.Art == Spaltenart.Feld;

    /// <summary>Erster Inhalt der Spalte, Sensibles verdeckt.</summary>
    public string Beispiel => beispiel.Length == 0 ? "leer" : IstFeld && Sensibel ? FeldViewModel.Verdeckt : beispiel;

    public Spalte AlsSpalte() => new(Art.Art, IstFeld ? Bezeichnung.Trim() : "", Typ.Typ, Sensibel);

    partial void OnArtChanged(SpaltenartWahl value) => dialog.ZuordnungGeaendert();
    partial void OnBezeichnungChanged(string value) => dialog.ZuordnungGeaendert();
    partial void OnTypChanged(FeldtypWahl value)
    {
        if (value.Typ.IstStandardmaessigSensibel()) Sensibel = true;
    }
}

/// <summary>Zeigt, was in der Datei steht, und fragt nach dem Ziel. Bei CSV auch nach der Zuordnung der Spalten.</summary>
public sealed partial class ImportDialog : DialogViewModel
{
    private readonly Importdatei _datei;
    private readonly IReadOnlyList<Vorlage> _vorlagen;

    /// <param name="tresorname">Geöffneter Tresor oder null.</param>
    public ImportDialog(Importdatei datei, string dateiname, string? tresorname, IReadOnlyList<Vorlage> vorlagen) : base("Tresordaten importieren")
    {
        _datei = datei;
        _vorlagen = vorlagen;
        Dateiname = dateiname;
        Tresorname = tresorname;
        InNeuen = tresorname is null;
        if (datei.Tabelle is { } t)
        {
            var spalten = CsvAustausch.Vorschlagen(t, vorlagen);
            Spalten = [.. t.Kopf.Select((k, i) => new Spaltenzeile(k, Kurz(t.Zeilen.Select(z => z[i]).FirstOrDefault(w => !string.IsNullOrWhiteSpace(w)) ?? ""), spalten[i], this))];
            Vorlagenwahl = [new Vorlage("Keine Vorlage", []), .. vorlagen];
            // Zugangsdaten aus anderen Programmen passen meist zur mitgelieferten Vorlage
            Vorlage = !CsvAustausch.IstEigene(t) && spalten.Any(s => s.Typ == Feldtyp.Passwort)
                && vorlagen.FirstOrDefault(v => v.Name == Vorlage.Mitgeliefert[0].Name) is { } login ? login : Vorlagenwahl[0];
        }
        Fehler = datei.Tabelle is null ? null : CsvAustausch.Pruefen([.. Spalten.Select(s => s.AlsSpalte())]);
    }

    public override double MaxBreite => 860;
    public override bool HatTitelleiste => true;
    public string Dateiname { get; }
    public string? Tresorname { get; }
    public bool HatTresor => Tresorname is not null;
    public bool OhneTresor => !HatTresor;
    public bool IstTabelle => _datei.Tabelle is not null;
    public IReadOnlyList<Spaltenzeile> Spalten { get; } = [];
    public IReadOnlyList<Vorlage> Vorlagenwahl { get; } = [];
    public string Zielverzeichnis => $"Import {Path.GetFileNameWithoutExtension(Dateiname)}";
    public string InOffenenText => $"In den geöffneten Tresor „{Tresorname}“, in das neue Verzeichnis „{Zielverzeichnis}“";

    public string Inhaltstext => _datei.Daten is { } d
        ? $"{Dateiname}: {TresorViewModel.SchubladenText(d.AnzahlSchubladen)}, {(d.AnzahlVerzeichnisse == 1 ? "1 Verzeichnis" : $"{d.AnzahlVerzeichnisse} Verzeichnisse")} und "
            + $"{(d.Vorlagen.Count == 1 ? "1 Vorlage" : $"{d.Vorlagen.Count} Vorlagen")}"
        : $"{Dateiname}: {(_datei.Tabelle!.Zeilen.Count == 1 ? "1 Eintrag" : $"{_datei.Tabelle.Zeilen.Count} Einträge")} mit {_datei.Tabelle.Kopf.Count} Spalten. Bitte die Zuordnung prüfen.";

    [ObservableProperty]
    public partial Vorlage? Vorlage { get; set; }

    /// <summary>Neuer Tresor statt des geöffneten.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InOffenen))]
    public partial bool InNeuen { get; set; }

    public bool InOffenen
    {
        get => !InNeuen;
        set => InNeuen = !value;
    }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportierenCommand))]
    public partial string? Fehler { get; private set; }

    public Austauschdaten? Ergebnis { get; private set; }

    public void ZuordnungGeaendert() => Fehler = CsvAustausch.Pruefen([.. Spalten.Select(s => s.AlsSpalte())]);

    private bool KannImportieren => Fehler is null;

    [RelayCommand(CanExecute = nameof(KannImportieren))]
    private void Importieren()
    {
        try
        {
            Ergebnis = _datei.Daten ?? CsvAustausch.Umsetzen(_datei.Tabelle!, [.. Spalten.Select(s => s.AlsSpalte())], _vorlagen,
                Vorlage is null || Vorlage == Vorlagenwahl[0] ? null : Vorlage);
            Schliessen();
        }
        catch (Core.TresorException e)
        {
            Fehler = e.Message;
        }
    }

    private static string Kurz(string wert)
    {
        wert = wert.ReplaceLineEndings(" ");
        return wert.Length > 60 ? wert[..60] + "…" : wert;
    }
}
