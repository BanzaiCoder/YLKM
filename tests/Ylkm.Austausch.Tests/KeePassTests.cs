using System.Text;
using Ylkm.Core;
using Ylkm.Core.Modell;

namespace Ylkm.Austausch.Tests;

/// <summary>
/// Die Dateien unter „Daten“ stammen von KeePassXC selbst (xc, nurschluessel) und von einer unabhängigen Umsetzung in Python,
/// jede wurde mit KeePassXC geöffnet. Die Inhalte sind erfunden.
/// </summary>
public class KeePassTests
{
    private const string Passwort = "Prüf-Passwort 1";

    private static string Pfad(string name) => Path.Combine(AppContext.BaseDirectory, "Daten", name);

    private static Austauschdaten Lesen(string name, string passwort = Passwort, string? schluesseldatei = null)
    {
        var datei = Importdatei.Lesen(Pfad(name));
        Assert.That((datei.Daten, datei.Tabelle), Is.EqualTo(((Austauschdaten?)null, (Tabelle?)null)));
        return KdbxImport.Lesen(datei.Kdbx!, passwort, schluesseldatei is null ? null : File.ReadAllBytes(Pfad(schluesseldatei)));
    }

    private static string Text(Verzeichnis v) => string.Join(" ", v.Unterverzeichnisse.Select(u => $"{u.Name}[{Text(u)}]").Concat(v.Schubladen.Select(s => s.Name)));
    private static string Wert(Tresorschublade s, string bezeichnung) => s.Felder.Single(f => f.Bezeichnung == bezeichnung).Wert;

    [TestCase("argon2d.kdbx", null), TestCase("chacha20.kdbx", null), TestCase("mit-schluesseldatei.kdbx", "schluessel.keyx")]
    public void Version_4(string name, string? schluesseldatei)
    {
        var d = Lesen(name, schluesseldatei: schluesseldatei);
        Assert.That(Text(d.Wurzel), Is.EqualTo("Banken[Depot[Depot X] Giro] Mail"));
        var mail = d.Wurzel.Schubladen.Single();
        Assert.That(string.Join("|", mail.Felder.Take(3).Select(f => f.Bezeichnung)), Is.EqualTo("Webadresse|Benutzername|Passwort"));
        Assert.That(Wert(mail, "Passwort"), Is.EqualTo("geheim ä€ <&>"));
        Assert.That(mail.Felder.Single(f => f.Bezeichnung == "Passwort").Sensibel, Is.True);
        Assert.That(mail.Notizen, Is.EqualTo("Zeile 1\nZeile 2"));
        var pin = mail.Felder.Single(f => f.Bezeichnung == "Kunden-PIN");
        Assert.That((pin.Typ, pin.Sensibel, pin.Wert), Is.EqualTo((Feldtyp.Pin, true, "4711")));
        Assert.That(mail.Felder.Single(f => f.Bezeichnung == "Filiale").Sensibel, Is.False);
        var depot = d.Wurzel.Unterverzeichnisse[0].Unterverzeichnisse[0].Schubladen.Single();
        Assert.That(Wert(depot, "Passwort"), Is.EqualTo("letztes"), "der innere Strom läuft über Verlauf und Papierkorb richtig weiter");
        Assert.That(Wert(depot, "Läuft ab am"), Is.EqualTo("05.03.2027"));
        Assert.That(depot.ErstelltAm.Year, Is.InRange(2026, 2100));
        Assert.That(d.Hinweis, Does.Contain("Papierkorb").And.Contain("Anzahl: 1"));
    }

    [TestCase("version3.kdbx"), TestCase("version3-twofish.kdbx")]
    public void Version_3(string name)
    {
        var d = Lesen(name);
        Assert.That(Text(d.Wurzel), Is.EqualTo("Banken[Giro] Mail"));
        Assert.That(Wert(d.Wurzel.Schubladen.Single(), "Passwort"), Is.EqualTo("neu ä€"));
        Assert.That(Wert(d.Wurzel.Schubladen.Single(), "Webadresse"), Is.EqualTo("https://mail.example.org").Or.EqualTo("mail.example.org"));
        Assert.That(Wert(d.Wurzel.Unterverzeichnisse.Single().Schubladen.Single(), "Passwort"), Is.EqualTo("letztes"));
        Assert.That(d.Wurzel.Schubladen.Single().ErstelltAm, Is.EqualTo(new DateTimeOffset(2020, 1, 2, 3, 4, 5, TimeSpan.Zero)));
        Assert.That(d.Hinweis, Is.Null);
    }

    [Test]
    public void Dateien_von_KeePassXC()
    {
        var giro = Lesen("xc.kdbx").Wurzel.Unterverzeichnisse.Single().Schubladen.Single();
        Assert.That((giro.Name, Wert(giro, "Benutzername"), Wert(giro, "Passwort")), Is.EqualTo(("Giro", "konto", "geheim ä€")));
        Assert.That(Text(Lesen("nurschluessel.kdbx", "", "v2.keyx").Wurzel), Is.EqualTo("Nur[Eins]"));
    }

    [Test]
    public void Falsches_Passwort_und_Beschaedigung()
    {
        foreach (string name in new[] { "argon2d.kdbx", "version3.kdbx", "version3-twofish.kdbx" })
            Assert.Throws<KdbxPasswortException>(() => Lesen(name, "falsch"), name);
        Assert.Throws<KdbxPasswortException>(() => Lesen("mit-schluesseldatei.kdbx"));

        // Jede Stelle verändert oder abgeschnitten: immer eine verständliche Meldung, nie ein Absturz
        var zufall = new Random(1);
        foreach (string name in new[] { "version3.kdbx", "version3-twofish.kdbx" })
        {
            byte[] gut = File.ReadAllBytes(Pfad(name));
            for (int i = 0; i < 300; i++)
            {
                byte[] schlecht = i % 3 == 0 ? gut[..zufall.Next(13, gut.Length)] : [.. gut];
                if (i % 3 != 0) schlecht[zufall.Next(8, i % 3 == 1 ? 230 : gut.Length)] ^= (byte)(1 << zufall.Next(8));
                try { KdbxImport.Lesen(schlecht, Passwort, null); }
                catch (TresorException e) { Assert.That(e.Message, Does.Not.Contain("neu ä€")); }
            }
        }
    }

    /// <summary>Der Kopf ist vor der Eingabe des Passworts ungeprüft: Falsche Angaben dürfen weder abstürzen noch den Rechner lahmlegen.</summary>
    [Test]
    public void Praeparierter_Kopf()
    {
        byte[] gut = File.ReadAllBytes(Pfad("argon2d.kdbx"));
        int Stelle(string name) => gut.AsSpan().IndexOf(Encoding.ASCII.GetBytes(name)) is var i and > 0 ? i + name.Length + 4 : throw new AssertionException(name);
        // falscher Typ: Kennung und Durchläufe als Text
        foreach (string name in new[] { "$UUID", "\u0001\0\0\0I" })
        {
            byte[] schlecht = [.. gut];
            schlecht[Stelle(name) - 4 - name.Length - (name[0] == '$' ? 5 : 1)] = name[0] == '$' ? (byte)0x05 : (byte)0x18;
            Assert.Throws<TresorException>(() => KdbxImport.Lesen(schlecht, Passwort, null), name);
        }
        byte[] langsam = [.. gut];
        BitConverter.TryWriteBytes(langsam.AsSpan(Stelle("\u0001\0\0\0I")), 900L);
        Assert.That(Assert.Throws<TresorException>(() => KdbxImport.Lesen(langsam, Passwort, null))!.Message, Does.Contain("zu aufwendig"));

        // Version 3: anderer Schlüssel für den inneren Strom ergäbe sonst unbemerkt falsche Passwörter. Und ein zu kurzes Salt.
        byte[] alt = File.ReadAllBytes(Pfad("version3.kdbx"));
        for (int pos = 12; alt[pos] != 0; pos += 3 + BitConverter.ToUInt16(alt, pos + 1))
        {
            if (alt[pos] is not (5 or 8)) continue;
            byte[] schlecht = alt[pos] == 8 ? [.. alt] : [.. alt[..(pos + 1)], 31, 0, .. alt[(pos + 4)..]];
            if (alt[pos] == 8) schlecht[pos + 5] ^= 1;
            Assert.That(Assert.Throws<TresorException>(() => KdbxImport.Lesen(schlecht, Passwort, null))!.Message, Does.Contain("beschädigt"), $"Feld {alt[pos]}");
        }
    }

    [Test, CancelAfter(20000)]
    public void Viele_Eintraege_bleiben_schnell()
    {
        var text = new StringBuilder();
        for (int i = 0; i < 20000; i++) text.Append($"[V{i % 5000}]\n\nGleich\nPasswort: x{i}\n\n");
        var d = Importdatei.Lesen(new MemoryStream(Encoding.UTF8.GetBytes(text.ToString())), "a.txt").Daten!;
        Assert.That((d.AnzahlSchubladen, d.AnzahlVerzeichnisse), Is.EqualTo((20000, 5000)));
        var v = new Tresorverwaltung(new TresorDokument());
        var alle = new Verzeichnis { Name = "x" };
        for (int i = 0; i < 20000; i++) alle.Schubladen.Add(new Tresorschublade { Name = "Gleich" });
        v.Importieren(alle, [], null);
        Assert.That(v.Dokument.Wurzel.Schubladen.Select(s => s.Name).Distinct().Count(), Is.EqualTo(20000));
        string breit = string.Join(';', Enumerable.Repeat("a", 2000)) + "\na;b\n";
        Assert.That(Assert.Throws<TresorException>(() => Importdatei.Lesen(new MemoryStream(Encoding.UTF8.GetBytes(breit)), "a.csv"))!.Message, Does.Contain("zu groß"));
        for (int i = 0; i < 40000; i++) alle.Schubladen.Add(new Tresorschublade { Name = "y" });
        Assert.Throws<TresorException>(() => v.Importieren(alle, [], null));
    }

    [Test]
    public void Einfache_Textliste()
    {
        const string text = """
            # Banken

            Giro
            IBAN: DE02120300000000202051
            Passwort: a:b = c
            Notizen: erste Zeile
            zweite Zeile

            [Webseiten]

            Forum

            Benutzer: max
            Kennwort = geheim1
            https://forum.example.org/x?a=b
            ohneBezeichnung

            Titel: Mail
            E-Mail: a@example.org
            Titel: Mail 2
            Website: mail.example.org
            """;
        var d = Importdatei.Lesen(new MemoryStream(Encoding.UTF8.GetBytes(text)), "alt.TXT").Daten!;
        Assert.That(Text(d.Wurzel), Is.EqualTo("Banken[Giro] Webseiten[Forum Mail Mail 2]"));
        var giro = d.Wurzel.Unterverzeichnisse[0].Schubladen.Single();
        Assert.That((giro.Felder[0].Typ, giro.Notizen), Is.EqualTo((Feldtyp.Iban, "erste Zeile\nzweite Zeile")));
        Assert.That((giro.Felder[1].Wert, giro.Felder[1].Sensibel), Is.EqualTo(("a:b = c", true)));
        var forum = d.Wurzel.Unterverzeichnisse[1].Schubladen[0];
        Assert.That(string.Join("|", forum.Felder.Select(f => $"{f.Bezeichnung}={f.Wert.Replace('\n', '/')}:{f.Sensibel}")),
            Is.EqualTo("Benutzername=max:False|Passwort=geheim1:True|Weitere Angaben=https://forum.example.org/x?a=b/ohneBezeichnung:True"), "Unbekanntes bleibt verdeckt und landet nie in den Notizen");
    }

    [Test]
    public void Textdatei_mit_Tabelle()
    {
        var d = Importdatei.Lesen(new MemoryStream(Encoding.UTF8.GetBytes("Name\tBenutzername\tPasswort\r\nMail\tich\tx1\r\n")), "liste.txt");
        Assert.That(d.Tabelle!.Zeilen, Has.Count.EqualTo(1));
        Assert.Throws<TresorException>(() => Importdatei.Lesen(new MemoryStream(Encoding.UTF8.GetBytes("\n\n")), "leer.txt"));
    }
}
