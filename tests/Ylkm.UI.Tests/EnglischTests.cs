using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.NUnit;
using Avalonia.VisualTree;
using Ylkm.Core;
using Ylkm.Core.Modell;
using Ylkm.Core.Speicherung;
using Ylkm.UI.Mobil;
using Ylkm.UI.ViewModels;
using Ylkm.UI.Views;

namespace Ylkm.UI.Tests;

/// <summary>Anzeigesprache Englisch: nirgends bleibt ein deutscher Text stehen und nichts wird abgeschnitten.</summary>
public class EnglischTests : OberflaechenTest
{
    private void AllesEnglisch(string wo)
    {
        Warten();
        var deutsch = Sprache.Woerterbuch.Where(p => p.Key != p.Value).Select(p => p.Key).ToHashSet();
        foreach (var c in Fenster.GetVisualDescendants().OfType<Control>().Where(c => c.IsEffectivelyVisible))
        {
            foreach (string? text in new[] { (c as TextBlock)?.Text, AutomationProperties.GetName(c), ToolTip.GetTip(c) as string, (c as TextBox)?.PlaceholderText, (c as Umrandung)?.Titel })
            {
                if (string.IsNullOrEmpty(text) || text is "Deutsch" or "ä ö ü ß § €" or "Sprache (Language)" || text.Contains("Creative House")) continue;
                Assert.That(deutsch, Does.Not.Contain(text), $"{wo}: „{text}“");
                Assert.That(text.Any(z => "äöüÄÖÜß„".Contains(z)), Is.False, $"{wo}: „{text}“");
            }
        }
    }

    private void Dialoge(Action<string> pruefen)
    {
        void Zeigen(string name, Action oeffnen)
        {
            oeffnen();
            WartenBis(() => Haupt.Dialog is not null);
            Bild($"e-{(Haupt.IstMobil ? "m" : "w")}-{name}");
            pruefen(name);
            while (Haupt.Dialog is { } d) { d.Schliessen(); Warten(); }
        }
        Zeigen("neu", () => Tresor.NeueSchubladeCommand.Execute(null));
        Zeigen("vorlagen", () => Haupt.VorlagenCommand.Execute(null));
        Zeigen("vorlage", () => _ = Tresor.VorlageBearbeitenAsync(Tresor.Vorlagen[1]));
        Zeigen("hilfe", () => Haupt.HilfeCommand.Execute(Hilfethema.Kurzanleitung));
        Zeigen("backup", () => Haupt.HilfeCommand.Execute(Hilfethema.Backup));
        Zeigen("tasten", () => Haupt.HilfeCommand.Execute(Hilfethema.Tastenkuerzel));
        Zeigen("passwort", () => Haupt.MasterpasswortAendernCommand.Execute(null));
        Zeigen("papierkorb", () => Tresor.PapierkorbOeffnenCommand.Execute(null));
        Zeigen("export", () => Haupt.ExportierenCommand.Execute(Austauschformat.Xml));
        Zeigen("kdbx", () => _ = Haupt.ZeigenAsync(new KdbxDialog("alt.kdbx", () => Task.FromResult<(string, byte[])?>(null), (_, _) => Task.FromResult<string?>(null))));
        Zeigen("generator", () => _ = Haupt.ZeigenAsync(new GeneratorDialog(Haupt.Kopieren) { Fortgeschritten = true }));
    }

    [AvaloniaTest]
    public void Windows()
    {
        Sprache.Setzen(Sprache.Englisch);
        StartenMitTresor();
        AllesEnglisch("Start");
        Anlegen("Banks", true);
        Anlegen("Checking", false, "Bank account");
        ((TresorViewModel)Haupt.Inhalt).Schublade!.AbbrechenCommand.Execute(null);
        Warten();
        Tresor.FavoritUmschaltenCommand.Execute(null);
        Warten();
        Bild("e-w-haupt");
        AllesEnglisch("Hauptansicht");
        Tresor.Schublade!.BearbeitenCommand.Execute(null);
        Bild("e-w-bearbeiten");
        AllesEnglisch("Bearbeiten");
        Tresor.Schublade.AbbrechenCommand.Execute(null);
        Dialoge(AllesEnglisch);
        Haupt.SperrenCommand.Execute(null);
        WartenBis(() => Haupt.Inhalt is StartViewModel);
        Bild("e-w-start");
        AllesEnglisch("Gesperrt");
    }

    [AvaloniaTest]
    public void Android()
    {
        Sprache.Setzen(Sprache.Englisch);
        Finger = new Fingerattrappe();
        TresorSitzung.Erstellen(new DateiSpeicher(Pfad), Passwort).Dispose();
        MobilStarten(360, 760, Pfad);
        AllesEnglisch("Start");
        Bild("e-m-start");
        Tippen(Passwort);
        Taste(Avalonia.Input.Key.Enter);
        WartenBis(() => Haupt.Dialog is FrageDialog);
        Pruefen("Finger");
        Haupt.Dialog!.Schliessen();
        Warten();
        _ = Tresor.NeueSchubladeCommand.ExecuteAsync(null);
        Warten();
        ((NameDialog)Haupt.Dialog!).Vorlage = ((NameDialog)Haupt.Dialog!).Vorlagen!.Single(v => v.Name == "Credit card");
        Tippen("Card");
        Taste(Avalonia.Input.Key.Enter);
        Warten();
        Mobil.OeffnenCommand.Execute(Knoten("Card"));
        WartenBis(() => Mobil.Offen is not null);
        if (!Mobil.Offen!.IstBearbeitung) Mobil.Offen.BearbeitenCommand.Execute(null);
        Warten();
        Bild("e-m-bearbeiten");
        Pruefen("Bearbeiten");
        Mobil.Offen!.NotizenEntwurf = "x";
        Mobil.Zurueck();
        Warten();
        Bild("e-m-ungespeichert");
        Pruefen("Ungespeichert");
        ((UngespeichertDialog)Haupt.Dialog!).VerwerfendCommand.Execute(null);
        Warten();
        Pruefen("Schublade");
        foreach (var bereich in new[] { Bereich.Favoriten, Bereich.Generator, Bereich.Mehr })
        {
            Mobil.BereichWaehlenCommand.Execute(bereich);
            Warten();
            Bild("e-m-" + bereich);
            Pruefen(bereich.ToString());
        }
        Dialoge(Pruefen);

        void Pruefen(string wo)
        {
            AllesEnglisch(wo);
            foreach (var t in Fenster.GetVisualDescendants().OfType<TextBlock>().Where(t => t.IsEffectivelyVisible && t.Bounds.Width > 0 && t.TextTrimming == Avalonia.Media.TextTrimming.None && !string.IsNullOrEmpty(t.Text)
                && t.FindAncestorOfType<Button>() is not null))
                Assert.That(t.TextLayout.Width, Is.LessThanOrEqualTo((t.GetVisualParent() as Control)!.Bounds.Width + 1), $"{wo}: „{t.Text}“ ist abgeschnitten");
            foreach (var b in Fenster.GetVisualDescendants().OfType<Button>().Where(b => b.IsEffectivelyVisible && b.Bounds.Width > 0))
                Assert.That(b.TranslatePoint(new Point(b.Bounds.Width, 0), Fenster)!.Value.X, Is.LessThanOrEqualTo(Fenster.Bounds.Width + 0.6), $"{wo}: {b.Content}");
        }
    }

    [AvaloniaTest]
    public void Umschalten_waehrend_ein_Tresor_offen_ist()
    {
        StartenMitTresor();
        Anlegen("Banken", true);
        var vorher = Fenster.Content;
        Haupt.SpracheWaehlenCommand.Execute("en");
        Warten();
        Assert.That(Fenster.Content, Is.Not.SameAs(vorher).And.InstanceOf<HauptView>());
        Assert.That(Fenster.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Banken"), Is.True, "der Tresor bleibt offen");
        AllesEnglisch("nach dem Umschalten");
        Bild("e-w-umgeschaltet");
        Assert.That(Dienste.Einstellungen.Laden(Path.Combine(Ordner, "einstellungen.json")).Sprache, Is.EqualTo("en"));
        Haupt.SpracheWaehlenCommand.Execute("de");
        Warten();
        Assert.That(Knopf("+ Verzeichnis").IsEffectivelyVisible, Is.True);
    }
}
