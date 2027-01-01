using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Austausch;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

public enum Austauschformat { Csv, Xml, Html }

/// <summary>Fragt vor einer heiklen Aktion erneut nach dem Master-Passwort.</summary>
public sealed partial class BestaetigungDialog(string titel, string text, Func<string, Task<bool>> pruefen) : DialogViewModel(titel)
{
    public override void Bereinigen() => Passwort = "";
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
        else Fehler = T("Das Master-Passwort ist falsch.");
    }
}

/// <summary>Passwort und bei Bedarf Schlüsseldatei einer KeePass-Datei.</summary>
public sealed partial class KdbxDialog(string dateiname, Func<Task<(string Name, byte[] Inhalt)?>> waehlen, Func<string, byte[]?, Task<string?>> oeffnen)
    : DialogViewModel(T("KeePass-Datei öffnen"))
{
    private byte[]? _schluesseldatei;

    public override void Bereinigen()
    {
        Passwort = "";
        if (_schluesseldatei is not null) System.Security.Cryptography.CryptographicOperations.ZeroMemory(_schluesseldatei);
        (_schluesseldatei, Schluesseldatei) = (null, null);
    }

    public string Text => F($"„{dateiname}“ ist verschlüsselt. Bitte das Passwort eingeben, mit dem sich die Datei in KeePassXC öffnen lässt. Die Datei selbst bleibt unverändert.");
    public bool Bestaetigt { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(OeffnenCommand))]
    public partial string Passwort { get; set; } = "";

    /// <summary>Name der gewählten Schlüsseldatei.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HatSchluesseldatei), nameof(SchluesseldateiText))]
    [NotifyCanExecuteChangedFor(nameof(OeffnenCommand))]
    public partial string? Schluesseldatei { get; private set; }

    public bool HatSchluesseldatei => Schluesseldatei is not null;
    public string SchluesseldateiText => Schluesseldatei is { } name ? F($"Schlüsseldatei: {name}") : T("Nur nötig, wenn die Datei zusätzlich damit geschützt ist.");

    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstBereit))]
    public partial bool Arbeitet { get; private set; }

    public bool IstBereit => !Arbeitet;
    private bool KannOeffnen => Passwort.Length > 0 || HatSchluesseldatei;

    partial void OnPasswortChanged(string value)
    {
        if (value.Length > 0) Fehler = null;
    }

    [RelayCommand]
    private async Task SchluesseldateiWaehlen()
    {
        try
        {
            if (await waehlen() is not { } gewaehlt) return;
            (_schluesseldatei, Schluesseldatei, Fehler) = (gewaehlt.Inhalt, gewaehlt.Name, null);
        }
        catch (Exception e) when (HauptViewModel.Fehlertext(e) is not null) { Fehler = HauptViewModel.Fehlertext(e); }
    }

    [RelayCommand(CanExecute = nameof(KannOeffnen))]
    private async Task Oeffnen()
    {
        Arbeitet = true;
        string? fehler = await oeffnen(Passwort, _schluesseldatei);
        Arbeitet = false;
        Passwort = "";
        if ((Fehler = fehler) is not null) return;
        Bestaetigt = true;
        Schliessen();
        Bereinigen();
    }
}

public sealed record SpaltenartWahl(Spaltenart Art, string Name)
{
    public static IReadOnlyList<SpaltenartWahl> Alle =>
    [
        new(Spaltenart.Feld, T("Feld")), new(Spaltenart.Name, T("Name")), new(Spaltenart.Verzeichnis, T("Verzeichnis")),
        new(Spaltenart.Vorlage, T("Vorlage")), new(Spaltenart.Notizen, T("Notizen")), new(Spaltenart.Weglassen, T("Weglassen")),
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
    public string Beispiel => beispiel.Length == 0 ? T("leer") : IstFeld && Sensibel ? FeldViewModel.Verdeckt : beispiel;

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
    public override bool IstSeite => true;
    private Importdatei _datei;
    private readonly IReadOnlyList<Vorlage> _vorlagen;

    /// <param name="tresorname">Geöffneter Tresor oder null.</param>
    public ImportDialog(Importdatei datei, string dateiname, string? tresorname, IReadOnlyList<Vorlage> vorlagen) : base(T("Tresordaten importieren"))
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
            Vorlagenwahl = [new Vorlage(T("Keine Vorlage"), []), .. vorlagen];
            // Zugangsdaten aus anderen Programmen passen meist zur mitgelieferten Vorlage
            Vorlage = !CsvAustausch.IstEigene(t) && spalten.Any(s => s.Typ == Feldtyp.Passwort)
                && vorlagen.FirstOrDefault(v => v.Name == Vorlage.Mitgeliefert[0].Name) is { } login ? login : Vorlagenwahl[0];
        }
        Fehler = datei.Tabelle is null ? null : CsvAustausch.Pruefen([.. Spalten.Select(s => s.AlsSpalte())]);
    }

    public override void Bereinigen()
    {
        _datei = new Importdatei(new Austauschdaten(), null);
        Ergebnis = null;
        Spalten = [];
    }

    public override double MaxBreite => 860;
    public override bool HatTitelleiste => true;
    public string Dateiname { get; }
    public string? Tresorname { get; }
    public bool HatTresor => Tresorname is not null;
    public bool OhneTresor => !HatTresor;
    public bool IstTabelle => _datei.Tabelle is not null;
    public IReadOnlyList<Spaltenzeile> Spalten { get; private set; } = [];
    public IReadOnlyList<Vorlage> Vorlagenwahl { get; } = [];
    public string Zielverzeichnis => F($"Import {Path.GetFileNameWithoutExtension(Dateiname)}");
    public string InOffenenText => F($"In den geöffneten Tresor „{Tresorname}“, in das neue Verzeichnis „{Zielverzeichnis}“");

    public string Inhaltstext => _datei.Daten is { } d
        ? F($"{Dateiname}: {TresorViewModel.SchubladenText(d.AnzahlSchubladen)}, {(d.AnzahlVerzeichnisse == 1 ? T("1 Verzeichnis") : F($"{d.AnzahlVerzeichnisse} Verzeichnisse"))} und ")
            + $"{(d.Vorlagen.Count == 1 ? T("1 Vorlage") : F($"{d.Vorlagen.Count} Vorlagen"))}"
        : F($"{Dateiname}: {(_datei.Tabelle!.Zeilen.Count == 1 ? T("1 Eintrag") : F($"{_datei.Tabelle.Zeilen.Count} Einträge"))} mit {_datei.Tabelle.Kopf.Count} Spalten. Bitte die Zuordnung prüfen.");

    /// <summary>Was die Datei enthält, aber nicht mitkommt.</summary>
    public string? Hinweis => _datei.Daten?.Hinweis;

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
