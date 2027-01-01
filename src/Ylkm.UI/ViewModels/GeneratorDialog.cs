using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using Ylkm.UI.Dienste;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

/// <summary>Fertige Einstellung für einen Zweck.</summary>
public sealed record Generatorprofil(string Name, int Laenge, Zeichengruppen Gruppen, bool OhneVerwechselbare = true, string Zusaetzlich = "")
{
    private const Zeichengruppen Buchstaben = Zeichengruppen.Kleinbuchstaben | Zeichengruppen.Grossbuchstaben;

    public static Generatorprofil Standard => new(T("Standard"), 20, Zeichengruppen.Alle);
    public static Generatorprofil Pin => new("PIN", 6, Zeichengruppen.Ziffern, OhneVerwechselbare: false);

    public static IReadOnlyList<Generatorprofil> Alle =>
    [
        Standard,
        new(T("Besonders stark"), 40, Zeichengruppen.Alle, OhneVerwechselbare: false),
        new(T("Zum Abtippen"), 16, Buchstaben | Zeichengruppen.Ziffern),
        Pin,
        new(T("Hexadezimal"), 64, Zeichengruppen.Keine, OhneVerwechselbare: false, "0123456789abcdef"),
    ];
}

public sealed record SchreibweiseWahl(Schreibweise Art, string Name)
{
    public static IReadOnlyList<SchreibweiseWahl> Alle =>
    [
        new(Schreibweise.Klein, T("alles klein")), new(Schreibweise.GrosserAnfang, T("Wortanfang Groß")), new(Schreibweise.Gross, T("ALLES GROSS")),
    ];
}

public sealed record WortschatzWahl(Wortschatz Art, string Name, string Erklaerung)
{
    public static IReadOnlyList<WortschatzWahl> Alle =>
    [
        new(Wortschatz.Deutsch, T("Deutsch"), T("Zufällige Wörter aus einer Liste mit 7.776 deutschen Wörtern, ohne Umlaute.")),
        new(Wortschatz.Englisch, T("Englisch"), T("Zufällige Wörter aus einer Liste mit 7.772 englischen Wörtern.")),
        new(Wortschatz.SprachMix, T("Sprach-Mix DE/EN"), T("Deutsche und englische Wörter gemischt, beide Sprachen kommen vor.")),
        new(Wortschatz.Aussprechbar, T("Aussprechbar"), T("Kleine, meist unsinnige Sätze. Sie lassen sich leicht merken, brauchen für die gleiche Stärke aber mehr Wörter.")),
    ];
}

/// <summary>Erzeugt ein zufälliges Passwort, eine PIN oder eine Passphrase.</summary>
public sealed partial class GeneratorDialog : DialogViewModel
{
    public override bool IstSeite => true;
    private readonly Kopierdienst _ablage;
    private bool _stellt;

    /// <param name="fuerFeld">Für ein Feld in Bearbeitung mit „Übernehmen“, sonst als Werkzeug mit „Kopieren“.</param>
    public GeneratorDialog(Kopierdienst ablage, bool fuerFeld = false, bool pin = false)
        : base(!fuerFeld ? T("Passwortgenerator") : pin ? T("PIN erzeugen") : T("Passwort erzeugen"))
    {
        _ablage = ablage;
        FuerFeld = fuerFeld;
        HatReiter = !pin;
        Profil = pin ? Generatorprofil.Pin : Generatorprofil.Standard;
    }

    public override double MaxBreite => 820;
    public override bool HatTitelleiste => true;
    public bool FuerFeld { get; }
    public bool IstWerkzeug => !FuerFeld;
    public bool HatReiter { get; }
    public string? Ergebnis { get; private set; }

    /// <summary>0: Passwort, 1: Passphrase.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstPassphrase), nameof(IstPasswort))]
    public partial int Reiter { get; set; }

    public bool IstPassphrase => Reiter == 1;
    public bool IstPasswort => Reiter != 1;

    // ---- Passwort ----

    public IReadOnlyList<Generatorprofil> Profile => Generatorprofil.Alle;

    /// <summary>null, sobald etwas von Hand geändert wurde.</summary>
    [ObservableProperty]
    public partial Generatorprofil? Profil { get; set; }

    public int MinLaenge => Passwortgenerator.MinLaenge;
    public int MaxLaenge => Passwortgenerator.MaxLaenge;

    [ObservableProperty]
    public partial int Laenge { get; set; } = 20;

    [ObservableProperty]
    public partial bool Kleinbuchstaben { get; set; }

    [ObservableProperty]
    public partial bool Grossbuchstaben { get; set; }

    [ObservableProperty]
    public partial bool Ziffern { get; set; }

    /// <summary>In der einfachen Ansicht alle gängigen zusammen.</summary>
    [ObservableProperty]
    public partial bool Sonderzeichen { get; set; }

    /// <summary>Zeigt weitere Einstellungen und die Sonderzeichen einzeln.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstEinfach))]
    public partial bool Fortgeschritten { get; set; }

    public bool IstEinfach => !Fortgeschritten;

    [ObservableProperty]
    public partial bool Satzzeichen { get; set; }

    [ObservableProperty]
    public partial bool Anfuehrungszeichen { get; set; }

    [ObservableProperty]
    public partial bool Striche { get; set; }

    [ObservableProperty]
    public partial bool Rechenzeichen { get; set; }

    [ObservableProperty]
    public partial bool Klammern { get; set; }

    [ObservableProperty]
    public partial bool Symbole { get; set; }

    [ObservableProperty]
    public partial bool Umlaute { get; set; }

    [ObservableProperty]
    public partial string Zusaetzlich { get; set; } = "";

    [ObservableProperty]
    public partial string Ausgeschlossen { get; set; } = "";

    [ObservableProperty]
    public partial bool OhneVerwechselbare { get; set; }

    [ObservableProperty]
    public partial bool AusJederGruppe { get; set; } = true;

    private Zeichengruppen Gruppen
    {
        get
        {
            var g = (Kleinbuchstaben ? Zeichengruppen.Kleinbuchstaben : 0) | (Grossbuchstaben ? Zeichengruppen.Grossbuchstaben : 0)
                | (Ziffern ? Zeichengruppen.Ziffern : 0);
            if (!Fortgeschritten) return g | (Sonderzeichen ? Zeichengruppen.Sonderzeichen : 0);
            return g | (Satzzeichen ? Zeichengruppen.Satzzeichen : 0) | (Anfuehrungszeichen ? Zeichengruppen.Anfuehrungszeichen : 0)
                | (Striche ? Zeichengruppen.Striche : 0) | (Rechenzeichen ? Zeichengruppen.Rechenzeichen : 0)
                | (Klammern ? Zeichengruppen.Klammern : 0) | (Symbole ? Zeichengruppen.Symbole : 0) | (Umlaute ? Zeichengruppen.Umlaute : 0);
        }
    }

    private Generatorvorgaben Vorgaben => new(Laenge, Gruppen)
    {
        OhneVerwechselbare = OhneVerwechselbare,
        Zusaetzlich = Zusaetzlich,
        Ausgeschlossen = Ausgeschlossen,
        AusJederGruppe = AusJederGruppe,
    };

    partial void OnProfilChanged(Generatorprofil? value)
    {
        if (value is null) return;
        _stellt = true;
        Laenge = value.Laenge;
        Kleinbuchstaben = value.Gruppen.HasFlag(Zeichengruppen.Kleinbuchstaben);
        Grossbuchstaben = value.Gruppen.HasFlag(Zeichengruppen.Grossbuchstaben);
        Ziffern = value.Gruppen.HasFlag(Zeichengruppen.Ziffern);
        Sonderzeichen = value.Gruppen.HasFlag(Zeichengruppen.Sonderzeichen);
        EinzelneSetzen(Sonderzeichen);
        Umlaute = false;
        OhneVerwechselbare = value.OhneVerwechselbare;
        Zusaetzlich = value.Zusaetzlich;
        Ausgeschlossen = "";
        AusJederGruppe = true;
        _stellt = false;
        Erzeugen();
    }

    // Anführungszeichen machen am ehesten Ärger und bleiben deshalb aus, bis sie jemand möchte
    private void EinzelneSetzen(bool an) =>
        (Satzzeichen, Anfuehrungszeichen, Striche, Rechenzeichen, Klammern, Symbole) = (an, false, an, an, an, an);

    partial void OnFortgeschrittenChanged(bool value)
    {
        _stellt = true;
        if (value) EinzelneSetzen(Sonderzeichen);
        else
        {
            Sonderzeichen = Satzzeichen || Anfuehrungszeichen || Striche || Rechenzeichen || Klammern || Symbole;
            // Was die einfache Ansicht nicht zeigt, soll dort auch nicht heimlich gelten
            Umlaute = false;
            if (Profil is null) Zusaetzlich = "";
            Ausgeschlossen = "";
            AusJederGruppe = true;
        }
        _stellt = false;
        Erzeugen();
    }

    partial void OnLaengeChanged(int value) => Geaendert();
    partial void OnKleinbuchstabenChanged(bool value) => Geaendert();
    partial void OnGrossbuchstabenChanged(bool value) => Geaendert();
    partial void OnZiffernChanged(bool value) => Geaendert();
    partial void OnSonderzeichenChanged(bool value) => Geaendert();
    partial void OnSatzzeichenChanged(bool value) => Geaendert();
    partial void OnAnfuehrungszeichenChanged(bool value) => Geaendert();
    partial void OnStricheChanged(bool value) => Geaendert();
    partial void OnRechenzeichenChanged(bool value) => Geaendert();
    partial void OnKlammernChanged(bool value) => Geaendert();
    partial void OnSymboleChanged(bool value) => Geaendert();
    partial void OnUmlauteChanged(bool value) => Geaendert();
    partial void OnZusaetzlichChanged(string value) => Geaendert();
    partial void OnAusgeschlossenChanged(string value) => Geaendert();
    partial void OnOhneVerwechselbareChanged(bool value) => Geaendert();
    partial void OnAusJederGruppeChanged(bool value) => Geaendert();

    private void Geaendert()
    {
        if (_stellt) return;
        Profil = null;
        if (!Fortgeschritten && Zusaetzlich.Length > 0)
        {
            _stellt = true;
            Zusaetzlich = ""; // stammt aus einem Profil und ist hier nicht zu sehen
            _stellt = false;
        }
        Erzeugen();
    }

    // ---- Passphrase ----

    public int MinWoerter => Passphrasengenerator.MinWoerter;
    public int MaxWoerter => Passphrasengenerator.MaxWoerter;
    public IReadOnlyList<SchreibweiseWahl> Schreibweisen => SchreibweiseWahl.Alle;

    [ObservableProperty]
    public partial int Woerter { get; set; } = 6;

    public IReadOnlyList<WortschatzWahl> Wortschaetze => WortschatzWahl.Alle;

    [ObservableProperty]
    public partial WortschatzWahl Wortschatz { get; set; } = WortschatzWahl.Alle[0];

    [ObservableProperty]
    public partial string Trenner { get; set; } = "-";

    [ObservableProperty]
    public partial SchreibweiseWahl Schreibweise { get; set; } = SchreibweiseWahl.Alle[1];

    [ObservableProperty]
    public partial bool MitZahl { get; set; }

    partial void OnReiterChanged(int value) => Erzeugen();
    partial void OnWoerterChanged(int value) => Erzeugen();

    partial void OnWortschatzChanged(WortschatzWahl oldValue, WortschatzWahl newValue)
    {
        // Sätze bestehen aus kleineren Listen: gleiche Stärke braucht mehr Wörter
        _stellt = true;
        if (newValue?.Art == Core.Modell.Wortschatz.Aussprechbar && Woerter == 6) Woerter = 10;
        else if (oldValue?.Art == Core.Modell.Wortschatz.Aussprechbar && Woerter == 10) Woerter = 6;
        _stellt = false;
        Erzeugen();
    }

    partial void OnTrennerChanged(string value) => Erzeugen();
    partial void OnSchreibweiseChanged(SchreibweiseWahl value) => Erzeugen();
    partial void OnMitZahlChanged(bool value) => Erzeugen();

    public override void Bereinigen()
    {
        Vorschau = "";
        Ergebnis = null;
    }

    // ---- Ergebnis ----

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Anzeige))]
    [NotifyCanExecuteChangedFor(nameof(UebernehmenCommand), nameof(KopierenCommand))]
    public partial string Vorschau { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Anzeige))]
    public partial bool IstVerdeckt { get; set; }

    public string Anzeige => IstVerdeckt && Vorschau.Length > 0 ? FeldViewModel.Verdeckt : Vorschau;

    [ObservableProperty]
    public partial string Angaben { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstSchwach), nameof(IstMittel), nameof(IstGut))]
    public partial double Bits { get; private set; }

    public bool IstSchwach => Bits < 50;
    public bool IstMittel => Bits is >= 50 and < 75;
    public bool IstGut => Bits >= 75;

    /// <summary>Rückmeldung nach dem Kopieren.</summary>
    [ObservableProperty]
    public partial string? Meldung { get; private set; }

    [RelayCommand]
    private void VerdeckenUmschalten() => IstVerdeckt = !IstVerdeckt;

    [RelayCommand]
    private void ArtWaehlen(int reiter) => Reiter = reiter;

    [RelayCommand]
    private void Erzeugen()
    {
        if (_stellt) return;
        Meldung = null;
        if (IstPassphrase)
        {
            var schatz = (Wortschatz ?? Wortschaetze[0]).Art;
            int woerter = Math.Clamp(Woerter, MinWoerter, MaxWoerter);
            Vorschau = Passphrasengenerator.Erzeugen(schatz, woerter, Trenner ?? "", (Schreibweise ?? Schreibweisen[0]).Art, MitZahl);
            Bits = Passphrasengenerator.Bits(schatz, woerter, MitZahl);
        }
        else
        {
            var vorgaben = Vorgaben with { Laenge = Math.Clamp(Laenge, MinLaenge, MaxLaenge) };
            if (Passwortgenerator.Pruefen(vorgaben) is { } fehler)
            {
                (Vorschau, Bits, Angaben) = ("", 0, fehler);
                return;
            }
            Vorschau = Passwortgenerator.Erzeugen(vorgaben);
            Bits = Passwortgenerator.Bits(vorgaben);
        }
        string guete = IstSchwach ? T("Schwach") : IstMittel ? T("Mittel") : Bits < 100 ? T("Gut") : T("Sehr gut");
        Angaben = !IstPassphrase && Gruppen == Zeichengruppen.Ziffern && Laenge <= 8
            ? T("Nur für PINs geeignet, bei denen Fehlversuche begrenzt sind.")
            : F($"{guete}, rund {Bits:0} Bit bei {Vorschau.Length} Zeichen");
    }

    private bool HatVorschau => Vorschau.Length > 0;

    [RelayCommand(CanExecute = nameof(HatVorschau))]
    private void Uebernehmen()
    {
        Ergebnis = Vorschau;
        Schliessen();
    }

    [RelayCommand(CanExecute = nameof(HatVorschau))]
    private async Task Kopieren() =>
        Meldung = await _ablage.KopierenAsync(Vorschau, sensibel: true)
            ? F($"Kopiert. Wird in {_ablage.LoeschenNach.TotalSeconds:0} Sekunden aus der Zwischenablage gelöscht.")
            : T("Kopieren nicht möglich. Ein anderes Programm blockiert die Zwischenablage.");
}
