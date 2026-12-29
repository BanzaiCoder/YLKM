# Your Local Key Manager (YLKM) 1.4.2

Passworttresor für Windows 10 und 11 (64 Bit), bis Version 1.1 unter dem Namen „Passworttresor“. Zugangsdaten, PINs, Bankverbindungen
und andere vertrauliche Angaben liegen verschlüsselt in einer einzigen Tresordatei auf dem eigenen Rechner. Ein Master-Passwort öffnet sie.

**Bewusst schlank:** eine einzelne EXE ohne Installation, keine Cloud, kein Internetzugriff, startbar aus jedem Ordner oder vom USB-Stick,
keine Bilder oder Symbole als Ballast.

**Das Wichtigste:** Verzeichnisse und Tresorschubladen wie im Windows-Explorer, Favoriten für häufig Gebrauchtes, frei definierbare Felder
und Vorlagen, Suche, mehrstufiger Passwortgenerator, automatische Backups der letzten 10 Stände, Export und Import, geschütztes Kopieren
und automatische Sperre.

**Neu in 1.4.2:** Favoriten, alle Verzeichnisse auf einmal auf- und zuklappen, klarere Einrückung und kräftigere Trennlinien im Verzeichnis.

Webseite: https://creahouse.de/ylkm · Quellcode: https://github.com/BanzaiCoder/YLKM · Kontakt: ylkm@creahouse.de

## Vor dem Einsatz mit echten Daten

- Der Code wurde automatisch getestet, aber nicht von unabhängigen Fachleuten geprüft.
- Ohne Master-Passwort sind die Daten verloren. Es gibt keine Wiederherstellung.
- Die Backups liegen neben der Tresordatei. Kopiere die Tresordatei regelmäßig auch auf einen
  anderen Datenträger, sonst ist bei einem Defekt beides weg.

**Backup verwenden:** Über Datei > Tresor öffnen im Ordner `<Name>-Backups` den gewünschten Stand wählen.
Zum dauerhaften Weiterarbeiten die Datei vorher aus dem Ordner herauskopieren.

## Umstieg von „Passworttresor“

- `YLKM.exe` ersetzt `Passworttresor.exe`. Die alte EXE kann danach gelöscht werden.
- Einstellungen und der zuletzt geöffnete Tresor werden beim ersten Start übernommen.
- Neue Tresore enden auf `.ylkm`. Vorhandene `.tresor`-Dateien lassen sich unverändert weiter nutzen.
- Wer umbenennen möchte: Programm schließen, im Explorer nur die Endung `.tresor` in `.ylkm` ändern, dann über
  Datei > Tresor öffnen auswählen. Der Ordner mit den Backups gehört weiter dazu.
- Tresore aus Version 1.0 öffnet Version 1.0 nach dem ersten Speichern nicht mehr.

## Aus dem Quellcode starten und bauen

Voraussetzung ist das .NET 10 SDK (x64). Im Ordner `YLKM` ein Terminal öffnen:

| Zweck | Befehl |
|---|---|
| Starten | `dotnet run --project src/Ylkm.Desktop` |
| Tests | `dotnet test` (140 + 18 + 99 Tests, alle erfolgreich) |
| EXE bauen | `dotnet publish src/Ylkm.Desktop -c Release -r win-x64 -o fertig` |

Die EXE liegt danach als `fertig\YLKM.exe` bereit und läuft ohne installiertes .NET.
Beim ersten Mal werden Pakete von nuget.org geladen. Die Anwendung selbst greift nicht auf das Netz zu.

## Bedienung

| Taste | Wirkung |
|---|---|
| Strg+F | Suchen (Esc beendet die Suche) |
| Strg+N | Neue Tresorschublade |
| Strg+Umschalt+N | Neues Verzeichnis |
| Strg+D | Kopie des Gewählten oder Markierten |
| Strg+Pfeil ab, Strg+Pfeil auf | Alle Verzeichnisse aufklappen, zuklappen |
| F2 | Umbenennen, auch mit einem zweiten Klick auf den Namen |
| Entf | In den Papierkorb, auch mehrere markierte Tresorschubladen |
| Strg+Klick, Umschalt+Klick | Mehrere Verzeichnisse und Tresorschubladen markieren |
| Ziehen, Strg+Ziehen | Verschieben, kopieren |
| Strg+S | Tresorschublade speichern |
| Strg+O | Tresor öffnen |
| Strg+L | Sperren |
| F1 | Hilfe |

Neues entsteht im gewählten Verzeichnis. Für die oberste Ebene vorher auf die freie Fläche
unter dem Baum klicken. Änderungen am Verzeichnis werden sofort gespeichert, Änderungen
an Feldern mit „Speichern“.

| Menü | Inhalt |
|---|---|
| Datei | Tresor öffnen, neuer Tresor, sperren, Master-Passwort ändern, exportieren, importieren, beenden |
| Tools | Passwortgenerator |
| Einstellungen | Erscheinung (Hell, Dunkel, Wie Windows), automatische Sperre (1, 5, 15, 30 Minuten), Bildschirmaufnahmen erlauben, Vorlagen |
| Hilfe | Kurzanleitung, Tastenkürzel, Backup wieder nutzbar machen, Über YLKM (Lizenzen, Debug-Infos) |

**Suche:** in Namen, Feldbezeichnungen und nicht sensiblen Inhalten. Sensible Inhalte werden nie durchsucht.

**Passwort erzeugen:** beim Bearbeiten eines Passwort- oder PIN-Feldes über „Erzeugen …“, unabhängig davon über
Tools > Passwortgenerator. „Erweitert“ zeigt die Sonderzeichen einzeln, eigene und ausgeschlossene Zeichen.
Passphrasen gibt es auf Deutsch, Englisch, gemischt oder als aussprechbare, meist unsinnige Sätze.

**Gemeinsame Vorlagen:** Beim Öffnen und Anlegen eines Tresors werden seine Vorlagen mit denen der anderen Tresore
abgeglichen. Neue kommen dazu, bei Unterschieden gilt die zuletzt geänderte Fassung. Zugehörige Tresorschubladen
bekommen neue Felder leer dazu, Ausgefülltes bleibt immer erhalten, und vorher entsteht ein Backup. Gelöschte Vorlagen
fehlen in neuen Tresoren, in vorhandenen bleiben sie stehen. Für den Abgleich liegt unter `%AppData%\YLKM\vorlagen.dat` eine Kopie von
Namen und Feldaufbau, ohne Inhalte und verschlüsselt für das Windows-Benutzerkonto.

**Exportieren:** Nach einer Warnung und der Eingabe des Master-Passworts entsteht eine **unverschlüsselte** Datei. Der
Papierkorb ist nie enthalten. Solche Dateien nach Gebrauch löschen.

| Format | Wofür | Was erhalten bleibt |
|---|---|---|
| XML | Übertragung in einen anderen Tresor | Alles: Verzeichnisse, Feldtypen, Vorlagen, Favoriten, Zeitpunkte |
| HTML | Lesen und Drucken im Browser | Alles. Wieder einlesen geht nur, solange die Datei unverändert ist |
| CSV | Tabellen und andere Passwort-Manager | Verzeichnis, Name, Vorlagenname, Inhalte, Notizen. Keine Feldtypen |

Excel deutet beim Öffnen einer CSV-Datei manche Inhalte um: Führende Nullen fallen weg, Texte mit `=` am Anfang werden als Formel
gelesen. Deshalb eine in Excel gespeicherte CSV-Datei nicht wieder importieren.

**Importieren:** in den geöffneten Tresor (dort in ein neues Verzeichnis) oder in einen neuen. Vorhandenes wird nie geändert, vorher entsteht ein Backup.
Bei CSV erscheint jede Spalte mit einem Beispiel und änderbarer Zuordnung. Erkannt werden unter anderem Exporte aus KeePassXC, Bitwarden,
Firefox und Chrome. Dateien ohne passenden Aufbau, etwa mit nur einer Spalte, werden abgelehnt.

**Verschieben und kopieren:** Verzeichnisse mit ihrem ganzen Inhalt und Tresorschubladen, einzeln oder mehrere zugleich, mit der Maus oder
über das Rechtsklickmenü („Verschieben nach …“, „Kopieren nach …“). Bei Umschalt+Klick von Tresorschublade zu Tresorschublade bleiben die
Verzeichnisse dazwischen unmarkiert, sonst käme ihr ganzer Inhalt mit. Vor einer Aktion mit mehreren Einträgen entsteht ein Backup.

**Favoriten:** über das Häkchen „Favorit“ in der Tresorschublade oder mit der rechten Maustaste. Sie stehen zusätzlich ganz oben im grünen
Verzeichnis „Favoriten“, das mit dem letzten Favoriten wieder verschwindet. Es ist jeweils dieselbe Tresorschublade, keine Kopie: Änderungen
gelten an beiden Stellen. Umbenennen, verschieben, kopieren und löschen geht nur am eigentlichen Ort.

**Alles auf- und zuklappen:** mit den beiden Doppelpfeilen über dem Verzeichnis.

**Linien im Verzeichnis:** Kräftige Linien trennen die Einträge der obersten Ebene. Eine feine, eingerückte Linie steht dort, wo unter
Unterverzeichnissen Tresorschubladen folgen. Diese stehen so weit links wie das Verzeichnis, zu dem sie gehören.

**Mehrere löschen:** Das geht nur mit Tresorschubladen, Verzeichnisse lassen sich zur Sicherheit nur einzeln löschen. Vor dem Löschen
erscheint die Liste der Namen, ab 10 muss die Anzahl eingetippt werden. Alles landet im Papierkorb.

**IBAN:** Beim Verlassen des Feldes werden Großbuchstaben und Viererblöcke gesetzt. Hinweise gibt es zu Aufbau,
Stellenzahl des jeweiligen Landes und Prüfziffer. Speichern ist trotzdem immer möglich.

**Vorlagen:** Eine geänderte Vorlage passt alle zugehörigen Tresorschubladen an, auch im Papierkorb.
Ausgefüllte Felder und eigene Zusatzfelder bleiben dabei immer erhalten, vorher entsteht ein Backup.
Auch die mitgelieferten Vorlagen lassen sich ändern, umbenennen, kopieren und löschen.

**Vorlage wechseln:** in der Ansicht über „Vorlage …“ oder beim Bearbeiten. Ausgefüllte Inhalte werden den Feldern
der neuen Vorlage zugeordnet, Unsicheres ist markiert und änderbar. Was nicht passt, kommt in die Notizen,
Sensibles bleibt als eigenes, verdecktes Feld. Beim Zurückwechseln kehren diese Zeilen in ihre Felder zurück. Leere bisherige Felder entfallen. Gilt erst nach dem Speichern.

**Neue Felder:** Nach dem Speichern fragt die Anwendung, ob sie auch in die Vorlage sollen.

**Notizen:** Freitext in jeder Tresorschublade. Nicht verdeckt und durchsuchbar, daher nichts Sensibles eintragen.

**Namen von Kopien:** Gibt es den Namen am Ziel schon, heißen Kopien `Name_01`, `Name_02` und so weiter. Kopierte Tresorschubladen enthalten alle Inhalte.

**Webadressen:** `domain.de` wird beim Verlassen des Feldes zu `https://domain.de`. Wer `http://` braucht,
gibt es mit ein.

## Aufbau

| Ordner | Inhalt |
|---|---|
| `src/Ylkm.Core` | Verschlüsselung, Datenmodell, Speicherung |
| `src/Ylkm.Austausch` | Export und Import als CSV, XML und HTML |
| `src/Ylkm.UI` | Oberfläche, gemeinsam für Windows und später Android |
| `src/Ylkm.Desktop` | Windows-Programm |
| `grafik` | Programmsymbol als SVG und PNG |
| `tests` | Automatische Tests für Kern, Austausch und Oberfläche |

## Lizenz

Copyright © 2026 Creative House - Jürgen Pruß. YLKM ist freie Software unter der GNU General Public License, Version 3 oder neuer
(Text in `LICENSE`). Es gibt keine Gewährleistung. Quellcode: https://github.com/BanzaiCoder/YLKM

Fremde Bestandteile und ihre Lizenzen stehen in `THIRD-PARTY-NOTICES.txt`, im Programm unter Hilfe > Über YLKM.
Direkt verwendet werden Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2, BouncyCastle.Cryptography 2.7.0 und
Microsoft.Win32.SystemEvents 10.0.16, nur für die Tests NUnit, NUnit3TestAdapter, Microsoft.NET.Test.Sdk und Avalonia.Headless.NUnit.

## Sicherheitskonzept

- **Schlüssel:** Argon2id, 64 MB Speicher, 3 Iterationen, 4 Bahnen, 32 Byte zufälliger Salt pro Tresor.
- **Verschlüsselung:** AES-256-GCM aus .NET, bei jedem Speichern eine neue zufällige Nonce.
  Verschlüsselt ist der gesamte Inhalt samt allen Namen. Der Dateikopf ist gegen Änderung geschützt.
- **Speichern:** Neue Datei vollständig schreiben, bisherigen Stand sichern, dann ersetzen.
  Die letzten 10 Stände liegen verschlüsselt im Ordner `<Name>-Backups`. Gesichert wird bei der
  ersten Änderung nach dem Öffnen, danach höchstens alle 10 Minuten.
- **Fremde Änderungen:** Wurde die Datei seit dem Öffnen woanders geändert, wird das gemeldet
  und nicht stillschweigend überschrieben.
- **Sensible Felder:** Immer acht Sternchen. Nach dem Anklicken 20 Sekunden sichtbar, beim Wechsel sofort verdeckt.
- **Zwischenablage:** Kopiertes ist vom Verlauf (Win+V) und der Cloud ausgeschlossen. Sensible Werte werden
  nach 30 Sekunden gelöscht, beim Sperren alles aus dem Tresor, beim Schließen die gesamte Zwischenablage.
- **Automatische Sperre:** Nach Untätigkeit, beim Sperren von Windows und im Energiesparmodus. Eine angefangene
  Bearbeitung wird dabei als eigene Tresorschublade gesichert und überschreibt nichts.
- **Bildschirmaufnahmen:** Alle Fenster und Menüs der Anwendung sind ab Windows 10 Version 2004 in Bildschirmfotos und
  -aufnahmen unsichtbar, davor erscheint eine schwarze Fläche. Die Ausnahme unter Einstellungen gilt bis zum Beenden.
  Nicht erfasst sind der Dateidialog von Windows und ein Foto vom Bildschirm.
- **Ziehen mit der Maus:** Läuft nur innerhalb der Anwendung, nicht über das System-Drag & Drop.
- **Export:** Einziger Weg, auf dem Inhalte unverschlüsselt auf den Datenträger gelangen. Die Datei wird direkt am gewählten Ort
  geschrieben, ohne Zwischendatei.
- **Import:** XML und HTML werden ohne externe Verweise und Entitäten gelesen, Dateien über 50 MB abgelehnt.
- **Außerhalb des Tresors:** In `%AppData%\YLKM\einstellungen.json` stehen nur der Pfad
  des zuletzt geöffneten Tresors, die Erscheinung, die Sperrzeit, die Fensterlage und die Breite des Verzeichnisses.
- **Dateigröße:** Der Inhalt wird auf Vielfache von 4 KB aufgefüllt.

Das genaue Dateiformat steht als Kommentar in `Krypto/Tresorformat.cs`.

## Grenzen

- Schlüssel und Puffer werden beim Sperren überschrieben. Das eingetippte Master-Passwort und
  einzelne Feldwerte liegen als .NET-Text im Speicher und lassen sich dort nicht gezielt löschen.
- Bei einem Absturz oder Beenden über den Task-Manager wird die Zwischenablage nicht geleert.
- Die Stärkeanzeige ist eine Schätzung.
- Gegen Schadsoftware auf dem PC schützt die Verschlüsselung bei geöffnetem Tresor nicht.
- Nach einer Änderung des Master-Passworts lassen sich ältere Backups weiterhin mit dem
  alten Passwort öffnen, außer sie werden dabei gelöscht (wählbar).
- Verzeichnisse sind bis 100 Ebenen tief verschachtelbar.
