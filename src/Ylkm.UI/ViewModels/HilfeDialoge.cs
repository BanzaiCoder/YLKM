using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using static Ylkm.Core.Sprache;

namespace Ylkm.UI.ViewModels;

public sealed record Hilfeabschnitt(string Titel, string Text);

public sealed record Tastenzeile(string Taste, string Wirkung);

public enum Hilfethema { Kurzanleitung, Tastenkuerzel, Backup }

public sealed partial class HilfeDialog(Hilfethema thema, Func<Task>? ordnerOeffnen, bool istMobil = false) : DialogViewModel(T("Hilfe"))
{
    public override bool IstSeite => true;
    public override string Seitentitel => IstBackup ? T("Backup nutzbar machen") : T("Kurzanleitung");
    public override double MaxBreite => 760;
    public override bool HatTitelleiste => true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IstKurzanleitung), nameof(IstTasten), nameof(IstBackup))]
    public partial int Reiter { get; set; } = (int)thema;

    public bool IstKurzanleitung => Reiter == (int)Hilfethema.Kurzanleitung;
    public bool IstTasten => Reiter == (int)Hilfethema.Tastenkuerzel;
    public bool IstBackup => Reiter == (int)Hilfethema.Backup;
    public bool HatOrdner => ordnerOeffnen is not null;

    public string OrdnerText => istMobil ? T("Backups anzeigen …") : T("Backup-Ordner öffnen");

    [RelayCommand]
    private Task OrdnerOeffnen() => ordnerOeffnen?.Invoke() ?? Task.CompletedTask;

    public IReadOnlyList<Hilfeabschnitt> Kurzanleitung { get; } = !istMobil ? KurzanleitungWindows :
    [
        new(T("Tresor anlegen"), T("Mehr > Neuer Tresor, Speicherort und Master-Passwort wählen. Die Tresor-Datei lässt sich nur mit dem Master-Passwort öffnen. Geht das Master-Passwort verloren, besteht keine Möglichkeit mehr auf den Inhalt der Tresor-Datei zuzugreifen. Daher das Master-Passwort nicht vergessen und nicht verlieren!")),
        new(T("Tresor vom Desktop verwenden"), T("Die Tresordatei (.ylkm) auf das Mobilgerät kopieren und über Mehr > Anderen Tresor öffnen auswählen. Der Inhalt ist derselbe wie unter Windows. Vorsicht beim Bearbeiten von Inhalten auf zwei oder mehreren Geräten gleichzeitig (Überschreibkonflikte beim Übertragen der Tresor-Datei)!")),
        new(T("Verzeichnisse und Tresorschubladen"), T("Antippen öffnet ein Verzeichnis oder eine Tresorschublade. Über dem Verzeichnis-/Tresorschubladen-Namen sieht man, in welcher Verzeichniseebene man sich befindet. Der Pfeil, die Zurück-Geste oder ein Antippen des Tresor-Icons führt eine Ebene zurück. „+“ legt an der angezeigten Position eine neue Tresorschublade oder ein neues Verzeichnis an. Innerhalb eines Verzeichnisses kann es Verzeichnis-Namen oder Tresorschubladen-Namen nur einmal geben.")),
        new(T("Funktionen"), T("Einen Eintrag gedrückt halten: bearbeiten, umbenennen, kopieren, verschieben, löschen, als Favorit markieren oder mehrere auswählen. Die drei Punkte oben enthalten nur die Funktionen, die für die gerade angezeigte Seite gültig sind.")),
        new(T("Inhalte bearbeiten"), T("In der Tresorschublade auf den Stift tippen, Felder ausfüllen, dann „Speichern“. Die drei Punkte neben einem Feld ändern Titel, Typ und Reihenfolge. Längeres Antippen der drei Punkte ermöglicht das rauf-/runterschieben eines Feldes. Datum, IBAN, BIC, MAC-Adressen und Kartennummern werden von YLKM automatisch in die ISO-genormte Schreibweise formatiert, zum Beispiel wird ein eingetipptes Datum 110226 zu 11.02.2026. Bei ungewöhnlichen Eingaben oder Phantasie-Nummern erscheint ein Hinweis. Das Speichern der Tresorschublade ist jedoch immer möglich.")),
        new(T("Anzeigen und kopieren"), T("Sensible Felder sind verdeckt, das Auge zeigt den Inhalt für 20 Sekunden lang an. Das Doppel-Quadrat-Symbol rechts daneben kopiert den Inhalt. Sensible Daten werden nach 30 Sekunden aus der Zwischenablage wieder entfernt. Ebenso das Antippen von Mehr > Beenden löscht die gesamte Zwischenablage.")),
        new(T("Favoriten"), T("Tresorschubladen können durch den Stern als Favorit markiert werden. Diese Favoriten-Tresorschubladen sind dann zusätzlich im gleichnamigen Bereich sichtbar. Favoriten können über Antippen des Favoriten-Icons in der unteren Funktionsleiste angezeigt werden. Änderungen an Favoriten-Tresorschubladen können vorgenommen werden und gelten an beiden Speicherstellen.")),
        new(T("Suchen"), T("Mit der Such-Lupe können Namen, nicht sensible Inhalte und Notizen durchsucht werden. Die Titel von Feldern und Felder mit sensiblen Inhalten werden nicht durchsucht.")),
        new(T("Notizen"), T("Notizen sind offen lesbar und werden von der Such-Lupe durchsucht. Somit gehören sensible Informationen nicht in das Notizen-Feld! Sensible Angaben gehören immer in ein Feld mit eingeschalteter Sensible-Funktion.")),
        new(T("Vorlagen"), T("Mehr > Vorlagen. Durch Antippen einer Vorlage oder dem Dreipunkte-Symbol öffnet sich zuerst das Tool-Fenster, um die nächste Aktion auszuwählen. Längeres Antippen einer Vorlage oder des Dreipunkte-Symbols ermöglicht das Verschieben der Vorlage. Wird eine Vorlage geändert, passen sich alle zugeordneten Tresorschubladen automatisch mit an. Ausgefülltes bleibt immer erhalten.")),
        new(T("Passwörter erzeugen"), T("Um Passwörter oder Passphrasen zu generieren, kann der Passwort-Generator über das Schlüssel-Icon in der unteren Menü-Leiste aufgerufen werden. Im Bearbeitungsfeld eines Passwortes können Passwörter oder Passphrasen direkt über das Schlüsselsymbol in das Passwortfeld übernommen werden.")),
        new(T("Exportieren und importieren"), T("Mehr > Exportieren. Beim Exportieren des Inhaltes einer Tresor-Datei werden die Daten unverschlüsselt in eine XML-, HTML- oder CSV-Datei geschrieben. Daher ist ein vorsichtiger Umgang mit solchen Dateien oberstes Gebot. Wird eine exportierte Datei nicht mehr benötigt, ist diese umgehend sicher zu löschen!")),
        new(T("Sperren"), T("YLKM wird gesperrt durch das Antippen des Schloss-Symbols, das Ausschalten des Bildschirms oder wenn eine Zeitlang keine Eingabe erfolgt. Die Zeitspanne der Inaktivität bis zum Sperren kann im Menü Mehr eingestellt werden.")),
    ];

    private static IReadOnlyList<Hilfeabschnitt> KurzanleitungWindows =>
    [
        new(T("Tresor anlegen"), T("Datei > Neuer Tresor, Speicherort und Master-Passwort wählen. Die Tresor-Datei lässt sich nur mit dem Master-Passwort öffnen. Geht das Master-Passwort verloren, besteht keine Möglichkeit mehr auf den Inhalt der Tresor-Datei zuzugreifen. Daher das Master-Passwort nicht vergessen und nicht verlieren!")),
        new(T("Verzeichnisse und Tresorschubladen"), T("Durch die zwei Buttons links unten „+ Verzeichnis“ oder „+ Schublade“ kann man ein neues Verzeichnis oder eine neue Tresorschublade an der Position anlegen, wo man zuletzt hingeklickt hatte. Durch einen Rechtsklick auf ein Verzeichnis oder Tresorschublade öffnet sich ein Bearbeitungsmenü. Verschieben lassen sich Verzeichnisse und Tresorschubladen mit Anklicken und gedrückter linker Maustaste. Wird dabei noch die Strg-Taste gedrückt, wird das Verzeichnis oder die Tresorschublade kopiert. Es können auch mehrere Verzeichnisse oder Tresorschubladen gleichzeitig verschoben oder kopiert werden. Innerhalb eines Verzeichnisses dürfen keine doppelten Namen (Verzeichnis/Tresorschublade) vorkommen.")),
        new(T("Verzeichnisinhalt anzeigen"), T("Ein Klick auf ein Verzeichnis im linken Verzeichnisbaum zeigt im rechten Fenster dessen Inhalt an. Ein Doppelklick klappt zusätzlich das Verzeichnis auf. Durch einen Doppelklick auf ein Verzeichnis oder eine Tresorschublade im rechten Fenster wird das nächste Verzeichnis oder die Tresorschublade angezeigt/geöffnet. In der Überschriftenzeile sieht man, in welcher Verzeichniseebene man sich befindet. Durch einen Mausklick auf einen Überschriften-Abschnitt gelangt man an die entsprechende Verzeichnisebene zurück. Innerhalb eines Verzeichnisses kann es Verzeichnis-Namen oder Tresorschubladen-Namen nur einmal geben.")),
        new(T("Suchen"), T("Es werden nur Namen, nicht sensible Inhalte und Notizen durchsucht. Die Titel von Feldern und Felder mit sensiblen Inhalten werden nicht durchsucht.")),
        new(T("Alles auf- und zuklappen"), T("Der Verzeichnisbaum kann durch die beiden Doppelpfeile über dem Verzeichnisbaum oder der Strg+Pfeil ab und Strg+Pfeil auf auf- und zugeklappt werden.")),
        new(T("Favoriten"), T("Tresorschubladen können durch Setzen des Häkchens als Favorit markiert werden. Diese Favoriten-Tresorschubladen sind dann zusätzlich in einem Favoriten-Verzeichnis sichtbar. Favoriten können in dem Favoriten-Verzeichnis wie gewohnt bearbeitet werden. Änderungen werden auch an der Tresorschublade im Ursprungsverzeichnis vorgenommen. Ebenso beim Umbenennen und Kopieren.")),
        new(T("Inhalte bearbeiten"), T("In der Tresorschubladenansicht den Button Bearbeiten wählen oder mit Rechtsklick auf einen Tresorschubladennamen Bearbeiten aus dem Auswahlmenü wählen. Durch Anklicken und Halten des Punkte-Symbols links vom Feld kann das Feld mit der Maus nach oben und unten verschoben werden. Datum, IBAN, BIC, MAC-Adressen und Kartennummern werden von YLKM automatisch in die ISO-genormte Schreibweise formatiert, zum Beispiel wird 110226 zu 11.02.2026. Bei ungewöhnlichen Eingaben oder Phantasie-Nummern erscheint ein Hinweis. Das Speichern der Tresorschublade ist jedoch immer möglich.")),
        new(T("Kopieren"), T("Der Button „Kopieren“ neben einem Feld legt dessen Inhalt in die Zwischenablage. Sensible Daten werden nach 30 Sekunden oder beim Beenden von YLKM aus der Zwischenablage wieder gelöscht.")),
        new(T("Notizen"), T("Notizen sind offen lesbar und werden von der Such-Funktion mit durchsucht. Somit gehören sensible Informationen nicht in das Notizen-Feld! Sensible Angaben gehören immer in ein Feld mit eingeschalteter Sensible-Funktion.")),
        new(T("Vorlagen"), T("Vorlagen können über das Menü Einstellungen > Vorlagen angesehen und bearbeitet werden. Wird eine Vorlage geändert, passen sich alle zugehörigen Tresorschubladen automatisch mit an. Ausgefülltes bleibt immer erhalten. Vorlagen gelten für alle Tresore des aktuellen Benutzerkontos.")),
        new(T("Passwörter erzeugen"), T("Um Passwörter oder Passphrasen zu generieren, kann der Passwort-Generator über das Menü Tools aufgerufen werden. Im Bearbeitungsfeld eines Passwortes können Passwörter oder Passphrasen direkt über den Button Erzeugen in das Passwortfeld übernommen werden.")),
        new(T("Exportieren und importieren"), T("Tresor-Daten können über das Menü Datei > Exportieren und Importieren exportiert und importiert werden. Beim Exportieren des Inhaltes einer Tresor-Datei werden die Daten unverschlüsselt in eine XML-, HTML- oder CSV-Datei geschrieben. Daher ist ein vorsichtiger Umgang mit solchen Dateien oberstes Gebot. Wird eine exportierte Datei nicht mehr benötigt, ist diese umgehend sicher zu löschen!")),
        new(T("Sperren"), T("YLKM kann durch die Tastenkombination Strg+L, durch Anklicken des Buttons Sperren oder das Sperren des Desktops gesperrt werden. YLKM wird automatisch gesperrt, wenn eine Zeitlang keine Eingabe erfolgt. Die Zeitspanne der Inaktivität bis zum Sperren kann im Menü Einstellungen > Automatisch sperren eingestellt werden.")),
    ];

    public IReadOnlyList<Tastenzeile> Tasten { get; } =
    [
        new(T("Strg+F"), T("Suchen, Esc beendet die Suche")),
        new(T("Strg+N"), T("Neue Tresorschublade")),
        new(T("Strg+Umschalt+N"), T("Neues Verzeichnis")),
        new(T("Strg+D"), T("Kopie des Gewählten oder Markierten erstellen")),
        new(T("Strg+S"), T("Bearbeitete Tresorschublade speichern")),
        new(T("Strg+Pfeil ab / auf"), T("Alle Verzeichnisse aufklappen / zuklappen")),
        new("F2", T("Umbenennen, auch mit einem weiteren Klick auf den Namen")),
        new(T("Entf"), T("In den Papierkorb, auch mehrere markierte Tresorschubladen")),
        new(T("Strg+Klick"), T("Eintrag zusätzlich markieren oder herausnehmen")),
        new(T("Umschalt+Klick"), T("Alle Einträge bis hierher markieren")),
        new(T("Strg+Ziehen"), T("Kopieren statt verschieben")),
        new(T("Strg+O"), T("Tresor öffnen")),
        new(T("Strg+L"), T("Tresor sperren")),
        new("F1", T("Diese Hilfe")),
        new(T("Esc"), T("Bearbeiten abbrechen, Dialog schließen oder Suche beenden")),
    ];

    public IReadOnlyList<Hilfeabschnitt> Backup { get; } = !istMobil ? BackupWindows :
    [
        new(T("Wo die Backups liegen"), T("Im geschützten Bereich von YLKM auf diesem Gerät, je Tresor die letzten 10 Stände. Sie sind genauso verschlüsselt wie der Tresor. Andere Apps kommen dort nicht hin.")),
        new(T("Backup wieder als Tresor nutzen"), T("Mehr > Backups anzeigen, den gewünschten Stand wählen und unter neuem Namen speichern. Danach über Mehr > Anderen Tresor öffnen auswählen. Es gilt das Master-Passwort von damals.")),
        new(T("Achtung beim Deinstallieren"), T("Mit der App werden auch ihre Backups gelöscht. Die Tresordatei selbst bleibt dort, wo du sie gespeichert hast.")),
        new(T("Zusätzlich sichern"), T("Kopiere die Tresordatei regelmäßig auf ein anderes Gerät. Geht das Handy verloren, sind sonst Tresor und Backups weg.")),
    ];

    private static IReadOnlyList<Hilfeabschnitt> BackupWindows =>
    [
        new(T("Wo die Backups liegen"), T("Neben der Tresordatei, im Ordner mit dem Namen des Tresors und dem Zusatz „-Backups“. Dort liegen die letzten 10 Stände. Sie sind genauso verschlüsselt wie der Tresor. Datum und Uhrzeit stehen im Dateinamen.")),
        new(T("1. Backup ansehen"), T("Datei > Tresor öffnen, im Backup-Ordner den gewünschten Stand wählen und das Master-Passwort eingeben, das damals galt.")),
        new(T("2. Backup wieder als Tresor nutzen"), T("YLKM beenden. Im Explorer die Backup-Datei aus dem Ordner herauskopieren, neben die bisherige Tresordatei. Der Kopie einen eigenen Namen geben, zum Beispiel „Mein Tresor wiederhergestellt.ylkm“. Danach über Datei > Tresor öffnen auswählen.")),
        new(T("Nicht im Backup-Ordner weiterarbeiten"), T("Dort räumt YLKM ältere Stände automatisch weg, sobald mehr als 10 vorhanden sind.")),
        new(T("Zusätzlich sichern"), T("Kopiere die Tresordatei regelmäßig auf einen anderen Datenträger. Ist die Festplatte defekt, sind sonst Tresor und Backups weg.")),
    ];
}

/// <summary>Angaben zum Programm, Lizenzen und unbedenkliche Angaben für Fehlermeldungen.</summary>
public sealed partial class InfoDialog(HauptViewModel haupt) : DialogViewModel(T("Über YLKM"))
{
    public override bool IstSeite => true;
    public override string Seitentitel => Reiter switch { 1 => T("Lizenz"), 2 => T("Fremde Bestandteile"), 3 => T("Debug-Infos"), _ => T("Über YLKM") };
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

    public string Version { get; } = F($"Version {Programminfo.VolleVersion} ({Programminfo.Architektur})");
    public string LizenzKurz => T("Freie Software unter der GNU General Public License, Version 3 oder neuer: Du darfst YLKM nutzen, weitergeben und verändern. ")
        + T("Weitergegebene Änderungen müssen unter derselben Lizenz stehen, samt Quellcode. Es gibt keine Gewährleistung.");

    /// <summary>Absatzweise, damit auch der lange Text sofort erscheint.</summary>
    public IReadOnlyList<Textabsatz> Zeilen => IstLizenz ? Lesen("LICENSE") : IstFremd ? Lesen("THIRD-PARTY-NOTICES.txt") : [];

    /// <summary>Keine Namen, Pfade oder Tresorinhalte.</summary>
    public string Debuginfo { get; } = string.Join(Environment.NewLine,
        $"Programm: {Programminfo.Name} {Programminfo.VolleVersion} ({Programminfo.Architektur})",
        $"Betriebssystem: {RuntimeInformation.OSDescription.Trim()} ({RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant()})",
        $"Laufzeit: {RuntimeInformation.FrameworkDescription}",
        $"Oberfläche: Avalonia {typeof(Avalonia.Application).Assembly.GetName().Version?.ToString(3)}",
        $"Sprache: {CultureInfo.CurrentUICulture.Name}",
        $"Bildschirme: {haupt.Bildschirme?.Invoke() ?? "unbekannt"}",
        $"Erscheinung: {(haupt.Erscheinung == Dienste.Erscheinung.WieWindows ? T("wie das System") : haupt.Erscheinung)}",
        $"Bildschirmschutz: {(haupt.AufnahmenErlaubt ? "aus" : "aktiv")}");

    [ObservableProperty]
    public partial string? Meldung { get; private set; }

    [RelayCommand]
    private Task Oeffnen(string adresse) => haupt.Webadressen.OeffnenAsync(new Uri(adresse));

    [RelayCommand]
    private async Task DebugKopieren() =>
        Meldung = await haupt.Kopieren.KopierenAsync(Debuginfo, sensibel: false) ? T("Kopiert.") : T("Kopieren nicht möglich. Ein anderes Programm blockiert die Zwischenablage.");

    private static IReadOnlyList<Textabsatz> Lesen(string name)
    {
        using var quelle = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)!);
        return Lizenztext.Aufbereiten(quelle.ReadToEnd());
    }
}
