using System.Text.RegularExpressions;
using Ylkm.Core.Modell;

namespace Ylkm.Core.Tests;

[NonParallelizable]
public class SpracheTests
{
    [TearDown]
    public void Deutsch() => Sprache.Setzen(Sprache.Deutsch);

    [Test]
    public void Uebersetzungen_passen_zu_ihren_Schluesseln()
    {
        Assert.That(Sprache.Woerterbuch, Has.Count.GreaterThan(600));
        foreach (var (de, en) in Sprache.Woerterbuch)
        {
            Assert.That(en, Is.Not.Empty, de);
            Assert.That(Platzhalter(en).Except(Platzhalter(de)), Is.Empty, de);
            Assert.That((en.StartsWith(' '), en.EndsWith(' ')), Is.EqualTo((de.StartsWith(' '), de.EndsWith(' '))), de);
            Assert.DoesNotThrow(() => _ = string.Format(en, [.. Enumerable.Repeat<object>(1, 6)]), de);
        }
        static IEnumerable<string> Platzhalter(string text) => Regex.Matches(text, @"\{\d").Select(m => m.Value);
    }

    [Test]
    public void Vorlagen_behalten_ihre_Kennungen()
    {
        var deutsch = Vorlage.Mitgeliefert;
        Sprache.Setzen(Sprache.Englisch);
        var englisch = Vorlage.Mitgeliefert;
        Assert.That(englisch.Select(v => v.Name), Is.EqualTo(new[] { "Account login", "Bank account", "Credit card" }));
        Assert.That(englisch.Select(v => v.Id), Is.EqualTo(deutsch.Select(v => v.Id)));
        Assert.That(englisch.SelectMany(v => v.Felder).Select(f => f.Id), Is.EqualTo(deutsch.SelectMany(v => v.Felder).Select(f => f.Id)));
        Assert.That(englisch.Concat(deutsch).All(v => v.IstMitgeliefert), Is.True);
        Assert.That(Assert.Throws<TresorException>(() => new Tresorverwaltung(TresorDokument.Neu()).Umbenennen(Guid.NewGuid(), "x"))!.Message, Is.EqualTo("The item was not found."));
    }
}
