using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Ylkm.UI.ViewModels;

public sealed record Hilfeabschnitt(string Titel, string Text);

public sealed record Tastenzeile(string Taste, string Wirkung);

public enum Hilfethema { Kurzanleitung, Tastenkuerzel, Backup }

public sealed partial class HilfeDialog(Hilfethema thema, Func<Task>? ordnerOeffnen) : DialogViewModel("Hilfe")
{
    public override double MaxBreite => 760;
    public override bool HatTitelleiste => true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstKurzanleitung), nameof(IstTasten), nameof(IstBackup))]
    public partial int Reiter { get; set; } = (int)thema;

    public bool IstKurzanleitung => Reiter == (int)Hilfethema.Kurzanleitung;
    public bool IstTasten => Reiter == (int)Hilfethema.Tastenkuerzel;
    public bool IstBackup => Reiter == (int)Hilfethema.Backup;
    public bool HatOrdner => ordnerOeffnen is not null;

    [RelayCommand]
    private Task OrdnerOeffnen() => ordnerOeffnen?.Invoke() ?? Task.CompletedTask;

    public IReadOnlyList<Hilfeabschnitt> Kurzanleitung { get; } =
    [
        new("Tresor anlegen", "Datei > Neuer Tresor, Speicherort und Master-Passwort wählen. Das Master-Passwort lässt sich nicht wiederherstellen. Ohne dieses Passwort sind die Daten verloren."),
        new("Verzeichnisse und Tresorschubladen", "Links unten „+ Verzeichnis“ oder „+ Schublade“. Neues entsteht im gewählten Verzeichnis, für die oberste Ebene vorher auf die freie Fläche klicken. Mit der Maus lässt sich alles verschieben, mit gedrückter Strg-Taste kopieren. Beides geht auch über die rechte Maustaste und mit mehreren markierten Einträgen."),
        new("Alles auf- und zuklappen", "Die beiden Doppelpfeile über dem Verzeichnis oder Strg+Pfeil ab und Strg+Pfeil auf."),
        new("Favoriten", "Das Häkchen „Favorit“ in der Tresorschublade oder „Als Favorit markieren“ mit der rechten Maustaste. Favoriten stehen zusätzlich ganz oben. Es ist dieselbe Tresorschublade, Änderungen gelten also an beiden Stellen."),
        new("Linien im Verzeichnis", "Kräftige Linien trennen die Einträge der obersten Ebene. Eine feine, eingerückte Linie steht dort, wo unter Unterverzeichnissen Tresorschubladen folgen. Diese stehen so weit links wie das Verzeichnis, zu dem sie gehören."),
        new("Inhalte bearbeiten", "Rechts „Bearbeiten“, Felder ausfüllen oder ergänzen, dann „Speichern“. Sensible Felder sind verdeckt, ein Klick zeigt sie 20 Sekunden lang."),
        new("Kopieren", "Der Knopf „Kopieren“ neben einem Feld legt den Inhalt in die Zwischenablage. Sensibles verschwindet dort nach 30 Sekunden, beim Beenden wird die gesamte Zwischenablage geleert."),
        new("Notizen", "Notizen sind offen lesbar und werden durchsucht. Sensibles gehört in ein eigenes Feld."),
        new("Vorlagen", "Einstellungen > Vorlagen. Wird eine Vorlage geändert, passen sich alle zugehörigen Tresorschubladen an. Ausgefülltes bleibt immer erhalten. Vorlagen gelten für alle Tresore dieses Benutzerkontos."),
        new("Passwörter erzeugen", "Tools > Passwortgenerator oder beim Bearbeiten eines Passwortfeldes über „Erzeugen …“."),
        new("Exportieren und importieren", "Datei > Exportieren schreibt eine unverschlüsselte Datei. XML enthält alles, HTML ist zum Lesen und Drucken, CSV für Tabellen und andere Programme. Lösche solche Dateien, sobald du sie nicht mehr brauchst."),
        new("Sperren", "Strg+L oder der Knopf „Sperren“. Nach einer Weile ohne Eingabe sperrt sich der Tresor selbst, die Zeit steht unter Einstellungen."),
    ];

    public IReadOnlyList<Tastenzeile> Tasten { get; } =
    [
        new("Strg+F", "Suchen, Esc beendet die Suche"),
        new("Strg+N", "Neue Tresorschublade"),
        new("Strg+Umschalt+N", "Neues Verzeichnis"),
        new("Strg+D", "Kopie des Gewählten oder Markierten erstellen"),
        new("Strg+S", "Bearbeitete Tresorschublade speichern"),
        new("Strg+Pfeil ab / auf", "Alle Verzeichnisse aufklappen / zuklappen"),
        new("F2", "Umbenennen, auch mit einem weiteren Klick auf den Namen"),
        new("Entf", "In den Papierkorb, auch mehrere markierte Tresorschubladen"),
        new("Strg+Klick", "Eintrag zusätzlich markieren oder herausnehmen"),
        new("Umschalt+Klick", "Alle Einträge bis hierher markieren"),
        new("Strg+Ziehen", "Kopieren statt verschieben"),
        new("Strg+O", "Tresor öffnen"),
        new("Strg+L", "Tresor sperren"),
        new("F1", "Diese Hilfe"),
        new("Esc", "Dialog schließen oder Suche beenden"),
    ];

    public IReadOnlyList<Hilfeabschnitt> Backup { get; } =
    [
        new("Wo die Backups liegen", "Neben der Tresordatei, im Ordner mit dem Namen des Tresors und dem Zusatz „-Backups“. Dort liegen die letzten 10 Stände. Sie sind genauso verschlüsselt wie der Tresor. Datum und Uhrzeit stehen im Dateinamen."),
        new("1. Backup ansehen", "Datei > Tresor öffnen, im Backup-Ordner den gewünschten Stand wählen und das Master-Passwort eingeben, das damals galt."),
        new("2. Backup wieder als Tresor nutzen", "YLKM beenden. Im Explorer die Backup-Datei aus dem Ordner herauskopieren, neben die bisherige Tresordatei. Der Kopie einen eigenen Namen geben, zum Beispiel „Mein Tresor wiederhergestellt.ylkm“. Danach über Datei > Tresor öffnen auswählen."),
        new("Nicht im Backup-Ordner weiterarbeiten", "Dort räumt YLKM ältere Stände automatisch weg, sobald mehr als 10 vorhanden sind."),
        new("Zusätzlich sichern", "Kopiere die Tresordatei regelmäßig auf einen anderen Datenträger. Ist die Festplatte defekt, sind sonst Tresor und Backups weg."),
    ];
}

/// <summary>Angaben zum Programm, Lizenzen und unbedenkliche Angaben für Fehlermeldungen.</summary>
public sealed partial class InfoDialog(HauptViewModel haupt) : DialogViewModel("Über YLKM")
{
    public const string Webseite = "https://creahouse.de/ylkm";
    public const string Quellcode = "https://github.com/BanzaiCoder/YLKM";
    public const string Kontakt = "ylkm@creahouse.de";

    public override double MaxBreite => 760;
    public override bool HatTitelleiste => true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstUeber), nameof(IstLizenz), nameof(IstFremd), nameof(IstDebug), nameof(Zeilen), nameof(IstText))]
    public partial int Reiter { get; set; }

    public bool IstUeber => Reiter == 0;
    public bool IstLizenz => Reiter == 1;
    public bool IstFremd => Reiter == 2;
    public bool IstDebug => Reiter == 3;
    public bool IstText => IstLizenz || IstFremd;

    public string Version { get; } = $"Version {Programminfo.VolleVersion} ({Programminfo.Architektur})";
    public string LizenzKurz => "Freie Software unter der GNU General Public License, Version 3 oder neuer: Du darfst YLKM nutzen, weitergeben und verändern. "
        + "Weitergegebene Änderungen müssen unter derselben Lizenz stehen, samt Quellcode. Es gibt keine Gewährleistung.";

    /// <summary>Zeilenweise, damit auch der lange Text sofort erscheint.</summary>
    public IReadOnlyList<string> Zeilen => IstLizenz ? Lesen("LICENSE") : IstFremd ? Lesen("THIRD-PARTY-NOTICES.txt") : [];

    /// <summary>Keine Namen, Pfade oder Tresorinhalte.</summary>
    public string Debuginfo { get; } = string.Join(Environment.NewLine,
        $"Programm: {Programminfo.Name} {Programminfo.VolleVersion} ({Programminfo.Architektur})",
        $"Betriebssystem: {RuntimeInformation.OSDescription.Trim()} ({RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()})",
        $"Laufzeit: {RuntimeInformation.FrameworkDescription}",
        $"Oberfläche: Avalonia {typeof(Avalonia.Application).Assembly.GetName().Version?.ToString(3)}",
        $"Sprache: {CultureInfo.CurrentUICulture.Name}",
        $"Bildschirme: {haupt.Bildschirme?.Invoke() ?? "unbekannt"}",
        $"Erscheinung: {haupt.Erscheinung}",
        $"Bildschirmschutz: {(haupt.AufnahmenErlaubt ? "aus" : "aktiv")}");

    [ObservableProperty]
    public partial string? Meldung { get; private set; }

    [RelayCommand]
    private Task Oeffnen(string adresse) => haupt.Webadressen.OeffnenAsync(new Uri(adresse));

    [RelayCommand]
    private async Task DebugKopieren() =>
        Meldung = await haupt.Kopieren.KopierenAsync(Debuginfo, sensibel: false) ? "Kopiert." : "Kopieren nicht möglich. Ein anderes Programm blockiert die Zwischenablage.";

    private static string[] Lesen(string name)
    {
        using var quelle = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!);
        return quelle.ReadToEnd().ReplaceLineEndings("\n").Split('\n');
    }
}
