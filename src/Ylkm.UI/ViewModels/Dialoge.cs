using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Ylkm.Core.Modell;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

/// <summary>Dialog, der innerhalb des Fensters angezeigt wird. Das funktioniert auch unter Android.</summary>
public abstract partial class DialogViewModel(string titel) : ObservableObject
{
    private readonly TaskCompletionSource _geschlossen = new();

    public string Titel => titel;
    public virtual double MaxBreite => 520;

    /// <summary>Mobil: füllt den Bildschirm wie eine eigene Seite.</summary>
    public virtual bool IstSeite => false;

    /// <summary>Mobil: Überschrift der Seite.</summary>
    public virtual string Seitentitel => Titel;

    /// <summary>Mit Symbol und × wie ein Fenster, an der Titelleiste verschiebbar.</summary>
    public virtual bool HatTitelleiste => false;

    /// <summary>Für das × in der Titelleiste.</summary>
    public virtual IRelayCommand KreuzCommand => SchliessenCommand;

    /// <summary>Wohin der Dialog gegenüber der Mitte verschoben wurde.</summary>
    public Avalonia.Vector Versatz { get; set; }

    public Task Geschlossen => _geschlossen.Task;

    [RelayCommand]
    public void Schliessen() => _geschlossen.TrySetResult();

    /// <summary>Vor einer Sperre: Eingetipptes und Erzeugtes soll nicht länger als nötig im Speicher stehen.</summary>
    public virtual void Bereinigen() { }
}

public sealed partial class FrageDialog(string titel, string text, string ja, string? abbrechen = "Abbrechen", bool gefaehrlich = false)
    : DialogViewModel(titel)
{
    public string Text => text;
    public string Ja => ja;
    public string? Abbrechen => abbrechen is null ? null : T(abbrechen);
    public bool Gefaehrlich => gefaehrlich;
    public bool Ergebnis { get; private set; }

    [RelayCommand]
    private void Bestaetigen()
    {
        Ergebnis = true;
        Schliessen();
    }
}

/// <summary>Speichern, verwerfen oder weiter bearbeiten.</summary>
public sealed partial class UngespeichertDialog(string name) : DialogViewModel(T("Änderungen speichern?"))
{
    public string Text => F($"„{name}“ wurde geändert, aber noch nicht gespeichert.");
    public bool Speichern { get; private set; }
    public bool Verwerfen { get; private set; }

    [RelayCommand]
    private void Speichernd()
    {
        Speichern = true;
        Schliessen();
    }

    [RelayCommand]
    private void Verwerfend()
    {
        Verwerfen = true;
        Schliessen();
    }
}

/// <param name="pruefen">Liefert, warum ein Name nicht geht, sonst null.</param>
public sealed partial class NameDialog(string titel, string ok, string name = "", IReadOnlyList<Vorlage>? vorlagen = null, Func<string, string?>? pruefen = null, string? hinweis = null)
    : DialogViewModel(titel)
{
    /// <summary>Nur beim Anlegen einer Tresorschublade.</summary>
    public IReadOnlyList<Vorlage>? Vorlagen => vorlagen;
    public bool HatVorlagen => vorlagen is not null;

    [ObservableProperty]
    public partial Vorlage? Vorlage { get; set; } = vorlagen?[0];

    /// <summary>Was die Änderung sonst noch bewirkt.</summary>
    public string? Hinweis => hinweis;

    public string Ok => ok;
    public int MaxLaenge => Tresorverwaltung.MaxNamenslaenge;
    public string? Ergebnis { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BestaetigenCommand))]
    public partial string Name { get; set; } = name;

    /// <summary>Etwa bei einem schon vergebenen Namen. Die Eingabe bleibt stehen.</summary>
    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    partial void OnNameChanged(string value) => Fehler = null;

    private bool KannBestaetigen => !string.IsNullOrWhiteSpace(Name);

    [RelayCommand(CanExecute = nameof(KannBestaetigen))]
    private void Bestaetigen()
    {
        Fehler = pruefen?.Invoke(Name.Trim());
        if (Fehler is not null) return;
        Ergebnis = Name.Trim();
        Schliessen();
    }
}

public sealed record Zielverzeichnis(Guid Id, string Name, int Tiefe)
{
    public double Einzug => Tiefe * 18;
}

public sealed partial class ZielDialog(string titel, string ok, IReadOnlyList<Zielverzeichnis> ziele) : DialogViewModel(titel)
{
    public override bool IstSeite => true;
    public string Ok => ok;
    public IReadOnlyList<Zielverzeichnis> Ziele => ziele;
    public Zielverzeichnis? Ergebnis { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(BestaetigenCommand))]
    public partial Zielverzeichnis? Auswahl { get; set; }

    private bool KannBestaetigen => Auswahl is not null;

    [RelayCommand(CanExecute = nameof(KannBestaetigen))]
    private void Bestaetigen()
    {
        Ergebnis = Auswahl;
        Schliessen();
    }
}

public sealed record Backupzeile(Ylkm.UI.Dienste.Backupstand Stand)
{
    public string Name => Stand.Tresorname;
    public string Zeit => F($"{Stand.Zeitpunkt.ToLocalTime():dd.MM.yyyy, HH:mm} Uhr");
}

/// <summary>Einen der intern abgelegten Stände auswählen, um ihn als Datei zu speichern.</summary>
public sealed partial class BackupsDialog(IReadOnlyList<Ylkm.UI.Dienste.Backupstand> staende) : DialogViewModel(T("Backups auf diesem Gerät"))
{
    public override bool IstSeite => true;
    public override bool HatTitelleiste => true;
    public IReadOnlyList<Backupzeile> Zeilen { get; } = [.. staende.Select(s => new Backupzeile(s))];
    public bool IstLeer => Zeilen.Count == 0;
    public bool Bestaetigt { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SpeichernCommand))]
    public partial Backupzeile? Auswahl { get; set; }

    private bool KannSpeichern => Auswahl is not null;

    [RelayCommand(CanExecute = nameof(KannSpeichern))]
    private void Speichern()
    {
        Bestaetigt = true;
        Schliessen();
    }
}

/// <param name="Pfad">Leer auf der obersten Ebene.</param>
public sealed record Loeschzeile(string Name, string Pfad);

/// <summary>Rückfrage vor dem Löschen mehrerer Tresorschubladen. Viele müssen durch Eintippen der Anzahl bestätigt werden.</summary>
public sealed partial class MehrereLoeschenDialog(IReadOnlyList<Loeschzeile> zeilen) : DialogViewModel(F($"{zeilen.Count} Tresorschubladen löschen?"))
{
    public const int EintippenAb = 10;

    public IReadOnlyList<Loeschzeile> Zeilen => zeilen;
    public bool MussEintippen => zeilen.Count >= EintippenAb;
    public string Aufforderung => F($"Zur Sicherheit die Anzahl eintippen ({zeilen.Count})");
    public bool Bestaetigt { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LoeschenCommand))]
    public partial string Eingabe { get; set; } = "";

    private bool KannLoeschen => !MussEintippen || Eingabe.Trim() == zeilen.Count.ToString();

    [RelayCommand(CanExecute = nameof(KannLoeschen))]
    private void Loeschen()
    {
        Bestaetigt = true;
        Schliessen();
    }
}

public sealed class PapierkorbZeile(PapierkorbEintrag eintrag)
{
    public Guid Id => eintrag.Id;
    public string Name => eintrag.Verzeichnis?.Name ?? eintrag.Schublade?.Name ?? "";
    public bool IstVerzeichnis => eintrag.Verzeichnis is not null;

    public string Angaben =>
        F($"{(IstVerzeichnis ? T("Verzeichnis") : T("Tresorschublade"))}, gelöscht am {eintrag.GeloeschtAm.ToLocalTime():dd.MM.yyyy, HH:mm} Uhr");
}

public sealed partial class PapierkorbDialog : DialogViewModel
{
    public override bool IstSeite => true;
    private readonly TresorViewModel _tresor;

    public PapierkorbDialog(TresorViewModel tresor) : base(T("Papierkorb"))
    {
        _tresor = tresor;
        Aktualisieren();
    }

    public ObservableCollection<PapierkorbZeile> Eintraege { get; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LeerenCommand))]
    public partial bool IstLeer { get; private set; }

    private bool KannLeeren => !IstLeer;

    [RelayCommand]
    private async Task Wiederherstellen(PapierkorbZeile zeile)
    {
        await _tresor.WiederherstellenAsync(zeile.Id);
        Aktualisieren();
    }

    [RelayCommand]
    private async Task EndgueltigLoeschen(PapierkorbZeile zeile)
    {
        await _tresor.EndgueltigLoeschenAsync(zeile);
        Aktualisieren();
    }

    [RelayCommand(CanExecute = nameof(KannLeeren))]
    private async Task Leeren()
    {
        await _tresor.PapierkorbLeerenAsync(Eintraege.Count);
        Aktualisieren();
    }

    private void Aktualisieren()
    {
        Eintraege.Clear();
        if (!_tresor.IstGesperrt)
            foreach (var eintrag in _tresor.Papierkorb.Reverse())
                Eintraege.Add(new PapierkorbZeile(eintrag));
        IstLeer = Eintraege.Count == 0;
    }
}

public sealed partial class PasswortDialog(Func<string, string, bool, Task<string?>> aendern) : DialogViewModel(T("Master-Passwort ändern"))
{
    public override void Bereinigen() => Bisher = Neu = Wiederholung = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(AendernCommand))]
    public partial string Bisher { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Stufe), nameof(Staerketext), nameof(WiederholungWeichtAb))]
    [NotifyCanExecuteChangedFor(nameof(AendernCommand))]
    public partial string Neu { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WiederholungWeichtAb))]
    [NotifyCanExecuteChangedFor(nameof(AendernCommand))]
    public partial string Wiederholung { get; set; } = "";

    [ObservableProperty]
    public partial bool BackupsLoeschen { get; set; }

    [ObservableProperty]
    public partial string? Fehler { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstBereit))]
    public partial bool Arbeitet { get; private set; }

    public bool IstBereit => !Arbeitet;
    public bool Geaendert { get; private set; }
    public int Stufe => (int)Passwortbewertung.Bewerten(Neu);
    public string Staerketext => StartViewModel.TextZurStaerke(Neu);
    public bool WiederholungWeichtAb => Wiederholung.Length > 0 && Wiederholung != Neu;

    private bool KannAendern => Bisher.Length > 0 && Neu == Wiederholung && Passwortbewertung.Bewerten(Neu) != Staerke.ZuKurz;

    [RelayCommand(CanExecute = nameof(KannAendern))]
    private async Task Aendern()
    {
        Arbeitet = true;
        Fehler = await aendern(Bisher, Neu, BackupsLoeschen);
        Arbeitet = false;
        if (Fehler is null)
        {
            Geaendert = true;
            Neu = Wiederholung = "";
            Schliessen();
        }
        Bisher = "";
    }
}
