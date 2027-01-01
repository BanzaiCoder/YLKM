# Your Local Key Manager (YLKM) 1.5.2

Passworttresor für Windows 10 und 11 (64 Bit) und Android ab Version 12. Zugangsdaten, PINs, Bankverbindungen
und andere vertrauliche Angaben liegen verschlüsselt in einer einzigen Tresordatei auf dem eigenen Rechner. Ein Master-Passwort öffnet sie.

**Bewusst schlank:** eine einzelne EXE ohne Installation, keine Cloud, kein Internetzugriff, startbar aus jedem Ordner oder vom USB-Stick,
keine Bilder oder Symbole als Ballast.

**Das Wichtigste:** Verzeichnisse und Tresorschubladen wie im Windows-Explorer, Favoriten für häufig Gebrauchtes, frei definierbare Felder
und Vorlagen, Suche, mehrstufiger Passwortgenerator, automatische Backups der letzten 10 Stände, Export und Import, geschütztes Kopieren
und automatische Sperre.

**Neu in 1.5.2:**
-	Datums-Eingaben ohne Punkte oder Leerzeichen (z.B. 110226) werden automatisch in das korrekte Anzeigeformat 11.05.2026 formatiert. Zu kurze und nicht eindeutig zu deutende Eingaben wie z.B. 11226 werden durch eine Meldung hervorgehoben, dass diese bitte zu korrigieren sind.
-	BIC/SWIFT Nummern werden nun nach ISO-9362 und ISO-3166-1 korrekt formatiert angezeigt.
-	Namens-Quer-Check beim Erstellen und Umbenennen von Tresorschubladen und Verzeichnissen. Vermeiden von gleichnamigen Tresorschubladen innerhalb eines Verzeichnisses und vermeiden von gleichnamigen Verzeichnissen innerhalb eines Verzeichnisses implementiert. Gleiche Schubladen-Namen in verschiedenen Schubladen und Verzeichnissnamen sind weiterhin erlaubt, bis eine gleichnamige Schublade in ein Verzeichniss verschoben wird wo solch eine gleichnamige Schublade sich schon befindet. Gleiches gilt beim Verschieben von Verzeichnissen.
-	Lizenz- und Hilfe-Texte haben nun mehr Abstand zu den Fensterrändern erhalten. Überschriften im Hilfe-Text nun in Textfarbe blau. Tasten-Kürzel ebenfalls in Textfarbe blau.
-	Beim Bearbeiten von Feldern einer Tresorschublade können Felder nun auch mit der linken Maus-Taste gedrückt rauf und runter verschoben werden.
-	Beim Bearbeiten von Feldern einer Vorlage können Felder nun auch mit der linken Maus-Taste gedrückt rauf und runter verschoben werden.
-	Informationszeile „Zuletzt geändert am …, Vorlage „Vorlagenname““ in der Tresorschubladen-Ansicht entfernt. Infozeile in das Bearbeitungsfenster verschoben.
-	Beim Bearbeiten von einer Tresoschublade kann nun auch die ESC-Taste für Beenden und Abbrechen benutzt werden. Sollte ein Feld geändert worden sein, erscheint das bekannte Hinweis-/Aktions-Fenster.
-	Suche-Funktion nur auf die Einträge eines Feldes fokussiert. Bisher wurden auch die Feld-Titel mit im Suchergebniss angezeigt. 
-	Bei einem einfachen Maus-Klick auf ein Verzeichnis wird dessen Inhalt zusätzlich im rechten Fenster mit angezeigt. Sind nur Unterverzeichniss in der ersten Ebene enthalten, werden nur diese Angezeigt. Sind auch Tresorschubladen neben weiteren Verzeichnissen enthalten, werden beides in den jeweiligen Schriftfarben- und typen angezeigt. Ein Maus-Klick öffnet jedes weitere Verzeichnis oder zeigt den Inhalt einer Tresorschublade an.
-	Im Bearbeitungsfenster einer Tresorschublade sind die eigentlichen Inhaltsfelder nun mit einem blauen Feldrahmen hervorgehoben. Bei Änderung des Inhalt-Titels oder Inhalt-Types erscheint ein Hinweis, dass dies eine Titel und Type aus einer Vorlage ist und eine Änderung bei einem Vorlagenwechsel zu Anomalien führen kann.
-	Android-Version: Login und Entsperren per Fingerabdruck implementiert
-	Android-Version: Sperr-Button (Schloss-Symbol) nun auch im Ansichts-Fenster einer Tresorschublade vorhanden.
-	Verschieben von Verzeichnissen und Tresorschubladen wurde optimiert in Bezug auf Auswahl, Handhabung und optischer Darstellung.
-	Hinweis-Fenster bei Bearbeitungs-Abbruch einer Tresorschublade bei verschiedenen Abbruch-Szenarien vereinheitlicht.
-	Kleinere optische und farbliche Anpassungen 
-	Kurzanleitungen für Windows und Android überarbeitet und erweitert.
-	Windows-Version: Titel-Anzeige (Verzeichnis-Position) nun mit aktiver Anklick-Funktion um darüber direkt in das jeweilig vorherigen Verzeichnis-Segment zu gelangen.
-	Windows-Version: Vereinheitlichung der Rechtsklick-Bearbeitungs-Fenster.
- Import aus KeePassXC und KeePass 2 (`.kdbx`, auch mit Schlüsseldatei) und aus einfachen Textdateien (`.txt`).
- Englisch als zweite Anzeigesprache (Einstellungen > Sprache, unter Android Mehr > Sprache).
- Beim Ziehen rücken die Nachbarn auseinander und zeigen so, wo der Eintrag landet: im Verzeichnis, rechts in der Verzeichnisansicht und bei Feldern.
- Favoriten lassen sich untereinander verschieben, umbenennen und kopieren.
- Beim Abbrechen mit ungespeicherten Änderungen: Weiter bearbeiten, Verwerfen oder Speichern.
- Windows: rechts dasselbe Menü mit der rechten Maustaste wie links, Doppelklick auf das Verzeichnis im Titel einer Tresorschublade.
- Android: Anmeldung per Fingerabdruck, Verschieben mit dem Finger wie bei App-Symbolen.
- Neues, stärker abgesichertes Dateiformat und weitere Härtungen nach einer Sicherheitsprüfung.

**Wichtig:** Ein Tresor, der einmal mit 1.5.2 gespeichert wurde, lässt sich mit älteren Versionen nicht mehr öffnen. Deshalb alle Geräte gemeinsam
aktualisieren. Ältere Tresore öffnet 1.5.2 ohne Weiteres, der Stand vor der Umstellung bleibt als Backup liegen.

Webseite: https://creahouse.de/ylkm · Quellcode: https://github.com/BanzaiCoder/YLKM · Kontakt: ylkm@creahouse.de

## Vor dem Einsatz mit echten Daten

- Der Code wurde automatisch getestet, aber nicht von unabhängigen Fachleuten geprüft.
- Ohne Master-Passwort sind die Daten verloren. Es gibt keine Wiederherstellung.
- Die Backups liegen neben der Tresordatei. Kopiere die Tresordatei regelmäßig auch auf einen
  anderen Datenträger, sonst ist bei einem Defekt beides weg.

**Backup verwenden:** Über Datei > Tresor öffnen im Ordner `<Name>-Backups` den gewünschten Stand wählen.
Zum dauerhaften Weiterarbeiten die Datei vorher aus dem Ordner herauskopieren.

## Android

**Installieren:** Die APK-Datei auf das Gerät kopieren und dort öffnen. Android fragt einmalig, ob die Dateiverwaltung unbekannte Apps
installieren darf. Neue Versionen lassen sich darüber installieren, Tresore und Einstellungen bleiben erhalten.

**Tresor vom PC verwenden:** Die `.ylkm`-Datei auf das Gerät kopieren und über „Andere Datei öffnen“ auswählen, bei geöffnetem Tresor über Mehr > Anderen Tresor öffnen. Dateiformat und
Master-Passwort sind dieselben. Zwischen den Geräten gibt es keinen automatischen Abgleich.

**Aufbau:** Unten (im Querformat und auf Tablets links) stehen Tresor, Favoriten, Generator und Mehr. Antippen öffnet ein Verzeichnis oder eine
Tresorschublade als Seite, „Zurück“ führt eine Ebene nach oben. Einen Eintrag gedrückt halten öffnet seine Funktionen, die drei Punkte oben die der
Seite. Kopiert wird nur über das Symbol neben dem Inhalt. Einstellungen, Papierkorb, Export, Import und Hilfe stehen unter Mehr.

**Verschieben:** Einen Eintrag gedrückt halten. Zuerst kommen die Funktionen, wer weiter hält, hat ihn am Finger. Über einem Zwischenraum rücken die Nachbarn
auseinander, über einem Verzeichnis kurz verweilen öffnet es, über dem Kopf der Seite geht es eine Ebene zurück. „Verschieben nach …“ in den Funktionen
hebt den Eintrag hervor, dann lässt er sich sofort ziehen, mit „Hierher“ ablegen oder über das Symbol oben rechts in ein Verzeichnis aus der Liste verschieben.

**Fingerabdruck:** Freiwillig, je Tresor und Gerät (Mehr > Mit Fingerabdruck anmelden). Hinterlegt wird nicht das Master-Passwort, sondern der Schlüssel des Tresors, verschlüsselt
mit einem Schlüssel, den das Gerät nur nach einem Fingerabdruck freigibt. Neue Fingerabdrücke am Gerät oder ein neues Master-Passwort machen ihn ungültig.
Wer das Handy mit deinem Finger entsperren kann, kann dann auch den Tresor öffnen.

| Unterschied zu Windows | Grund |
|---|---|
| Handy und Tablet im Hochformat: Verzeichnis und Tresorschublade nacheinander, Tablet im Querformat: nebeneinander | Platz |
| Gedrückt halten statt rechter Maustaste, noch länger halten zum Verschieben, „Mehrere auswählen“ statt Strg+Klick | Bedienung mit dem Finger |
| Backups liegen im geschützten Bereich der App (Mehr > Backups anzeigen) und verschwinden beim Deinstallieren | Android gibt nur die eine ausgewählte Datei frei |
| Beim Kopieren sensibler Inhalte erscheint 30 Sekunden lang ein laufender Dienst | Sonst hält Android die App im Hintergrund an, und das Löschen bliebe aus |
| Sperre auch beim Ausschalten des Bildschirms. Im Hintergrund kann Android sie etwas verzögern | Stromsparen |
| Mehr > Beenden leert die Zwischenablage und beendet die App. Wird sie nur aus der Übersicht gewischt, ist das nicht sicher | Android meldet das der App nicht zuverlässig |

Die App hat keine Berechtigung für Internet oder Speicher und nimmt nicht an der Sicherung in der Cloud teil. Bildschirmaufnahmen sind wie
unter Windows gesperrt, auch in der Übersicht der zuletzt benutzten Apps. Bildschirmtastaturen werden angewiesen, sich nichts zu merken. Das setzt eine
vertrauenswürdige Tastatur voraus.

## Aus dem Quellcode starten und bauen

Voraussetzung ist das .NET 10 SDK (x64). Im Ordner `YLKM` ein Terminal öffnen:

| Zweck | Befehl |
|---|---|
| Starten | `dotnet run --project src/Ylkm.Desktop` |
| Tests | `dotnet test` (250 + 31 + 143 Tests, alle erfolgreich) |
| EXE bauen | `dotnet publish src/Ylkm.Desktop -c Release -r win-x64 -o fertig` |

Die EXE liegt danach als `fertig\YLKM.exe` bereit und läuft ohne installiertes .NET.
**Android:** Zusätzlich sind `dotnet workload install android`, ein JDK 21 und das Android-SDK (Plattform 36) nötig. Das Projekt steht nicht in der
Projektmappe, damit Windows auch ohne diese Werkzeuge baut:

`dotnet publish src/Ylkm.Android -c Release -r android-arm64 -o fertig`

Ohne Angaben zur Signatur (`AndroidKeyStore`, `AndroidSigningKeyStore`, `AndroidSigningKeyAlias`, `AndroidSigningStorePass`, `AndroidSigningKeyPass`)
entsteht eine Fassung mit Testschlüssel, die sich nicht über eine anders signierte installieren lässt.

**Veröffentlichen:** Signatur über SignPath und GitHub Actions sowie der Weg in den Play Store stehen in `docs/VEROEFFENTLICHEN.md`.

## Bedienung

| Taste | Wirkung |
|---|---|
| Strg+F | Suchen (Esc beendet die Suche) |
| Esc | Bearbeiten abbrechen, bei Änderungen mit Rückfrage |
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
| Einstellungen | Erscheinung (Hell, Dunkel, Wie Windows), Sprache (Deutsch, English, Wie Windows), automatische Sperre (1, 5, 15, 30 Minuten), Bildschirmaufnahmen erlauben, Vorlagen |
| Hilfe | Kurzanleitung, Tastenkürzel, Backup wieder nutzbar machen, Über YLKM (Lizenzen, Debug-Infos) |

**Suche:** in Namen, nicht sensiblen Inhalten und Notizen. Feldtitel und sensible Inhalte werden nicht durchsucht.

**Verzeichnisinhalt:** Ein Klick auf ein Verzeichnis zeigt rechts, was direkt darin liegt. Doppelklick öffnet dort das nächste Verzeichnis oder die
Tresorschublade. Oben steht der Pfad, ein Klick auf einen Teil davon führt dorthin zurück.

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

**Import aus KeePassXC und KeePass 2:** `.kdbx`-Dateien der Versionen 3.1 und 4 direkt, mit Passwort und bei Bedarf Schlüsseldatei. Der Umweg über eine
unverschlüsselte CSV-Datei entfällt damit. Übernommen werden Gruppen, Namen, Zugangsdaten, eigene Felder, Notizen, TOTP-Schlüssel und Ablaufdatum, nicht aber
Papierkorb, früher gültige Werte und Dateianhänge. Hardware-Schlüssel wie YubiKey werden nicht unterstützt.

**Import aus Textdateien:** In `.txt`-Dateien trennen Leerzeilen die Einträge, die erste Zeile ist der Name, aus `Passwort: geheim` wird ein Feld. `[Banken]` oder
`# Banken` beginnt ein Verzeichnis. Zeilen ohne Bezeichnung kommen verdeckt in das Feld „Weitere Angaben“, weil es Passwörter sein könnten. Enthält die Datei eine
Tabelle, gilt die Zuordnung wie bei CSV.

**Verschieben und kopieren:** Verzeichnisse mit ihrem ganzen Inhalt und Tresorschubladen, einzeln oder mehrere zugleich, mit der Maus oder
über das Rechtsklickmenü („Verschieben nach …“, „Kopieren nach …“). Bei Umschalt+Klick von Tresorschublade zu Tresorschublade bleiben die
Verzeichnisse dazwischen unmarkiert, sonst käme ihr ganzer Inhalt mit. Vor einer Aktion mit mehreren Einträgen entsteht ein Backup.

**Favoriten:** über das Häkchen „Favorit“ in der Tresorschublade oder mit der rechten Maustaste. Sie stehen zusätzlich ganz oben im grünen
Verzeichnis „Favoriten“, das mit dem letzten Favoriten wieder verschwindet. Es ist jeweils dieselbe Tresorschublade, keine Kopie: Änderungen
gelten an beiden Stellen. Umbenennen gilt ebenfalls für beide, eine Kopie entsteht zusätzlich am eigentlichen Ort, verschieben geht nur innerhalb der
Favoriten. Darauf weist YLKM jeweils hin. Gelöscht wird nur am eigentlichen Ort.

**Alles auf- und zuklappen:** mit den beiden Doppelpfeilen über dem Verzeichnis.

**Linien im Verzeichnis:** Kräftige Linien trennen die Einträge der obersten Ebene. Eine feine, eingerückte Linie steht dort, wo unter
Unterverzeichnissen Tresorschubladen folgen. Diese stehen so weit links wie das Verzeichnis, zu dem sie gehören.

**Mehrere löschen:** Das geht nur mit Tresorschubladen, Verzeichnisse lassen sich zur Sicherheit nur einzeln löschen. Vor dem Löschen
erscheint die Liste der Namen, ab 10 muss die Anzahl eingetippt werden. Alles landet im Papierkorb.

**IBAN:** Beim Verlassen des Feldes werden Großbuchstaben und Viererblöcke gesetzt. Hinweise gibt es zu Aufbau,
Stellenzahl des jeweiligen Landes und Prüfziffer. Speichern ist trotzdem immer möglich.

**BIC/SWIFT:** Leerzeichen entfallen, Buchstaben werden groß geschrieben. Hinweise gibt es zum Aufbau nach ISO 9362 und zum Ländercode nach ISO 3166-1.
Das Feld „BIC“ der mitgelieferten Vorlage „Bankverbindung“ bekommt den neuen Typ von selbst, sofern die Vorlage nie geändert wurde. Die Android-Version 1.5.0
zeigt BIC-, MAC- und IP-Felder als Text. Speichert sie den Tresor, können daraus wieder Textfelder werden, der Inhalt bleibt.

**MAC-Adressen:** `fe1234f9ab86` wird zu `FE:12:34:F9:AB:86`. Möglich sind 6 Byte (EUI-48) und 8 Byte (EUI-64), auch mit Bindestrichen, Punkten oder
Leerzeichen eingegeben. Hinweise gibt es zu Stellenzahl und unzulässigen Zeichen.

**IP-Adressen:** IPv4 und IPv6 ohne Prüfung und ohne Umformatierung, auch mit Präfix oder Subnetzmaske, zum Beispiel `192.168.1.10/24` oder `2001:db8:85a3:1::1/64`.

**Kartennummern:** Ziffern werden gruppiert (meist 4-4-4-4). Hinweise gibt es nach ISO/IEC 7812 zu Stellenzahl, erster Ziffer, Herausgeberbereich und
Prüfziffer. „Kopieren“ liefert die Nummer ohne Leerzeichen, wie Bestellformulare sie erwarten.

**Datum:** `110226`, `11022026` oder `11.2.26` wird zu `11.02.2026`. Uneindeutiges wie `11226` wird rot umrandet, vor dem Speichern erscheint eine Rückfrage.
Zweistellige Jahre gelten bis 30 Jahre in der Zukunft, sonst als Vergangenheit.

Alle diese Hinweise verhindern das Speichern nicht, auch eigene Fantasieangaben sind möglich.

**Gleiche Namen:** Im selben Verzeichnis kann ein Name für Tresorschubladen und für Verzeichnisse jeweils nur einmal vorkommen, Groß- und Kleinschreibung zählt nicht.
Das gilt beim Anlegen, Umbenennen und Verschieben. Beim Importieren und Wiederherstellen aus dem Papierkorb bekommt der zweite Eintrag eine Nummer.
Doppelte Namen aus älteren Versionen bleiben bestehen, bis sie umbenannt werden.

**Felder verschieben:** an den Punkten links oder am freien Rand des Feldes mit gedrückter linker Maustaste, sonst mit den Pfeilen.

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
| `src/Ylkm.UI` | Oberfläche, gemeinsam für Windows und Android |
| `src/Ylkm.Desktop` | Windows-Programm |
| `src/Ylkm.Android` | Android-App |
| `grafik` | Programmsymbol als SVG und PNG |
| `tests` | Automatische Tests für Kern, Austausch und Oberfläche |

## Lizenz

Copyright © 2026 Creative House - Jürgen Pruß. YLKM ist freie Software unter der GNU General Public License, Version 3 oder neuer
(Text in `LICENSE`). Es gibt keine Gewährleistung. Quellcode: https://github.com/BanzaiCoder/YLKM

Fremde Bestandteile und ihre Lizenzen stehen in `THIRD-PARTY-NOTICES.txt`, im Programm unter Hilfe > Über YLKM.
Direkt verwendet werden Avalonia 12.2.2, CommunityToolkit.Mvvm 8.4.2, BouncyCastle.Cryptography 2.7.0 und
Microsoft.Win32.SystemEvents 10.0.16, für Android zusätzlich Avalonia.Android 12.2.2 samt AndroidX, nur für die Tests NUnit, NUnit3TestAdapter, Microsoft.NET.Test.Sdk und Avalonia.Headless.NUnit.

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
